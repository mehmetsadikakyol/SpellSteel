using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;
using ForgeOfMagic.Core;

namespace ForgeOfMagic.Board
{
    // Board/menü hero görseli. useVideo açıksa ırka göre tek idle videosunu LOOP eder (+ victory/defeat), kapalıysa sabit sprite.
    // Irkı maçtan ApplyHeroId(hero.id) ile alır (per-side doğru kaynak).
    //
    // VideoPlayer bu objede DEĞİL: HeroVideoPool'dan BİR KEZ kiralanır (havuzda sabit 2 VideoPlayer → en fazla 2 HW decoder,
    // create/destroy churn'ü yok → Android decoder sızıntısı/siyah-ekran kök çözümü). Idle tek klip + isLooping=true →
    // klip değişmez → re-prepare/donma yok. Başlangıçta rastgele 0–5sn seek offset → aynı ırktan 2 hero senkron oynamaz.
    // Android'de (decoder darboğazı) idle yerine lowResolutionIdle oynar. Düşük cihazda (<1GB) video kapalı → statik.
    //
    // Güvenlik ağı: decoder hata verirse (errorReceived) ya da ~2.5s'de ilk kare gelmezse statik sprite'a düşer.
    public class HeroVideoController : MonoBehaviour
    {
        [System.Serializable]
        public class RaceVisuals
        {
            public string    race;                  // human | undead | tower | chaos | nature | inferno
            public Sprite    staticSprite;          // video kapalıyken; boşsa HeroSpriteLibrary.ForRace(race)
            public VideoClip  idleClip;             // tek idle (loop; variety klip-içinde gömülü)
            public VideoClip  lowResolutionIdle;    // Android'de bu oynar (boşsa idleClip)
            public VideoClip  victoryClip;
            public VideoClip  lowResolutionVictory; // Android'de bu oynar (boşsa victoryClip)
            public VideoClip  defeatClip;
            public VideoClip  lowResolutionDefeat;  // Android'de bu oynar (boşsa defeatClip)
        }

        [Header("Mod")]
        public bool useVideo;                    // açık: video; kapalı: sabit sprite
        public bool idleVideoRandomSeek = true;  // idle başında rastgele 0–5sn seek → aynı ırktan 2 hero senkron oynamaz. Battle menu'de tek hero var → kapat (seek atlaması orada görünür).

        [Header("Hedefler")]
        public Image    staticImage;          // video kapalıyken görünür
        public RawImage videoImage;           // video açıkken görünür (RenderTexture'a çizilir)

        [Header("Irk görselleri (6 ırk)")]
        public RaceVisuals[] races;

        [Header("Editör önizleme (opsiyonel)")]
        public string previewRace;            // doluysa Start'ta uygulanır; maç ApplyHeroId ile ezer

        enum Mode { Idle, Victory, Defeat }

        VideoPlayer   _vp;         // havuzdan kiralanan VideoPlayer (null = kiralanmadı/low)
        RenderTexture _rt;         // controller'a ait; kiralanan VP buna çizer
        RaceVisuals   _current;
        Mode          _mode;
        double        _seekOffset;   // idle başlangıç seek offset'i (prepareCompleted'ta uygulanır)
        Coroutine     _frameWatch;
        bool          _rtPrimed;     // RT'ye en az bir kare çizildi mi? false iken video görünür yapılmaz (siyah flaş önlenir)

        // Low cihazda (Android, <1GB) video zorla kapalı → sadece statik sprite (decoder + RT belleği yok).
        bool UseVideoActive => useVideo && !ForgeOfMagic.Core.DeviceProfile.IsLowEnd;

        void Awake()
        {
            // Eski [RequireComponent(VideoPlayer)]'dan kalma VideoPlayer varsa kaldır (artık havuzdan kiralıyoruz).
            var leftover = GetComponent<VideoPlayer>();
            if (leftover != null) Destroy(leftover);
            EnsureVideoPlayer();
        }

        // Havuzdan VideoPlayer kirala + RT'yi kur/bağla. Idempotent: battle menu'de parent'ın OnEnable'ı bu objenin
        // Awake'inden ÖNCE ApplyRace çağırabiliyor → orada da garantiye alınır, yoksa _vp null kalıp statik'e düşerdi.
        void EnsureVideoPlayer()
        {
            if (_vp != null || !UseVideoActive) return;
            _vp = HeroVideoPool.Instance.Acquire(this, null, OnVideoError);   // idle loop → clip-ended switch yok
            _vp.prepareCompleted += OnPrepared;                              // seek offset uygula + Play
            var sizer = AnyClip();
            if (sizer != null)
            {
                _rt = new RenderTexture((int)sizer.width, (int)sizer.height, 0);
                _vp.targetTexture = _rt;
                if (videoImage) videoImage.texture = _rt;
            }
        }

        void Start()
        {
            if (!string.IsNullOrEmpty(previewRace)) ApplyRace(previewRace);
        }

        // "hero_undead_001" → "undead" → ApplyRace
        public void ApplyHeroId(string heroId)
        {
            if (string.IsNullOrEmpty(heroId)) return;
            var parts = heroId.Split('_');
            if (parts.Length >= 2) ApplyRace(parts[1]);
        }

        public void ApplyRace(string race)
        {
            EnsureVideoPlayer();   // menü açılışında da garanti (parent OnEnable → child Awake'inden önce)
            _current = EntryFor(race);
            _mode    = Mode.Idle;

            if (_vp != null && PlatformIdle() != null)
                ShowVideoIdle();
            else
                ShowStatic(race);
        }

        public void PlayVictory() => PlayOneShot(Mode.Victory, _current == null ? null : PlatformClip(_current.victoryClip, _current.lowResolutionVictory));
        public void PlayDefeat()  => PlayOneShot(Mode.Defeat,  _current == null ? null : PlatformClip(_current.defeatClip,  _current.lowResolutionDefeat));

        void PlayOneShot(Mode mode, VideoClip clip)
        {
            if (_vp == null || clip == null) return;   // sabit mod / low / klip yok
            _mode = mode;
            _vp.isLooping = false;   // victory/defeat bir kez oynar, son karede durur
            _seekOffset = 0;         // baştan oyna
            BeginVideo(clip);
        }

        void ShowVideoIdle()
        {
            var clip = PlatformIdle();
            // Rastgele 0–5sn seek offset → aynı ırktan 2 hero bağımsız loop fazında olur, birebir aynı oynamaz.
            // (isLooping'te faz korunur: ikisi aynı anda 0'a dönmez, offset her döngüde sürer.) Battle menu'de kapalı → 0'dan oynar, atlama yok.
            _seekOffset = idleVideoRandomSeek ? Random.Range(0f, Mathf.Min(5f, (float)clip.length)) : 0;
            _vp.isLooping = true;
            BeginVideo(clip);
        }

        // Oynatmayı başlat + görünürlüğü zamanla. RT hiç render edilmediyse (ilk-ever oynatış: maç açılışı / battle menu
        // açılışı) videoyu HEMEN gösterme — boş/siyah RT 1-2 kare görünürdü; statik sprite'ı tut, ilk kare RT'ye düşünce
        // (FirstFrameWatchdog) RevealVideo ile geç. RT primed'se (sonraki ırk/victory/defeat geçişleri) anında göster:
        // RT eski kareyi koruduğu için siyah flaş olmaz.
        void BeginVideo(VideoClip clip)
        {
            if (_rtPrimed) RevealVideo();
            else           ShowStaticSprite(_current != null ? _current.race : null);
            StartPrepared(clip);
        }

        VideoClip PlatformIdle() => _current == null ? null : PlatformClip(_current.idleClip, _current.lowResolutionIdle);

        // Android'de düşük-çöz. varyant (varsa), diğer platformlarda (desktop/iOS) normal klip.
        static VideoClip PlatformClip(VideoClip normal, VideoClip lowRes)
            => Application.platform == RuntimePlatform.Android && lowRes != null ? lowRes : normal;

        // Klibi hazırla (Stop → aynı klipte bile prepareCompleted yeniden tetiklensin), hazır olunca OnPrepared seek+Play yapar.
        void StartPrepared(VideoClip clip)
        {
            _vp.Stop();
            _vp.clip = clip;
            _vp.Prepare();
        }

        void OnPrepared(VideoPlayer vp)
        {
            if (_seekOffset > 0.0) vp.time = _seekOffset;
            vp.Play();
            StartFrameWatch();
        }

        // Fallback / video-yok: video'yu durdur, frame-watch'ı kes, statik sprite'a sabitle.
        void ShowStatic(string race)
        {
            if (_vp != null && _vp.isPlaying) _vp.Stop();   // VP'yi bırakma, sadece durdur
            if (_frameWatch != null) { StopCoroutine(_frameWatch); _frameWatch = null; }
            ShowStaticSprite(race);
        }

        // Yalnız görünürlük: statik sprite'ı göster, video'yu gizle (VP'ye dokunmaz — deferred reveal "tut" aşamasında kullanılır).
        void ShowStaticSprite(string race)
        {
            if (videoImage) videoImage.gameObject.SetActive(false);
            if (staticImage)
            {
                var sprite = _current?.staticSprite != null ? _current.staticSprite : HeroSpriteLibrary.ForRace(race);
                if (sprite != null) staticImage.sprite = sprite;
                staticImage.gameObject.SetActive(true);
            }
        }

        // RT'de kare hazır olunca: video'yu göster, statik'i gizle.
        void RevealVideo()
        {
            if (staticImage) staticImage.gameObject.SetActive(false);
            if (videoImage)  videoImage.gameObject.SetActive(true);
        }

        // ── Fallback (güvenlik ağı) ────────────────────────
        void StartFrameWatch()
        {
            if (_frameWatch != null) StopCoroutine(_frameWatch);
            _frameWatch = StartCoroutine(FirstFrameWatchdog());
        }

        // Decoder tükenir/bozulur ve Unity errorReceived ateşlemezse sadece siyah kalır → ~2.5s'de kare gelmezse statik.
        IEnumerator FirstFrameWatchdog()
        {
            float t = 0f;
            while (t < 2.5f)
            {
                if (_vp != null && _vp.isPlaying && _vp.frame > 1)   // kare akıyor → RT dolu, sağlıklı
                {
                    _rtPrimed = true;
                    RevealVideo();   // ilk-ever oynatışta statik → video geçişi tam burada; RT artık siyah değil
                    _frameWatch = null;
                    yield break;
                }
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            _frameWatch = null;
            FallbackToStatic();
        }

        void OnVideoError(VideoPlayer vp, string message) => FallbackToStatic();

        void FallbackToStatic() => ShowStatic(_current != null ? _current.race : null);

        // RT boyutunu kurmak için platforma uygun ilk idle klibi (tüm ırklar aynı çözünürlük varsayımı).
        VideoClip AnyClip()
        {
            if (races == null) return null;
            foreach (var r in races)
                if (r != null) { var c = PlatformClip(r.idleClip, r.lowResolutionIdle); if (c != null) return c; }
            foreach (var r in races)
                if (r != null)
                {
                    var v = PlatformClip(r.victoryClip, r.lowResolutionVictory); if (v != null) return v;
                    var d = PlatformClip(r.defeatClip,  r.lowResolutionDefeat);  if (d != null) return d;
                }
            return null;
        }

        RaceVisuals EntryFor(string race)
        {
            if (races == null || string.IsNullOrEmpty(race)) return null;
            foreach (var r in races) if (r != null && r.race == race) return r;
            return null;
        }

        void OnDestroy()
        {
            if (_vp != null) { _vp.prepareCompleted -= OnPrepared; HeroVideoPool.ReleaseOwner(this); _vp = null; }
            if (_rt) { _rt.Release(); _rt = null; }
        }
    }
}

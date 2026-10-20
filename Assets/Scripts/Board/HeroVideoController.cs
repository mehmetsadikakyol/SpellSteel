using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;
using ForgeOfMagic.Core;

namespace ForgeOfMagic.Board
{
    // Board/menü hero görseli. useVideo açıksa ırka göre video oynatır (rastgele idle playlist + victory/defeat),
    // kapalıysa sabit sprite. Irkı maçtan ApplyHeroId(hero.id) ile alır (per-side doğru kaynak).
    //
    // VideoPlayer kendi objesinde DEĞİL: oyun boyunca sabit 2 VideoPlayer'lık HeroVideoPool'dan kiralanır (round-robin) →
    // en fazla 2 HW decoder yaşar, create/destroy churn'ü yok (Android decoder sızıntısı/siyah-ekran kök çözümü).
    // Kiralama video oynarken yapılır, statik'e geçince / gizlenince / yok olunca geri bırakılır.
    //
    // Güvenlik ağı: decoder yine de hata verirse (errorReceived) ya da ~2.5s'de ilk kare gelmezse statik sprite'a düşer.
    public class HeroVideoController : MonoBehaviour
    {
        [System.Serializable]
        public class RaceVisuals
        {
            public string      race;          // human | undead | tower | chaos | nature | inferno
            public Sprite      staticSprite;  // video kapalıyken; boşsa HeroSpriteLibrary.ForRace(race)
            public VideoClip[] idleClips;     // rastgele idle playlist (hepsi aynı çözünürlük)
            public VideoClip   victoryClip;
            public VideoClip   defeatClip;
        }

        [Header("Mod")]
        public bool useVideo;                 // açık: video; kapalı: sabit sprite

        [Header("Hedefler")]
        public Image    staticImage;          // video kapalıyken görünür
        public RawImage videoImage;           // video açıkken görünür (RenderTexture'a çizilir)

        [Header("Irk görselleri (6 ırk)")]
        public RaceVisuals[] races;

        [Header("Editör önizleme (opsiyonel)")]
        public string previewRace;            // doluysa Start'ta uygulanır; maç ApplyHeroId ile ezer

        enum Mode { Idle, Victory, Defeat }

        VideoPlayer   _vp;         // havuzdan kiralanan VideoPlayer (kirada değilken null)
        RenderTexture _rt;         // controller'a ait; kiralanan VP buraya çizer
        RaceVisuals   _current;
        Mode          _mode;
        int           _lastIdle = -1;
        Coroutine     _frameWatch;

        // Low cihazda (Android, <1GB) video zorla kapalı → sadece statik sprite (decoder + RT belleği yok).
        bool UseVideoActive => useVideo && !ForgeOfMagic.Core.DeviceProfile.IsLowEnd;

        void Awake()
        {
            // Eski [RequireComponent(VideoPlayer)]'dan kalma VideoPlayer varsa kaldır — artık havuzdan kiralıyoruz,
            // bu objede VP OLMAMALI (kalırsa kendi başına decoder tutup "max 2" garantisini bozabilir).
            var leftover = GetComponent<VideoPlayer>();
            if (leftover != null) Destroy(leftover);
        }

        void Start()
        {
            if (!string.IsNullOrEmpty(previewRace)) ApplyRace(previewRace);
        }

        void OnEnable()
        {
            // disable→enable sonrası (ör. battle menu paneli yeniden açılınca) idle video modundaysak kiralayıp devam et.
            if (_mode == Mode.Idle && UseVideoActive && _current != null
                && _current.idleClips != null && _current.idleClips.Length > 0)
                ShowVideoIdle();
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
            _current = EntryFor(race);
            _mode    = Mode.Idle;

            if (UseVideoActive && _current != null && _current.idleClips != null && _current.idleClips.Length > 0)
                ShowVideoIdle();
            else
                ShowStatic(race);
        }

        public void PlayVictory() => PlayOneShot(Mode.Victory, _current?.victoryClip);
        public void PlayDefeat()  => PlayOneShot(Mode.Defeat,  _current?.defeatClip);

        void PlayOneShot(Mode mode, VideoClip clip)
        {
            if (!UseVideoActive || clip == null) return;   // sabit modda, low cihazda veya klip yoksa dokunma
            _mode = mode;
            AcquireVideoPlayer();
            EnsureRenderTexture(clip);
            if (staticImage) staticImage.gameObject.SetActive(false);
            if (videoImage)  videoImage.gameObject.SetActive(true);
            _vp.clip = clip;
            _vp.Play();
            StartFrameWatch();
        }

        void ShowVideoIdle()
        {
            if (staticImage) staticImage.gameObject.SetActive(false);
            AcquireVideoPlayer();
            EnsureRenderTexture(FirstClip());
            if (videoImage) videoImage.gameObject.SetActive(true);
            _lastIdle = -1;
            PlayNextIdle();
            StartFrameWatch();
        }

        void PlayNextIdle()
        {
            if (_vp == null) return;
            var clips = _current.idleClips;
            int i;
            if (clips.Length == 1 || _lastIdle < 0) i = Random.Range(0, clips.Length);
            else { i = Random.Range(0, clips.Length - 1); if (i >= _lastIdle) i++; }   // arka arkaya aynısı gelmesin
            _lastIdle = i;
            _vp.clip = clips[i];
            _vp.Play();
        }

        void OnClipEnded(VideoPlayer vp)
        {
            if (_mode == Mode.Idle && _vp != null) PlayNextIdle();   // victory/defeat: son karede durur
        }

        void ShowStatic(string race)
        {
            ReleaseVideoPlayer();
            if (videoImage) videoImage.gameObject.SetActive(false);
            if (staticImage)
            {
                var sprite = _current?.staticSprite != null ? _current.staticSprite : HeroSpriteLibrary.ForRace(race);
                if (sprite != null) staticImage.sprite = sprite;
                staticImage.gameObject.SetActive(true);
            }
        }

        // ── Havuz kiralama ─────────────────────────────────
        void AcquireVideoPlayer()
        {
            if (_vp == null) _vp = HeroVideoPool.Instance.Acquire(this, OnClipEnded, OnVideoError);
        }

        void ReleaseVideoPlayer()
        {
            if (_frameWatch != null) { StopCoroutine(_frameWatch); _frameWatch = null; }
            if (_vp != null) { HeroVideoPool.Instance.Release(this); _vp = null; }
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
                if (_vp != null && _vp.isPlaying && _vp.frame > 1) { _frameWatch = null; yield break; }   // kare akıyor → sağlıklı
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            _frameWatch = null;
            FallbackToStatic();
        }

        void OnVideoError(VideoPlayer vp, string message) => FallbackToStatic();

        void FallbackToStatic() => ShowStatic(_current != null ? _current.race : null);

        // ── RenderTexture (controller'a ait; kiralanan VP buraya çizer) ──
        void EnsureRenderTexture(VideoClip clip)
        {
            if (clip == null || _vp == null) return;
            int w = (int)clip.width, h = (int)clip.height;
            if (_rt != null && (_rt.width != w || _rt.height != h)) { _rt.Release(); _rt = null; }
            if (_rt == null) _rt = new RenderTexture(w, h, 0);
            if (videoImage) videoImage.texture = _rt;
            _vp.targetTexture = _rt;
        }

        VideoClip FirstClip()
        {
            if (_current == null) return null;
            if (_current.idleClips != null && _current.idleClips.Length > 0 && _current.idleClips[0] != null)
                return _current.idleClips[0];
            return _current.victoryClip != null ? _current.victoryClip : _current.defeatClip;
        }

        RaceVisuals EntryFor(string race)
        {
            if (races == null || string.IsNullOrEmpty(race)) return null;
            foreach (var r in races) if (r != null && r.race == race) return r;
            return null;
        }

        void OnDisable()
        {
            ReleaseVideoPlayer();   // controller gizlenince decoder'ı bırak (OnEnable video modunda yeniden kiralar)
        }

        void OnDestroy()
        {
            ReleaseVideoPlayer();
            if (_rt) { _rt.Release(); _rt = null; }
        }
    }
}

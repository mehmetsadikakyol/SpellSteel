using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Playables;
using ForgeOfMagic.Cards;
using ForgeOfMagic.Board;    // CardView
using ForgeOfMagic.Network;  // ChestOpenResult

namespace ForgeOfMagic.MainMenu
{
    // Tam-ekran luck-chest açılış sekansı. Server açılışı ÖNCEDEN karar verir (ChestOpenResult: tapResults + finalStar + card);
    // bu view sadece oynatır. 3 faz:
    //   1) TAP   — ırkın 3D prefab'ı spawn edilip IDLE'da gösterilir (PlayableDirector Timeline'ı 0'da duraklatılır → kapak
    //              kapalı, Explosion timeline-gated kapalı; Loot/Activation ambient partikülleri döner = idle). Ayrı perspektif
    //              kamera (chestCamera) prefab'ı RenderTexture'a çizer, chestRender RawImage'ta gösterilir. Oyuncu chest'e tap atar
    //              (hak = tapResults.Length): true → yıldız +1 (pop+ses), false → "olmadı" sesi. Sonuç belli, heyecan oynatımda.
    //              (3D rig bağlı değilse büyük 2D ikon fallback gösterilir.)
    //   2) OPEN  — son tap'te director.Play() → Timeline açılışı (kapak + Explosion patlaması). Chest reveal boyunca açık kalır.
    //   3) REVEAL — kart overshoot pop-in (CardView) + rarity'ye göre ödül sesi. Boşluğa tıkla → kapat (onDismiss → market tazele).
    //
    // GÖRÜNÜRLÜK: MarketRewardView ile aynı — SetActive DEĞİL, CanvasGroup (GameObject hep aktif → coroutine sorunsuz).
    //
    // 3D KURULUM (bir kez, Inspector): (a) yeni Layer "ChestRender"; (b) perspektif Camera → sadece o Layer'ı culle,
    //    Clear Flags=Solid Color (alpha 0 → şeffaf burst), targetTexture=yeni RenderTexture, başta enabled kapalı;
    //    (c) o RenderTexture'ı chestRender (RawImage).texture'a ver; (d) chestAnchor = kameranın önünde boş Transform (Layer=ChestRender),
    //    prefab buraya spawn edilir; (e) chest'i aydınlatan bir Light (Layer=ChestRender, culling mask o Layer). Spawn edilen prefab'ın
    //    tüm child'ları runtime'da chestAnchor'ın Layer'ına alınır → kamera yalnız chest'i görür, menü kamerası görmez.
    //    3D alanları boş bırakılırsa OPEN fazı atlanır (tap + reveal yine çalışır → aşamalı kurulum/test mümkün).
    [RequireComponent(typeof(CanvasGroup))]
    public class ChestOpenView : MonoBehaviour
    {
        enum Phase { Hidden, Tapping, Opening, Revealed }

        [Header("Görünürlük")]
        [Tooltip("Boşsa bu GameObject'teki CanvasGroup otomatik kullanılır.")]
        public CanvasGroup canvasGroup;
        public Button       dismissButton;   // reveal sonrası tıkla-kapat (tam-ekran şeffaf buton önerilir)

        [Header("Tap fazı — chest + yıldız")]
        public Button          tapButton;     // chest'in üstündeki buton; tap fazında yıldızı yükseltir
        [Tooltip("Sadece FALLBACK — 3D rig (prefab+kamera) bağlıysa kullanılmaz; 3D yoksa büyük 2D ikon gösterilir.")]
        public Image           chestIcon;     // 2D chest görseli (ırka göre) — 3D rig yoksa fallback
        public RectTransform   chestShake;    // tap'te sarsılan kök (boşsa chestRender → yoksa chestIcon rect'i)
        public float           shakeDuration = 0.22f;
        public float           shakeMagnitude = 14f;

        [Header("Yıldız sırası (soldan sağa 1..5 bağla)")]
        public Image[] starIcons;
        public Sprite  starFilled;
        public Sprite  starEmpty;
        public float   starPopDuration = 0.3f;
        [Tooltip("Upgrade hit: yıldız scale up/down tepe değeri (1 → tepe → 1 punch).")]
        public float   starHitScale    = 1.5f;
        [Tooltip("Tap → hit gecikmesi (sn). Hit hemen başlamaz; sesin patlama noktasına denk gelsin diye bekler.")]
        public float   starHitDelay    = 1f;
        [Tooltip("Tap başına minimum TOPLAM süre (sn) — bir sonraki tap bu kadar sonra mümkün. Hit bu sürenin içinde olur, kalanı beklenir.")]
        public float   tapCooldown     = 2f;

        [Header("Tap göstergeleri (CR-tarzı — kaç tap kaldı; alta bağla)")]
        [Tooltip("Soldan sağa ? yuvarlakları (en çok 5). Gerekli sayı kadarı gösterilir; sırası geçen 'used' olur, sıradaki zıplar.")]
        public Image[] tapIndicators;
        public Sprite  tapAvailableSprite;   // ? (basılabilir)
        public Sprite  tapUsedSprite;        // boş/koyu yuvarlak (sırası geçti)
        public float   tapSpacing      = 150f;   // ? göstergeleri arası yatay mesafe; gösterilen sayıya göre x=0'da merkezlenir
        public float   tapBounceHeight = 12f;
        public float   tapBounceSpeed  = 6f;
        [Tooltip("Açılış tap'i için 'Tap to open' metni (CR-tarzı). Tüm star-roll'lar bitince görünür, star-roll sırasında gizli. İçine localize TMP koy.")]
        public GameObject openPrompt;

        [Header("Chest 2D ikonu (ırka göre)")]
        public Sprite humanChest;
        public Sprite undeadChest;
        public Sprite chaosChest;
        public Sprite towerChest;
        public Sprite natureChest;
        public Sprite infernoChest;

        [Header("Open fazı — 3D chest (RenderTexture)")]
        public RawImage  chestRender;    // chestCamera'nın RenderTexture'ını gösterir
        public Camera    chestCamera;    // perspektif; sadece chestAnchor Layer'ını culler; GameObject'i kod aç/kapatır (idle+açılışta açık)
        public Transform chestAnchor;    // prefab'ın spawn edileceği nokta (dedicated Layer). Öne bakış ChestCamera'nın konumuyla ayarlanır (chest döndürülmez).
        [Tooltip("Idle loop penceresi (Timeline saniye; 6 chest aynı Lootbox_Chest timeline'ı). Spawn→Idle oynar, idle burada döner; son tap'te Open'a geçer.")]
        public float     idleLoopStart = 2.2f;
        public float     idleLoopEnd   = 3.6f;
        public float     openDuration  = 3.5f;   // idleLoopEnd'ten Timeline sonuna kadar açılış süresi (Open ~5.9'da biter)

        [Header("Arka plan (ChestCamera içinde → RT opak → şeffaf-RT additive partikül artefaktı biter)")]
        [Tooltip("Sadece sprite bağla. Kod bir SpriteRenderer kurar (built-in sprite materyali → pembe olmaz, material yok). Tek/standalone sprite.")]
        public Sprite    backgroundSprite;
        [Tooltip("Arka planın kameradan uzaklığı — kamera↔chest mesafesinden DAHA UZAK olmalı, yoksa chest arkada kalır.")]
        public float     backgroundDistance = 8f;

        [Header("Open fazı — 3D chest prefab (ırka göre)")]
        public GameObject humanChestPrefab;
        public GameObject undeadChestPrefab;
        public GameObject chaosChestPrefab;
        public GameObject towerChestPrefab;
        public GameObject natureChestPrefab;
        public GameObject infernoChestPrefab;

        [Header("Reveal fazı — kart")]
        public RectTransform cardHolder;   // pop-scale edilen kart kökü
        public CardView      cardView;     // kazanılan kartı gösterir
        public float         popDuration = 0.5f;

        [Header("Ses")]
        public AudioSource audioSource;
        [Tooltip("Chest ekranı BG müziği CLIP'i (loop). Kod kendi AudioSource'unu kurar (ayrıca eklemene gerek yok). Girişte menü müziği pause, çıkışta resume.")]
        public AudioClip bgMusic;
        [Range(0f, 1f)] public float bgMusicVolume = 0.5f;   // BG müzik baz ses (× Music seviyesi)
        [Range(0f, 1f)] public float volume = 1f;
        public AudioClip tapUpgrade;     // tap → yıldız yükseldi
        public AudioClip tapNoUpgrade;   // tap → yükselmedi
        public AudioClip chestOpenSound; // 3D burst anı
        [Tooltip("Kart görünürken (CardHolder açılıp pop'larken) çalan ek ses — rarity reveal sesinden ayrı.")]
        public AudioClip cardRevealSound;
        public AudioClip revealCommon;
        public AudioClip revealRare;
        public AudioClip revealEpic;
        public AudioClip revealLegendary;
        public AudioClip revealMythic;

        Phase         _phase = Phase.Hidden;
        ChestOpenResult _result;
        int           _tapIndex;
        int           _currentStar;
        bool          _tapBusy;
        Coroutine     _co;
        System.Action _onDismiss;
        Vector3       _cardBaseScale = Vector3.one;
        Vector2       _chestBasePos;
        int           _tapTotal;
        Vector2[]     _tapBase;
        AudioSource   _bgMusicSource;

        void Awake()
        {
            if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
            if (dismissButton != null) dismissButton.onClick.AddListener(Dismiss);
            if (tapButton != null)     tapButton.onClick.AddListener(OnTap);
            if (cardHolder != null)  _cardBaseScale = cardHolder.localScale;
            if (chestShake == null) chestShake = chestRender != null ? chestRender.rectTransform : (chestIcon != null ? chestIcon.rectTransform : null);
            if (chestShake != null)  _chestBasePos = chestShake.anchoredPosition;
            if (tapIndicators != null)
            {
                _tapBase = new Vector2[tapIndicators.Length];
                for (int i = 0; i < tapIndicators.Length; i++)
                    if (tapIndicators[i] != null) _tapBase[i] = tapIndicators[i].rectTransform.anchoredPosition;
            }
            if (audioSource != null)
            {
                audioSource.spatialBlend = 0f;
                audioSource.volume       = 1f;
                audioSource.playOnAwake  = false;
                ForgeOfMagic.Core.AudioSettings.RegisterSfx(audioSource);
            }
            HideRender();
            SetVisible(false);
        }

        void OnEnable()  { SetVisible(false); _phase = Phase.Hidden; HideRender(); }
        void OnDisable() { if (_co != null) { StopCoroutine(_co); _co = null; } ClearChest(); ExitAudio(); }

        // Satın al = aç: server ChestOpenResult döndü → sekansı başlat. onDismiss = kapanınca (market gold/claimed tazele).
        public void Play(ChestOpenResult result, System.Action onDismiss = null)
        {
            if (result == null || !result.ok || !isActiveAndEnabled) return;
            _result    = result;
            _onDismiss = onDismiss;
            EnterAudio();   // menü müziğini pause + chest BG müziğini çal
            if (_co != null) StopCoroutine(_co);
            _co = StartCoroutine(TapPhase());
        }

        // Girişte: menü müziğini pause + chest ekranı BG müziğini (loop) çal (Music seviyesine saygılı).
        void EnterAudio()
        {
            FindFirstObjectByType<MainMenuManager>()?.PauseMusic();
            if (bgMusic == null) return;
            if (_bgMusicSource == null)
            {
                _bgMusicSource = gameObject.AddComponent<AudioSource>();
                _bgMusicSource.clip        = bgMusic;
                _bgMusicSource.loop        = true;
                _bgMusicSource.playOnAwake = false;
            }
            _bgMusicSource.volume = bgMusicVolume * ForgeOfMagic.Core.AudioSettings.Music;
            if (!_bgMusicSource.isPlaying) _bgMusicSource.Play();
        }

        // Çıkışta: chest BG müziğini durdur + menü müziğini resume.
        void ExitAudio()
        {
            if (_bgMusicSource != null && _bgMusicSource.isPlaying) _bgMusicSource.Stop();
            FindFirstObjectByType<MainMenuManager>()?.ResumeMusic();
        }

        // ── Faz 1: TAP ────────────────────────────────
        IEnumerator TapPhase()
        {
            _tapIndex    = 0;
            _tapBusy     = false;
            _tapTotal    = _result.tapResults.Length + 1;   // star-roll tap'leri + 1 ekstra açılış tap'i
            _currentStar = Mathf.Clamp(_result.startStar, 0, StarCount);

            // 3D chest spawn → Timeline oynar (Spawn→Idle); Idle penceresi loop'lanır. 3D rig yoksa 2D ikon fallback.
            bool has3D = SpawnChest();
            if (chestIcon != null)
            {
                if (has3D) chestIcon.enabled = false;
                else { chestIcon.sprite = IconFor(_result.race); chestIcon.enabled = chestIcon.sprite != null; }
            }
            if (tapButton != null)     tapButton.gameObject.SetActive(true);       // tap fazında aç
            if (dismissButton != null) dismissButton.gameObject.SetActive(false);  // dismiss açılış animasyonu bitene kadar kapalı
            if (chestShake != null) chestShake.anchoredPosition = _chestBasePos;
            ApplyStars(_currentStar);
            SetupTapIndicators();
            if (openPrompt != null) openPrompt.SetActive(false);

            ResetRevealVisuals();
            SetVisible(true);
            _phase = Phase.Tapping;
            if (has3D) StartCoroutine(IdleLoop());   // phase set edildikten SONRA başlat
            StartCoroutine(TapBounceLoop());

            // Overlay fade-in + chest pop-in; sonrası oyuncunun tap'ini bekler.
            float t = 0f, dur = Mathf.Max(0.05f, popDuration);
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                if (canvasGroup != null) canvasGroup.alpha = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / dur), 3f);
                yield return null;
            }
            if (canvasGroup != null) canvasGroup.alpha = 1f;
            _co = null;   // bundan sonrası tap-driven (OnTap)
        }

        void OnTap()
        {
            if (_phase != Phase.Tapping || _tapBusy || _result?.tapResults == null) return;
            if (_tapIndex >= _tapTotal) return;
            bool isOpenTap = _tapIndex >= _result.tapResults.Length;   // star-roll'lardan sonraki tap = açılış
            bool upgraded  = !isOpenTap && _result.tapResults[_tapIndex];
            if (!isOpenTap) MarkTapUsed(_tapIndex);   // açılış tap'inin göstergesi yok
            _tapIndex++;
            StartCoroutine(TapRoutine(upgraded, isOpenTap));
        }

        IEnumerator TapRoutine(bool upgraded, bool isOpenTap)
        {
            _tapBusy = true;   // cooldown: animasyon bitene kadar yeni tap yok
            float started = Time.unscaledTime;

            if (!isOpenTap)
            {
                bool doUpgrade = upgraded && _currentStar < StarCount;
                int idx = _currentStar;   // dolacak yıldız (varsa)
                if (doUpgrade) _currentStar++;
                PlaySound(doUpgrade ? tapUpgrade : tapNoUpgrade);   // ses tap anında (patlamaya build-up)
                yield return Shake();
                float wait = Mathf.Max(0f, starHitDelay - shakeDuration), t = 0f;   // hit'i sesin patlamasına denk getir
                while (t < wait) { t += Time.unscaledDeltaTime; yield return null; }
                if (doUpgrade) yield return StarHit(idx);   // scale up/down hit — sesin patlamasında
                while (Time.unscaledTime - started < tapCooldown) yield return null;   // tap başına min toplam süre → kalanı bekle
            }
            else yield return Shake();   // açılış tap'i — sadece sarsıntı

            _tapBusy = false;
            if (!isOpenTap && _tapIndex >= _result.tapResults.Length) HideTapIndicators();   // son star-roll bitti → ? ve circle'lar kaybolsun ("Tap to open" gelir)
            if (isOpenTap) _co = StartCoroutine(OpenPhase());   // ekstra açılış tap'i → tam açılış
        }

        IEnumerator Shake()
        {
            if (chestShake == null) { yield break; }
            float t = 0f, dur = Mathf.Max(0.01f, shakeDuration);
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                float damp = 1f - Mathf.Clamp01(t / dur);
                float x = Mathf.Sin(t * 60f) * shakeMagnitude * damp;
                chestShake.anchoredPosition = _chestBasePos + new Vector2(x, 0f);
                yield return null;
            }
            chestShake.anchoredPosition = _chestBasePos;
        }

        IEnumerator StarHit(int idx)
        {
            if (starIcons == null || idx < 0 || idx >= starIcons.Length || starIcons[idx] == null) yield break;
            var img = starIcons[idx];
            if (starFilled != null) img.sprite = starFilled;
            var rt = img.rectTransform;
            float t = 0f, dur = Mathf.Max(0.05f, starPopDuration);
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                float s = 1f + (starHitScale - 1f) * Mathf.Sin(Mathf.Clamp01(t / dur) * Mathf.PI);   // 1 → tepe → 1 (hit punch)
                rt.localScale = Vector3.one * s;
                yield return null;
            }
            rt.localScale = Vector3.one;
        }

        // ── Tap göstergeleri (CR-tarzı) ───────────────
        void SetupTapIndicators()
        {
            if (tapIndicators == null) return;
            int count = _result.tapResults.Length;   // açılış tap'i (son) göstergesiz → sadece star-roll'lar kadar ?
            for (int i = 0; i < tapIndicators.Length; i++)
            {
                if (tapIndicators[i] == null) continue;
                bool show = i < count;
                tapIndicators[i].gameObject.SetActive(show);
                if (show)
                {
                    tapIndicators[i].sprite = tapAvailableSprite;
                    // Sayıya göre x=0'da merkezle: 3 tap → -150/0/150, 5 tap → -300/-150/0/150/300. Y Inspector'daki gibi korunur.
                    float y = (_tapBase != null && i < _tapBase.Length) ? _tapBase[i].y : tapIndicators[i].rectTransform.anchoredPosition.y;
                    Vector2 pos = new Vector2((i - (count - 1) * 0.5f) * tapSpacing, y);
                    tapIndicators[i].rectTransform.anchoredPosition = pos;
                    if (_tapBase != null && i < _tapBase.Length) _tapBase[i] = pos;   // bounce bu merkezlenmiş konuma dönsün
                }
            }
        }

        void HideTapIndicators()
        {
            if (tapIndicators == null) return;
            foreach (var t in tapIndicators) if (t != null) t.gameObject.SetActive(false);
        }

        void MarkTapUsed(int i)
        {
            if (tapIndicators == null || i < 0 || i >= tapIndicators.Length || tapIndicators[i] == null) return;
            tapIndicators[i].sprite = tapUsedSprite;
            if (_tapBase != null && i < _tapBase.Length) tapIndicators[i].rectTransform.anchoredPosition = _tapBase[i];   // bounce offset temizle
        }

        // Sıradaki göstergeyi tap beklenirken zıplatır (busy'ken base'de durur). Tap fazı bitince hepsi base'e döner.
        IEnumerator TapBounceLoop()
        {
            while (_phase == Phase.Tapping)
            {
                int c = _tapIndex;
                bool openReady = c >= _result.tapResults.Length;   // star-roll'lar bitti → açılış tap'i sırası
                if (openPrompt != null) openPrompt.SetActive(openReady && !_tapBusy);   // "Tap to open" (animasyon yokken)
                if (!openReady && tapIndicators != null && c < tapIndicators.Length
                    && tapIndicators[c] != null && _tapBase != null && c < _tapBase.Length)
                {
                    float off = _tapBusy ? 0f : Mathf.Abs(Mathf.Sin(Time.unscaledTime * tapBounceSpeed)) * tapBounceHeight;
                    tapIndicators[c].rectTransform.anchoredPosition = _tapBase[c] + new Vector2(0f, off);
                }
                yield return null;
            }
            if (openPrompt != null) openPrompt.SetActive(false);
            if (tapIndicators != null && _tapBase != null)
                for (int i = 0; i < tapIndicators.Length && i < _tapBase.Length; i++)
                    if (tapIndicators[i] != null) tapIndicators[i].rectTransform.anchoredPosition = _tapBase[i];
        }

        // ── Faz 2: OPEN (Timeline açılışı) ────────────
        // Tap fazında spawn edilmiş chest'in Timeline'ını baştan oynatır → kapak + patlama. Chest reveal boyunca
        // açık kalır (temizlenmez; kart onun önünde pop'lar). Dismiss'te temizlenir.
        IEnumerator OpenPhase()
        {
            _phase = Phase.Opening;
            PlaySound(chestOpenSound);
            if (tapButton != null) tapButton.gameObject.SetActive(false);  // reveal'da dismiss'i engellemesin

            // Idle'dan Open'a atla: director zaten oynuyor → idleLoopEnd'ten ileri Open çalar (kapak açılır + Explosion + loot).
            if (_director != null)
            {
                _director.time = idleLoopEnd;
                float t = 0f;
                while (t < openDuration) { t += Time.unscaledDeltaTime; yield return null; }
            }
            else if (chestIcon != null) chestIcon.enabled = false;   // 2D fallback: ikonu kapat

            _co = StartCoroutine(RevealPhase());
        }

        // ── Faz 3: REVEAL (kart) ──────────────────────
        IEnumerator RevealPhase()
        {
            if (cardHolder != null) cardHolder.gameObject.SetActive(true);   // kartı şimdi göster (pop-in)
            PlaySound(cardRevealSound);   // kart görünürken ek ses (rarity sesinden ayrı)
            if (cardView != null && _result.card != null)
            {
                cardView.Setup(_result.card, 0);   // art'ı kendi kanonik yolundan yükler (DeviceProfile.CardArtUrl)
                cardView.SetScaleImmediate(1f);     // CardView'in kendi pop'unu iptal et — pop bizde (cardHolder)
                cardView.cardButton?.onClick.RemoveAllListeners();
            }
            PlayRevealSound(_result.card != null ? _result.card.Rarity : Rarity.Common);

            if (cardHolder != null)
            {
                float t = 0f, dur = Mathf.Max(0.05f, popDuration);
                while (t < dur)
                {
                    t += Time.unscaledDeltaTime;
                    cardHolder.localScale = _cardBaseScale * Mathf.LerpUnclamped(0.3f, 1f, OutBack(Mathf.Clamp01(t / dur)));
                    yield return null;
                }
                cardHolder.localScale = _cardBaseScale;
            }
            _phase = Phase.Revealed;
            if (dismissButton != null) dismissButton.gameObject.SetActive(true);   // açılış+reveal bitti → dismiss aktif (tam ekran)
            _co = null;
        }

        public void Dismiss()
        {
            if (_phase != Phase.Revealed) return;   // sadece reveal'dan sonra kapanır
            _phase = Phase.Hidden;
            if (_co != null) { StopCoroutine(_co); _co = null; }
            HideRender();
            ClearChest();
            ExitAudio();   // chest BG müziğini durdur + menü müziğini resume
            StartCoroutine(DismissRoutine());
        }

        IEnumerator DismissRoutine()
        {
            float t = 0f, dur = 0.2f, a0 = canvasGroup != null ? canvasGroup.alpha : 1f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                if (canvasGroup != null) canvasGroup.alpha = Mathf.Lerp(a0, 0f, t / dur);
                yield return null;
            }
            SetVisible(false);
            _onDismiss?.Invoke();
        }

        // ── 3D chest instance yönetimi ────────────────
        GameObject       _chest;
        PlayableDirector _director;
        GameObject       _bg;

        // Irkın 3D prefab'ını chestAnchor'a spawn eder, Timeline'ı baştan oynatır (Spawn→Idle), kamera+RawImage'ı açar.
        // Idle, IdleLoop() ile idleLoopStart..idleLoopEnd arasında döner; OpenPhase idleLoopEnd'e atlayıp Open'a geçer.
        // Tek instance → respawn yok (director oynadığı için 2-mesh/2-chest oluşmaz). 3D rig eksikse false (2D ikon fallback).
        bool SpawnChest()
        {
            var prefab = PrefabFor(_result.race);
            if (prefab == null || chestCamera == null || chestRender == null || chestAnchor == null) return false;
            ClearChest();
            _chest = Instantiate(prefab, chestAnchor);
            _chest.transform.localPosition = Vector3.zero;
            _chest.transform.localRotation = Quaternion.identity;   // doğal yön; öne bakış ChestCamera konumuyla ayarlanır (chest döndürülmez → render bozulmaz)
            SetLayerRecursively(_chest, chestAnchor.gameObject.layer);
            _director = _chest.GetComponentInChildren<PlayableDirector>(true);
            if (_director != null) { _director.enabled = true; _director.time = 0; _director.Play(); }
            chestCamera.gameObject.SetActive(true);
            chestRender.gameObject.SetActive(true);
            SetupBackground();
            return true;
        }

        // Idle animasyonunu loop'la: director idleLoopEnd'i geçince idleLoopStart'a sar (tap fazı boyunca).
        IEnumerator IdleLoop()
        {
            while (_phase == Phase.Tapping)
            {
                if (_director != null && _director.time >= idleLoopEnd) _director.time = idleLoopStart;
                yield return null;
            }
        }

        void ClearChest()
        {
            _director = null;
            if (_chest != null) { Destroy(_chest); _chest = null; }
        }

        // ChestCamera'nın önüne kadrajı dolduran bir SpriteRenderer kurar (backgroundSprite). Built-in sprite materyali kullanır
        // → Shader.Find YOK, pembe olmaz, material gerekmez. RT opak → additive partikül artefaktı yok. Chest ÖNDE kalır
        // (backgroundDistance > kamera↔chest mesafesi; sortingOrder çok düşük → tüm partiküllerin arkasında).
        void SetupBackground()
        {
            if (backgroundSprite == null || chestCamera == null) return;
            SpriteRenderer sr;
            if (_bg == null)
            {
                _bg = new GameObject("ChestBackground(auto)");
                _bg.transform.SetParent(chestCamera.transform, false);
                _bg.layer = (chestAnchor != null ? chestAnchor : chestCamera.transform).gameObject.layer;
                sr = _bg.AddComponent<SpriteRenderer>();
                sr.sortingOrder = -100;   // chest + partiküllerin arkasında
            }
            else sr = _bg.GetComponent<SpriteRenderer>();
            sr.sprite = backgroundSprite;
            _bg.transform.localPosition = new Vector3(0f, 0f, backgroundDistance);
            _bg.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);   // kameraya dönük (ayna değil)
            var b = backgroundSprite.bounds.size;
            float h = 2f * backgroundDistance * Mathf.Tan(chestCamera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            if (b.x > 0f && b.y > 0f) _bg.transform.localScale = new Vector3((h * chestCamera.aspect) / b.x, h / b.y, 1f);
        }

        void HideRender()
        {
            if (chestCamera != null) chestCamera.gameObject.SetActive(false);
            if (chestRender != null) chestRender.gameObject.SetActive(false);
        }

        // Reveal kartını (küçük) ve yıldız ölçeklerini sıfır-durumdan başlat (stale görsel/ölçek kalmasın).
        void ResetRevealVisuals()
        {
            if (cardHolder != null) { cardHolder.localScale = _cardBaseScale * 0.3f; cardHolder.gameObject.SetActive(false); }   // kart reveal'a kadar gizli
            if (starIcons != null)
                foreach (var s in starIcons) if (s != null) s.rectTransform.localScale = Vector3.one;
        }

        static void SetLayerRecursively(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform c in go.transform) SetLayerRecursively(c.gameObject, layer);
        }

        // ── Yardımcılar ───────────────────────────────
        int StarCount => starIcons != null ? starIcons.Length : 5;

        void ApplyStars(int star)
        {
            if (starIcons == null) return;
            for (int i = 0; i < starIcons.Length; i++)
                if (starIcons[i] != null)
                    starIcons[i].sprite = i < star ? starFilled : starEmpty;
        }

        void SetVisible(bool v)
        {
            if (canvasGroup == null) return;
            canvasGroup.alpha          = v ? 1f : 0f;
            canvasGroup.interactable   = v;
            canvasGroup.blocksRaycasts = v;
        }

        void PlaySound(AudioClip clip)
        {
            if (audioSource != null && clip != null) audioSource.PlayOneShot(clip, volume);
        }

        void PlayRevealSound(Rarity r)
        {
            AudioClip clip = r switch
            {
                Rarity.Mythic    => revealMythic ?? revealLegendary ?? revealEpic ?? revealRare ?? revealCommon,
                Rarity.Legendary => revealLegendary ?? revealEpic ?? revealRare ?? revealCommon,
                Rarity.Epic      => revealEpic ?? revealRare ?? revealCommon,
                Rarity.Rare      => revealRare ?? revealCommon,
                _                => revealCommon,
            };
            PlaySound(clip);
        }

        Sprite IconFor(string race) => (race ?? "").ToLowerInvariant() switch
        {
            "human"   => humanChest,
            "undead"  => undeadChest,
            "chaos"   => chaosChest,
            "tower"   => towerChest,
            "nature"  => natureChest,
            "inferno" => infernoChest,
            _         => null,
        };

        GameObject PrefabFor(string race) => (race ?? "").ToLowerInvariant() switch
        {
            "human"   => humanChestPrefab,
            "undead"  => undeadChestPrefab,
            "chaos"   => chaosChestPrefab,
            "tower"   => towerChestPrefab,
            "nature"  => natureChestPrefab,
            "inferno" => infernoChestPrefab,
            _         => null,
        };

        static float OutBack(float x)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
        }
    }
}

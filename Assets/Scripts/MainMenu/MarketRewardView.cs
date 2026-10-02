using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using ForgeOfMagic.Cards;
using ForgeOfMagic.Board;    // CardView
using ForgeOfMagic.Network;  // ImageLoader

namespace ForgeOfMagic.MainMenu
{
    // Market'ten kart alınca "piyango kazandın" reveal: karartma (CanvasGroup fade) + kartın overshoot'lu pop-in'i +
    // Card Effects paketi partikülleri (vfx) + rarity'ye göre ödül sesi. Boşluğa/karta tıkla → kapanır (dismissButton).
    //
    // GÖRSEL: efektler bu asset paketinin PARTIKÜL prefab'larından gelir (Image-tabanlı glow/rays YOK). Partikül
    // Overlay canvas'ta render OLMAZ → canvas Screen Space - Camera olmalı (menü canvas'ı Camera'ya çevrildi).
    //
    // GÖRÜNÜRLÜK: panel SetActive DEĞİL — CanvasGroup (alpha/interactable/blocksRaycasts). Böylece bu script'in
    // GameObject'i HEP AKTİF kalır → StartCoroutine "inactive" hatası vermez. NOT: CanvasGroup partikülü GİZLEMEZ →
    // partikül Play/Stop ile yönetilir (prefab'da Play On Awake KAPALI olsun; gizliyken StopVfx ile temizlenir).
    //
    // KURULUM: tam-ekran reward root (HEP AKTİF) → CanvasGroup + bu script. Çocuklar: dismissButton (tam-ekran şeffaf
    // tıkla-kapat), cardHolder (pop-scale, içinde CardView), VFX prefab'ı (kök ParticleSystem'leri vfx[]'e).
    // MarketManager.rewardView alanına ver.
    [RequireComponent(typeof(CanvasGroup))]
    public class MarketRewardView : MonoBehaviour
    {
        [Header("Görünürlük")]
        [Tooltip("Boşsa bu GameObject'teki CanvasGroup otomatik kullanılır.")]
        public CanvasGroup canvasGroup;
        public Button       dismissButton;  // tıklayınca kapat (tam-ekran şeffaf buton önerilir)
        [Tooltip("Tam-ekran şeffaf Button (kartın ARKASINA koy) — karta tıklamadan boşluğa/kartın etrafına tıklayınca kapatır. DeckBuilder/Market preview backdrop'uyla aynı.")]
        public Button       previewBackdrop;

        [Header("Card")]
        public RectTransform cardHolder;    // pop-scale edilen kart görsel kökü
        public CardView      cardView;      // opsiyonel — tam kart göster (Setup edilir)
        public Image         cardArt;       // opsiyonel — CardView yoksa sadece art bu Image'e yüklenir

        [Header("Particle VFX (Card Effects paketi)")]
        [Tooltip("Panele koyduğun VFX prefab'ının KÖK ParticleSystem'i/leri. Reveal'da Play, kapanınca Stop.\n" +
                 "Prefab'da Play On Awake KAPALI olsun (gizliyken görünmesin). Canvas Screen Space - Camera olmalı.")]
        public ParticleSystem[] vfx;

        [Header("Ses (rarity'ye göre; üst yoksa alttakine düşer)")]
        public AudioSource audioSource;
        [Range(0f, 1f)] public float volume = 1f;   // ödül sesi seviyesi (1 = full)
        public AudioClip   revealCommon;
        public AudioClip   revealRare;
        public AudioClip   revealEpic;
        public AudioClip   revealLegendary;
        public AudioClip   revealMythic;

        [Header("Zamanlama")]
        public float popDuration = 0.5f;    // karartma fade + kart pop-in süresi (s)

        Coroutine     _co;
        bool          _showing;
        System.Action _onDismiss;
        Vector3       _cardBaseScale = Vector3.one;   // CardHolder'ın editördeki ölçeği (pop bunun HEDEFİ; 1'e ezmez)

        void Awake()
        {
            if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
            if (dismissButton != null) dismissButton.onClick.AddListener(Dismiss);
            if (previewBackdrop != null) previewBackdrop.onClick.AddListener(Dismiss);
            if (cardHolder != null) _cardBaseScale = cardHolder.localScale;   // editör değerini (ör. 2.5) yakala
            if (audioSource != null)
            {
                audioSource.spatialBlend = 0f;   // 2D UI sesi → mesafeyle kısılmaz (3D ise dinleyiciye uzak olup kısık gelirdi)
                audioSource.volume       = 1f;   // AudioSource'un kendi kısıcısını aç; seviye 'volume' alanıyla kontrol edilir
                audioSource.playOnAwake  = false;
                ForgeOfMagic.Core.AudioSettings.RegisterSfx(audioSource);   // reveal sesi → SFX seviyesi (base 1 × Sfx, PlayOneShot 'volume' ile ölçekler)
            }
            SetVisible(false);
            StopVfx();   // prefab Play On Awake olsa bile başta partikül çalmasın
        }

        void OnEnable()  { SetVisible(false); _showing = false; StopVfx(); }   // market açılınca gizli başla (stale reveal/partikül kalmasın)
        void OnDisable() { if (_co != null) { StopCoroutine(_co); _co = null; } StopVfx(); }

        // Market'ten kart alınınca çağrılır. onDismiss = kullanıcı kapatınca (opsiyonel).
        public void Play(MarketCard card, System.Action onDismiss = null)
        {
            if (card == null || !isActiveAndEnabled) return;
            _onDismiss = onDismiss;
            if (_co != null) StopCoroutine(_co);
            _co = StartCoroutine(PlayRoutine(card));
        }

        IEnumerator PlayRoutine(MarketCard card)
        {
            _showing = true;

            // Kart görseli
            var url = !string.IsNullOrEmpty(card.thumb_image_url) ? card.thumb_image_url : card.image_url;
            Image artTarget = null;
            if (cardView != null)
            {
                cardView.Setup(card, 0);
                cardView.SetScaleImmediate(1f);                 // CardView'in kendi pop coroutine'ini iptal et (pop bizde: cardHolder)
                cardView.cardButton?.onClick.RemoveAllListeners();
                artTarget = cardView.artImage;
            }
            else artTarget = cardArt;

            // Önceki reveal'in görselini HEMEN temizle (yeni kart açılırken eski kart görünmesin) + yeni art'ı yükle.
            // Reveal'i art YÜKLENENE kadar bekletiyoruz → panel her zaman DOĞRU kartla açılır (mid-animasyon swap olmaz).
            if (artTarget != null) artTarget.sprite = null;
            bool loaded = false;
            if (artTarget != null && !string.IsNullOrEmpty(url))
                ImageLoader.Instance?.LoadImage(url, artTarget, () => loaded = true);
            else
                loaded = true;
            float waited = 0f;
            while (!loaded && waited < 2f) { waited += Time.unscaledDeltaTime; yield return null; }

            PlayRevealSound(card.Rarity);
            PlayVfx();                                          // Card Effects partikülleri
            SetVisible(true, 0f);                               // etkileşim açık; overlay alpha 0'dan fade

            // Karartma fade-in + kart pop-in (overshoot). Bitince overlay + partikül dismiss'e kadar durur.
            float dur = Mathf.Max(0.05f, popDuration), t = 0f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                float p    = Mathf.Clamp01(t / dur);
                float ease = 1f - Mathf.Pow(1f - p, 3f);
                if (canvasGroup != null) canvasGroup.alpha = ease;
                if (cardHolder  != null) cardHolder.localScale = _cardBaseScale * Mathf.LerpUnclamped(0.3f, 1f, OutBack(p));
                yield return null;
            }
            if (canvasGroup != null) canvasGroup.alpha = 1f;
            if (cardHolder  != null) cardHolder.localScale = _cardBaseScale;   // editördeki ölçeğe otur (1'e DEĞİL)
            _co = null;
        }

        public void Dismiss()
        {
            if (!_showing) return;
            _showing = false;
            if (_co != null) { StopCoroutine(_co); _co = null; }
            StopVfx();   // partikülleri hemen durdur
            StartCoroutine(DismissRoutine());
        }

        IEnumerator DismissRoutine()
        {
            float t = 0f, dur = 0.2f;
            float a0 = canvasGroup != null ? canvasGroup.alpha : 1f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                if (canvasGroup != null) canvasGroup.alpha = Mathf.Lerp(a0, 0f, t / dur);
                yield return null;
            }
            SetVisible(false);
            _onDismiss?.Invoke();
        }

        // Card Effects partikülleri: reveal'da GameObject'i AKTİF et + çal; gizliyken durdur + GameObject'i KAPAT.
        // CanvasGroup partikülü gizlemez → GameObject'i SetActive ile kapatmak tek garantili yol (Play On Awake/loop olsa bile).
        void PlayVfx()
        {
            if (vfx == null) return;
            foreach (var p in vfx)
                if (p != null)
                {
                    p.gameObject.SetActive(true);   // önce aktif et (inactive'ken Play çalışmaz)
                    p.Clear(true);
                    p.Play(true);
                }
        }

        void StopVfx()
        {
            if (vfx == null) return;
            foreach (var p in vfx)
                if (p != null)
                {
                    p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    p.gameObject.SetActive(false);  // görünmesin diye tamamen kapat (reveal'da PlayVfx geri açar)
                }
        }

        // Görünürlük: SetActive DEĞİL, CanvasGroup ile → GameObject hep aktif, coroutine sorunsuz.
        void SetVisible(bool v, float alpha = -1f)
        {
            if (canvasGroup == null) return;
            canvasGroup.alpha          = alpha >= 0f ? alpha : (v ? 1f : 0f);
            canvasGroup.interactable   = v;
            canvasGroup.blocksRaycasts = v;
        }

        void PlayRevealSound(Rarity r)
        {
            if (audioSource == null) return;
            AudioClip clip = r switch
            {
                Rarity.Mythic    => revealMythic ?? revealLegendary ?? revealEpic ?? revealRare ?? revealCommon,
                Rarity.Legendary => revealLegendary ?? revealEpic ?? revealRare ?? revealCommon,
                Rarity.Epic      => revealEpic ?? revealRare ?? revealCommon,
                Rarity.Rare      => revealRare ?? revealCommon,
                _                => revealCommon,
            };
            if (clip != null) audioSource.PlayOneShot(clip, volume);
        }

        // Overshoot ease (easeOutBack): pop hissi — hedefi hafif aşıp yerine oturur.
        static float OutBack(float x)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
        }
    }
}

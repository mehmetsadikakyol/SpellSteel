using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ForgeOfMagic.Network;
using ForgeOfMagic.Core;

namespace ForgeOfMagic.Board
{
    // GameScene'e eklenecek VS loading paneli.
    // NetworkGameManager.LoadGameScene tarafından aktive edilir,
    // tüm resimler preload olunca kapanır.
    public class MatchVSPanel : MonoBehaviour
    {
        public static MatchVSPanel Instance { get; private set; }

        [Header("Player Side")]
        public Image           playerHeroImage;
        public TextMeshProUGUI playerNameText;

        [Header("Opponent Side")]
        public Image           opponentHeroImage;
        public TextMeshProUGUI opponentNameText;

        [Header("Badges (yanyana — kazanılan rozetler)")]
        public Transform   playerBadgeContainer;     // Layout Group (Horizontal) olan parent
        public Transform   opponentBadgeContainer;
        public GameObject  badgeItemPrefab;          // Image içeren prefab (BadgeItemView opsiyonel)
        public BadgeIcon[] badgeIcons;               // rozet id → sprite

        [System.Serializable]
        public class BadgeIcon { public string id; public Sprite sprite; }

        [Header("Status")]
        public TextMeshProUGUI loadingText;
        public Slider          progressBar;   // isteğe bağlı

        [Header("Content Root")]
        public GameObject contentRoot;  // gösterilecek/gizlenecek child panel

        void Awake()
        {
            Instance = this;
            // Sahne yüklenir yüklenmez battlefield'i ÖRT — yoksa loading gelene kadar 1-2 frame battlefield görünür.
            // ShowAndPreloadUrls içeriği doldurur + yükleme bitince gizler.
            if (contentRoot) contentRoot.SetActive(true);
            // Panel tıklamayı engellemesin
            foreach (var img in GetComponentsInChildren<Image>(true))
                img.raycastTarget = false;
        }

        // NetworkGameManager tarafından çağrılır — deck URL'leri server'dan geliyor
        // İsim tek satıra sığmazsa 2. satıra GEÇMESİN, font otomatik küçülsün. Idempotent:
        // ilk çağrıda mevcut fontSize'ı üst sınır alır (gerekirse yarısına kadar küçültür).
        static void FitOneLine(TextMeshProUGUI t)
        {
            if (t == null) return;
            t.enableWordWrapping = false;
            if (!t.enableAutoSizing)
            {
                float baseSize = t.fontSize;
                t.enableAutoSizing = true;
                t.fontSizeMax = baseSize;
                t.fontSizeMin = Mathf.Max(8f, baseSize * 0.5f);
            }
        }

        public IEnumerator ShowAndPreloadUrls(
            string playerHeroId, string playerName,
            string opponentHeroId, string opponentName,
            string[] playerBadges, string[] opponentBadges,
            HashSet<string> imageUrls,
            System.Action onDone)
        {
            if (contentRoot) contentRoot.SetActive(true);
            float shownAt = Time.realtimeSinceStartup;   // minimum gösterim süresi için (aşağıda)

            if (playerNameText)   { playerNameText.text   = playerName;   FitOneLine(playerNameText); }
            if (opponentNameText) { opponentNameText.text = opponentName; FitOneLine(opponentNameText); }
            BuildBadges(playerBadgeContainer,   playerBadges);
            BuildBadges(opponentBadgeContainer, opponentBadges);
            if (loadingText)      loadingText.text       = ForgeOfMagic.Core.Loc.T("Loading...");
            if (progressBar)      progressBar.value      = 0f;

            // Hero portreleri LOCAL sprite (bundle), snapshot hero.id'sine göre (doğru per-side) → ANINDA, network YOK.
            if (playerHeroImage)   { var hs = ForgeOfMagic.Core.HeroSpriteLibrary.ForHeroId(playerHeroId);   if (hs) playerHeroImage.sprite   = hs; }
            if (opponentHeroImage) { var hs = ForgeOfMagic.Core.HeroSpriteLibrary.ForHeroId(opponentHeroId); if (hs) opponentHeroImage.sprite = hs; }

            var loader = ImageLoader.Instance;
            if (loader == null) { onDone?.Invoke(); yield break; }

            int total = imageUrls.Count;
            if (loadingText) loadingText.text = ForgeOfMagic.Core.Loc.T("Loading...");

            // Paralel indirme — tüm requestler aynı anda başlar
            int completed = 0;
            foreach (var url in imageUrls)
            {
                if (!string.IsNullOrEmpty(url))
                    StartCoroutine(LoadParallel(loader, url, () => completed++));
            }

            // Hepsi GERÇEKTEN yüklenene kadar bekle, progress göster. Genel güvenlik tavanı (45s) → bir resim
            // hiç yanıt vermezse panel sonsuza kadar takılmasın (DoLoad başarı/başarısızlıkta onDone tetikler).
            float waited = 0f;
            while (completed < total && waited < 45f)
            {
                waited += Time.deltaTime;
                if (progressBar) progressBar.value = (float)completed / total;
                yield return null;
            }

            if (progressBar) progressBar.value = 1f;
            if (loadingText) loadingText.text   = ForgeOfMagic.Core.Loc.T("Ready!");

            // Kartlar artık LOCAL (bundle) → preload anında bitiyor, loading/VS ekranı flaş yapıyordu. Minimum gösterim
            // süresi: panel açıldığından beri en az 5 sn geçmeden KAPATMA (hızlı yüklemede de VS ekranı otursun).
            // Yavaş yüklemede (≥5s) yine kısa "Ready!" beklemesi kalır. WaitForSecondsRealtime → timeScale'den bağımsız.
            const float minShowSeconds = 5f;
            float remaining = minShowSeconds - (Time.realtimeSinceStartup - shownAt);
            yield return new WaitForSecondsRealtime(remaining > 0.3f ? remaining : 0.3f);

            if (contentRoot) contentRoot.SetActive(false);
            onDone?.Invoke();
        }

        // Kazanılan rozetleri container'a yanyana üret (badgeIcons sırasına göre). Önce eskileri temizle.
        void BuildBadges(Transform container, string[] earned)
        {
            if (container == null || badgeItemPrefab == null || badgeIcons == null) return;
            for (int i = container.childCount - 1; i >= 0; i--) Destroy(container.GetChild(i).gameObject);
            if (earned == null) return;
            foreach (var b in badgeIcons)
            {
                if (b == null || !Has(earned, b.id)) continue;
                var go = Instantiate(badgeItemPrefab, container);
                go.SetActive(true);
                var item = go.GetComponent<ForgeOfMagic.MainMenu.BadgeItemView>();
                if (item) item.Set(b.sprite, null);
                else { var img = go.GetComponentInChildren<Image>(); if (img && b.sprite) img.sprite = b.sprite; }
            }
        }

        static bool Has(string[] earned, string id)
        {
            if (earned == null || string.IsNullOrEmpty(id)) return false;
            foreach (var e in earned) if (e == id) return true;
            return false;
        }

        // Paralel çağrı için — resim GERÇEKTEN yüklenince (veya hata verince) counter artırır. Per-image timeout YOK.
        // Eski 10s/resim timeout'u bug'a yol açıyordu: 60+ resmin coroutine'i aynı anda başlar ama tarayıcı ~6'sını
        // paralel indirir → kuyruktakilerin timer'ı indirme BAŞLAMADAN dolar → 'completed' sahte dolup panel erken
        // kapanır, kartlar beyaz kalırdı. Artık done bekleniyor (DoLoad başarı/başarısızlıkta onDone tetikler).
        IEnumerator LoadParallel(ImageLoader loader, string url, System.Action onDone)
        {
            bool done = false;
            loader.LoadImage(url, null, () => done = true);
            while (!done) yield return null;
            onDone?.Invoke();
        }

        IEnumerator LoadSingle(ImageLoader loader, string url, Image target)
        {
            bool done = false;
            loader.LoadImage(url, target, () => done = true);
            float t = 0f;
            while (!done && t < 5f) { t += Time.deltaTime; yield return null; }
        }
    }
}

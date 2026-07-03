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

        [Header("Status")]
        public TextMeshProUGUI loadingText;
        public Slider          progressBar;   // isteğe bağlı

        [Header("Content Root")]
        public GameObject contentRoot;  // gösterilecek/gizlenecek child panel

        void Awake()
        {
            Instance = this;
            if (contentRoot) contentRoot.SetActive(false);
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
            string playerHeroUrl, string playerName,
            string opponentHeroUrl, string opponentName,
            HashSet<string> imageUrls,
            System.Action onDone)
        {
            if (contentRoot) contentRoot.SetActive(true);

            if (playerNameText)   { playerNameText.text   = playerName;   FitOneLine(playerNameText); }
            if (opponentNameText) { opponentNameText.text = opponentName; FitOneLine(opponentNameText); }
            if (loadingText)      loadingText.text       = "Loading...";
            if (progressBar)      progressBar.value      = 0f;

            var loader = ImageLoader.Instance;
            if (loader == null) { onDone?.Invoke(); yield break; }

            // Hero resimlerini göster — NetworkGameManager bunları sahne yüklenmeden ÖNCE preload ettiği için
            // (ImageLoader cache'i DontDestroyOnLoad) burada cache hit olur → portreler ANINDA gelir, beyaz akma yok.
            if (!string.IsNullOrEmpty(playerHeroUrl))
                yield return StartCoroutine(LoadSingle(loader, playerHeroUrl, playerHeroImage));
            if (!string.IsNullOrEmpty(opponentHeroUrl))
                yield return StartCoroutine(LoadSingle(loader, opponentHeroUrl, opponentHeroImage));

            int total = imageUrls.Count;
            if (loadingText) loadingText.text = $"Loading {total} images...";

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
                if (loadingText) loadingText.text   = $"Loading {completed}/{total}...";
                yield return null;
            }

            if (progressBar) progressBar.value = 1f;
            if (loadingText) loadingText.text   = "Ready!";
            yield return new WaitForSeconds(0.3f);

            if (contentRoot) contentRoot.SetActive(false);
            onDone?.Invoke();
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

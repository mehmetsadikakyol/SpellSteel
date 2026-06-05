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
        }

        // NetworkGameManager tarafından çağrılır
        public IEnumerator ShowAndPreload(
            string playerHeroUrl, string playerName,
            string opponentHeroUrl, string opponentName,
            string playerRace, string opponentRace,
            System.Action onDone)
        {
            if (contentRoot) contentRoot.SetActive(true);

            if (playerNameText)   playerNameText.text   = playerName;
            if (opponentNameText) opponentNameText.text = opponentName;
            if (loadingText)      loadingText.text       = "Loading...";
            if (progressBar)      progressBar.value      = 0f;

            // Hero resimlerini yükle
            var loader = ImageLoader.Instance;
            if (loader == null) { onDone?.Invoke(); yield break; }

            // Önce hero resimlerini hemen göster
            if (!string.IsNullOrEmpty(playerHeroUrl))
                yield return StartCoroutine(LoadSingle(loader, playerHeroUrl, playerHeroImage));
            if (!string.IsNullOrEmpty(opponentHeroUrl))
                yield return StartCoroutine(LoadSingle(loader, opponentHeroUrl, opponentHeroImage));

            // Kart URL'lerini API'den çek
            var allUrls = new HashSet<string>();
            int fetched = 0;
            int total   = 2;

            void CardsDone(System.Collections.Generic.List<ForgeOfMagic.Cards.CardData> cards)
            {
                foreach (var c in cards)
                    if (!string.IsNullOrEmpty(c?.image_url)) allUrls.Add(c.image_url);
                fetched++;
            }

            ApiClient.Instance?.GetCards(playerRace,   cards => CardsDone(cards));
            ApiClient.Instance?.GetCards(opponentRace, cards => CardsDone(cards));

            // Her iki API cevabını bekle
            float timeout = 10f;
            while (fetched < total && timeout > 0f)
            {
                timeout -= Time.deltaTime;
                yield return null;
            }

            if (loadingText) loadingText.text = $"Preloading {allUrls.Count} images...";

            // Tüm kart resimlerini preload et
            int done = 0;
            foreach (var url in allUrls)
            {
                yield return StartCoroutine(LoadSingle(loader, url, null));
                done++;
                if (progressBar) progressBar.value = (float)done / allUrls.Count;
            }

            if (loadingText) loadingText.text = "Ready!";
            yield return new WaitForSeconds(0.3f);

            if (contentRoot) contentRoot.SetActive(false);
            onDone?.Invoke();
        }

        IEnumerator LoadSingle(ImageLoader loader, string url, Image target)
        {
            bool done = false;
            loader.LoadImage(url, target, () => done = true);
            // Cache hit ise zaten done=true, beklemek gerekmez
            float t = 0f;
            while (!done && t < 5f) { t += Time.deltaTime; yield return null; }
        }
    }
}

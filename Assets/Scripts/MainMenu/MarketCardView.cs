using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ForgeOfMagic.Cards;
using ForgeOfMagic.Network;

namespace ForgeOfMagic.MainMenu
{
    // Market slotu kartı — art + fiyat + Buy/Sold butonu + rarity gem + preview. Prefab'a ekle, alanları bağla.
    public class MarketCardView : MonoBehaviour
    {
        [Header("UI")]
        public Image           artImage;
        public TextMeshProUGUI nameText;      // opsiyonel
        public TextMeshProUGUI priceText;     // "25"
        public Button          buyButton;     // alttaki Buy butonu
        public TextMeshProUGUI buyLabel;      // "Buy" / satın alınca "Sold"
        public GameObject      soldOverlay;   // satın alınca gösterilecek overlay — opsiyonel
        public Button          artButton;     // art'a tıklayınca preview
        public Material        grayscaleMaterial;  // sold/kapasite-dolu art'ı için (deck builder ile aynı UI/Grayscale)

        [Header("Rarity gem (opsiyonel)")]
        public Image  rarityGem;
        public Sprite commonGem;
        public Sprite rareGem;
        public Sprite epicGem;
        public Sprite legendaryGem;
        public Sprite mythicGem;

        [Header("Rarity gem glow (opsiyonel — additive)")]
        public Image  rarityGemGlow;   // gem'in ARKASINA additive-blend glow; Image'e additive material ata
        public Sprite commonGemGlow;
        public Sprite rareGemGlow;
        public Sprite epicGemGlow;
        public Sprite legendaryGemGlow;
        public Sprite mythicGemGlow;

        [Header("Race badge (opsiyonel — kartın ırkını gösterir)")]
        [Tooltip("Kartın köşesindeki ırk göstergesi. Sprite kartın ırkına göre seçilir; bilinmeyen/none ırk → gizli.")]
        public Image  raceBadge;
        public Sprite towerRace;
        public Sprite undeadRace;
        public Sprite infernoRace;
        public Sprite chaosRace;
        public Sprite natureRace;
        public Sprite humanRace;

        MarketCard _card;
        public MarketCard Card => _card;
        CanvasGroup _cg;

        static readonly System.Collections.Generic.Dictionary<string, int> COPY_LIMIT =
            new System.Collections.Generic.Dictionary<string, int> { { "common", 3 }, { "rare", 2 }, { "epic", 2 }, { "legendary", 1 }, { "mythic", 1 } };

        public void Setup(MarketCard card, Action<MarketCard> onBuy, Action<MarketCard> onPreview)
        {
            _card = card;
            if (nameText)  nameText.text  = ForgeOfMagic.Core.Loc.T(card.name);
            // Ücretsiz slot (price 0 — ilk slot) "0" yerine "FREE" gösterir.
            if (priceText)
            {
                priceText.enableWordWrapping = false;   // tek satır — "ÜCRETSİZ" 2. satıra düşmesin
                if (!priceText.enableAutoSizing)         // sığmazsa fontu küçült (bir kez kur)
                {
                    priceText.fontSizeMax     = priceText.fontSize;
                    priceText.fontSizeMin     = Mathf.Max(6f, priceText.fontSize * 0.4f);
                    priceText.enableAutoSizing = true;
                }
                priceText.text = card.price <= 0 ? ForgeOfMagic.Core.Loc.T("FREE") : card.price.ToString();
            }

            // Art fade-in (thumb tercih)
            if (_cg == null && !TryGetComponent(out _cg)) _cg = gameObject.AddComponent<CanvasGroup>();
            _cg.alpha = 0f;
            if (artImage) artImage.color = Color.white;
            var imgUrl = !string.IsNullOrEmpty(card.thumb_image_url) ? card.thumb_image_url : card.image_url;
            if (artImage != null && !string.IsNullOrEmpty(imgUrl))
                ImageLoader.Instance?.LoadImage(imgUrl, artImage, FadeIn);
            else
                FadeIn();

            ApplyGem(card.Rarity);
            ApplyRace(card.race);

            // Alınabilir mi: satın ALINMAMIŞ ve kapasite dolu DEĞİL (owned < kopya limiti).
            int limit = COPY_LIMIT.TryGetValue(card.rarity ?? "", out var l) ? l : 1;
            bool available = !card.purchased && card.owned < limit;
            ApplyAvailability(available, card.purchased);

            if (buyButton)
            {
                buyButton.onClick.RemoveAllListeners();
                buyButton.onClick.AddListener(() => onBuy?.Invoke(_card));
            }
            if (buyLabel) buyLabel.text = "Buy";
            if (artButton)
            {
                artButton.onClick.RemoveAllListeners();
                artButton.onClick.AddListener(() => onPreview?.Invoke(_card));
            }
        }

        // available değilse (SOLD veya KAPASİTE DOLU): Buy butonu GİZLİ + art grayscale. Fiyat her zaman görünür.
        void ApplyAvailability(bool available, bool purchased)
        {
            if (buyButton) buyButton.gameObject.SetActive(available);
            if (artImage != null && grayscaleMaterial != null)
                artImage.material = available ? null : grayscaleMaterial;
            if (soldOverlay) soldOverlay.SetActive(purchased);
        }

        // Satın alma başarılı (MarketManager çağırır) → sold state: Buy gizli + grayscale + overlay.
        public void MarkPurchased()
        {
            if (_card != null) _card.purchased = true;
            ApplyAvailability(false, true);
        }

        void FadeIn()
        {
            if (_cg == null) return;
            if (!isActiveAndEnabled) { _cg.alpha = 1f; return; }
            StopCoroutine("FadeCo"); StartCoroutine("FadeCo");
        }
        IEnumerator FadeCo()
        {
            float t = 0f;
            while (t < 0.2f) { t += Time.unscaledDeltaTime; if (_cg) _cg.alpha = Mathf.Clamp01(t / 0.2f); yield return null; }
            if (_cg) _cg.alpha = 1f;
        }

        // Irk badge: kartın ırkına göre sprite. Bilinmeyen / 'none' ırk → badge gizli.
        void ApplyRace(string race)
        {
            if (raceBadge == null) return;
            var sprite = (race ?? "").ToLowerInvariant() switch
            {
                "tower"   => towerRace,
                "undead"  => undeadRace,
                "inferno" => infernoRace,
                "chaos"   => chaosRace,
                "nature"  => natureRace,
                "human"   => humanRace,
                _         => null,
            };
            raceBadge.sprite  = sprite;
            raceBadge.enabled = sprite != null;
        }

        void ApplyGem(Rarity r)
        {
            if (rarityGem == null) return;
            rarityGem.sprite = r switch
            {
                Rarity.Rare      => rareGem,
                Rarity.Epic      => epicGem,
                Rarity.Legendary => legendaryGem,
                Rarity.Mythic    => mythicGem,
                _                => commonGem,
            };

            // Glow katmanı (opsiyonel): glow sprite'ı varsa additive blend ile gem'in ARKASINDA göster; yoksa gizle.
            if (rarityGemGlow != null)
            {
                var glow = r switch
                {
                    Rarity.Rare      => rareGemGlow,
                    Rarity.Epic      => epicGemGlow,
                    Rarity.Legendary => legendaryGemGlow,
                    Rarity.Mythic    => mythicGemGlow,
                    _                => commonGemGlow,
                };
                rarityGemGlow.sprite  = glow;
                rarityGemGlow.enabled = glow != null;
            }
        }
    }
}

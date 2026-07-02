using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ForgeOfMagic.Cards;
using ForgeOfMagic.Network;

namespace ForgeOfMagic.MainMenu
{
    // Deck-builder için HAFİF kart görünümü. In-game Board/CardView'dan bağımsızdır
    // (seçim/saber/hand-layout/kart-oynama mantığı YOK). Hem koleksiyon hem deste grid'inde kullanılır.
    // Prefab'a ekle; alanları Inspector'da bağla.
    public class DeckCardView : MonoBehaviour
    {
        [Header("UI")]
        public TextMeshProUGUI nameText;
        public TextMeshProUGUI manaText;
        public TextMeshProUGUI attackText;
        public TextMeshProUGUI healthText;
        public Image           artImage;
        public TextMeshProUGUI countBadge;   // "1/2" (koleksiyon: destede/limit) veya "x2" (deste) — opsiyonel
        public GameObject      dimOverlay;    // maxlanmış kartı soluklaştıran overlay — opsiyonel
        public Button          button;        // alttaki Add/Remove butonu
        public TextMeshProUGUI buttonLabel;   // butonun içindeki Text (TMP) — "Add"/"Remove"
        public Button          artButton;     // art image üzerindeki buton → tıklayınca büyük preview açılır

        [Header("Rarity gem (opsiyonel)")]
        public Image  rarityGem;
        public Sprite commonGem;
        public Sprite rareGem;
        public Sprite epicGem;
        public Sprite legendaryGem;
        public Sprite mythicGem;

        DeckCardData _card;
        public DeckCardData Card => _card;

        public void Setup(DeckCardData card, string badge, bool dimmed, Action<DeckCardData> onClick,
                          string actionLabel = "", Action<DeckCardData> onPreview = null)
        {
            if (buttonLabel) buttonLabel.text = actionLabel;
            _card = card;

            if (nameText) nameText.text = card.name;
            if (manaText) manaText.text = card.mana_cost.ToString();

            bool minion = card.CardType == CardType.Minion;
            if (attackText) { attackText.gameObject.SetActive(minion); attackText.text = card.attack.ToString(); }
            if (healthText) { healthText.gameObject.SetActive(minion); healthText.text = card.health.ToString(); }

            // Hızlı yüklensin diye 256px thumbnail'i tercih et; yoksa tam görsele düş.
            var imgUrl = !string.IsNullOrEmpty(card.thumb_image_url) ? card.thumb_image_url : card.image_url;
            if (artImage != null)
            {
                // Yüklenene kadar art'ı ŞEFFAF tut (beyaz kutu görünmesin); yüklenince opak yap.
                var col = artImage.color;
                artImage.color = new Color(col.r, col.g, col.b, 0f);
                if (!string.IsNullOrEmpty(imgUrl))
                    ImageLoader.Instance?.LoadImage(imgUrl, artImage, () =>
                    {
                        if (artImage) { var c2 = artImage.color; artImage.color = new Color(c2.r, c2.g, c2.b, 1f); }
                    });
            }

            ApplyGem(card.Rarity);

            if (countBadge) countBadge.text = badge ?? "";
            if (dimOverlay) dimOverlay.SetActive(dimmed);

            if (button)
            {
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(() => onClick?.Invoke(_card));
            }
            if (artButton)
            {
                artButton.onClick.RemoveAllListeners();
                artButton.onClick.AddListener(() => onPreview?.Invoke(_card));
            }
        }

        // Incremental güncelleme — tüm Setup'ı (görsel yükleme dahil) tekrar çalıştırmadan sadece rozet/dim değişir.
        public void SetBadge(string badge) { if (countBadge) countBadge.text = badge ?? ""; }
        public void SetDimmed(bool dimmed) { if (dimOverlay) dimOverlay.SetActive(dimmed); }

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
        }
    }
}

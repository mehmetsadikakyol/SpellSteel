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
        public Button          button;

        [Header("Rarity gem (opsiyonel)")]
        public Image  rarityGem;
        public Sprite commonGem;
        public Sprite rareGem;
        public Sprite epicGem;
        public Sprite legendaryGem;
        public Sprite mythicGem;

        DeckCardData _card;
        public DeckCardData Card => _card;

        public void Setup(DeckCardData card, string badge, bool dimmed, Action<DeckCardData> onClick)
        {
            _card = card;

            if (nameText) nameText.text = card.name;
            if (manaText) manaText.text = card.mana_cost.ToString();

            bool minion = card.CardType == CardType.Minion;
            if (attackText) { attackText.gameObject.SetActive(minion); attackText.text = card.attack.ToString(); }
            if (healthText) { healthText.gameObject.SetActive(minion); healthText.text = card.health.ToString(); }

            if (artImage != null && !string.IsNullOrEmpty(card.image_url))
                ImageLoader.Instance?.LoadImage(card.image_url, artImage);

            ApplyGem(card.Rarity);

            if (countBadge) countBadge.text = badge ?? "";
            if (dimOverlay) dimOverlay.SetActive(dimmed);

            if (button)
            {
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(() => onClick?.Invoke(_card));
            }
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
        }
    }
}

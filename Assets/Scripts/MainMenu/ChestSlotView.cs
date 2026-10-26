using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ForgeOfMagic.Network;

namespace ForgeOfMagic.MainMenu
{
    // Market 6. slot — ırk-temelli luck chest kartı (düz 2D). Chest ikonu (ırka göre) + başlangıç yıldızı + fiyat + Open butonu.
    // 3D açılış TAM EKRAN ChestOpenView'de olur; bu slot sadece günün teklifini gösterir + açılışı tetikler.
    // Prefab'a ekle, alanları bağla; MarketManager.chestSlot alanına ver. Market kartlarıyla (MarketCardView) aynı UI dili.
    public class ChestSlotView : MonoBehaviour
    {
        [Header("UI")]
        public Image           chestIcon;          // ırka göre seçilen chest görseli
        public TextMeshProUGUI priceText;          // "250"
        public Button          openButton;         // satın al = aç
        public TextMeshProUGUI openLabel;          // "Open" / açıldıysa "Opened"
        public GameObject      claimedOverlay;     // bugün açıldıysa gösterilir — opsiyonel
        public Material        grayscaleMaterial;  // açıldıysa ikon grayscale (market kartlarıyla aynı UI/Grayscale)

        [Header("Yıldız sırası (soldan sağa 1..5 bağla)")]
        public Image[] starIcons;
        public Sprite  starFilled;
        public Sprite  starEmpty;

        [Header("Chest ikonu (ırka göre — ChestOpenView'deki 3D prefab'ın 2D karşılığı)")]
        public Sprite humanChest;
        public Sprite undeadChest;
        public Sprite chaosChest;
        public Sprite towerChest;
        public Sprite natureChest;
        public Sprite infernoChest;

        [Header("Race badge (opsiyonel — chest'in ırkını gösterir; market kartlarıyla aynı sprite'lar)")]
        public Image  raceBadge;
        public Sprite towerRace;
        public Sprite undeadRace;
        public Sprite infernoRace;
        public Sprite chaosRace;
        public Sprite natureRace;
        public Sprite humanRace;

        LuckChest _chest;
        public LuckChest Chest => _chest;

        public void Setup(LuckChest chest, Action<LuckChest> onOpen)
        {
            _chest = chest;
            if (chestIcon)
            {
                chestIcon.sprite  = IconFor(chest.race);
                chestIcon.enabled = chestIcon.sprite != null;
            }
            if (priceText) priceText.text = chest.price.ToString();
            ApplyStars(chest.startStar);
            ApplyRace(chest.race);
            ApplyClaimed(chest.opened);

            if (openButton)
            {
                openButton.onClick.RemoveAllListeners();
                openButton.onClick.AddListener(() => onOpen?.Invoke(_chest));
            }
            if (openLabel) openLabel.text = "Open";
        }

        // Açılış başarılı (MarketManager çağırır) → claimed: buton gizli + ikon grayscale + overlay.
        public void MarkOpened()
        {
            if (_chest != null) _chest.opened = true;
            ApplyClaimed(true);
        }

        void ApplyClaimed(bool opened)
        {
            if (openButton) openButton.gameObject.SetActive(!opened);
            if (chestIcon != null && grayscaleMaterial != null)
                chestIcon.material = opened ? grayscaleMaterial : null;
            if (claimedOverlay) claimedOverlay.SetActive(opened);
        }

        // Irk badge: chest'in ırkına göre sprite. Bilinmeyen / 'none' ırk → badge gizli. (MarketCardView ile aynı.)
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

        void ApplyStars(int star)
        {
            if (starIcons == null) return;
            for (int i = 0; i < starIcons.Length; i++)
                if (starIcons[i] != null)
                    starIcons[i].sprite = i < star ? starFilled : starEmpty;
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
    }
}

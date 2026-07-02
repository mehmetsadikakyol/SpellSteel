using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ForgeOfMagic.Network;

namespace ForgeOfMagic.MainMenu
{
    // Deste listesindeki bir satır (ad, ırk, 30/30, aktif rozeti, tıkla→editörü aç).
    // Prefab'a ekle; alanları Inspector'da bağla. DeckBuilderManager bunu instantiate eder.
    public class DeckListItem : MonoBehaviour
    {
        [Header("UI")]
        public TextMeshProUGUI nameText;
        public TextMeshProUGUI raceText;
        public TextMeshProUGUI countText;    // "30/30"
        public GameObject      activeBadge;  // aktif deste işareti — opsiyonel
        public Button          button;

        public void Setup(DeckSummary deck, Action<DeckSummary> onClick)
        {
            if (nameText)  nameText.text  = deck.name;
            if (raceText)  raceText.text  = deck.race;
            if (countText) countText.text = $"{deck.card_count}/30";
            if (activeBadge) activeBadge.SetActive(deck.is_active);
            if (button)
            {
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(() => onClick?.Invoke(deck));
            }
        }
    }
}

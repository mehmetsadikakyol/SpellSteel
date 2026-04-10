using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ForgeOfMagic.Cards;
using ForgeOfMagic.Core;

namespace ForgeOfMagic.Board
{
    public class CardView : MonoBehaviour
    {
        [Header("UI")]
        public TextMeshProUGUI nameText;
        public TextMeshProUGUI descText;
        public TextMeshProUGUI manaCostText;
        public TextMeshProUGUI attackText;
        public TextMeshProUGUI healthText;
        public Image           artImage;
        public Image           cardFrame;
        public Button          cardButton;

        CardData _card;
        int      _handIndex;

        public void Setup(CardData card, int handIndex)
        {
            _card      = card;
            _handIndex = handIndex;

            if (nameText)    nameText.text    = card.name;
            if (descText)    descText.text    = card.description ?? "";
            if (manaCostText) manaCostText.text = card.mana_cost.ToString();

            if (attackText) attackText.gameObject.SetActive(card.CardType == CardType.Minion);
            if (healthText) healthText.gameObject.SetActive(card.CardType == CardType.Minion);
            if (attackText) attackText.text = card.attack.ToString();
            if (healthText) healthText.text = card.health.ToString();

            cardButton?.onClick.AddListener(OnClicked);
        }

        void OnClicked()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;

            if (gm.IsHandCardSelected(_handIndex))
            {
                // İkinci tıklama: oyna
                gm.PlaySelectedCard();
            }
            else
            {
                gm.SelectHandCard(_handIndex);
                SetSelected(true);
            }
        }

        public void SetSelected(bool selected)
        {
            if (cardFrame)
                cardFrame.color = selected ? Color.yellow : Color.white;
        }
    }
}

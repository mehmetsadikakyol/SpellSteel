using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ForgeOfMagic.Cards;

namespace ForgeOfMagic.Board
{
    public class HeroView : MonoBehaviour
    {
        [Header("UI")]
        public TextMeshProUGUI nameText;
        public TextMeshProUGUI healthText;
        public TextMeshProUGUI armorText;
        public Image           portrait;
        public Button          heroButton;

        public void Refresh(HeroData hero, int health, int armor)
        {
            if (nameText)   nameText.text   = hero?.name ?? "—";
            if (healthText) healthText.text = health.ToString();
            if (armorText)  armorText.gameObject.SetActive(armor > 0);
            if (armorText)  armorText.text  = armor.ToString();
        }

        public void SetAttackTarget(bool isTarget)
        {
            // İleride glow efekti buradan tetiklenecek
            if (heroButton) heroButton.targetGraphic.color = isTarget ? Color.red : Color.white;
        }
    }
}

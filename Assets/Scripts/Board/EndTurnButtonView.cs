using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace ForgeOfMagic.Board
{
    public class EndTurnButtonView : MonoBehaviour
    {
        [Header("References")]
        public Button             button;
        public Image              borderImage;
        public TextMeshProUGUI    buttonText;

        [Header("Sprites")]
        public Sprite             borderNormal;
        public Sprite             borderDisabled;

        [Header("Text")]
        public string             activeText   = "END TURN";
        public string             disabledText = "Opponent's Turn";

        public void SetInteractable(bool active)
        {
            if (button)      button.interactable      = active;
            if (borderImage) borderImage.sprite        = active ? borderNormal : borderDisabled;
            if (buttonText)  buttonText.text           = active ? activeText   : disabledText;
        }

        public void AddClickListener(UnityEngine.Events.UnityAction action)
        {
            button?.onClick.AddListener(action);
        }
    }
}

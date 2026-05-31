using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace ForgeOfMagic.Board
{
    public class EndTurnButtonView : MonoBehaviour
    {
        [Header("References")]
        public Button          button;
        public TextMeshProUGUI buttonText;

        [Header("Sprites")]
        public Sprite normalSprite;
        public Sprite highlightedSprite;
        public Sprite disabledSprite;

        [Header("Text")]
        public string activeText   = "END TURN";
        public string disabledText = "Opponent's Turn";

        void Awake()
        {
            if (button == null) return;
            button.transition = Selectable.Transition.SpriteSwap;
            if (button.targetGraphic is Image img && normalSprite != null)
                img.sprite = normalSprite;
            button.spriteState = new SpriteState
            {
                highlightedSprite = highlightedSprite,
                pressedSprite     = highlightedSprite,
                disabledSprite    = disabledSprite,
            };
        }

        static readonly Color ActiveTextColor   = Color.white;
        static readonly Color DisabledTextColor = new Color(192f / 255f, 192f / 255f, 192f / 255f);

        public void SetInteractable(bool active)
        {
            if (button)     button.interactable = active;
            if (buttonText)
            {
                buttonText.text  = active ? activeText : disabledText;
                buttonText.color = active ? ActiveTextColor : DisabledTextColor;
            }
        }

        public void AddClickListener(UnityEngine.Events.UnityAction action)
        {
            button?.onClick.AddListener(action);
        }
    }
}

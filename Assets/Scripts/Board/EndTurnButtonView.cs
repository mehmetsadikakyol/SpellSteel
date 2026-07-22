using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace ForgeOfMagic.Board
{
    public class EndTurnButtonView : MonoBehaviour
    {
        [Header("References")]
        public Button                button;
        public TextMeshProUGUI       buttonText;
        public SaberSimpleController saberSimple;
        public AudioSource           audioSource;

        [Header("Sprites")]
        public Sprite normalSprite;
        public Sprite highlightedSprite;
        public Sprite disabledSprite;

        [Header("Text")]
        public string activeText   = "END TURN";
        public string disabledText = "Opponent's Turn";

        [Header("Hotkey Hint (E)")]
        [Tooltip("Aktif metindeki ilk 'E' harfini klavye kısayolu olarak vurgular (bold + altçizgi + renk). TMP'de Rich Text açık olmalı.")]
        public bool  showHotkeyHint = true;
        [Tooltip("Hotkey vurgu rengi.")]
        public Color hotkeyColor    = new Color(1f, 0.82f, 0.30f);   // #FFD24D altın

        [Header("Sound")]
        public AudioClip saberActivateClip;
        [Range(0f, 1f)]
        public float     saberActivateVolume = 1f;

        static readonly Color ActiveTextColor   = Color.white;
        static readonly Color DisabledTextColor = new Color(192f / 255f, 192f / 255f, 192f / 255f);

        bool      _saberActive;
        Coroutine _saberPending;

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

        public void SetInteractable(bool active)
        {
            if (button)     button.interactable = active;
            if (buttonText)
            {
                buttonText.text  = active ? ActiveLabel() : disabledText;
                buttonText.color = active ? ActiveTextColor : DisabledTextColor;
            }
            if (!active) UpdateSaber(false);
        }

        // Aktif etiket: showHotkeyHint ise ilk 'E' harfini kısayol olarak vurgula (bold + altçizgi + renk).
        // "END TURN" → E vurgulu. Rich text ile; base renk beyaz kalır, sadece E renklenir.
        string ActiveLabel()
        {
            if (!showHotkeyHint || string.IsNullOrEmpty(activeText)) return activeText;
            int i = activeText.IndexOf('E');
            if (i < 0) i = activeText.IndexOf('e');
            if (i < 0) return activeText;
            string hex = ColorUtility.ToHtmlStringRGB(hotkeyColor);
            return activeText.Substring(0, i)
                 + "<b><u><color=#" + hex + ">" + activeText[i] + "</color></u></b>"
                 + activeText.Substring(i + 1);
        }

        public void UpdateSaber(bool active)
        {
            if (!active)
            {
                if (_saberPending != null) { StopCoroutine(_saberPending); _saberPending = null; }
                _saberActive = false;
                saberSimple?.SetActive(false);
                return;
            }
            if (_saberActive || _saberPending != null) return;
            _saberPending = StartCoroutine(ActivateSaberDelayed());
        }

        System.Collections.IEnumerator ActivateSaberDelayed()
        {
            yield return new WaitForSeconds(0.4f);
            _saberPending = null;
            _saberActive  = true;
            if (saberActivateClip != null && audioSource != null)
                audioSource.PlayOneShot(saberActivateClip, saberActivateVolume);
            saberSimple?.SetActive(true);
        }

        public void AddClickListener(UnityEngine.Events.UnityAction action)
        {
            button?.onClick.AddListener(action);
        }
    }
}

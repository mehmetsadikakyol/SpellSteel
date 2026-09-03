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
        public Color hotkeyColor    = new Color(1f, 0.92f, 0.60f);   // #FFD24D altın

        [Header("Sound")]
        public AudioClip saberActivateClip;
        [Range(0f, 1f)]
        public float     saberActivateVolume = 1f;

        [Header("Saber Blink")]
        [Tooltip("Aktif saber glow'unun yanıp sönme (pulse) hızı — tam pulse/saniye (0→1→0). Küçük = yavaş.")]
        public float          blinkSpeed = 0.7f;
        [Range(0f, 1f), Tooltip("Pulse'un en düşük glow alfası.")]
        public float          blinkMin = 0f;
        [Range(0f, 1f), Tooltip("Pulse'un en yüksek glow alfası.")]
        public float          blinkMax = 1f;
        [Range(1f, 4f), Tooltip("1 = simetrik smooth ease-in-out (yukarı/aşağı eşit). >1 = tepede daha az kalır, koyuya kayar.")]
        public float          blinkSharpness = 1f;

        static readonly Color ActiveTextColor   = Color.white;
        static readonly Color DisabledTextColor = new Color(192f / 255f, 192f / 255f, 192f / 255f);

        bool      _saberActive;
        Coroutine _saberPending;
        Coroutine _blinkCo;

        void Awake()
        {
            ForgeOfMagic.Core.AudioSettings.RegisterSfx(audioSource);   // saber-aktivasyon sesi → SFX seviyesi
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
                buttonText.text  = active ? ActiveLabel() : ForgeOfMagic.Core.Loc.T(disabledText);
                buttonText.color = active ? ActiveTextColor : DisabledTextColor;
            }
            if (!active) UpdateSaber(false);
        }

        // Aktif etiket: showHotkeyHint ise ilk 'E' harfini kısayol olarak vurgula (bold + altçizgi + renk).
        // "END TURN" → E vurgulu. Rich text ile; base renk beyaz kalır, sadece E renklenir.
        string ActiveLabel()
        {
            string label = ForgeOfMagic.Core.Loc.T(activeText);   // önce çevir, sonra hotkey (E) vurgusunu çevrilmiş metne uygula
            if (!showHotkeyHint || string.IsNullOrEmpty(label)) return label;
            int i = label.IndexOf('E');
            if (i < 0) i = label.IndexOf('e');
            if (i < 0) return label;
            string hex = ColorUtility.ToHtmlStringRGB(hotkeyColor);
            return label.Substring(0, i)
                 + "<b><u><color=#" + hex + ">" + label[i] + "</color></u></b>"
                 + label.Substring(i + 1);
        }

        public void UpdateSaber(bool active)
        {
            if (!active)
            {
                if (_saberPending != null) { StopCoroutine(_saberPending); _saberPending = null; }
                if (_blinkCo != null)      { StopCoroutine(_blinkCo);      _blinkCo = null; }
                _saberActive = false;
                saberSimple?.SetActive(false);
                return;
            }
            if (_saberActive || _saberPending != null) return;
            _saberPending = StartCoroutine(ActivateSaberDelayed());
        }

        System.Collections.IEnumerator ActivateSaberDelayed()
        {
            yield return new WaitForSeconds(0.2f);
            _saberPending = null;
            _saberActive  = true;
            if (saberActivateClip != null && audioSource != null)
                audioSource.PlayOneShot(saberActivateClip, saberActivateVolume);
            saberSimple?.SetActive(true);
            if (_blinkCo != null) StopCoroutine(_blinkCo);
            _blinkCo = StartCoroutine(BlinkSaber());
        }

        // Aktif saber glow alfasını blinkMin↔blinkMax arasında yumuşak pulse eder (fark edilirlik için).
        System.Collections.IEnumerator BlinkSaber()
        {
            while (_saberActive)
            {
                // Cosine pulse: 0→1→0, her yönde ease-in-out. Tüm ara değerler (0.1,0.2…) yumuşak geçilir.
                // blinkSharpness=1 → saf simetrik; >1 → tepede daha az kalır (koyuya kayar).
                float phase = (Time.unscaledTime * blinkSpeed) % 1f;             // her cycle 0..1
                float pulse = 0.5f - 0.5f * Mathf.Cos(phase * 2f * Mathf.PI);    // 0→1→0 (ease-in-out)
                float t     = blinkSharpness == 1f ? pulse : Mathf.Pow(pulse, blinkSharpness);
                // glowAlpha (shader _GlowAlpha) → YUMUŞAK. (SetGlowAlpha image-alpha'ydı, blend yüzünden sertti.)
                if (saberSimple != null) saberSimple.glowAlpha = Mathf.Lerp(blinkMin, blinkMax, t);
                yield return null;
            }
            if (saberSimple != null) saberSimple.glowAlpha = blinkMax;   // reset (tam görünür)
            _blinkCo = null;
        }

        public void AddClickListener(UnityEngine.Events.UnityAction action)
        {
            button?.onClick.AddListener(action);
        }
    }
}

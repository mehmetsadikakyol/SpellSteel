using UnityEngine;
using UnityEngine.UI;

namespace ForgeOfMagic.Board
{
    /// <summary>
    /// Attaches a SaberBurning shader-driven glow to a minion card.
    /// Add this component to the MinionView GameObject (alongside MinionView).
    /// The controller creates a child Image with the glow material and sizes it
    /// slightly larger than the card so the glow bleeds outside the border.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class SaberGlowController : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("The SaberBurning material (create one from the shader in the Project window)")]
        public Material saberMaterial;

        [Header("Size")]
        [Tooltip("Extra pixels added on each side for the outer glow to extend into")]
        public float glowPaddingPx = 28f;

        // ── Runtime ──────────────────────────────────────────────────────
        RectTransform _cardRT;
        RectTransform _glowRT;
        Image         _glowImage;
        Material      _matInstance;
        bool          _isActive;

        static readonly int PropPadU         = Shader.PropertyToID("_PadU");
        static readonly int PropPadV         = Shader.PropertyToID("_PadV");
        static readonly int PropTransparency = Shader.PropertyToID("_Transparency");

        // ─────────────────────────────────────────────────────────────────

        void Awake()
        {
            _cardRT = GetComponent<RectTransform>();
            BuildGlowImage();
        }

        void BuildGlowImage()
        {
            if (saberMaterial == null)
            {
                Debug.LogWarning("[SaberGlowController] No SaberBurning material assigned — glow disabled.");
                return;
            }

            // Create child GameObject for the glow
            var go        = new GameObject("SaberGlow");
            go.transform.SetParent(transform, false);

            _glowRT            = go.AddComponent<RectTransform>();
            _glowRT.pivot      = new Vector2(0.5f, 0.5f);
            _glowRT.anchorMin  = new Vector2(0.5f, 0.5f);
            _glowRT.anchorMax  = new Vector2(0.5f, 0.5f);
            _glowRT.anchoredPosition = Vector2.zero;

            _glowImage          = go.AddComponent<Image>();
            _matInstance        = Instantiate(saberMaterial);   // per-instance material
            _glowImage.material = _matInstance;
            _glowImage.color    = Color.white;
            _glowImage.raycastTarget = false;

            // Place behind card art (sibling index 0)
            go.transform.SetSiblingIndex(0);

            // Size + padding params depend on card size which may not be set yet in Awake.
            // We update lazily in the first few frames.
            _isActive = false;
            _glowImage.gameObject.SetActive(false);
        }

        void UpdateGlowSize()
        {
            if (_glowRT == null) return;
            var cardSize   = _cardRT.rect.size;
            var glowSize   = cardSize + Vector2.one * (glowPaddingPx * 2f);
            _glowRT.sizeDelta = glowSize;

            if (_matInstance == null) return;
            float padU = glowPaddingPx / glowSize.x;
            float padV = glowPaddingPx / glowSize.y;
            _matInstance.SetFloat(PropPadU, padU);
            _matInstance.SetFloat(PropPadV, padV);
        }

        // ─────────────────────────────────────────────────────────────────
        //  Public API
        // ─────────────────────────────────────────────────────────────────

        public void SetActive(bool active)
        {
            _isActive = active;
            if (_glowImage == null) return;

            if (active)
            {
                UpdateGlowSize();
                _glowImage.gameObject.SetActive(true);
            }
            else
            {
                _glowImage.gameObject.SetActive(false);
            }
        }

        public bool IsActive => _isActive;

        // ─────────────────────────────────────────────────────────────────
        //  Update size if card was resized after the component initialized
        // ─────────────────────────────────────────────────────────────────

        void LateUpdate()
        {
            if (!_isActive || _glowRT == null) return;
            // Cheap: only re-calculate if card size changed
            var expected = _cardRT.rect.size + Vector2.one * (glowPaddingPx * 2f);
            if (_glowRT.sizeDelta != expected)
                UpdateGlowSize();
        }

        void OnDestroy()
        {
            if (_matInstance != null)
                Destroy(_matInstance);
        }
    }
}

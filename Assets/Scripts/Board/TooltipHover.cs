using UnityEngine;

namespace ForgeOfMagic.Board
{
    // Ability ikonu hover tooltip'i. Raycast/PointerEnter'a HİÇ güvenmez — her frame imlecin ikon rect'inin içinde olup
    // olmadığına GEOMETRİK olarak bakar (RectangleContainsScreenPoint) ve tooltip'i ona göre açar/kapatır.
    // Sebep: rakip minyonların ikonlarının ÖNÜNDE raycast'i kesen bir UI öğesi var → EventTrigger PointerEnter bir kez
    // ateşleyip sonra hiç ateşlemiyordu. Poll geometriye baktığı için önündeki öğe raycast'i kesse bile çalışır.
    // Sadece masaüstü (mouse); mobilde hover yok, orada long-press önizleme ayrı.
    [RequireComponent(typeof(RectTransform))]
    public class TooltipHover : MonoBehaviour
    {
        public GameObject tooltip;

        RectTransform _rt;
        Canvas        _canvas;
        bool          _shown;

        void Awake() => _rt = GetComponent<RectTransform>();

        void Update()
        {
            bool over = Input.mousePresent && Over(Input.mousePosition);
            if (over && !_shown)       Show();
            else if (!over && _shown)  Hide();
        }

        bool Over(Vector2 screenPos)
        {
            if (_rt == null) return false;
            if (_canvas == null) _canvas = GetComponentInParent<Canvas>();
            Camera cam = (_canvas != null && _canvas.renderMode != RenderMode.ScreenSpaceOverlay) ? _canvas.worldCamera : null;
            return RectTransformUtility.RectangleContainsScreenPoint(_rt, screenPos, cam);
        }

        void Show() { if (tooltip != null) tooltip.SetActive(true);  _shown = true; }
        void Hide() { if (tooltip != null) tooltip.SetActive(false); _shown = false; }

        void OnDisable() { if (_shown) Hide(); }
    }
}

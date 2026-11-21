using UnityEngine;
using UnityEngine.EventSystems;

namespace ForgeOfMagic.Board
{
    // Ability ikonu açıklama tooltip'i — iki platform da buradan yönetilir (tek sahiplik).
    // Masaüstü: her frame imlecin ikon rect'inin içinde olup olmadığına GEOMETRİK bakar (RectangleContainsScreenPoint)
    //   ve tooltip'i ona göre açar/kapatır. Raycast/PointerEnter'a güvenmez — rakip minyon ikonlarının ÖNÜNDE raycast'i
    //   kesen bir UI öğesi var → PointerEnter bir kez atıp sonra hiç ateşlemiyordu. Poll geometriye baktığı için çalışır.
    // Mobil: ikona dokununca tooltip açılır/kapanır (hover yok). Aynı anda tek tooltip açık; birkaç saniyede kendi kapanır.
    //   Dokunma ikonun IPointerClickHandler'ında tüketilir → altındaki minyon butonu (saldırı/seçim) tetiklenmez.
    [RequireComponent(typeof(RectTransform))]
    public class TooltipHover : MonoBehaviour, IPointerClickHandler
    {
        public GameObject tooltip;

        const float MobileAutoHide = 5f;
        static TooltipHover _mobileShown;   // mobilde aynı anda açık olan tek tooltip

        RectTransform _rt;
        Canvas        _canvas;
        Canvas        _tipCanvas;   // tooltip'in kendi override Canvas'ı (ilk Show'da kurulur)
        bool          _shown;
        float         _hideAt;

        void Awake() => _rt = GetComponent<RectTransform>();

        void Update()
        {
            if (Application.isMobilePlatform)
            {
                if (_shown && Time.unscaledTime >= _hideAt) Hide();
                return;
            }
            bool over = Input.mousePresent && Over(Input.mousePosition);
            if (over && !_shown)       Show();
            else if (!over && _shown)  Hide();
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (!Application.isMobilePlatform) return;   // masaüstünde hover yönetir
            if (_shown) { Hide(); return; }
            if (_mobileShown != null && _mobileShown != this) _mobileShown.Hide();
            Show();
            _mobileShown = this;
            _hideAt = Time.unscaledTime + MobileAutoHide;
        }

        bool Over(Vector2 screenPos)
        {
            if (_rt == null) return false;
            if (_canvas == null) _canvas = GetComponentInParent<Canvas>();
            Camera cam = (_canvas != null && _canvas.renderMode != RenderMode.ScreenSpaceOverlay) ? _canvas.worldCamera : null;
            return RectTransformUtility.RectangleContainsScreenPoint(_rt, screenPos, cam);
        }

        void Show()
        {
            if (tooltip != null)
            {
                tooltip.SetActive(true);
                // Her zaman ÜSTTE: yer minyonları sibling-index (reverseZOrder, soldaki üstte) ile katmanlanıyor →
                // tooltip aksi halde komşu minyonların ALTINDA kalıyor. Override Canvas'ı BURADA kuruyoruz: tooltip
                // artık aktif ve RectTransform'u hazır (SetActive sonrası) — SetSelected'ın çalışan deseniyle birebir.
                // Pasif / RectTransform'suz GO'ya canvas eklendiğinde sorting override uygulanmıyordu (asıl bug buydu).
                // sortingOrder 300 = seçili/saldıran minyonun 200'ünün de üstü. Raycaster YOK (tooltip raycastTarget=false).
                if (_tipCanvas == null)
                {
                    _tipCanvas = tooltip.GetComponent<Canvas>();
                    if (_tipCanvas == null) _tipCanvas = tooltip.AddComponent<Canvas>();
                }
                _tipCanvas.overrideSorting = true;
                _tipCanvas.sortingOrder    = 300;
            }
            _shown = true;
        }

        void Hide()
        {
            if (tooltip != null) tooltip.SetActive(false);
            _shown = false;
            if (_mobileShown == this) _mobileShown = null;
        }

        void OnDisable() { if (_shown) Hide(); }
    }
}

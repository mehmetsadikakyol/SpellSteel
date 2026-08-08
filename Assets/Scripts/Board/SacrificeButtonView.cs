using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ForgeOfMagic.Core;

namespace ForgeOfMagic.Board
{
    // Seçili el kartını feda etmek için buton. Bir el kartı seçilince (ve feda edilebilirse) görünür,
    // "Sacrifice +N" yazar; basınca kart mana için feda edilir. Aksi halde gizli.
    //
    // Kurulum: bu script'i bir Button GameObject'ine (veya butonu saran bir container'a) ekle, alanları bağla.
    // Görünürlük CanvasGroup ile yönetilir (SetActive DEĞİL) → GameObject hep aktif kalır, event dinlemeye devam eder
    // (self-disable tuzağı yok). CanvasGroup yoksa otomatik eklenir.
    [RequireComponent(typeof(CanvasGroup))]
    public class SacrificeButtonView : MonoBehaviour
    {
        [Header("References")]
        public Button          button;
        public TextMeshProUGUI label;    // opsiyonel — "Sacrifice +N" gösterir

        [Header("Text")]
        [Tooltip("{0} = kazanılacak mana. Örn: 'Sacrifice +{0}' → 'Sacrifice +2'.")]
        public string labelFormat = "Sacrifice +{0}";

        CanvasGroup _cg;

        void Awake()
        {
            _cg = GetComponent<CanvasGroup>();
            if (_cg == null) _cg = gameObject.AddComponent<CanvasGroup>();
            if (button != null) button.onClick.AddListener(OnClicked);
            SetVisible(false);
        }

        void OnEnable()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnSelectionChanged += Refresh;
                GameManager.Instance.OnSnapshotChanged  += OnSnapshot;
            }
            Refresh();
        }

        void OnDisable()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnSelectionChanged -= Refresh;
                GameManager.Instance.OnSnapshotChanged  -= OnSnapshot;
            }
        }

        void OnSnapshot(GameSnapshot _) => Refresh();

        void OnClicked()
        {
            // BoardController: ses + feda kartı yerinde fade + kalan el kaydırma + feda (CanSacrificeSelected içeride kontrol edilir).
            BoardController.Instance?.SacrificePlayerSelectedCard();
            Refresh();   // feda sonrası seçim temizlenir → hemen gizle
        }

        void Refresh()
        {
            var gm = GameManager.Instance;
            bool show = gm != null && gm.CanSacrificeSelected();
            SetVisible(show);
            if (show && label != null)
                // labelFormat ("Sacrifice +{0}") önce çevrilir → sonra sayıyla doldurulur (loc/*.json).
                label.text = string.Format(ForgeOfMagic.Core.Loc.T(labelFormat), gm.SelectedSacrificeGain());
        }

        // Görünürlük: GameObject'i KAPATMADAN (event dinlemeye devam etmesi için) CanvasGroup ile gizle.
        void SetVisible(bool v)
        {
            if (_cg == null) return;
            _cg.alpha          = v ? 1f : 0f;
            _cg.interactable   = v;
            _cg.blocksRaycasts = v;
        }
    }
}

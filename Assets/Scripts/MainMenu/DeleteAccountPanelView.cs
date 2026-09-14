using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ForgeOfMagic.Core;
using ForgeOfMagic.Network;

namespace ForgeOfMagic.MainMenu
{
    // Uygulama içi hesap silme onay dialogu (Apple 5.1.1(v)). Info paneldeki "Delete Account" → Open().
    // JWT ile siler → HER hesap tipinde (e-posta/Steam/Google/Apple) çalışır; e-posta/şifre veya web sayfası gerekmez.
    // Onaydan sonra tam logout + login ekranı (MainMenuManager.OnLogoutClicked ile, test edilmiş akış).
    public class DeleteAccountPanelView : MonoBehaviour
    {
        [Header("Panel")]
        public GameObject panel;

        [Header("UI")]
        public Button          confirmButton;   // "Delete Account" (kalıcı sil)
        public Button          cancelButton;    // "Cancel"
        public TextMeshProUGUI warningText;     // opsiyonel — uyarı metni
        public TextMeshProUGUI errorText;       // hata mesajı
        public GameObject      busyIndicator;   // opsiyonel — istek sürerken

        bool _busy;
        string Token => PlayerSession.Instance?.Token;

        void Awake()
        {
            if (confirmButton) confirmButton.onClick.AddListener(Confirm);
            if (cancelButton)  cancelButton.onClick.AddListener(Close);
            // panel bu component'in KENDİ GameObject'iyse SetActive(false) YAPMA: Open() aktifleştirince Awake ilk kez
            // çalışıp paneli hemen geri kapatırdı (→ ilk basışta açılmaz, ikincide açılırdı). Ayrı bir child ise güvenle gizle.
            if (panel != null && panel != gameObject) panel.SetActive(false);
        }

        public void Open()
        {
            _busy = false;
            if (confirmButton) confirmButton.interactable = true;
            if (warningText)   warningText.text = Loc.T("This permanently deletes your account and all your data. This cannot be undone.");
            if (errorText)     errorText.text = "";
            if (busyIndicator) busyIndicator.SetActive(false);
            if (panel) panel.SetActive(true);
        }

        public void Close()
        {
            if (panel) panel.SetActive(false);
        }

        void Confirm()
        {
            if (_busy) return;
            var token = Token;
            if (string.IsNullOrEmpty(token)) { if (errorText) errorText.text = Loc.T("Please log in first."); return; }

            _busy = true;
            if (confirmButton) confirmButton.interactable = false;
            if (busyIndicator) busyIndicator.SetActive(true);
            if (errorText) errorText.text = "";

            ApiClient.Instance?.DeleteMyAccount(token,
                () =>
                {
                    _busy = false;
                    Close();
                    // Hesap silindi → tam logout + login ekranı (mevcut, test edilmiş logout akışının aynısı).
                    FindFirstObjectByType<MainMenuManager>()?.OnLogoutClicked();
                },
                err =>
                {
                    _busy = false;
                    if (confirmButton) confirmButton.interactable = true;
                    if (busyIndicator) busyIndicator.SetActive(false);
                    if (errorText) errorText.text = Loc.T(err);
                });
        }
    }
}

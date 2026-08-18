using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ForgeOfMagic.Core;
using ForgeOfMagic.Network;

namespace ForgeOfMagic.MainMenu
{
    // "Add email login" — Steam/Google Play ile açılmış (e-postası OLMAYAN) hesaba e-posta+şifre bağlar.
    // Bağlandıktan sonra kullanıcı bu e-postayla HER platformda (desktop/mobil) aynı hesaba girer → cross-platform.
    //
    // Görünürlük (GetMe otoriter): hesabın zaten e-postası varsa (email account VEYA önceden bağlanmış) form gizlenir,
    // "linked" gösterimi açılır; guest'te ikisi de gizli. Yani panel yalnız e-postasız provider hesaplarında formu gösterir.
    //
    // Kurulum: Settings/hesap paneline bir alt-panel olarak ekle, aşağıdaki alanları Inspector'dan bağla.
    public class LinkEmailPanelView : MonoBehaviour
    {
        [Header("Trigger (e-postasız hesapta ÖNCE bu görünür)")]
        [Tooltip("E-postasız hesapta önce bu buton görünür; basınca formRoot açılır (form başta gizli).")]
        public Button          openFormButton;

        [Header("Form (openFormButton'a basınca açılır)")]
        [Tooltip("email + şifre + link buton container'ı. Başta gizli; openFormButton ile açılır.")]
        public GameObject      formRoot;
        public TMP_InputField  emailInput;
        public TMP_InputField  passwordInput;          // Inspector: Content Type = Password
        public TMP_InputField  confirmPasswordInput;   // Inspector: Content Type = Password (şifre tekrar)
        public Button          linkButton;
        public Button          backButton;      // formu kapatır → trigger'a (openFormButton) döner
        public TextMeshProUGUI statusText;      // hata/başarı mesajı

        [Header("Linked durumu (opsiyonel)")]
        [Tooltip("Hesabın e-postası VARSA gösterilecek container (ör. 'Email linked: x@y.com'). Opsiyonel.")]
        public GameObject      linkedRoot;
        public TextMeshProUGUI linkedEmailText;

        bool _busy;
        string Token => PlayerSession.Instance?.Token;

        void OnEnable()
        {
            if (linkButton)     { linkButton.onClick.RemoveListener(OnLinkClicked);         linkButton.onClick.AddListener(OnLinkClicked); }
            if (openFormButton) { openFormButton.onClick.RemoveListener(OnOpenFormClicked); openFormButton.onClick.AddListener(OnOpenFormClicked); }
            if (backButton)     { backButton.onClick.RemoveListener(OnBackClicked);         backButton.onClick.AddListener(OnBackClicked); }
            // Enter → submit: son alanda (confirm) Enter → Link (register paneldeki onSubmit mantığı).
            if (confirmPasswordInput != null) { confirmPasswordInput.onSubmit.RemoveListener(OnConfirmSubmit); confirmPasswordInput.onSubmit.AddListener(OnConfirmSubmit); }
            SetPasswordMask(passwordInput);         // register paneldeki gibi **** maskesi
            SetPasswordMask(confirmPasswordInput);
            SetStatus("");
            Refresh();
        }

        // Hesabın e-postası var mı? GetMe otoriter → trigger/form/linked'e karar ver. Form HER ZAMAN collapsed başlar
        // (e-postasız hesapta trigger buton görünür, form gizli; kullanıcı butona basınca açılır).
        void Refresh()
        {
            var token = Token;
            if (string.IsNullOrEmpty(token)) { ShowOpenButton(false); ShowForm(false); ShowLinked(false); return; }   // guest

            ApiClient.Instance?.GetMe(token,
                resp =>
                {
                    bool hasEmail = resp?.user != null && !string.IsNullOrEmpty(resp.user.email);
                    ShowForm(false);              // form daima collapsed başlar
                    ShowOpenButton(!hasEmail);    // e-postasızsa trigger buton görünür
                    ShowLinked(hasEmail);
                    if (hasEmail && linkedEmailText) linkedEmailText.text = resp.user.email;
                },
                _ => { ShowOpenButton(true); ShowForm(false); ShowLinked(false); });   // GetMe hatası → trigger göster (güvenli)
        }

        // Trigger butonu → formu aç (form başta gizli).
        void OnOpenFormClicked()
        {
            SetStatus("");
            ShowOpenButton(false);
            ShowForm(true);
        }

        // Back butonu → formu kapat, trigger'a (openFormButton) dön.
        void OnBackClicked()
        {
            SetStatus("");
            ShowForm(false);
            ShowOpenButton(true);
        }

        void OnLinkClicked()
        {
            if (_busy) return;
            var token = Token;
            if (string.IsNullOrEmpty(token)) { SetStatus(Loc.T("Please log in first.")); return; }

            string email   = emailInput ? emailInput.text.Trim() : "";
            string pass    = passwordInput ? passwordInput.text : "";
            string confirm = confirmPasswordInput ? confirmPasswordInput.text : "";
            if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(pass)) { SetStatus(Loc.T("Enter an email and password.")); return; }
            if (pass.Length < 8) { SetStatus(Loc.T("Password must be at least 8 characters.")); return; }
            if (pass != confirm) { SetStatus(Loc.T("Passwords do not match.")); return; }

            _busy = true;
            if (linkButton) linkButton.interactable = false;
            SetStatus(Loc.T("Linking..."));

            ApiClient.Instance.LinkEmail(token, email, pass,
                onSuccess: _ =>
                {
                    _busy = false;
                    SetStatus(Loc.T("Email linked! You can now log in with it on any device."));
                    Refresh();   // formu gizle, linked göster
                },
                onError: err =>
                {
                    _busy = false;
                    if (linkButton) linkButton.interactable = true;
                    SetStatus(err);   // sunucu alan-bazlı/jenerik mesaj döner (İngilizce, ürün dili)
                });
        }

        void ShowOpenButton(bool v) { if (openFormButton != null) openFormButton.gameObject.SetActive(v); }
        void ShowForm(bool v)    { if (formRoot   != null) formRoot.SetActive(v); }
        void ShowLinked(bool v)  { if (linkedRoot != null) linkedRoot.SetActive(v); }
        void SetStatus(string m) { if (statusText != null) statusText.text = m; }

        // Şifre alanını maskele (register paneldeki SetPasswordMask ile aynı → **** görünür).
        static void SetPasswordMask(TMP_InputField field)
        {
            if (field == null) return;
            field.contentType = TMP_InputField.ContentType.Password;
            field.ForceLabelUpdate();
        }

        void OnConfirmSubmit(string _) => OnLinkClicked();   // confirm alanında Enter → Link

        // Tab → sonraki input (Shift+Tab → önceki). SADECE form açıkken. Register paneldeki Tab mantığının aynısı;
        // sıra: email → password → confirm. Unity'de Tab varsayılan navigasyona dahil değil → el ile.
        void Update()
        {
            if (!Input.GetKeyDown(KeyCode.Tab)) return;
            if (formRoot == null || !formRoot.activeInHierarchy) return;   // form kapalıysa dokunma

            var fields = new[] { emailInput, passwordInput, confirmPasswordInput };
            int cur = -1;
            for (int i = 0; i < fields.Length; i++)
                if (fields[i] != null && fields[i].isFocused) { cur = i; break; }

            if (cur < 0) { foreach (var f in fields) if (f != null) { FocusField(f); break; } return; }

            int dir = (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) ? -1 : 1;
            for (int step = 1; step <= fields.Length; step++)
            {
                int idx = ((cur + dir * step) % fields.Length + fields.Length) % fields.Length;
                var f = fields[idx];
                if (f != null && f.gameObject.activeInHierarchy) { FocusField(f); break; }
            }
        }

        static void FocusField(TMP_InputField f)
        {
            f.Select();
            f.ActivateInputField();
        }
    }
}

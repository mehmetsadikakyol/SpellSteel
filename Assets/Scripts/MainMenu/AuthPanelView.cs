using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ForgeOfMagic.Core;
using ForgeOfMagic.Network;

namespace ForgeOfMagic.MainMenu
{
    public class AuthPanelView : MonoBehaviour
    {
        [Header("Sub-Panels")]
        public GameObject landingPanel;    // Guest / Login / Sign Up butonları
        public GameObject loginPanel;      // Email + Şifre formu
        public GameObject registerPanel;   // Username + Email + Şifre formu

        [Header("Login Form")]
        public TMP_InputField loginEmail;
        public TMP_InputField loginPassword;
        public TextMeshProUGUI loginError;

        [Header("Register Form")]
        public TMP_InputField registerUsername;
        public TMP_InputField registerEmail;
        public TMP_InputField registerPassword;
        public TMP_InputField registerConfirmPassword;   // YENİ: şifre tekrar (Unity sahnesinde ekle + wire et)
        public TextMeshProUGUI registerError;

        const int MinPasswordLength = 8;

        MainMenuManager _manager;

        void Awake()
        {
            _manager = GetComponentInParent<MainMenuManager>() ?? FindFirstObjectByType<MainMenuManager>();

            // Şifre alanlarını maskele (****) — Inspector'a gerek kalmadan kod ile (standart davranış).
            SetPasswordMask(loginPassword);
            SetPasswordMask(registerPassword);
            SetPasswordMask(registerConfirmPassword);
        }

        static void SetPasswordMask(TMP_InputField field)
        {
            if (field == null) return;
            field.contentType = TMP_InputField.ContentType.Password;
            field.ForceLabelUpdate();
        }

        void OnEnable() => ShowLanding();

        void ShowLanding()
        {
            landingPanel?.SetActive(true);
            loginPanel?.SetActive(false);
            registerPanel?.SetActive(false);
        }

        // ── Landing Butonları ─────────────────────────────

        public void OnGuestClicked()
        {
            PlayerSession.Instance.SetGuest();
            _manager.ShowMainMenu();
        }

        public void OnLoginClicked()
        {
            landingPanel?.SetActive(false);
            loginPanel?.SetActive(true);
            if (loginError) loginError.text = "";
        }

        public void OnRegisterClicked()
        {
            landingPanel?.SetActive(false);
            registerPanel?.SetActive(true);
            if (registerError) registerError.text = "";
        }

        // ── Login Formu ───────────────────────────────────

        public void OnLoginSubmit()
        {
            var email    = loginEmail?.text.Trim()    ?? "";
            var password = loginPassword?.text        ?? "";

            if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password))
            {
                if (loginError) loginError.text = "Please fill in all fields.";
                return;
            }

            if (loginError) loginError.text = "";

            ApiClient.Instance.Login(email, password,
                onSuccess: resp =>
                {
                    PlayerSession.Instance.SetLoggedIn(resp.token, resp.user);
                    _manager.ShowMainMenu();
                },
                onError: err =>
                {
                    if (loginError) loginError.text = ParseError(err);
                }
            );
        }

        public void OnLoginBack() => ShowLanding();

        // ── Register Formu ────────────────────────────────

        public void OnRegisterSubmit()
        {
            var username = registerUsername?.text.Trim() ?? "";
            var email    = registerEmail?.text.Trim()    ?? "";
            var password = registerPassword?.text        ?? "";
            var confirm  = registerConfirmPassword?.text ?? "";

            // Confirm alanı wire edildiyse o da zorunlu (yoksa eski davranış bozulmaz).
            bool confirmRequired = registerConfirmPassword != null;

            if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password)
                || (confirmRequired && string.IsNullOrEmpty(confirm)))
            {
                if (registerError) registerError.text = "Please fill in all fields.";
                return;
            }

            if (password.Length < MinPasswordLength)
            {
                if (registerError) registerError.text = $"Password must be at least {MinPasswordLength} characters.";
                return;
            }

            if (confirmRequired && password != confirm)
            {
                if (registerError) registerError.text = "Passwords do not match.";
                return;
            }

            if (registerError) registerError.text = "";

            ApiClient.Instance.Register(username, email, password,
                onSuccess: resp =>
                {
                    PlayerSession.Instance.SetLoggedIn(resp.token, resp.user);
                    _manager.ShowMainMenu();
                },
                onError: err =>
                {
                    if (registerError) registerError.text = ParseError(err);
                }
            );
        }

        public void OnRegisterBack() => ShowLanding();

        // ─────────────────────────────────────────────────

        [System.Serializable] class ErrorResponse { public string error; }

        static string ParseError(string raw)
        {
            try
            {
                var r = JsonUtility.FromJson<ErrorResponse>(raw);
                return !string.IsNullOrEmpty(r?.error) ? r.error : raw;
            }
            catch { return raw; }
        }
    }
}

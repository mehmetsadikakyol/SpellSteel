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

        [Header("Steam Login (landing panel)")]
        [Tooltip("Landing panelindeki 'Sign in with Steam' butonu. Steam kullanılamıyorsa (WebGL/mobil/Steam kapalı) otomatik gizlenir. OnClick → OnSteamLoginClicked.")]
        public Button steamLoginButton;
        [Tooltip("Landing'deki 'Sign in with Google Play' butonu. Yalnız Android'de görünür. OnClick → OnGoogleLoginClicked.")]
        public Button googleLoginButton;
        [Tooltip("Landing'deki 'Sign in with Apple' butonu. Yalnız iOS cihazda görünür (Apple HIG). OnClick → OnAppleLoginClicked.")]
        public Button appleLoginButton;
        [Tooltip("Opsiyonel: Steam/Google giriş durum/hata metni (landing panelinde).")]
        public TextMeshProUGUI landingError;

        const int MinPasswordLength = 8;

        MainMenuManager _manager;

        void Awake()
        {
            _manager = GetComponentInParent<MainMenuManager>() ?? FindFirstObjectByType<MainMenuManager>();

            // Şifre alanlarını maskele (****) — Inspector'a gerek kalmadan kod ile (standart davranış).
            SetPasswordMask(loginPassword);
            SetPasswordMask(registerPassword);
            SetPasswordMask(registerConfirmPassword);

            // Enter → submit: login şifre alanında Enter → Login butonu; register şifre-tekrar (son alan) → Sign Up butonu.
            // onSubmit tek-satır alanda Enter'a basınca tetiklenir (onEndEdit'ten farklı → odak kaybında çalışmaz).
            if (loginPassword != null)           loginPassword.onSubmit.AddListener(_ => OnLoginSubmit());
            if (registerConfirmPassword != null) registerConfirmPassword.onSubmit.AddListener(_ => OnRegisterSubmit());
        }

        static void SetPasswordMask(TMP_InputField field)
        {
            if (field == null) return;
            field.contentType = TMP_InputField.ContentType.Password;
            field.ForceLabelUpdate();
        }

        // Tab → sonraki input alanına geç (Shift+Tab → önceki). Unity'de Tab varsayılan navigasyona dahil değil,
        // o yüzden el ile. Aktif panele göre sıra: login (email→şifre), register (username→email→şifre→tekrar).
        void Update()
        {
            if (!Input.GetKeyDown(KeyCode.Tab)) return;

            TMP_InputField[] fields = null;
            if (loginPanel != null && loginPanel.activeInHierarchy)
                fields = new[] { loginEmail, loginPassword };
            else if (registerPanel != null && registerPanel.activeInHierarchy)
                fields = new[] { registerUsername, registerEmail, registerPassword, registerConfirmPassword };
            if (fields == null) return;

            int cur = -1;
            for (int i = 0; i < fields.Length; i++)
                if (fields[i] != null && fields[i].isFocused) { cur = i; break; }

            // Hiçbiri odakta değilse ilk alana odaklan.
            if (cur < 0)
            {
                foreach (var f in fields) if (f != null) { FocusField(f); break; }
                return;
            }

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

        void OnEnable() => ShowLanding();

        void ShowLanding()
        {
            landingPanel?.SetActive(true);
            loginPanel?.SetActive(false);
            registerPanel?.SetActive(false);
            SetLandingInteractable(true);   // önceki bir kilidi (Steam login hatası vb.) sıfırla
            if (landingError) landingError.text = "";

            // Steam butonu SADECE Steam kullanılabilirse görünür (Steam desktop build + Steam açık + init OK).
            // WebGL/mobil ve Steam kapalıysa gizli → email/şifre login her yerde çalışmaya devam eder.
            if (steamLoginButton)
            {
                bool steamOk = SteamAuthManager.Instance != null && SteamAuthManager.Instance.IsAvailable;
                steamLoginButton.gameObject.SetActive(steamOk);
                steamLoginButton.interactable = true;
            }

            // Google Play butonu SADECE Android'de (PGS kullanılabilir) görünür. Diğer build'lerde gizli.
            if (googleLoginButton)
            {
                bool googleOk = GooglePlayAuthManager.Instance != null && GooglePlayAuthManager.Instance.IsAvailable;
                googleLoginButton.gameObject.SetActive(googleOk);
                googleLoginButton.interactable = true;
            }

            // Apple butonu SADECE iOS cihazda (Sign in with Apple kullanılabilir) görünür. Diğer build'lerde gizli.
            if (appleLoginButton)
            {
                bool appleOk = AppleSignInManager.Instance != null && AppleSignInManager.Instance.IsAvailable;
                appleLoginButton.gameObject.SetActive(appleOk);
                appleLoginButton.interactable = true;
            }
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

        // Landing'deki "Sign in with Steam" butonuna bağla. Steam ticket alır → /auth/steam → email login'le
        // AYNI akış (SetLoggedIn + ShowMainMenu). Steam yoksa buton zaten gizli; yine de güvenli kontrol var.
        public void OnSteamLoginClicked()
        {
            var mgr = SteamAuthManager.Instance;
            if (mgr == null || !mgr.IsAvailable)
            {
                if (landingError) landingError.text = ForgeOfMagic.Core.Loc.T("Steam is not available.");
                return;
            }

            if (landingError) landingError.text = ForgeOfMagic.Core.Loc.T("Connecting to Steam...");
            SetLandingInteractable(false);   // login sonuçlanana kadar TÜM landing butonları kilitli

            mgr.SignIn(
                onSuccess: resp =>
                {
                    PlayerSession.Instance.SetLoggedIn(resp.token, resp.user, viaSteam: true);
                    _manager.ShowMainMenu();   // sahne/panel değişir; kilit önemsiz
                },
                onError: err =>
                {
                    SetLandingInteractable(true);   // hata → tekrar denenebilsin
                    if (landingError) landingError.text = ParseError(err);
                }
            );
        }

        // Landing'deki "Sign in with Google Play" butonuna bağla. PGS server auth code alır → /auth/google-play →
        // email/steam login'le AYNI akış (SetLoggedIn + ShowMainMenu). Google yoksa buton zaten gizli; güvenli kontrol var.
        public void OnGoogleLoginClicked()
        {
            var mgr = GooglePlayAuthManager.Instance;
            if (mgr == null || !mgr.IsAvailable)
            {
                if (landingError) landingError.text = ForgeOfMagic.Core.Loc.T("Google Play is not available.");
                return;
            }

            if (landingError) landingError.text = ForgeOfMagic.Core.Loc.T("Connecting to Google Play...");
            SetLandingInteractable(false);   // login sonuçlanana kadar TÜM landing butonları kilitli

            mgr.SignIn(
                onSuccess: resp =>
                {
                    PlayerSession.Instance.SetLoggedIn(resp.token, resp.user, viaGooglePlay: true);
                    _manager.ShowMainMenu();   // sahne/panel değişir; kilit önemsiz
                },
                onError: err =>
                {
                    SetLandingInteractable(true);   // hata → tekrar denenebilsin
                    if (landingError) landingError.text = ParseError(err);
                }
            );
        }

        // Landing'deki "Sign in with Apple" butonuna bağla. Apple identityToken alır → /auth/apple →
        // email/steam/google login'le AYNI akış (SetLoggedIn + ShowMainMenu). Apple yoksa buton zaten gizli; güvenli kontrol var.
        public void OnAppleLoginClicked()
        {
            var mgr = AppleSignInManager.Instance;
            if (mgr == null || !mgr.IsAvailable)
            {
                if (landingError) landingError.text = ForgeOfMagic.Core.Loc.T("Sign in with Apple is not available.");
                return;
            }

            if (landingError) landingError.text = ForgeOfMagic.Core.Loc.T("Connecting to Apple...");
            SetLandingInteractable(false);   // login sonuçlanana kadar TÜM landing butonları kilitli

            mgr.SignIn(
                onSuccess: resp =>
                {
                    PlayerSession.Instance.SetLoggedIn(resp.token, resp.user, viaApple: true);
                    _manager.ShowMainMenu();   // sahne/panel değişir; kilit önemsiz
                },
                onError: err =>
                {
                    SetLandingInteractable(true);   // hata → tekrar denenebilsin
                    if (landingError) landingError.text = ParseError(err);
                }
            );
        }

        // Landing panelindeki TÜM butonları (Guest/Login/Sign Up/Steam) kilitle/aç — Steam login sürerken
        // başka düğmeye basılamasın. CanvasGroup runtime'da eklenir (Inspector'da bir şey bağlamaya gerek yok).
        void SetLandingInteractable(bool on)
        {
            if (landingPanel == null) return;
            var cg = landingPanel.GetComponent<CanvasGroup>();
            if (cg == null) cg = landingPanel.AddComponent<CanvasGroup>();
            cg.interactable = on;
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
                if (loginError) loginError.text = ForgeOfMagic.Core.Loc.T("Please fill in all fields.");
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

        // "Forgot password?" — login formundaki e-postaya (kayıtlıysa) yeni geçici şifre gönderir.
        // Butonun OnClick'ine bunu bağla.
        public void OnForgotPasswordClicked()
        {
            var email = loginEmail?.text.Trim() ?? "";
            if (string.IsNullOrEmpty(email))
            {
                if (loginError) loginError.text = ForgeOfMagic.Core.Loc.T("Enter your email first.");
                return;
            }
            if (loginError) loginError.text = ForgeOfMagic.Core.Loc.T("Sending...");
            ApiClient.Instance.ForgotPassword(email,
                onSuccess: msg => { if (loginError) loginError.text = msg; },
                onError:   err => { if (loginError) loginError.text = ParseError(err); }
            );
        }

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
                if (registerError) registerError.text = ForgeOfMagic.Core.Loc.T("Please fill in all fields.");
                return;
            }

            if (password.Length < MinPasswordLength)
            {
                if (registerError) registerError.text = $"Password must be at least {MinPasswordLength} characters.";
                return;
            }

            if (confirmRequired && password != confirm)
            {
                if (registerError) registerError.text = ForgeOfMagic.Core.Loc.T("Passwords do not match.");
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

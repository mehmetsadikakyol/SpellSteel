using System.Collections;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;
using UnityEngine.UI;
using ForgeOfMagic.Core;
using ForgeOfMagic.Network;

namespace ForgeOfMagic.MainMenu
{
    public class MainMenuManager : MonoBehaviour
    {
        [Header("Panels")]
        public GameObject authPanel;
        public GameObject mainMenuPanel;
        public GameObject loadingPanel;
        public GameObject battleMenuPanel;
        public GameObject deckBuilderPanel;   // DeckBuilderManager bu panelde; OnEnable'da kendini yükler
        public GameObject marketPanel;        // MarketManager bu panelde; OnEnable'da market'i yükler
        public GameObject settingsPanel;      // SettingsPanelView bu panelde; OnEnable'da slider'ları kayıtlı değerlerle doldurur
        public GameObject infoPanel;          // InfoPanelView bu panelde; Settings'ten açılır, 4 web-linki + Back
        public GameObject profilePanel;       // ProfilePanelView bu panelde; main menu profileOpen ile açılır, OnEnable'da /profile çeker

        [Header("Bağlantı hatası (opsiyonel)")]
        [Tooltip("Açılışta startupConnectTimeout içinde sunucuya ULAŞILAMAZSA gösterilir (internet yok vб.). Bir 'Retry' butonu koy. Wire edilmemişse login gösterilir (takılı kalmaz).")]
        public GameObject connectionErrorPanel;
        public Button     retryButton;                 // 'Retry' → session doğrulamayı tekrar dener
        public float      startupConnectTimeout = 20f; // saniye

        [Header("UI")]
        public TMPro.TextMeshProUGUI usernameText;
        [FormerlySerializedAs("logoutButtonText")]
        public TMPro.TextMeshProUGUI authSlotText;   // ana menü auth/profile slotu: giriş yapıldıysa "Profile", guest ise "Login" yazar

        [Header("Hesap gerektiren butonlar (guest ise pasif)")]
        public Button decksButton;    // guest'in destesi/koleksiyonu yok
        public Button marketButton;   // opsiyonel — guest satın alamaz
        public Button seasonButton;   // guest'in sezon ilerlemesi/ligi yok
        public Button profileButton;  // guest'in profili/istatistiği/rozeti yok

        [Header("Desktop (WebGL'de otomatik gizlenir)")]
        public Button exitButton;     // Exit Game — sadece standalone build'de görünür/çalışır (tarayıcıda anlamsız)

        [Header("Audio")]
        public AudioClip menuMusic;                 // opsiyonel: Inspector'dan ata. Boşsa Resources/MenuMusic yüklenir.
        [Range(0f, 1f)] public float menuMusicVolume = 0.5f;
        AudioSource _musicSource;

        bool _notifiedReady;   // sayfa loading-screen sinyali tek sefer (ilk gerçek ekran çizilince)
        int  _sessionCheckGen; // startup session-doğrulama nesli — timeout/geç-callback/retry yarışını çözer (yalnız güncel nesil iş yapar)

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void NotifyMenuReady();
#endif

        void Start()
        {
            authPanel?.SetActive(false);
            mainMenuPanel?.SetActive(false);
            loadingPanel?.SetActive(true);
            if (connectionErrorPanel) connectionErrorPanel.SetActive(false);
            if (retryButton) { retryButton.onClick.RemoveListener(OnRetryClicked); retryButton.onClick.AddListener(OnRetryClicked); }

            var session = PlayerSession.Instance;
            if (session == null || !session.IsLoggedIn)
            {
                ShowAuthPanel();
                return;
            }

            // Token var — sunucuda doğrula (timeout'lu: internet yoksa sonsuza kadar loading'de kalmasın)
            VerifySession(session.Token);
        }

        // Token'ı sunucuda doğrula. startupConnectTimeout içinde cevap gelmezse bağlantı-hatası gösterilir (retry'li).
        // Nesil (_sessionCheckGen): timeout / geç-gelen-callback / retry yarışını çözer → yalnız GÜNCEL nesil ekranı değiştirir.
        void VerifySession(string token)
        {
            loadingPanel?.SetActive(true);
            if (connectionErrorPanel) connectionErrorPanel.SetActive(false);
            int gen = ++_sessionCheckGen;
            StartCoroutine(StartupTimeout(gen));
            // gen'i çözümde ARTIR → hem timeout'u hem geç-gelen callback'i geçersiz kılar (loadingPanel wire'ından BAĞIMSIZ).
            // BAĞLANTI hatası ile GEÇERSİZ-TOKEN ayrı: internet yoksa kullanıcı login'e ATILMAZ, bağlantı-hatası gösterilir.
            ApiClient.Instance.VerifyToken(token,
                onValid:        () => { if (gen == _sessionCheckGen) { _sessionCheckGen++; ShowMainMenu(); } },
                onInvalidToken: () => { if (gen == _sessionCheckGen) { _sessionCheckGen++; ShowAuthPanel(); } },       // 401 → gerçekten login gerek
                onNoConnection: () => { if (gen == _sessionCheckGen) { _sessionCheckGen++; ShowConnectionError(); } }  // internet yok/ulaşılamıyor → retry ekranı
            );
        }

        IEnumerator StartupTimeout(int gen)
        {
            yield return new WaitForSecondsRealtime(startupConnectTimeout);
            // Hâlâ bu nesil = GetMe çözülmedi (loadingPanel atanmasa da çalışır) → bağlantı hatası göster.
            if (gen == _sessionCheckGen)
                ShowConnectionError();
        }

        void ShowConnectionError()
        {
            _sessionCheckGen++;   // bekleyen eski GetMe callback'ini geçersiz kıl (geç gelirse ekranı ezmesin)
            loadingPanel?.SetActive(false);
            authPanel?.SetActive(false);
            mainMenuPanel?.SetActive(false);
            if (connectionErrorPanel) connectionErrorPanel.SetActive(true);
            else ShowAuthPanel();   // panel wire edilmemişse en azından login göster (takılı kalmasın)
        }

        // 'Retry' butonu → session doğrulamayı baştan dene (yeni nesil + yeni timeout).
        public void OnRetryClicked()
        {
            if (connectionErrorPanel) connectionErrorPanel.SetActive(false);
            var session = PlayerSession.Instance;
            if (session == null || !session.IsLoggedIn) { ShowAuthPanel(); return; }
            VerifySession(session.Token);
        }

        public void ShowAuthPanel()
        {
            loadingPanel?.SetActive(false);
            authPanel?.SetActive(true);
            mainMenuPanel?.SetActive(false);
            profilePanel?.SetActive(false);   // profilden logout → panel auth'un üstünde kalmasın
            if (PlayerInfoBar.Instance) PlayerInfoBar.Instance.gameObject.SetActive(false);   // login ekranında bar gizli
            ScheduleMenuReady();   // ilk gerçek ekran (auth) → sayfa loading-screen'i kalkabilir
            PlayMenuMusic();       // ilk açılış login/register'da da müzik başlasın; menüye geçince zaten çalıyorsa restart YOK
        }

        public void ShowMainMenu()
        {
            loadingPanel?.SetActive(false);
            authPanel?.SetActive(false);
            mainMenuPanel?.SetActive(true);

            var session = PlayerSession.Instance;
            if (usernameText != null)
            {
                usernameText.text = session != null ? session.Username : "";
                FitOneLine(usernameText);   // uzun isim 2. satıra düşmesin, otomatik küçülsün
            }

            // Slot etiketi: giriş yapan kullanıcı → "Profile" (profili açar; Logout içeride); misafir (token yok) → "Login".
            var btnText = authSlotText;
            if (btnText == null && mainMenuPanel != null)
            {
                // Inspector'da wire edilmemişse otomatik bul: mainMenuPanel içinde metni "Profile"/"Login" olan TMP.
                foreach (var t in mainMenuPanel.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true))
                {
                    var s = t.text.Trim();
                    if (s == "Profile" || s == "Login" || s == ForgeOfMagic.Core.Loc.T("Profile") || s == ForgeOfMagic.Core.Loc.T("Login")) { btnText = t; break; }
                }
            }
            bool loggedIn = session != null && session.IsLoggedIn;
            if (btnText != null)
                btnText.text = loggedIn ? ForgeOfMagic.Core.Loc.T("Profile") : ForgeOfMagic.Core.Loc.T("Login");

            // Hesap gerektiren butonlar: misafirken pasif (destesi/koleksiyonu yok).
            if (decksButton)  decksButton.interactable  = loggedIn;
            if (marketButton) marketButton.interactable = loggedIn;
            if (seasonButton) seasonButton.interactable = loggedIn;
            if (profileButton) profileButton.interactable = loggedIn;

            UpdateExitButtonVisibility();   // Exit sadece fullscreen'de (windowed'da OS kapatma düğmesi var; WebGL'de hiç)
            MaybeRequestRating(loggedIn);   // iOS/Android: 5+ galibiyet + henüz istenmemişse mağaza review istemi (bir kez)

            ScheduleMenuReady();   // ilk gerçek ekran (menü) → sayfa loading-screen'i kalkabilir
            PlayMenuMusic();       // menü görününce loop'lu BG müziği (sahne değişince/oyuna girince doğal durur)
            // Bar menüde görünür + tazelenir (login/guest/oyun sonrası). Auth ekranında ShowAuthPanel gizler.
            if (PlayerInfoBar.Instance)
            {
                PlayerInfoBar.Instance.gameObject.SetActive(true);
                PlayerInfoBar.Instance.Refresh();
            }
        }

        // İsim tek satıra sığmazsa 2. satıra GEÇMESİN, font otomatik küçülsün (idempotent).
        static void FitOneLine(TMPro.TextMeshProUGUI t)
        {
            if (t == null) return;
            t.enableWordWrapping = false;
            if (!t.enableAutoSizing)
            {
                float baseSize = t.fontSize;
                t.enableAutoSizing = true;
                t.fontSizeMax = baseSize;
                t.fontSizeMin = Mathf.Max(8f, baseSize * 0.5f);
            }
        }

        // İlk gerçek ekran çizildikten SONRA (engine hazır ≠ menü çizildi) sayfaya sinyal ver → loading screen kalksın.
        // EndOfFrame beklenir ki ilk frame gerçekten ekrana gelsin; aksi halde Unity'nin boş/yükleme karesi görünürdü.
        void ScheduleMenuReady()
        {
            if (_notifiedReady) return;
            _notifiedReady = true;
            StartCoroutine(NotifyAfterFrame());
        }

        IEnumerator NotifyAfterFrame()
        {
            yield return new WaitForEndOfFrame();   // ilk frame çizildi
            yield return null;                       // bir frame daha güvenlik payı
#if UNITY_WEBGL && !UNITY_EDITOR
            try { NotifyMenuReady(); } catch { /* köprü yoksa sessizce geç */ }
#endif
        }

        // Menü BG müziği: loop'lu. Sahne reload'unda (oyundan dönüş) yeniden başlar; oyuna LoadScene ile girince
        // bu MonoBehaviour + AudioSource yok olur → müzik otomatik durur. Aynı sahnede tekrar çağrılırsa restart etmez.
        void PlayMenuMusic()
        {
            if (_musicSource == null)
            {
                var clip = menuMusic != null ? menuMusic : Resources.Load<AudioClip>("MenuMusic");
                if (clip == null) return;   // ses dosyası yoksa sessizce geç
                _musicSource = gameObject.AddComponent<AudioSource>();
                _musicSource.clip        = clip;
                _musicSource.loop        = true;
                _musicSource.playOnAwake = false;
                ForgeOfMagic.Core.AudioSettings.Changed += ApplyMenuMusicVolume;   // slider değişince yeniden uygula
            }
            ApplyMenuMusicVolume();   // base (menuMusicVolume) × Music seviyesi
            if (!_musicSource.isPlaying) _musicSource.Play();
        }

        // Menü müziği sesi = base menuMusicVolume × MUSIC seviyesi (0..1). Slider değişince Changed ile tetiklenir.
        void ApplyMenuMusicVolume()
        {
            if (_musicSource != null) _musicSource.volume = menuMusicVolume * ForgeOfMagic.Core.AudioSettings.Music;
        }

        // Geçici ekranlar (ör. chest açılışı) kendi BG müziğini çalarken menü müziğini durdurabilsin diye.
        public void PauseMusic()  { if (_musicSource != null && _musicSource.isPlaying) _musicSource.Pause(); }
        public void ResumeMusic() { if (_musicSource != null) _musicSource.UnPause(); }

        void OnDestroy()
        {
            ForgeOfMagic.Core.AudioSettings.Changed -= ApplyMenuMusicVolume;   // sahne yıkılınca aboneliği bırak
        }

        // ── Main Menu Buton Aksiyonları ───────────────────

        public void OnBattleClicked()
        {
            mainMenuPanel?.SetActive(false);
            battleMenuPanel?.SetActive(true);
        }

        public void OnMarketClicked()
        {
            mainMenuPanel?.SetActive(false);
            marketPanel?.SetActive(true);   // MarketManager.OnEnable market'i yükler
        }

        // Market'i kapat → ana menü. marketPanel referansı burada olduğu için MarketManager panel root'unda
        // olmasa da doğru paneli kapatır; ShowMainMenu bar/gold'u tazeler (alışverişten sonra güncel görünsün).
        public void CloseMarket()
        {
            marketPanel?.SetActive(false);
            ShowMainMenu();
        }

        public void OnDecksClicked()
        {
            mainMenuPanel?.SetActive(false);
            deckBuilderPanel?.SetActive(true);   // DeckBuilderManager.OnEnable desteleri yükler
        }

        public void OnCreditsClicked()
        {
            // TODO: Credits paneli
        }

        // Ana menü auth/profile slotu (eski Logout düğmesinin yeri). Giriş yapıldıysa profili açar (Logout içeride);
        // misafirse eski Login akışına gider (auth paneli). Slot butonunun onClick'ini BUNA bağla.
        public void OnProfileOrAuthClicked()
        {
            if (PlayerSession.Instance?.IsLoggedIn == true) OpenProfilePanel();
            else OnLogoutClicked();
        }

        // Main menu profileOpen düğmesi → profil paneli (OnEnable'da /profile çeker). "Back" → CloseProfilePanel.
        public void OpenProfilePanel()
        {
            mainMenuPanel?.SetActive(false);
            profilePanel?.SetActive(true);
        }

        // Profil panelini kapat → ana menü.
        public void CloseProfilePanel()
        {
            profilePanel?.SetActive(false);
            ShowMainMenu();
        }

#if (UNITY_IOS || UNITY_ANDROID) && !UNITY_EDITOR
        bool _rateChecked;   // oturumda bir kez kontrol et (mark sonrası server zaten false döner)
#endif
        // iOS/Android'de bir kez: 5+ galibiyet + rate_requested=false ise mağaza review istemi göster + işaretle.
        // Desktop/WebGL/Editor: hiçbir şey yapmaz.
        void MaybeRequestRating(bool loggedIn)
        {
#if (UNITY_IOS || UNITY_ANDROID) && !UNITY_EDITOR
            if (_rateChecked || !loggedIn) return;   // guest/anon veya bu oturumda zaten bakıldı
            _rateChecked = true;
            var token = PlayerSession.Instance?.Token;
            if (string.IsNullOrEmpty(token)) return;
            ForgeOfMagic.Network.ApiClient.Instance?.GetShouldAskRate(token, shouldAsk =>
            {
                if (!shouldAsk) return;
                ForgeOfMagic.Core.StoreReviewBridge.RequestReview();
                ForgeOfMagic.Network.ApiClient.Instance?.MarkRateRequested(token);
            });
#endif
        }

        public void OnSettingsClicked()
        {
            mainMenuPanel?.SetActive(false);
            settingsPanel?.SetActive(true);   // SettingsPanelView.OnEnable slider'ları kayıtlı değerlerle doldurur
        }

        // Settings'i kapat → ana menü. Settings butonunun/panelinin "Back" düğmesine bunu bağla.
        public void CloseSettings()
        {
            settingsPanel?.SetActive(false);
            ShowMainMenu();
        }

        // Settings → Info. Settings panelindeki "Info" düğmesine bunu bağla.
        public void OpenInfoPanel()
        {
            settingsPanel?.SetActive(false);
            infoPanel?.SetActive(true);
        }

        // Info → Settings. Info panelinin "Back" düğmesine bunu bağla.
        public void CloseInfoPanel()
        {
            infoPanel?.SetActive(false);
            settingsPanel?.SetActive(true);
        }

        public void OnLogoutClicked()
        {
            PlayerSession.Instance?.Logout();
            ShowAuthPanel();
        }

        // Exit butonu görünürlüğü: WebGL ve iOS'ta asla (WebGL'de tarayıcıda kapatma yok; iOS'ta Apple HIG'de quit/close butonu
        // yoktur, kullanıcı Home ile çıkar). Desktop'ta SADECE fullscreen'de (windowed'da OS penceresinin kendi kapatma düğmesi
        // var → gereksiz). Android hep fullscreen → görünür. Menü her gösterildiğinde çağrılır; mod değişince otomatik tazelenir.
        void UpdateExitButtonVisibility()
        {
            if (exitButton == null) return;
#if (UNITY_WEBGL || UNITY_IOS) && !UNITY_EDITOR
            exitButton.gameObject.SetActive(false);
#else
            exitButton.gameObject.SetActive(ForgeOfMagic.Core.DisplaySettings.IsFullscreen);
#endif
        }

        // Exit Game — oyundan çık. Editor'de play mode'u durdurur; standalone build'de uygulamayı kapatır.
        // WebGL'de buton zaten gizli (UpdateExitButtonVisibility), Application.Quit tarayıcıda etkisizdir.
        public void OnExitClicked()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}

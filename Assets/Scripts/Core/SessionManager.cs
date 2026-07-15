using UnityEngine;
using ForgeOfMagic.Network;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace ForgeOfMagic.Core
{
    // Tek-oturum (single active session) + DEVRAL. Sahnede boş bir GameObject'e ekle (DontDestroyOnLoad olur).
    // Her app yüklemesinde rastgele sessionId üretir (KALICI DEĞİL) → login'liyken /session/claim ile oturumu
    // devralır, /session/heartbeat ile yoklar. Başka client devralırsa (active=false) → logout + "session ended" dialog.
    // Guest'ler enforce EDİLMEZ (Token boş → claim/heartbeat çalışmaz). WS de sessionId taşır (NetworkGameManager).
    public class SessionManager : MonoBehaviour
    {
        public static SessionManager Instance { get; private set; }
        public string SessionId { get; private set; }

        [Tooltip("Heartbeat aralığı (s). Oturum devralınınca eski client bu süre içinde fark edip kapanır.")]
        public float heartbeatInterval = 10f;

        [Tooltip("Oturum başka yerde açılınca gösterilecek dialog (UI'ı SEN kur, KAPALI başlat). OK butonu → SessionManager.ReloadToLogin()")]
        public GameObject sessionEndedDialog;

        string    _activeForToken;
        Coroutine _hb;
        bool      _takenOver;
        bool      _confirmedActive;   // claim en az bir kez heartbeat'te active=true onaylandı mı → focus-heartbeat yarışmasın

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void WebReloadPage();
#endif

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                // Maç sonrası MainMenuScene yeniden yüklenince kalıcı (DontDestroyOnLoad) instance'ın dialog referansı
                // STALE kalıyordu (ilk sahnenin dialog'u maça girince yok edildi). Yeni sahnedeki GEÇERLİ dialog
                // referansını kalıcı instance'a aktar → devralınınca dialog gerçekten gösterilebilsin.
                if (sessionEndedDialog != null)
                {
                    sessionEndedDialog.SetActive(false);
                    Instance.sessionEndedDialog = sessionEndedDialog;
                }
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            SessionId = System.Guid.NewGuid().ToString("N");   // her yüklemede YENİ → aynı tarayıcıdaki 2 tab'ı bile ayırır
            if (sessionEndedDialog) sessionEndedDialog.SetActive(false);
        }

        void Update()
        {
            var token = PlayerSession.Instance?.Token;
            if (!string.IsNullOrEmpty(token))
            {
                if (_activeForToken != token && ApiClient.Instance != null)   // yeni login (veya auto-login) → devral + heartbeat
                {                                                             // ApiClient hazır olmadan _activeForToken'ı işaretleme → claim kaçmasın
                    _activeForToken = token;
                    _confirmedActive = false;   // yeni claim → ilk heartbeat active=true dönene kadar focus-heartbeat YAPMA
                    ApiClient.Instance.ClaimSession(token, SessionId);
                    StartHeartbeat();
                }
            }
            else if (_activeForToken != null)   // logout → durdur
            {
                _activeForToken = null;
                _confirmedActive = false;
                StopHeartbeat();
            }
        }

        // Sekme yeniden odaklanınca (arka plandan dönüş) HEMEN yokla → başka client devraldıysa gecikmeden kapan.
        // WebGL sekmesi odak kaybedince pause olabildiği için periyodik heartbeat kaçabilir; focus'ta anında kontrol şart.
        // AMA: sadece claim ONAYLANDIKTAN sonra (_confirmedActive). Taze yükleme/refresh'te focus event'i claim sunucuya
        // ulaşmadan tetikleniyor → yeni SessionId henüz registry'de yok → active=false → HATALI logout (regresyon). Guard şart.
        void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus || !_confirmedActive) return;
            var token = PlayerSession.Instance?.Token;
            if (string.IsNullOrEmpty(token) || ApiClient.Instance == null) return;
            ApiClient.Instance.SessionHeartbeat(token, SessionId, active => { if (!active) HandleTakenOver(); }, _ => { });
        }

        void StartHeartbeat() { StopHeartbeat(); _hb = StartCoroutine(HeartbeatRoutine()); }
        void StopHeartbeat()  { if (_hb != null) { StopCoroutine(_hb); _hb = null; } }

        System.Collections.IEnumerator HeartbeatRoutine()
        {
            while (true)
            {
                yield return new WaitForSeconds(Mathf.Max(3f, heartbeatInterval));
                var token = PlayerSession.Instance?.Token;
                if (string.IsNullOrEmpty(token)) yield break;
                ApiClient.Instance?.SessionHeartbeat(token, SessionId, active =>
                {
                    if (!active) HandleTakenOver();
                    else        _confirmedActive = true;   // claim onaylandı → artık focus-heartbeat güvenli
                }, _ => { /* network hatası → yok say; sonraki heartbeat tekrar dener */ });
            }
        }

        // Oturum başka client tarafından devralındı → logout (token temizle ki reload'da TEKRAR claim etmesin = ping-pong yok) + dialog.
        // Heartbeat (HTTP) VEYA WS 'session_taken_over' mesajı (NetworkGameManager) tetikler.
        public void HandleTakenOver()
        {
            if (_takenOver) return;   // bir kez (dialog referansına bağlı değil → stale ref'te de tekrar tetiklenmez)
            _takenOver = true;
            StopHeartbeat();
            _activeForToken = null;
            PlayerSession.Instance?.Logout();
            // Dialog GEÇERLİYSE göster (OK butonu → ReloadToLogin). Referans stale/null ise (ör. maç içinde devralınma)
            // doğrudan login'e reload et → kullanıcı en azından login ekranına döner, "hiçbir şey olmuyor" durumu bitsin.
            if (sessionEndedDialog != null)
            {
                sessionEndedDialog.SetActive(true);
                // OK butonunun onClick'i Inspector'da SAHNEDEKİ SessionManager'a (singleton-guard'da DESTROY edilen SM2)
                // bağlıydı → maç sonrası tıklama no-op oluyordu. Butonu bul, onClick'i KALICI instance'a runtime bind et.
                var buttons = sessionEndedDialog.GetComponentsInChildren<UnityEngine.UI.Button>(true);
                UnityEngine.UI.Button ok = null;
                foreach (var b in buttons) if (b.name == "ButtonOk") { ok = b; break; }
                if (ok == null && buttons.Length > 0) ok = buttons[0];
                if (ok != null) { ok.onClick.RemoveAllListeners(); ok.onClick.AddListener(ReloadToLogin); }
            }
            else ReloadToLogin();
        }

        // "Session ended" dialog'unun OK butonuna bağla → sayfayı yeniden yükle (token temiz → auto-login yok → login ekranı).
        public void ReloadToLogin()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            WebReloadPage();
#else
            Debug.Log("[SessionManager] ReloadToLogin (editor: no-op)");
#endif
        }
    }
}

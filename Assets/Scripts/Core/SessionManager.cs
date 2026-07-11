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

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void WebReloadPage();
#endif

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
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
                if (_activeForToken != token)   // yeni login (veya auto-login) → oturumu devral + heartbeat başlat
                {
                    _activeForToken = token;
                    ApiClient.Instance?.ClaimSession(token, SessionId);
                    StartHeartbeat();
                }
            }
            else if (_activeForToken != null)   // logout → durdur
            {
                _activeForToken = null;
                StopHeartbeat();
            }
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
                }, _ => { /* network hatası → yok say; sonraki heartbeat tekrar dener */ });
            }
        }

        // Oturum başka client tarafından devralındı → logout (token temizle ki reload'da TEKRAR claim etmesin = ping-pong yok) + dialog.
        // Heartbeat (HTTP) VEYA WS 'session_taken_over' mesajı (NetworkGameManager) tetikler.
        public void HandleTakenOver()
        {
            if (sessionEndedDialog != null && sessionEndedDialog.activeSelf) return;   // zaten gösterildi
            StopHeartbeat();
            _activeForToken = null;
            PlayerSession.Instance?.Logout();
            if (sessionEndedDialog) sessionEndedDialog.SetActive(true);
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

using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ForgeOfMagic.Core;

namespace ForgeOfMagic.Board
{
    public class TurnTimerController : MonoBehaviour
    {
        [Header("Settings")]
        public float totalTime = 75f;
        public bool  noAutoEndTurn = false;
        [Tooltip("Client ve server timer farkı bu eşiği (saniye) aşarsa client kendini server değerine düzeltir")]
        public float syncThreshold = 1f;

        [Header("References")]
        public Image           background;      // kronometre gövdesi (statik)
        public RectTransform   hand;            // dönen ibre
        public TextMeshProUGUI countdownText;
        public GameObject      countdownPanel;
        public AudioSource     audioSource;
        public AudioClip       tickClip;
        public AudioClip       finishClip;

        static readonly Color ColorNormal = Color.white;
        static readonly Color ColorUrgent = new Color(1f, 0.15f, 0.1f);

        // Sayaç GERÇEK saat (realtimeSinceStartup) tabanlı bir deadline'dan türetilir.
        // Time.deltaTime biriktirmek yerine deadline kullanmak, WebGL'de sekme arka plana
        // geçince (Update durur) refocus'ta gerçek geçen süreyi otomatik yansıtır.
        float _deadline;        // realtimeSinceStartup cinsinden bitiş anı
        bool  _running;
        int   _lastTickSecond = -1;
        bool  _finishPlayed   = false;
        bool  _spectator      = false;  // true = rakip turu: ibre rakibin süresini gösterir, gerisayım/tık/urgency/timeout YOK
        bool  _spectatorHasTime = false;  // PvP rakip turu: true=server'dan gerçek kalan süre geldi (ibre o değerle akar)
        bool  _spectatorLocal   = false;  // CPU rakip turu: server mesajı yok → ibre YEREL sayaçla tam süreden iner

        void Awake()
        {
            ForgeOfMagic.Core.AudioSettings.RegisterSfx(audioSource);   // tick sesi → SFX seviyesi
        }

        // Süre dolunca BİR KEZ tetiklenir. Gong'u burada (timer'ın audioSource'unda) çalmıyoruz —
        // çünkü HideTimer objeyi SetActive(false) yapınca ses kesiliyor. BoardController bunu
        // dinleyip gong'u kendi KALICI audioSource'undan çalar.
        public System.Action OnTimeout;

        float Remaining => Mathf.Max(0f, _deadline - Time.realtimeSinceStartup);

        void FireTimeoutOnce()
        {
            if (_finishPlayed) return;
            _finishPlayed = true;
            OnTimeout?.Invoke();
        }

        // ── Public API ────────────────────────────────────────────────────

        public void StartTimer()
        {
            _deadline       = Time.realtimeSinceStartup + totalTime;
            _running        = true;
            _spectator      = false;
            _spectatorHasTime = false;
            _spectatorLocal = false;
            _lastTickSecond = -1;
            _finishPlayed   = false;
            gameObject.SetActive(true);
            if (countdownPanel) countdownPanel.SetActive(false);
            ApplyHand(totalTime);
        }

        public void StopTimer()
        {
            _running = false;
            if (countdownPanel) countdownPanel.SetActive(false);
        }

        public void HideTimer()
        {
            StopTimer();
            _spectator = false;
            _spectatorHasTime = false;
            _spectatorLocal = false;
            gameObject.SetActive(false);
        }

        // Rakip turu göstergesini aç. localCountdown=true (CPU, server mesajı yok) → ibre YEREL sayaçla
        // tam süreden iner. localCountdown=false (PvP) → ibre dolu konumda DONAR, ilk server mesajı
        // (ShowOpponentTimer) interpolasyonu gerçek değerden başlatana kadar ilerlemez. Hiçbir modda
        // gerisayım sayısı/tık/kırmızı/timeout YOK. Benim turum başlayınca StartTimer temizler.
        public void ShowOpponentTurnClock(bool localCountdown)
        {
            if (_spectator) return;   // zaten açık → modu/ibreyi bozma
            _spectator        = true;
            _spectatorLocal   = localCountdown;
            _spectatorHasTime = false;
            _running          = true;
            if (countdownPanel) countdownPanel.SetActive(false);
            if (countdownText)  countdownText.color = ColorNormal;
            gameObject.SetActive(true);
            _deadline = Time.realtimeSinceStartup + totalTime;
            ApplyHand(totalTime);     // dolu; CPU'da buradan iner, PvP'de ilk mesaja kadar donuk
        }

        // Rakibin authoritative kalan süresi (PvP, server 2sn'de bir yollar): ibre gerçek süreyle iner —
        // gerisayım sayısı/tık/kırmızı/timeout YOK. Donuk/yerel saat açıksa onu server-takipli moda yükseltir.
        public void ShowOpponentTimer(float remaining)
        {
            remaining = Mathf.Clamp(remaining, 0f, totalTime);
            if (!_spectator || !_spectatorHasTime)
            {
                _spectator        = true;
                _spectatorHasTime = true;
                _spectatorLocal   = false;
                _running          = true;
                if (countdownPanel) countdownPanel.SetActive(false);
                if (countdownText)  countdownText.color = ColorNormal;
                gameObject.SetActive(true);
                _deadline = Time.realtimeSinceStartup + remaining;
                ApplyHand(remaining);
                return;
            }
            float newDeadline = Time.realtimeSinceStartup + remaining;
            if (Mathf.Abs(newDeadline - _deadline) > syncThreshold)
                _deadline = newDeadline;
        }

        // Benim turuma geçişte, tur-başı animasyonları oynarken (StartTimer "ready"de henüz çalışmadı) çağrılır:
        // sayaç GİZLENMEZ — ibre dolu konuma alınıp DONDURULUR (gerisayım/tık/kırmızı/timeout yok). Rakip turundan
        // gelen (gerçek-süre takipli) ibre de böylece durur. StartTimer gerçek gerisayımı başlatınca devralır.
        // Sonuç: rakip→ben geçişinde timer hiç kaybolmaz; dolu-donuk'tan aktif gerisayıma dikişsiz geçer.
        public void ShowMyTurnPending()
        {
            _spectator        = true;   // "donuk görünür" modu
            _spectatorLocal   = false;
            _spectatorHasTime = false;
            _running          = true;
            if (countdownPanel) countdownPanel.SetActive(false);
            if (countdownText)  countdownText.color = ColorNormal;
            gameObject.SetActive(true);
            _deadline = Time.realtimeSinceStartup + totalTime;
            ApplyHand(totalTime);       // dolu, donuk
        }

        // Tur bitti (server snapshot'ı geldi) → timer'ı gizle. AMA tur TIMEOUT ile bittiyse
        // (oyuncu elle bitirmedi → timer hâlâ _running) gong'u garantile. Network modda snapshot,
        // client'ın kendi Update <=0 dalı gong'u çalmadan timer'ı kapatabiliyordu. Elle bitirmede
        // (end-turn click → StopTimer) _running=false olduğu için gong çalmaz — istenen davranış.
        public void NotifyTurnEnded()
        {
            // Rakip timer'ı gösteriliyorsa dokunma (bu metot rakip turunda her Refresh'te çağrılır).
            if (_spectator) return;
            // Tur TIMEOUT ile bittiyse (oyuncu elle bitirmedi → _running) gong'u tetikle.
            // Gong'u BoardController kalıcı audioSource'tan çalar (HideTimer objeyi kapatınca kesilmesin).
            if (_running) FireTimeoutOnce();
            HideTimer();
        }

        // Server'dan gelen authoritative kalan süre ile senkronla — deadline'ı yeniden hesaplar.
        // Sadece timer çalışırken ve fark eşiği aşınca uygulanır (küçük drift'lerde jitter olmasın).
        public void SyncRemaining(float serverRemaining)
        {
            if (!_running) return;
            serverRemaining = Mathf.Clamp(serverRemaining, 0f, totalTime);
            float newDeadline = Time.realtimeSinceStartup + serverRemaining;
            if (Mathf.Abs(newDeadline - _deadline) > syncThreshold)
                _deadline = newDeadline;
        }

        // ── Unity ─────────────────────────────────────────────────────────

        void Update()
        {
            if (!_running) return;

            float remaining = Remaining;

            // Rakip turu göstergesi: gerisayım sayısı/tık/kırmızı/timeout yok. İbre, elde taze bir kaynak
            // VARKEN iner (CPU: yerel sayaç; PvP: server süresi). PvP'de ilk mesaj gelene kadar donuk kalır
            // (stale/tahmini değerden ileri-geri zıplamayı önler). 0'a inince ibre bitişte bekler.
            if (_spectator)
            {
                if (_spectatorLocal || _spectatorHasTime) ApplyHand(remaining);
                return;
            }

            if (remaining <= 0f)
            {
                _running = false;
                ApplyHand(0f);
                if (countdownPanel) countdownPanel.SetActive(true);
                if (countdownText)
                {
                    countdownText.text  = "0";
                    countdownText.color = ColorUrgent;
                }
                FireTimeoutOnce();  // gong'u BoardController kalıcı audioSource'tan çalar
                // Network modunda server timeout authoritative — client auto-end yapmaz
                // (çift end-turn / browser-pause hilesini önler). Sadece görsel sayaç.
                if (!noAutoEndTurn && !ForgeOfMagic.Network.NetworkGameManager.IsActive)
                    GameManager.Instance?.EndTurn();
                return;
            }

            ApplyHand(remaining);

            // Son 10 saniye: sayı + tık
            if (remaining <= 10f)
            {
                int whole = Mathf.CeilToInt(remaining);
                if (countdownPanel) countdownPanel.SetActive(true);
                if (countdownText)
                {
                    countdownText.text  = whole.ToString();
                    countdownText.color = remaining <= 5f ? ColorUrgent : ColorNormal;
                }

                if (whole != _lastTickSecond)
                {
                    _lastTickSecond = whole;
                    if (audioSource && tickClip)
                        audioSource.PlayOneShot(tickClip);
                }
            }
            else
            {
                if (countdownPanel) countdownPanel.SetActive(false);
                if (countdownText)  countdownText.color = ColorNormal;
            }
        }

        // ── Private ───────────────────────────────────────────────────────

        void ApplyHand(float remaining)
        {
            if (hand == null) return;

            // ratio: 1=başlangıç (12 konumu), 0=bitiş (tam tur tamamlandı)
            float ratio = totalTime > 0f ? remaining / totalTime : 0f;

            // 12'den saat yönünde 360 derece: 0° = başlangıç, -360° = bitiş
            hand.localRotation = Quaternion.Euler(0f, 0f, ratio * 360f);
        }
    }
}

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
        [Tooltip("Client ve server timer farkı bu eşiği (saniye) aşarsa client kendini server değerine snap'ler")]
        public float syncThreshold = 2f;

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

        float _remaining;
        bool  _running;
        int   _lastTickSecond = -1;
        bool  _finishPlayed   = false;

        // ── Public API ────────────────────────────────────────────────────

        public void StartTimer()
        {
            _remaining      = totalTime;
            _running        = true;
            _lastTickSecond = -1;
            _finishPlayed   = false;
            gameObject.SetActive(true);
            if (countdownPanel) countdownPanel.SetActive(false);
            ApplyHand();
        }

        public void StopTimer()
        {
            _running = false;
            if (countdownPanel) countdownPanel.SetActive(false);
        }

        public void HideTimer()
        {
            StopTimer();
            gameObject.SetActive(false);
        }

        // Server'dan gelen authoritative kalan süre ile senkronla.
        // Sadece timer çalışırken ve fark eşiği aşınca uygulanır (küçük drift'lerde jitter olmasın).
        public void SyncRemaining(float serverRemaining)
        {
            if (!_running) return;
            serverRemaining = Mathf.Clamp(serverRemaining, 0f, totalTime);
            if (Mathf.Abs(_remaining - serverRemaining) > syncThreshold)
            {
                _remaining      = serverRemaining;
                _lastTickSecond = -1;   // tık sesi yeniden tetiklensin
                ApplyHand();
            }
        }

        // ── Unity ─────────────────────────────────────────────────────────

        void Update()
        {
            if (!_running) return;

            _remaining -= Time.deltaTime;

            if (_remaining <= 0f)
            {
                _remaining = 0f;
                _running   = false;
                ApplyHand();
                if (countdownPanel) countdownPanel.SetActive(true);
                if (countdownText)
                {
                    countdownText.text  = "0";
                    countdownText.color = ColorUrgent;
                }
                if (!_finishPlayed && audioSource && finishClip)
                {
                    _finishPlayed = true;
                    audioSource.PlayOneShot(finishClip);
                }
                // Network modunda server timeout authoritative — client auto-end yapmaz
                // (çift end-turn / browser-pause hilesini önler). Sadece görsel sayaç.
                if (!noAutoEndTurn && !ForgeOfMagic.Network.NetworkGameManager.IsActive)
                    GameManager.Instance?.EndTurn();
                return;
            }

            ApplyHand();

            // Son 10 saniye: sayı + tık
            if (_remaining <= 10f)
            {
                int whole = Mathf.CeilToInt(_remaining);
                if (countdownPanel) countdownPanel.SetActive(true);
                if (countdownText)
                {
                    countdownText.text  = whole.ToString();
                    countdownText.color = _remaining <= 5f ? ColorUrgent : ColorNormal;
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

        void ApplyHand()
        {
            if (hand == null) return;

            // ratio: 1=başlangıç (12 konumu), 0=bitiş (tam tur tamamlandı)
            float ratio = totalTime > 0f ? _remaining / totalTime : 0f;

            // 12'den saat yönünde 360 derece: 0° = başlangıç, -360° = bitiş
            hand.localRotation = Quaternion.Euler(0f, 0f, ratio * 360f);
        }
    }
}

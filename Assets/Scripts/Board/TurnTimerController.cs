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

        [Header("References")]
        public Image           timerImage;      // kum saati sprite'ını gösterir
        public Sprite[]        frames;          // Sprite Editor'dan slice edilmiş 8 frame (0=dolu → 7=boş)
        public TextMeshProUGUI countdownText;   // son 10s sayı göstergesi
        public GameObject      countdownPanel;
        public AudioSource     audioSource;
        public AudioClip       tickClip;

        float _remaining;
        bool  _running;
        int   _lastTickSecond = -1;

        // ── Public API ────────────────────────────────────────────────────

        public void StartTimer()
        {
            _remaining      = totalTime;
            _running        = true;
            _lastTickSecond = -1;
            gameObject.SetActive(true);
            if (countdownPanel) countdownPanel.SetActive(false);
            ApplyFrame();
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

        // ── Unity ─────────────────────────────────────────────────────────

        void Update()
        {
            if (!_running) return;

            _remaining -= Time.deltaTime;

            if (_remaining <= 0f)
            {
                _remaining = 0f;
                _running   = false;
                ApplyFrame();
                GameManager.Instance?.EndTurn();
                return;
            }

            ApplyFrame();

            // Son 10 saniye: sayı göster + tık sesi
            if (_remaining <= 10f)
            {
                int whole = Mathf.CeilToInt(_remaining);
                if (countdownPanel) countdownPanel.SetActive(true);
                if (countdownText) countdownText.text = whole.ToString();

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
            }
        }

        // ── Private ───────────────────────────────────────────────────────

        void ApplyFrame()
        {
            if (timerImage == null || frames == null || frames.Length == 0) return;

            float ratio      = totalTime > 0f ? _remaining / totalTime : 0f;         // 1=dolu 0=boş
            int   frameIndex = Mathf.Clamp((int)((1f - ratio) * frames.Length), 0, frames.Length - 1);
            timerImage.sprite = frames[frameIndex];
        }
    }
}

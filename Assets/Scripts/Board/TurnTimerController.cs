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
        // İki üst üste Image — imageA alt katman, imageB üst katman.
        // imageB, imageA'nın üstünde (hierarchy'de sonra) olmalı.
        public Image           imageA;          // mevcut frame
        public Image           imageB;          // sonraki frame (crossfade hedefi)
        public Sprite[]        frames;          // 0 = dolu → son = boş
        public TextMeshProUGUI countdownText;
        public GameObject      countdownPanel;
        public AudioSource     audioSource;
        public AudioClip       tickClip;
        public AudioClip       finishClip;

        static readonly Color ColorNormal = Color.white;
        static readonly Color ColorUrgent = new Color(1f, 0.15f, 0.1f);

        float _remaining;
        bool  _running;
        int   _lastTickSecond  = -1;
        bool  _finishPlayed    = false;

        // ── Public API ────────────────────────────────────────────────────

        public void StartTimer()
        {
            _remaining      = totalTime;
            _running        = true;
            _lastTickSecond = -1;
            _finishPlayed   = false;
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
                // 0 göster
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
                GameManager.Instance?.EndTurn();
                return;
            }

            ApplyFrame();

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

        void ApplyFrame()
        {
            if (imageA == null || imageB == null || frames == null || frames.Length == 0) return;

            // ratio: 1=dolu, 0=boş
            float ratio    = totalTime > 0f ? _remaining / totalTime : 0f;
            // framePos: 0.0 = ilk frame, frames.Length-1 = son frame
            float framePos = (1f - ratio) * (frames.Length - 1);

            int indexA = Mathf.Clamp(Mathf.FloorToInt(framePos), 0, frames.Length - 1);
            int indexB = Mathf.Clamp(indexA + 1,                  0, frames.Length - 1);
            float t    = framePos - indexA; // 0→1 arası blend oranı

            imageA.sprite = frames[indexA];
            imageB.sprite = frames[indexB];

            SetAlpha(imageA, 1f - t);
            SetAlpha(imageB, t);
        }

        static void SetAlpha(Image img, float a)
        {
            var c = img.color;
            img.color = new Color(c.r, c.g, c.b, a);
        }
    }
}

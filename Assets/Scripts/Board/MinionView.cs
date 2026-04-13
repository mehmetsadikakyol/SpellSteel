using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ForgeOfMagic.Core;
using ForgeOfMagic.Network;

namespace ForgeOfMagic.Board
{
    public class MinionView : MonoBehaviour
    {
        [Header("UI")]
        public TextMeshProUGUI attackText;
        public TextMeshProUGUI healthText;
        public Image           artImage;
        public Image           minionFrame;
        public Image           divineShieldGlow;
        public Image           tauntBorder;
        public Button          minionButton;

        [Header("Glow")]
        public Image glowOverlay;

        [Header("Sleep")]
        public TMP_FontAsset sleepFont;   // prefab'da sarı/yeşil transparan Image

        BoardMinion _minion;
        bool        _isOpponent;
        Coroutine   _glowCoroutine;

        public string MinionId => _minion?.InstanceId;

        public void Setup(BoardMinion minion, bool isOpponent)
        {
            _minion     = minion;
            _isOpponent = isOpponent;

            if (attackText) attackText.text = minion.Attack.ToString();
            if (healthText) healthText.text = minion.Health.ToString();

            if (divineShieldGlow) divineShieldGlow.gameObject.SetActive(minion.DivineShield);
            if (tauntBorder)      tauntBorder.gameObject.SetActive(minion.Taunt);

            if (artImage != null && !string.IsNullOrEmpty(minion.Card.image_url))
                ImageLoader.Instance?.LoadImage(minion.Card.image_url, artImage);

            if (!isOpponent)
                minionButton?.onClick.AddListener(OnPlayerMinionClicked);
            else
                minionButton?.onClick.AddListener(OnOpponentMinionClicked);

            // Summoning sickness: charge yoksa uyku animasyonu
            if (!isOpponent && minion.HasAttacked)
                StartCoroutine(SleepLoop());
        }

        void OnPlayerMinionClicked()
        {
            GameManager.Instance?.SelectBoardMinion(_minion.InstanceId);
        }

        void OnOpponentMinionClicked()
        {
            if (GameManager.Instance?.HasMinionSelection() == true)
                GameManager.Instance.AttackTarget(_minion.InstanceId);
        }

        public void SetSelected(bool selected)
        {
            if (minionFrame)
                minionFrame.color = selected ? Color.yellow : Color.white;
        }

        public void SetAttackTarget(bool isTarget)
        {
            if (minionFrame)
                minionFrame.color = isTarget ? Color.red : Color.white;
        }

        public void SetGlowActive(bool active)
        {
            if (glowOverlay == null) return;
            glowOverlay.gameObject.SetActive(active);
            if (_glowCoroutine != null) StopCoroutine(_glowCoroutine);
            _glowCoroutine = active ? StartCoroutine(PulseGlow()) : null;
        }

        IEnumerator SleepLoop()
        {
            yield return new WaitForSeconds(0.4f); // kart yerleşsin
            while (true)
            {
                StartCoroutine(FloatZ("Z", 0f,    28f, 76f));
                StartCoroutine(FloatZ("z", 0.35f,  8f, 58f));
                StartCoroutine(FloatZ("z", 0.65f, -6f, 40f));
                yield return new WaitForSeconds(2.8f);
            }
        }

        IEnumerator FloatZ(string letter, float delay, float xOffset, float yOffset = 40f)
        {
            yield return new WaitForSeconds(delay);

            var go  = new GameObject("Zzz");
            go.transform.SetParent(transform, false);
            var tmp            = go.AddComponent<TextMeshProUGUI>();
            tmp.text           = letter;
            tmp.fontSize       = 42f;
            tmp.fontStyle      = FontStyles.Bold;
            if (sleepFont != null) tmp.font = sleepFont;
            tmp.color          = Color.white;
            tmp.alignment      = TextAlignmentOptions.Center;

            var rt         = go.GetComponent<RectTransform>();
            rt.sizeDelta   = new Vector2(36f, 36f);
            rt.pivot       = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(xOffset, yOffset);

            float    duration = 2.2f;
            float    elapsed  = 0f;
            Vector2  startPos = rt.anchoredPosition;
            Vector2  endPos   = startPos + Vector2.up * 55f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / duration;
                rt.anchoredPosition = Vector2.Lerp(startPos, endPos, t);
                tmp.color = new Color(1f, 1f, 1f, 1f - t);
                yield return null;
            }

            Destroy(go);
        }

        IEnumerator PulseGlow()
        {
            float t = 0f;
            while (true)
            {
                t += Time.deltaTime * 3f;
                float alpha = Mathf.Lerp(0.25f, 0.85f, (Mathf.Sin(t) + 1f) * 0.5f);
                var c = glowOverlay.color;
                glowOverlay.color = new Color(c.r, c.g, c.b, alpha);
                yield return null;
            }
        }
    }
}

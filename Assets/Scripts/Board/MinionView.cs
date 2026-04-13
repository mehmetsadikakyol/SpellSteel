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
        public TextMeshProUGUI nameText;
        public TextMeshProUGUI attackText;
        public TextMeshProUGUI healthText;
        public Image           artImage;
        public Image           minionFrame;
        public Image           divineShieldGlow;
        public Image           tauntBorder;
        public Button          minionButton;

        [Header("Glow")]
        public Image glowOverlay;   // prefab'da sarı/yeşil transparan Image

        BoardMinion _minion;
        bool        _isOpponent;
        Coroutine   _glowCoroutine;

        public string MinionId => _minion?.InstanceId;

        public void Setup(BoardMinion minion, bool isOpponent)
        {
            _minion     = minion;
            _isOpponent = isOpponent;

            if (nameText)   nameText.text   = minion.Card.name;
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

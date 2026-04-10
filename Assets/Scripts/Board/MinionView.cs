using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ForgeOfMagic.Core;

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

        BoardMinion _minion;
        bool        _isOpponent;

        public void Setup(BoardMinion minion, bool isOpponent)
        {
            _minion     = minion;
            _isOpponent = isOpponent;

            if (nameText)   nameText.text   = minion.Card.name;
            if (attackText) attackText.text = minion.Attack.ToString();
            if (healthText) healthText.text = minion.Health.ToString();

            if (divineShieldGlow) divineShieldGlow.gameObject.SetActive(minion.DivineShield);
            if (tauntBorder)      tauntBorder.gameObject.SetActive(minion.Taunt);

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
    }
}

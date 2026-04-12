using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ForgeOfMagic.Core;

namespace ForgeOfMagic.Board
{
    /// <summary>
    /// Sahnenin kök controller'ı. GameManager snapshot'larına subscribe olur,
    /// tüm alt zone'ları günceller.
    /// </summary>
    public class BoardController : MonoBehaviour
    {
        [Header("Zones")]
        public Transform           opponentBoardZone;
        public Transform           playerBoardZone;
        public Transform           playerHandZone;
        public HandLayoutController handLayout;

        [Header("Hero UI")]
        public HeroView playerHeroView;
        public HeroView opponentHeroView;

        [Header("HUD")]
        public Button      endTurnButton;
        public ManaDisplay manaDisplay;
        public TextMeshProUGUI battleLogText;

        [Header("Deck")]
        public TextMeshProUGUI playerDeckCountText;
        public TextMeshProUGUI opponentDeckCountText;

        [Header("Prefabs")]
        public GameObject cardPrefab;
        public GameObject minionPrefab;

        // ── Lifecycle ────────────────────────────────────

        void Start()
        {
            GameManager.Instance.OnSnapshotChanged += Refresh;
            endTurnButton.onClick.AddListener(() => GameManager.Instance.EndTurn());
            Refresh(GameManager.Instance.CurrentSnapshot);
        }

        void OnDestroy()
        {
            if (GameManager.Instance != null)
                GameManager.Instance.OnSnapshotChanged -= Refresh;
        }

        // ── Refresh ──────────────────────────────────────

        void Refresh(GameSnapshot snap)
        {
            if (snap == null) return;

            playerHeroView?.Refresh(snap.Player.Hero, snap.Player.Health, snap.Player.Armor);
            opponentHeroView?.Refresh(snap.Opponent.Hero, snap.Opponent.Health, snap.Opponent.Armor);
            manaDisplay?.Refresh(snap.Player.Mana, snap.Player.MaxMana);

            if (playerDeckCountText)   playerDeckCountText.text   = snap.Player.DeckCount.ToString();
            if (opponentDeckCountText) opponentDeckCountText.text = snap.Opponent.DeckCount.ToString();

            endTurnButton.interactable = snap.Status == "active";

            RefreshHand(snap);
            RefreshPlayerBoard(snap);
            RefreshOpponentBoard(snap);
            RefreshBattleLog(snap);
        }

        // ── Hand ─────────────────────────────────────────

        void RefreshHand(GameSnapshot snap)
        {
            ClearChildren(playerHandZone);
            var cardObjects = new System.Collections.Generic.List<GameObject>();

            for (int i = 0; i < snap.Player.Hand.Count; i++)
            {
                int capturedIndex = i;
                var cardGO        = Instantiate(cardPrefab, playerHandZone);
                var cardView      = cardGO.GetComponent<CardView>();
                cardView?.Setup(snap.Player.Hand[i], capturedIndex);
                cardObjects.Add(cardGO);
            }

            handLayout?.ArrangeCards(cardObjects);
        }

        // ── Boards ───────────────────────────────────────

        void RefreshPlayerBoard(GameSnapshot snap)
        {
            ClearChildren(playerBoardZone);
            foreach (var minion in snap.Player.Board)
            {
                var go   = Instantiate(minionPrefab, playerBoardZone);
                var view = go.GetComponent<MinionView>();
                view?.Setup(minion, isOpponent: false);
            }
        }

        void RefreshOpponentBoard(GameSnapshot snap)
        {
            ClearChildren(opponentBoardZone);
            foreach (var minion in snap.Opponent.Board)
            {
                var go   = Instantiate(minionPrefab, opponentBoardZone);
                var view = go.GetComponent<MinionView>();
                view?.Setup(minion, isOpponent: true);
            }
        }

        // ── Battle Log ───────────────────────────────────

        void RefreshBattleLog(GameSnapshot snap)
        {
            if (battleLogText == null || snap.Log == null) return;
            battleLogText.text = string.Join("\n", snap.Log);
        }

        // ── Util ─────────────────────────────────────────

        static void ClearChildren(Transform parent)
        {
            if (parent == null) return;
            for (int i = parent.childCount - 1; i >= 0; i--)
                Destroy(parent.GetChild(i).gameObject);
        }
    }
}

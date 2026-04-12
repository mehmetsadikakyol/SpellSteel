using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ForgeOfMagic.Core;

namespace ForgeOfMagic.Board
{
    public class BoardController : MonoBehaviour
    {
        [Header("Zones")]
        public Transform            opponentBoardZone;
        public Transform            playerBoardZone;
        public Transform            playerHandZone;
        public HandLayoutController handLayout;

        [Header("Hero UI")]
        public HeroView playerHeroView;
        public HeroView opponentHeroView;

        [Header("HUD")]
        public Button          endTurnButton;
        public ManaDisplay     manaDisplay;
        public TextMeshProUGUI battleLogText;

        [Header("Deck")]
        public RectTransform   playerDeckPileRect;
        public TextMeshProUGUI playerDeckCountText;
        public TextMeshProUGUI opponentDeckCountText;
        public Sprite          cardBackSprite;

        [Header("Prefabs")]
        public GameObject cardPrefab;
        public GameObject minionPrefab;

        int _prevPlayerDeckCount = -1;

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

            bool cardDrawn = _prevPlayerDeckCount > 0 && snap.Player.DeckCount < _prevPlayerDeckCount;
            _prevPlayerDeckCount = snap.Player.DeckCount;

            if (cardDrawn && playerDeckPileRect != null && cardBackSprite != null && handLayout != null)
                StartCoroutine(DrawCardAnimation(snap));
            else
                RefreshHand(snap);

            RefreshPlayerBoard(snap);
            RefreshOpponentBoard(snap);
            RefreshBattleLog(snap);
        }

        // ── Draw Card Animation ───────────────────────────

        IEnumerator DrawCardAnimation(GameSnapshot snap)
        {
            int n     = snap.Player.Hand.Count;
            int prevN = n - 1;

            // 1. Mevcut kartların pozisyonlarını kaydet (soldan sağa sırala)
            var handRT        = (RectTransform)playerHandZone;
            var existingCards = new List<RectTransform>();
            foreach (RectTransform child in playerHandZone)
                existingCards.Add(child);

            // Sibling sırası sağdan sola — X'e göre sıralayarak soldan sağa al
            existingCards.Sort((a, b) => a.anchoredPosition.x.CompareTo(b.anchoredPosition.x));

            var oldPositions = new Vector2[existingCards.Count];
            for (int i = 0; i < existingCards.Count; i++)
                oldPositions[i] = existingCards[i].anchoredPosition;

            // 2. Yeni hedef pozisyonları hesapla
            Vector2[] targets = handLayout.CalculatePositions(n);

            // 3. Canvas'ı bul — backGO world space'de çalışsın
            var canvas = GetComponentInParent<Canvas>();

            // Layout settle olması için bir frame bekle
            yield return null;

            // Deck ve hedef pozisyonları layout sonrası hesapla
            Vector3 startWorld = playerDeckPileRect.position;
            // targets alt-orta pivot (0.5,0) — merkeze çevirmek için cardHeight/2 ekle
            Vector3 endWorld   = handRT.TransformPoint(new Vector3(
                targets[n - 1].x,
                targets[n - 1].y + handLayout.cardHeight / 2f,
                0f));

            // 5. Yeni kartın arka yüzünü Canvas'a bağla
            var backGO = new GameObject("CardBack_Fly");
            backGO.transform.SetParent(canvas.transform, false);
            backGO.transform.SetAsLastSibling();
            var backImg = backGO.AddComponent<Image>();
            backImg.sprite = cardBackSprite;
            var backRT    = backGO.GetComponent<RectTransform>();
            backRT.sizeDelta  = new Vector2(handLayout.cardWidth, handLayout.cardHeight);
            backRT.pivot      = new Vector2(0.5f, 0.5f);

            // DeckPile boyutundan kart boyutuna oranla başlangıç scale'ini hesapla
            Rect deckRect = playerDeckPileRect.rect;
            float initScaleX = deckRect.width  / handLayout.cardWidth;
            float initScaleY = deckRect.height / handLayout.cardHeight;
            backRT.localScale = new Vector3(initScaleX, initScaleY, 1f);
            backGO.transform.position = startWorld;

            // 6. Yeni kartın ön yüzünü hedef pozisyonda gizli oluştur
            var newCardGO   = Instantiate(cardPrefab, playerHandZone);
            var newCardView = newCardGO.GetComponent<CardView>();
            newCardView?.Setup(snap.Player.Hand[n - 1], n - 1);
            newCardView?.StopAllCoroutines();
            var newCardRT        = newCardGO.GetComponent<RectTransform>();
            newCardRT.sizeDelta  = new Vector2(handLayout.cardWidth, handLayout.cardHeight);
            newCardRT.pivot      = new Vector2(0.5f, 0f);
            newCardRT.anchoredPosition = targets[n - 1];
            newCardRT.localScale = new Vector3(0f, 1f, 1f);
            newCardGO.transform.SetSiblingIndex(0);

            // ── Animasyon döngüsü ────────────────────────
            float moveDuration  = 0.45f;
            float flipDuration  = 0.35f;
            float flipDelay     = moveDuration * 0.55f;
            float totalDuration = flipDelay + flipDuration; // flip tamamen bitene kadar bekle
            float elapsed       = 0f;

            bool flipped = false;

            while (elapsed < totalDuration)
            {
                elapsed += Time.deltaTime;
                float t    = Mathf.Clamp01(elapsed / totalDuration);
                float ease = 1f - Mathf.Pow(1f - t, 3f);

                // Hareket: sadece moveDuration sürer
                float moveT    = Mathf.Clamp01(elapsed / moveDuration);
                float moveEase = 1f - Mathf.Pow(1f - moveT, 3f);

                // Mevcut kartları kaydır
                for (int i = 0; i < existingCards.Count; i++)
                {
                    if (existingCards[i] == null) continue;
                    existingCards[i].anchoredPosition = Vector2.LerpUnclamped(oldPositions[i], targets[i], moveEase);
                }

                // Arka yüzü hareket ettir (world space)
                if (backGO != null)
                    backGO.transform.position = Vector3.LerpUnclamped(startWorld, endWorld, moveEase);

                // Scale: deste boyutundan kart boyutuna büyü
                float scaleX = Mathf.Lerp(initScaleX, 1f, moveEase);
                float scaleY = Mathf.Lerp(initScaleY, 1f, moveEase);

                // Flip zamanı geldiyse
                float flipElapsed = elapsed - flipDelay;
                if (flipElapsed > 0f)
                {
                    float ft = Mathf.Clamp01(flipElapsed / flipDuration);

                    if (ft < 0.5f)
                    {
                        // Arka yüz: scaleX mevcut değerden 0'a, scaleY büyümeye devam
                        float sx = Mathf.Lerp(scaleX, 0f, ft * 2f);
                        if (backGO != null)
                            backRT.localScale = new Vector3(sx, scaleY, 1f);
                    }
                    else
                    {
                        if (!flipped)
                        {
                            if (backGO != null) Destroy(backGO);
                            flipped = true;
                        }
                        float sx = (ft - 0.5f) * 2f;
                        if (newCardRT != null)
                            newCardRT.localScale = new Vector3(sx, 1f, 1f);
                    }
                }
                else if (backGO != null)
                {
                    backRT.localScale = new Vector3(scaleX, scaleY, 1f);
                }

                yield return null;
            }

            // Animasyon bitti — ели temiz rebuild et (sibling order dahil)
            if (backGO != null) Destroy(backGO);
            RefreshHand(snap);
        }

        // ── Hand ─────────────────────────────────────────

        void RefreshHand(GameSnapshot snap)
        {
            ClearChildren(playerHandZone);
            var cardObjects = new List<GameObject>();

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

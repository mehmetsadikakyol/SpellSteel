using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using ForgeOfMagic.Cards;
using ForgeOfMagic.Core;

namespace ForgeOfMagic.Board
{
    public class BoardController : MonoBehaviour
    {
        [Header("Zones")]
        public Transform            opponentBoardZone;
        public Transform            playerBoardZone;
        public Transform            playerHandZone;
        public Transform            opponentHandZone;
        public HandLayoutController handLayout;
        public HandLayoutController opponentHandLayout;
        public HandLayoutController playerBoardLayout;
        public HandLayoutController opponentBoardLayout;

        [Header("Hero UI")]
        public HeroView playerHeroView;
        public HeroView opponentHeroView;

        [Header("HUD")]
        public Button          endTurnButton;
        public ManaDisplay     manaDisplay;
        public TextMeshProUGUI battleLogText;

        [Header("Play Zone")]
        public Button playerBoardDropZone;
        public Image  playerBoardGlowOverlay;

        [Header("Deck")]
        public RectTransform   playerDeckPileRect;
        public RectTransform   opponentDeckPileRect;
        public TextMeshProUGUI playerDeckCountText;
        public TextMeshProUGUI opponentDeckCountText;
        public Sprite          cardBackSprite;

        [Header("Prefabs")]
        public GameObject cardPrefab;
        public GameObject minionPrefab;

        int     _prevPlayerDeckCount   = -1;
        int     _prevOpponentDeckCount = -1;
        bool    _pendingPlayAnimation  = false;
        Vector3 _pendingPlayStartWorld = Vector3.zero;

        // ── Lifecycle ────────────────────────────────────

        void Start()
        {
            GameManager.Instance.OnSnapshotChanged  += Refresh;
            GameManager.Instance.OnSelectionChanged += UpdateGlows;
            endTurnButton.onClick.AddListener(() => GameManager.Instance.EndTurn());
            opponentHeroView?.heroButton?.onClick.AddListener(OnOpponentHeroClicked);
            if (playerBoardDropZone != null)
            {
                var oc = playerBoardDropZone.gameObject.GetComponent<Canvas>();
                if (oc != null) { oc.overrideSorting = true; oc.sortingOrder = 100; }
                playerBoardDropZone.onClick.AddListener(OnPlayerBoardDropZoneClicked);
                playerBoardDropZone.gameObject.SetActive(false);
            }
            Refresh(GameManager.Instance.CurrentSnapshot);
        }

        void OnDestroy()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnSnapshotChanged  -= Refresh;
                GameManager.Instance.OnSelectionChanged -= UpdateGlows;
            }
        }

        void OnOpponentHeroClicked()
        {
            GameManager.Instance?.AttackTarget("hero");
        }

        void OnPlayerBoardDropZoneClicked()
        {
            var gm = GameManager.Instance;
            if (gm == null || !gm.HasHandSelection()) return;
            if (gm.GetSelectedHandCard()?.CardType != CardType.Minion) return;
            _pendingPlayStartWorld = CardView.GetCurrentSelectedWorldCenter();
            _pendingPlayAnimation  = true;
            CardView.ClearCurrentSelected();
            gm.PlaySelectedCard();
        }

        void UpdateGlows()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;

            bool minionAttacking = gm.HasMinionSelection();
            bool hasHand         = gm.HasHandSelection();
            var  selCard         = gm.GetSelectedHandCard();
            bool handMinionReady = hasHand && selCard?.CardType == CardType.Minion;

            if (playerBoardDropZone != null)
                playerBoardDropZone.gameObject.SetActive(handMinionReady);
            if (playerBoardGlowOverlay != null)
                playerBoardGlowOverlay.gameObject.SetActive(handMinionReady);

            // Opponent minyonlarına glow
            var targetIds = minionAttacking ? gm.GetValidAttackTargetIds() : new List<string>();
            foreach (Transform child in opponentBoardZone)
            {
                var view = child.GetComponent<MinionView>();
                if (view == null) continue;
                view.SetGlowActive(targetIds.Contains(view.MinionId));
            }

            // Opponent hero glow
            opponentHeroView?.SetGlowActive(minionAttacking && targetIds.Contains("hero"));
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

            bool playerCardDrawn   = _prevPlayerDeckCount   > 0 && snap.Player.DeckCount   < _prevPlayerDeckCount;
            bool opponentCardDrawn = _prevOpponentDeckCount > 0 && snap.Opponent.DeckCount < _prevOpponentDeckCount;
            _prevPlayerDeckCount   = snap.Player.DeckCount;
            _prevOpponentDeckCount = snap.Opponent.DeckCount;

            bool canAnimatePlayer   = playerCardDrawn   && playerDeckPileRect   != null && cardBackSprite != null && handLayout != null;
            bool canAnimateOpponent = opponentCardDrawn && opponentDeckPileRect != null && cardBackSprite != null;

            bool playingMinionAnim = _pendingPlayAnimation;
            _pendingPlayAnimation  = false;

            if (playingMinionAnim)
            {
                RefreshHand(snap);
                StartCoroutine(PlayMinionCardAnimation(snap, _pendingPlayStartWorld));
            }
            else if (canAnimateOpponent && canAnimatePlayer)
                StartCoroutine(DrawSequentialAnimations(snap));
            else if (canAnimateOpponent)
                StartCoroutine(DrawOpponentCardAnimation(snap));
            else if (canAnimatePlayer)
                StartCoroutine(DrawCardAnimation(snap));
            else
            {
                RefreshHand(snap);
                RefreshOpponentHand(snap);
            }

            if (!playingMinionAnim) RefreshPlayerBoard(snap);
            RefreshOpponentBoard(snap);
            RefreshBattleLog(snap);
        }

        // ── Sequential Animation ──────────────────────────

        IEnumerator DrawSequentialAnimations(GameSnapshot snap)
        {
            endTurnButton.interactable = false; // animasyon boyunca kilitle
            yield return StartCoroutine(DrawOpponentCardAnimation(snap));
            yield return StartCoroutine(DrawCardAnimation(snap));
            endTurnButton.interactable = snap.Status == "active";
        }

        // ── Play Minion Card Animation ────────────────────

        IEnumerator PlayMinionCardAnimation(GameSnapshot snap, Vector3 startWorld)
        {
            int n = snap.Player.Board.Count;
            if (n == 0 || playerBoardLayout == null) { RefreshPlayerBoard(snap); yield break; }

            var canvas  = GetComponentInParent<Canvas>();
            var boardRT = (RectTransform)playerBoardZone;

            // Mevcut minyonları yield'dan önce topla (draw animasyonuyla aynı pattern)
            var existingMinions = new List<RectTransform>();
            foreach (RectTransform child in playerBoardZone)
                existingMinions.Add(child);
            existingMinions.Sort((a, b) => a.anchoredPosition.x.CompareTo(b.anchoredPosition.x));

            var oldPositions = new Vector2[existingMinions.Count];
            for (int i = 0; i < existingMinions.Count; i++)
                oldPositions[i] = existingMinions[i].anchoredPosition;

            // Tüm n kart için hedef pozisyonlar (mevcut n-1 kart yeni yerlere kayar)
            Vector2[] boardPositions = playerBoardLayout.CalculatePositions(n);

            // Yeni minyonun hedef pozisyonu
            Vector2   targetLocal    = boardPositions[n - 1];
            float     descriptionAreaOffset = 50f;
            Vector3   endWorld       = boardRT.TransformPoint(new Vector3(targetLocal.x, targetLocal.y - descriptionAreaOffset, 0f));

            // Flying card: canvas'a bağlı, kart görünümünde
            var flyGO   = Instantiate(cardPrefab, canvas.transform);
            flyGO.transform.SetAsLastSibling();
            var flyView = flyGO.GetComponent<CardView>();
            if (flyView != null)
            {
                flyView.Setup(snap.Player.Board[n - 1].Card, -1);
                flyView.StopAllCoroutines();
                flyView.cardButton?.onClick.RemoveAllListeners();
            }
            var flyRT      = flyGO.GetComponent<RectTransform>();
            flyRT.sizeDelta = new Vector2(handLayout.cardWidth, handLayout.cardHeight);
            flyRT.pivot     = new Vector2(0.5f, 0.5f);
            flyRT.localScale = new Vector3(1.8f, 1.8f, 1f); // kart seçiliyken 1.8x
            flyGO.transform.position = startWorld;

            float targetScale = playerBoardLayout.cardWidth / handLayout.cardWidth; // uniform

            // Bezier kontrol noktası: iki nokta arasının üst ortası
            Vector3 controlPoint = (startWorld + endWorld) / 2f + Vector3.up * 10f;

            // Uçuş + scale animasyonu
            float moveDuration = 0.5f;
            float elapsed      = 0f;
            while (elapsed < moveDuration)
            {
                elapsed += Time.deltaTime;
                float t    = Mathf.Clamp01(elapsed / moveDuration);
                float ease = 1f - Mathf.Pow(1f - t, 3f);

                // Quadratic bezier
                float u = ease;
                Vector3 pos = (1 - u) * (1 - u) * startWorld
                            + 2 * (1 - u) * u * controlPoint
                            + u * u * endWorld;
                flyGO.transform.position = pos;

                float s = Mathf.Lerp(1.8f, targetScale, ease);
                flyRT.localScale = new Vector3(s, s, 1f);

                // Mevcut minyonları yeni pozisyonlara kaydır
                for (int i = 0; i < existingMinions.Count && i < boardPositions.Length; i++)
                {
                    if (existingMinions[i] == null) continue;
                    existingMinions[i].anchoredPosition = Vector2.LerpUnclamped(oldPositions[i], boardPositions[i], ease);
                }

                yield return null;
            }

            // Minyon prefabını yerleştir, gizli başlat
            RefreshPlayerBoard(snap);
            GameObject newMinionGO = playerBoardZone.childCount > 0
                ? playerBoardZone.GetChild(playerBoardZone.childCount - 1).gameObject
                : null;
            if (newMinionGO != null) SetChildrenAlpha(newMinionGO, 0f);

            // Crossfade: flying card out, minyon in
            float fadeDuration = 0.25f;
            elapsed = 0f;
            while (elapsed < fadeDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / fadeDuration);
                SetChildrenAlpha(flyGO,      1f - t);
                if (newMinionGO != null) SetChildrenAlpha(newMinionGO, t);
                yield return null;
            }

            Destroy(flyGO);
            if (newMinionGO != null) SetChildrenAlpha(newMinionGO, 1f);
        }

        void SetChildrenAlpha(GameObject go, float alpha)
        {
            foreach (var img in go.GetComponentsInChildren<Image>(true))
            {
                var c = img.color; img.color = new Color(c.r, c.g, c.b, alpha);
            }
            foreach (var tmp in go.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true))
            {
                var c = tmp.color; tmp.color = new Color(c.r, c.g, c.b, alpha);
            }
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

        // ── Draw Opponent Card Animation ──────────────────

        Vector2[] CalculateOpponentHandPositions(int n)
        {
            var   hl        = opponentHandLayout != null ? opponentHandLayout : handLayout;
            float cardW     = hl.cardWidth;
            float cardH     = hl.cardHeight;
            var   zoneRT    = opponentHandZone as RectTransform;
            float zoneWidth = zoneRT != null ? zoneRT.rect.width : 1200f;

            float totalWithNormal = cardW + (n - 1) * (cardW + hl.normalSpacing);
            float spacing = totalWithNormal <= zoneWidth
                ? hl.normalSpacing
                : (zoneWidth - cardW) / Mathf.Max(n - 1, 1) - cardW;

            float totalWidth = cardW + (n - 1) * (cardW + spacing);
            float startX     = -totalWidth / 2f + cardW / 2f;

            var positions = new Vector2[n];
            for (int i = 0; i < n; i++)
                positions[i] = new Vector2(startX + i * (cardW + spacing), cardH * 0.6f);
            return positions;
        }

        IEnumerator DrawOpponentCardAnimation(GameSnapshot snap)
        {
            int n = snap.Opponent.HandCount;
            if (n <= 0) { RefreshOpponentHand(snap); yield break; }

            var oppHandRT = (RectTransform)opponentHandZone;
            var hl        = opponentHandLayout != null ? opponentHandLayout : handLayout;
            var canvas    = GetComponentInParent<Canvas>();

            // 1. Mevcut kartları yield'dan ÖNCE topla (player animasyonuyla aynı pattern)
            var existingCards = new List<RectTransform>();
            foreach (RectTransform child in opponentHandZone)
                existingCards.Add(child);
            existingCards.Sort((a, b) => a.anchoredPosition.x.CompareTo(b.anchoredPosition.x));

            var oldPositions = new Vector2[existingCards.Count];
            for (int i = 0; i < existingCards.Count; i++)
                oldPositions[i] = existingCards[i].anchoredPosition;

            // Her zaman "1 kart ekleniyor" gibi animate et — net el sayısından bağımsız
            int animN = existingCards.Count + 1;
            Vector2[] targets = CalculateOpponentHandPositions(animN);

            yield return null; // layout settle

            Vector3 startWorld = opponentDeckPileRect.position;
            // Kartın görünür %40'ının merkezi: pivot (top) = cardH*0.6 yukarı,
            // görünür merkez = cardH*0.6 - cardH*0.8 = -cardH*0.2 (zone topunun altı)
            Vector3 endWorld = oppHandRT.TransformPoint(new Vector3(
                targets[animN - 1].x,
                targets[animN - 1].y - hl.cardHeight * 0.8f,
                0f));

            // Uçan kart-back
            var backGO  = new GameObject("OppCardBack_Fly");
            backGO.transform.SetParent(canvas.transform, false);
            backGO.transform.SetAsLastSibling();
            var backImg    = backGO.AddComponent<Image>();
            backImg.sprite = cardBackSprite;
            var backRT     = backGO.GetComponent<RectTransform>();
            backRT.sizeDelta  = new Vector2(hl.cardWidth, hl.cardHeight);
            backRT.pivot      = new Vector2(0.5f, 0.5f);

            Rect deckRect    = opponentDeckPileRect.rect;
            float initScaleX = deckRect.width  / hl.cardWidth;
            float initScaleY = deckRect.height / hl.cardHeight;
            backRT.localScale         = new Vector3(initScaleX, initScaleY, 1f);
            backGO.transform.position = startWorld;

            float moveDuration  = 0.45f;
            float totalDuration = moveDuration;
            float elapsed       = 0f;

            while (elapsed < totalDuration)
            {
                elapsed += Time.deltaTime;
                float moveT    = Mathf.Clamp01(elapsed / moveDuration);
                float moveEase = 1f - Mathf.Pow(1f - moveT, 3f);

                for (int i = 0; i < existingCards.Count && i < targets.Length; i++)
                {
                    if (!existingCards[i]) continue;
                    existingCards[i].anchoredPosition = Vector2.LerpUnclamped(oldPositions[i], targets[i], moveEase);
                }

                if (backGO != null)
                    backGO.transform.position = Vector3.LerpUnclamped(startWorld, endWorld, moveEase);

                float scaleX = Mathf.Lerp(initScaleX, 1f, moveEase);
                float scaleY = Mathf.Lerp(initScaleY, 1f, moveEase);
                if (backGO != null)
                    backRT.localScale = new Vector3(scaleX, scaleY, 1f);

                yield return null;
            }

            if (backGO != null) Destroy(backGO);
            RefreshOpponentHand(snap);
        }

        // ── Opponent Hand ─────────────────────────────────

        void RefreshOpponentHand(GameSnapshot snap)
        {
            if (opponentHandZone == null) return;
            ClearChildren(opponentHandZone);

            int n = snap.Opponent.HandCount;
            if (n == 0) return;

            var   hl     = opponentHandLayout != null ? opponentHandLayout : handLayout;
            float cardW  = hl.cardWidth;
            float cardH  = hl.cardHeight;
            var   zoneRT = opponentHandZone as RectTransform;
            float zoneWidth = zoneRT != null ? zoneRT.rect.width : 1200f;

            float totalWithNormal = cardW + (n - 1) * (cardW + hl.normalSpacing);
            float spacing = totalWithNormal <= zoneWidth
                ? hl.normalSpacing
                : (zoneWidth - cardW) / Mathf.Max(n - 1, 1) - cardW;

            float totalWidth = cardW + (n - 1) * (cardW + spacing);
            float startX     = -totalWidth / 2f + cardW / 2f;

            for (int i = 0; i < n; i++)
            {
                var go  = new GameObject($"OppCard_{i}");
                go.transform.SetParent(opponentHandZone, false);

                var img    = go.AddComponent<Image>();
                img.sprite = cardBackSprite;

                var rt          = go.GetComponent<RectTransform>();
                rt.sizeDelta    = new Vector2(cardW, cardH);
                rt.pivot        = new Vector2(0.5f, 1f); // top-center — üstten ekran dışına taşar
                rt.anchoredPosition = new Vector2(
                    startX + i * (cardW + spacing),
                    cardH * 0.6f  // %60'ı zone üstünde (ekran dışı)
                );

                // Soldan sağa overlap: soldaki üstte
                go.transform.SetSiblingIndex(n - 1 - i);
            }
        }

        // ── Boards ───────────────────────────────────────

        void RefreshPlayerBoard(GameSnapshot snap)
        {
            ClearChildren(playerBoardZone);
            var gos = new List<GameObject>();
            foreach (var minion in snap.Player.Board)
            {
                var go   = Instantiate(minionPrefab, playerBoardZone);
                var view = go.GetComponent<MinionView>();
                view?.Setup(minion, isOpponent: false);
                gos.Add(go);
            }
            playerBoardLayout?.ArrangeCards(gos);
        }

        void RefreshOpponentBoard(GameSnapshot snap)
        {
            ClearChildren(opponentBoardZone);
            var gos = new List<GameObject>();
            foreach (var minion in snap.Opponent.Board)
            {
                var go   = Instantiate(minionPrefab, opponentBoardZone);
                var view = go.GetComponent<MinionView>();
                view?.Setup(minion, isOpponent: true);
                gos.Add(go);
            }
            opponentBoardLayout?.ArrangeCards(gos);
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

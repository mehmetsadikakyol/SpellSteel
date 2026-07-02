using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ForgeOfMagic.Core;
using ForgeOfMagic.Network;

namespace ForgeOfMagic.MainMenu
{
    // Deck-builder controller. deckBuilderPanel root'una ekle, alanları Inspector'da bağla.
    // Akış: OnEnable → deste listesi. Deste seç → editör (solda koleksiyon, sağda deste).
    // Koleksiyondan tıkla→ekle, desteden tıkla→çıkar. Tüm kurallar sunucuda (sahiplik/kopya/30);
    // client sunucunun hata mesajını gösterir + başarıda yeniden yükler.
    // Deste listesindeki bir ırk butonu (6 SABİT; scroll YOK). Inspector'da race + button (+ label/badge) bağla.
    [System.Serializable]
    public class RaceDeckButton
    {
        public string          race;         // "human" | "undead" | "tower" | "chaos" | "nature" | "inferno"
        public Button          button;
        public TextMeshProUGUI label;        // opsiyonel: "30/30"
        public GameObject      activeBadge;  // opsiyonel: aktif deste işareti
    }

    public class DeckBuilderManager : MonoBehaviour
    {
        [Header("Views (alt görünümler)")]
        public GameObject deckListView;      // 6 deste listesi
        public GameObject deckEditorView;    // koleksiyon + deste editörü

        [Header("Deste listesi — 6 SABİT ırk butonu (scroll YOK; battle menü gibi)")]
        public RaceDeckButton[] raceButtons;    // her ırk için bir buton

        [Header("Editör")]
        public TextMeshProUGUI titleText;        // "Human Starter — 30/30 ★"
        public TextMeshProUGUI errorText;        // validasyon/hata mesajı
        public Transform  collectionContainer;   // sahip olunan kartlar grid parent'ı
        public Transform  deckContainer;         // destedeki kartlar grid parent'ı
        public GameObject cardPrefab;            // DeckCardView'lı prefab
        public Button     setActiveButton;
        public Button     backToListButton;      // editör → deste listesi

        [Header("Navigasyon")]
        public GameObject mainMenuPanel;         // kapatınca dönülecek ana menü paneli
        public Button     closeButton;           // deck-builder → ana menü

        const int DECK_SIZE = 30;
        static readonly Dictionary<string, int> COPY_LIMIT = new Dictionary<string, int>
        { { "common", 3 }, { "rare", 2 }, { "epic", 2 }, { "legendary", 1 }, { "mythic", 1 } };

        DeckSummary        _selected;
        DeckDetail         _deck;
        List<DeckCardData> _collection;

        string Token => PlayerSession.Instance?.Token;

        void OnEnable()
        {
            WireButton(backToListButton, ShowDeckList);
            WireButton(closeButton, CloseToMenu);
            WireButton(setActiveButton, OnSetActive);
            ShowDeckList();
        }

        void CloseToMenu()
        {
            gameObject.SetActive(false);
            if (mainMenuPanel) mainMenuPanel.SetActive(true);
        }

        // ── Deste listesi ─────────────────────────────
        void ShowDeckList()
        {
            if (deckEditorView) deckEditorView.SetActive(false);
            if (deckListView)   deckListView.SetActive(true);
            else Debug.LogWarning("[DeckBuilder] deckListView referansı BOŞ — Inspector'da bağla.");
            SetError("");

            var token = Token;
            Debug.Log($"[DeckBuilder] ShowDeckList — girisYapildi={!string.IsNullOrEmpty(token)}");
            if (string.IsNullOrEmpty(token))
            {
                SetError("Desteler için giriş yapmalısın.");   // misafirin hesabı/destesi yok
                return;
            }

            ApiClient.Instance.GetDecks(token, decks =>
            {
                Debug.Log($"[DeckBuilder] GetDecks OK — {decks.Count} deste geldi");
                // race → deste eşlemesi; 6 sabit butonu buna göre bağla.
                var byRace = new Dictionary<string, DeckSummary>();
                foreach (var d in decks) byRace[d.race] = d;

                if (raceButtons == null) return;
                foreach (var rb in raceButtons)
                {
                    if (rb == null || rb.button == null) continue;
                    rb.button.onClick.RemoveAllListeners();
                    if (byRace.TryGetValue(rb.race, out var deck) && deck != null)
                    {
                        rb.button.interactable = true;
                        if (rb.label)       rb.label.text = $"{deck.card_count}/30";
                        if (rb.activeBadge) rb.activeBadge.SetActive(deck.is_active);
                        var captured = deck;                       // closure için kopya
                        rb.button.onClick.AddListener(() => OpenEditor(captured));
                    }
                    else
                    {
                        rb.button.interactable = false;
                        if (rb.label)       rb.label.text = "-";
                        if (rb.activeBadge) rb.activeBadge.SetActive(false);
                        Debug.LogWarning($"[DeckBuilder] '{rb.race}' için deste bulunamadı (raceButtons'ta ırk yazımını kontrol et).");
                    }
                }
            }, err => { SetError("Desteler yüklenemedi: " + err); Debug.LogWarning("[DeckBuilder] GetDecks HATA: " + err); });
        }

        // ── Editör ────────────────────────────────────
        void OpenEditor(DeckSummary d)
        {
            _selected = d;
            if (deckListView)   deckListView.SetActive(false);
            if (deckEditorView) deckEditorView.SetActive(true);
            SetError("");
            RefreshEditor();
        }

        void RefreshEditor()
        {
            if (_selected == null || string.IsNullOrEmpty(Token)) return;

            ApiClient.Instance.GetDeck(Token, _selected.id, deck =>
            {
                _deck = deck;
                ApiClient.Instance.GetCollection(Token, deck.race, col =>
                {
                    _collection = col;
                    RenderEditor();
                }, err => SetError("Koleksiyon yüklenemedi: " + err));
            }, err => SetError("Deste yüklenemedi: " + err));
        }

        void RenderEditor()
        {
            if (titleText)
                titleText.text = $"{_deck.name}  {_deck.card_count}/{DECK_SIZE}" + (_deck.is_active ? "  (Aktif)" : "");

            // destedeki kopya sayıları
            var inDeck = new Dictionary<string, int>();
            if (_deck.cards != null)
                foreach (var c in _deck.cards) inDeck[c.id] = c.quantity;

            // KOLEKSİYON (sahip olunan kartlar) — tıkla→ekle
            ClearChildren(collectionContainer);
            if (_collection != null)
                foreach (var card in _collection)
                {
                    int used  = inDeck.TryGetValue(card.id, out var q) ? q : 0;
                    int limit = Mathf.Min(CopyLimit(card.rarity), card.owned);
                    bool maxed = used >= limit;
                    var go = Instantiate(cardPrefab, collectionContainer);
                    go.SetActive(true);
                    go.GetComponent<DeckCardView>()?.Setup(card, $"{used}/{limit}", maxed, OnCollectionClick);
                }

            // DESTE (kartlar) — tıkla→çıkar
            ClearChildren(deckContainer);
            if (_deck.cards != null)
                foreach (var c in _deck.cards)
                {
                    var go = Instantiate(cardPrefab, deckContainer);
                    go.SetActive(true);
                    go.GetComponent<DeckCardView>()?.Setup(c, "x" + c.quantity, false, OnDeckClick);
                }
        }

        void OnCollectionClick(DeckCardData card)
        {
            SetError("");
            ApiClient.Instance.AddCardToDeck(Token, _deck.id, card.id,
                _ => RefreshEditor(),
                err => SetError(ParseError(err)));
        }

        void OnDeckClick(DeckCardData card)
        {
            SetError("");
            ApiClient.Instance.RemoveCardFromDeck(Token, _deck.id, card.id,
                _ => RefreshEditor(),
                err => SetError(ParseError(err)));
        }

        void OnSetActive()
        {
            if (_deck == null || string.IsNullOrEmpty(Token)) return;
            ApiClient.Instance.SetActiveDeck(Token, _deck.id,
                () => { SetError("Aktif deste ayarlandı."); RefreshEditor(); },
                err => SetError(ParseError(err)));
        }

        // ── Yardımcılar ───────────────────────────────
        int CopyLimit(string rarity) => COPY_LIMIT.TryGetValue(rarity ?? "", out var v) ? v : 1;

        void SetError(string m) { if (errorText) errorText.text = m; }

        string ParseError(string json)
        {
            try { var r = JsonUtility.FromJson<DeckOpResult>(json); return string.IsNullOrEmpty(r?.error) ? json : r.error; }
            catch { return json; }
        }

        static void WireButton(Button b, UnityEngine.Events.UnityAction action)
        {
            if (b == null) return;
            b.onClick.RemoveAllListeners();
            b.onClick.AddListener(action);
        }

        static void ClearChildren(Transform t)
        {
            if (t == null) return;
            for (int i = t.childCount - 1; i >= 0; i--) Destroy(t.GetChild(i).gameObject);
        }
    }
}

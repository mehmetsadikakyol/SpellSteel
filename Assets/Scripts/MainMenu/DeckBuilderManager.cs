using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ForgeOfMagic.Core;
using ForgeOfMagic.Network;
using ForgeOfMagic.Board;   // in-game CardView (büyük preview için)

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

        [Header("Slot seçimi (multi-deck: race → 1/2/3 → editör). Varsayılan YOK, kullanıcı numara seçer.")]
        [Tooltip("Irk seçilince görünen slot butonları. 3 buton (index 0→slot1, 1→slot2, 2→slot3). Race hâlâ aktif → değiştirilebilir; slot seçilince ikisi de kilitlenir + seçili slotta saber.")]
        public GameObject        deckSlotView;       // opsiyonel container (slot butonlarını grupluyorsa); yoksa butonlar hep sahnede
        public Button[]          deckSlotButtons;    // 3 buton: [0]=Deck 1, [1]=Deck 2, [2]=Deck 3
        public TextMeshProUGUI[] deckSlotLabels;     // opsiyonel: her slotun "30/30"si (paralel dizi)

        Dictionary<string, List<DeckSummary>> _decksByRace = new Dictionary<string, List<DeckSummary>>();

        [Header("Editör")]
        public TextMeshProUGUI titleText;        // "Human Starter — 30/30 ★"
        public TextMeshProUGUI errorText;        // validasyon/hata mesajı
        public Transform  collectionContainer;   // sahip olunan kartlar grid parent'ı
        public Transform  deckContainer;         // destedeki kartlar grid parent'ı
        public GameObject cardPrefab;            // DeckCardView'lı prefab
        public Button     backToListButton;      // editör → deste listesi
        public Button     clearDeckButton;       // destedeki tüm kartları çıkar (sıfırdan kurmak için)
        public Image      heroPreviewImage;      // ırk seçilince o ırkın hero portresi (local sprite) — battle menü gibi
        public Image      heroFrameImage;        // portrenin frame'i — portreyle birlikte görünür/gizlenir
        public AudioSource voiceSource;          // ırk sesi + hata sesleri (yoksa otomatik oluşturulur)
        [Range(0f, 1f)] public float heroVolume = 1f;
        // Ses klipleri (select + deck-full + cant-add-more) HeroSpriteLibrary'de, ırka özel.

        [Header("Navigasyon")]
        public GameObject mainMenuPanel;         // kapatınca dönülecek ana menü paneli
        public Button     closeButton;           // deck-builder → ana menü

        [Header("Kart önizleme (art'a tıklayınca)")]
        public GameObject previewPanel;          // solda büyük kart paneli (başta KAPALI)
        public CardView   previewCard;           // paneldeki in-game CardView (normal cardprefab)
        public Button     previewCloseButton;    // kapat (dim arkaplan / X)
        [Tooltip("Tam-ekran şeffaf Button (kartın ARKASINA koy). Kart dışında herhangi bir yere basınca preview kapanır.")]
        public Button     previewBackdrop;

        const int DECK_SIZE = 30;
        const int MIN_DECK  = 20;   // savaşa-hazır eşiği (server ile aynı): altındaki deste slot butonunda kırmızı tint + maça giremez
        // Slot butonu tint'i: savaşa-hazır (≥20) beyaz, değilse kırmızı. Mevcut alpha (enable/disable) korunur.
        static readonly Color SlotReadyTint    = Color.white;
        static readonly Color SlotNotReadyTint = new Color(0.88f, 0.26f, 0.26f);
        // Kart buton etiketi. "Add"/"Remove" istersen bu ikisini değiştir yeter.
        const string ADD_LABEL    = "Add";   // koleksiyon → ekle
        const string REMOVE_LABEL = "Remove";   // deste → çıkar
        static readonly Dictionary<string, int> COPY_LIMIT = new Dictionary<string, int>
        { { "common", 3 }, { "rare", 2 }, { "epic", 2 }, { "legendary", 1 }, { "mythic", 1 } };

        DeckSummary        _selected;
        DeckDetail         _deck;
        List<DeckCardData> _collection;

        // incremental render — instantiate edilen view'lar kart-id ile tutulur (tüm grid'i baştan kurmamak için)
        readonly Dictionary<string, DeckCardView> _collViews = new Dictionary<string, DeckCardView>();
        readonly Dictionary<string, DeckCardView> _deckViews = new Dictionary<string, DeckCardView>();

        string Token => PlayerSession.Instance?.Token;

        void OnEnable()
        {
            WireButton(backToListButton, ShowDeckList);
            WireButton(clearDeckButton, OnClearDeckClicked);
            WireButton(closeButton, CloseToMenu);
            WireButton(previewCloseButton, HidePreview);
            WireButton(previewBackdrop, HidePreview);   // kart dışına (backdrop) tıklayınca kapat
            if (previewPanel) previewPanel.SetActive(false);   // başta kapalı
            ShowDeckList();
        }

        // Art'a tıklayınca: büyük CardView'i doldur + paneli aç. Büyük karta tıklayınca kapanır.
        void ShowPreview(DeckCardData card)
        {
            UISoundManager.Instance?.PlayClick();   // art tıklaması da buton → click sesi
            if (previewCard == null || previewPanel == null) return;

            previewPanel.SetActive(true);   // ÖNCE aktive et — CardView.Setup StartCoroutine çağırıyor, inaktifken patlar
            previewCard.Setup(card, 0);     // stat/frame/rarity + (tam görsel async yüklenir)

            // Stale/yavaş görsel çözümü: cache'li 256 thumb'ı ANINDA bas (tile'lar zaten yükledi) →
            // önceki kartın art'ı beklemez; tam görsel yüklenince netleşir.
            if (previewCard.artImage != null && !string.IsNullOrEmpty(card.thumb_image_url))
                ImageLoader.Instance?.LoadImage(card.thumb_image_url, previewCard.artImage);

            // CardView.Setup in-game OnClicked listener'ı ekliyor; sıyırıp yerine "kapat" koy.
            if (previewCard.cardButton != null)
            {
                previewCard.cardButton.onClick.RemoveAllListeners();
                previewCard.cardButton.onClick.AddListener(() => UISoundManager.Instance?.PlayClick());
                previewCard.cardButton.onClick.AddListener(HidePreview);
            }
        }

        void HidePreview()
        {
            if (previewPanel) previewPanel.SetActive(false);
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
            // Back'e basılır basılmaz collection + deck listelerini TEMİZLE — yeni ırk yüklenene kadar eski kartlar görünmesin.
            ClearChildren(collectionContainer); _collViews.Clear();
            ClearChildren(deckContainer);       _deckViews.Clear();
            ShowHero(null);   // liste görünümünde hiçbir ırk seçili değil → hero portresi + frame GİZLİ
            SetError("");

            var token = Token;
            Debug.Log($"[DeckBuilder] ShowDeckList — girisYapildi={!string.IsNullOrEmpty(token)}");
            if (string.IsNullOrEmpty(token))
            {
                SetError("Log in to manage your decks.");   // misafirin hesabı/destesi yok
                return;
            }

            ApiClient.Instance.GetDecks(token, decks =>
            {
                Debug.Log($"[DeckBuilder] GetDecks OK — {decks.Count} deste geldi");
                // Multi-deck: race → deste LİSTESİ (slot'a göre sıralı). Irk butonu → slot seçici.
                _decksByRace = new Dictionary<string, List<DeckSummary>>();
                foreach (var d in decks)
                {
                    if (!_decksByRace.TryGetValue(d.race, out var lst)) { lst = new List<DeckSummary>(); _decksByRace[d.race] = lst; }
                    lst.Add(d);
                }
                foreach (var lst in _decksByRace.Values) lst.Sort((a, b) => a.slot.CompareTo(b.slot));

                if (raceButtons == null) return;
                foreach (var rb in raceButtons)
                {
                    if (rb == null || rb.button == null) continue;
                    rb.button.onClick.RemoveAllListeners();
                    if (_decksByRace.TryGetValue(rb.race, out var decksForRace) && decksForRace.Count > 0)
                    {
                        rb.button.interactable = true;
                        if (rb.label)       rb.label.text = "";     // artık slot seçicide gösterilecek (ırk-üstü tek sayı anlamsız)
                        if (rb.activeBadge) rb.activeBadge.SetActive(false);
                        var capturedRace = rb.race;                 // closure için kopya
                        rb.button.onClick.AddListener(() => { UISoundManager.Instance?.PlayClick(); SelectRaceSaber(capturedRace); ShowSlotPicker(capturedRace); });
                    }
                    else
                    {
                        rb.button.interactable = false;
                        if (rb.label)       rb.label.text = "-";
                        if (rb.activeBadge) rb.activeBadge.SetActive(false);
                        Debug.LogWarning($"[DeckBuilder] '{rb.race}' için deste bulunamadı (raceButtons'ta ırk yazımını kontrol et).");
                    }
                }
                SelectRaceSaber(null);   // liste açılışında hiçbiri seçili değil → tüm saberler kapalı
                HideSlotPicker();
            }, err => { SetError("Failed to load decks: " + err); Debug.LogWarning("[DeckBuilder] GetDecks HATA: " + err); });
        }

        // Seçili race'in saberi açık, diğerleri kapalı (null → hepsi kapalı). Saber, race butonunun
        // altındaki SaberSimpleController'dan alınır (Inspector'da ekstra alan gerekmez).
        void SelectRaceSaber(string race)
        {
            if (raceButtons == null) return;
            foreach (var rb in raceButtons)
            {
                if (rb?.button == null) continue;
                var saber = rb.button.GetComponentInChildren<SaberSimpleController>(true);
                if (saber) saber.SetActive(rb.race == race);
            }
        }

        // ── Slot seçimi (race → 1/2/3) ────────────────
        // Irk seçilince: slot butonları görünür + o ırkın desteleriyle bağlanır, hero portresi/frame gösterilir ve
        // ırk sesi çalar. Race butonları AKTİF kalır → başka ırka geçilebilir (slot butonları + hero güncellenir).
        // Slot seçilince ikisi de kilitlenir + seçili slotta saber. Varsayılan slot seçimi YOK.
        void ShowSlotPicker(string race)
        {
            if (!_decksByRace.TryGetValue(race, out var decksForRace)) return;
            if (deckSlotView) deckSlotView.SetActive(true);
            ShowHero(race);        // hero portresi + frame — slot beklemeden ırk seçiminde
            PlayRaceVoice(race);   // ırk sesi — ırk seçiminde (her ırk değişiminde yeniden)
            SetSlotSaber(0);       // henüz slot seçilmedi → tüm slot saberleri kapalı

            for (int i = 0; i < 3; i++)
            {
                var btn = (deckSlotButtons != null && i < deckSlotButtons.Length) ? deckSlotButtons[i] : null;
                var lbl = (deckSlotLabels  != null && i < deckSlotLabels.Length)  ? deckSlotLabels[i]  : null;
                if (btn == null) continue;
                int slot = i + 1;
                var deck = decksForRace.Find(d => d.slot == slot);
                btn.onClick.RemoveAllListeners();
                if (deck != null)
                {
                    SetSlotButtonEnabled(btn, true);
                    SetSlotTint(btn, deck.card_count >= MIN_DECK);   // <20 → kırmızı (savaşa hazır değil)
                    if (lbl) lbl.text = $"{deck.card_count}/30";
                    var captured = deck;
                    btn.onClick.AddListener(() =>
                    {
                        UISoundManager.Instance?.PlayClick();
                        SetSlotSaber(captured.slot);              // seçili slotta saber (race seçimindeki gibi)
                        SetRaceButtonsInteractable(false);        // artık race değiştirilemez
                        SetSlotButtonsInteractable(false);        // slotlar da kilitli (seçili saber kalır, alpha 128)
                        OpenEditor(captured);
                    });
                }
                else
                {
                    SetSlotButtonEnabled(btn, false);
                    SetSlotTint(btn, true);   // boş slot → beyaz (başka ırktan kalma kırmızıyı sıfırla)
                    if (lbl) lbl.text = "-";
                }
            }
        }

        void HideSlotPicker() { if (deckSlotView) deckSlotView.SetActive(false); SetSlotSaber(0); }

        void SetSlotButtonsInteractable(bool on)
        {
            if (deckSlotButtons == null) return;
            foreach (var b in deckSlotButtons) SetSlotButtonEnabled(b, on);
        }

        // Slot butonları Sprite Swap transition kullanıyor → disabled'da alpha DÜŞMEZ (race butonları Color Tint ile 128).
        // Aynı görünüm için image alpha'yı elle ayarla: aktif 255, pasif 128. Tüm slot enable/disable buradan geçer.
        static void SetSlotButtonEnabled(Button b, bool on)
        {
            if (b == null) return;
            b.interactable = on;
            if (b.image != null) { var c = b.image.color; c.a = on ? 1f : 128f / 255f; b.image.color = c; }
        }

        // Slot butonu RGB tint'i (savaşa-hazır beyaz, değilse kırmızı). Mevcut alpha korunur → enable/disable'dan bağımsız.
        static void SetSlotTint(Button b, bool ready)
        {
            if (b == null || b.image == null) return;
            var c = ready ? SlotReadyTint : SlotNotReadyTint;
            c.a = b.image.color.a;
            b.image.color = c;
        }

        // Seçili slot → saber açık, diğerleri kapalı (0 → hepsi kapalı). Race saberiyle aynı desen.
        void SetSlotSaber(int selectedSlot)
        {
            if (deckSlotButtons == null) return;
            for (int i = 0; i < deckSlotButtons.Length; i++)
            {
                if (deckSlotButtons[i] == null) continue;
                var saber = deckSlotButtons[i].GetComponentInChildren<SaberSimpleController>(true);
                if (saber) saber.SetActive(i + 1 == selectedSlot);
            }
        }

        // ── Editör ────────────────────────────────────
        void OpenEditor(DeckSummary d)
        {
            _selected = d;
            // Race + slot butonları kilitli (slot onClick'te set edildi). Liste/slot görünür kalır (seçili saberler açık).
            SetRaceButtonsInteractable(false);
            if (deckEditorView) deckEditorView.SetActive(true);
            ShowHero(d.race);   // hero zaten ırk seçiminde gösterildi; idempotent (ses TEKRAR ÇALMAZ — sadece görsel)
            SetError("");
            LoadEditorData();   // deste + koleksiyon SADECE burada bir kez çekilir
        }

        // Irkın hero portresini + frame'ini göster (sprite varsa ikisi görünür, yoksa ikisi gizli).
        // race null/geçersizse (liste görünümü) hero portresi + frame GİZLİ; ırk seçiliyse ikisi görünür.
        void ShowHero(string race)
        {
            var s = ForgeOfMagic.Core.HeroSpriteLibrary.ForRace(race);
            bool has = s != null;
            if (heroPreviewImage != null) { if (has) heroPreviewImage.sprite = s; heroPreviewImage.enabled = has; }
            if (heroFrameImage   != null) heroFrameImage.enabled = has;
        }

        AudioSource EnsureAudio()
        {
            if (voiceSource == null)
            {
                voiceSource = gameObject.AddComponent<AudioSource>();
                voiceSource.playOnAwake  = false;
                voiceSource.spatialBlend = 0f;   // 2D
            }
            return voiceSource;
        }

        // Irk seçilince o ırkın kısa hero sesini çal (HeroSpriteLibrary'den; önceki sesi keserek).
        void PlayRaceVoice(string race)
        {
            var clip = ForgeOfMagic.Core.HeroSpriteLibrary.SelectVoiceForRace(race);
            if (clip == null) return;
            var src = EnsureAudio();
            src.Stop();
            src.volume = heroVolume * ForgeOfMagic.Core.AudioSettings.Sfx;   // base hero volume × SFX seviyesi (error sfx PlayOneShot bunu miras alır)
            src.clip   = clip;
            src.Play();
        }

        // Kısa hata/SFX sesi — hero voice'u kesmeden üstüne çalar.
        // Echo önleme: peşpeşe add/remove spam'inde aynı hata sesi üst üste binmesin → son sesten 1 sn geçmeden çalma.
        float _lastSfxTime = -999f;
        void PlaySfx(AudioClip clip)
        {
            if (clip == null) return;
            if (Time.unscaledTime - _lastSfxTime < 1f) return;
            _lastSfxTime = Time.unscaledTime;
            EnsureAudio().PlayOneShot(clip, heroVolume);
        }

        void SetRaceButtonsInteractable(bool on)
        {
            if (raceButtons == null) return;
            foreach (var rb in raceButtons)
                if (rb?.button != null) rb.button.interactable = on;
        }

        // Editör açılışında bir kez: deste detayı + koleksiyon. Sonraki ekle/çıkarlar tamamen LOCAL
        // (optimistic) → tıklama başına sunucu GET'i YOK. Koleksiyon (sahiplik) düzenleme boyunca değişmez.
        void LoadEditorData()
        {
            if (_selected == null || string.IsNullOrEmpty(Token)) return;
            ApiClient.Instance.GetDeck(Token, _selected.id, deck =>
            {
                _deck = deck;
                if (_deck.cards == null) _deck.cards = new List<DeckCardData>();
                ApiClient.Instance.GetCollection(Token, deck.race, col =>
                {
                    _collection = col;
                    RenderEditor();
                }, err => SetError("Failed to load collection: " + err));
            }, err => SetError("Failed to load deck: " + err));
        }

        // TAM render (editör açılışında bir kez). View'ları dictionary'lere kaydeder → sonrası incremental.
        void RenderEditor()
        {
            if (_deck == null) return;
            UpdateTitle();

            var inDeck = new Dictionary<string, int>();
            if (_deck.cards != null)
                foreach (var c in _deck.cards) inDeck[c.id] = c.quantity;

            // KOLEKSİYON (sabit kartlar; sadece badge/dim değişir)
            ClearChildren(collectionContainer); _collViews.Clear();
            if (_collection != null)
                foreach (var card in _collection)
                {
                    bool owned = card.owned > 0;   // koleksiyonda TÜM kartlar var; sahip değilse grayscale + Add gizli
                    int used  = inDeck.TryGetValue(card.id, out var q) ? q : 0;
                    int limit = Mathf.Min(CopyLimit(card.rarity), card.owned);
                    string badge  = owned ? $"{used}/{limit}" : "";        // sahip değilse rozet boş
                    bool   dimmed = owned && used >= limit;                 // maxed-dim SADECE sahip olunanlarda
                    var view = Instantiate(cardPrefab, collectionContainer).GetComponent<DeckCardView>();
                    if (view == null) continue;
                    view.gameObject.SetActive(true);
                    view.Setup(card, badge, dimmed, OnCollectionClick, ADD_LABEL, ShowPreview, owned);
                    _collViews[card.id] = view;
                }

            // DESTE
            ClearChildren(deckContainer); _deckViews.Clear();
            if (_deck.cards != null)
                foreach (var c in _deck.cards)
                {
                    var view = Instantiate(cardPrefab, deckContainer).GetComponent<DeckCardView>();
                    if (view == null) continue;
                    view.gameObject.SetActive(true);
                    view.Setup(c, "x" + c.quantity, false, OnDeckClick, REMOVE_LABEL, ShowPreview);
                    _deckViews[c.id] = view;
                }
        }

        // INCREMENTAL — SADECE tek kartın UI'ını local state'e göre günceller (tüm grid'i baştan kurmaz).
        void ApplyCardChange(string cardId)
        {
            int qty = InDeckCount(cardId);

            // koleksiyon rozeti/dim
            var col = FindCollection(cardId);
            if (col != null && _collViews.TryGetValue(cardId, out var cv))
            {
                int limit = Mathf.Min(CopyLimit(col.rarity), col.owned);
                cv.SetBadge($"{qty}/{limit}");
                cv.SetDimmed(qty >= limit);
            }

            // deste view: ekle / güncelle / kaldır
            if (qty > 0)
            {
                if (_deckViews.TryGetValue(cardId, out var dv))
                    dv.SetBadge("x" + qty);
                else
                {
                    var view = Instantiate(cardPrefab, deckContainer).GetComponent<DeckCardView>();
                    if (view != null)
                    {
                        view.gameObject.SetActive(true);
                        view.Setup(FindInDeck(cardId), "x" + qty, false, OnDeckClick, REMOVE_LABEL, ShowPreview);
                        _deckViews[cardId] = view;
                    }
                }
            }
            else if (_deckViews.TryGetValue(cardId, out var dv))
            {
                Destroy(dv.gameObject);
                _deckViews.Remove(cardId);
            }

            UpdateTitle();
        }

        // Başlık "X/30" + düzenlenen slotun tint'i (ikisi de canlı count'u yansıtır) — her mutasyon (add/remove/clear) buradan geçer.
        void UpdateTitle()
        {
            if (titleText)
                titleText.text = $"{ForgeOfMagic.Core.Loc.T(_deck.name)}  {DeckTotal()}/{DECK_SIZE}";
            RefreshSelectedSlotTint();
        }

        // Düzenlenen desteye ait slot butonunu anlık tint'le: 20 altı kırmızı, 20+ beyaz (geri gitmeye gerek kalmadan).
        void RefreshSelectedSlotTint()
        {
            if (_selected == null || deckSlotButtons == null) return;
            int idx = _selected.slot - 1;
            if (idx < 0 || idx >= deckSlotButtons.Length) return;
            SetSlotTint(deckSlotButtons[idx], DeckTotal() >= MIN_DECK);
        }

        // Ekle: LOCAL doğrula + güncelle + SADECE o kartı çiz + click sesi; sunucu arka planda; hata→geri al.
        void OnCollectionClick(DeckCardData card)
        {
            SetError("");
            UISoundManager.Instance?.PlayClick();   // her tıklamada ses — geçersiz (limit/dolu) olsa bile
            int used  = InDeckCount(card.id);
            int limit = Mathf.Min(CopyLimit(card.rarity), card.owned);
            var race = _selected?.race;   // düzenlenen ırk → hero kendi sesiyle söyler
            if (DeckTotal() >= DECK_SIZE) { SetError($"Deck is full ({DECK_SIZE})"); PlaySfx(ForgeOfMagic.Core.HeroSpriteLibrary.DeckFullVoiceForRace(race)); return; }
            if (used >= limit)            { SetError($"You can't add more (max {limit})"); PlaySfx(ForgeOfMagic.Core.HeroSpriteLibrary.CantAddMoreVoiceForRace(race)); return; }

            LocalAdd(card);
            ApplyCardChange(card.id);
            ApiClient.Instance.AddCardToDeck(Token, _deck.id, card.id,
                _   => { },
                err => { LocalRemove(card.id); ApplyCardChange(card.id); SetError(ParseError(err)); });
        }

        // Çıkar: optimistic + incremental + ses.
        void OnDeckClick(DeckCardData card)
        {
            SetError("");
            UISoundManager.Instance?.PlayClick();   // her tıklamada ses
            if (InDeckCount(card.id) <= 0) return;
            // Alt-taban YOK: 20'nin altına inmeye/boşaltmaya izin ver (sıfırdan kurma). Savaşa-hazırlık battle menüde denetlenir.
            LocalRemove(card.id);
            ApplyCardChange(card.id);
            ApiClient.Instance.RemoveCardFromDeck(Token, _deck.id, card.id,
                _   => { },
                err => { LocalAdd(card); ApplyCardChange(card.id); SetError(ParseError(err)); });
        }

        // Clear Deck: destedeki tüm kartları çıkar (optimistic + tam render). Hata → tekrar yükle (kaynak-of-truth).
        void OnClearDeckClicked()
        {
            SetError("");
            if (_deck?.cards == null || _deck.cards.Count == 0 || string.IsNullOrEmpty(Token)) return;
            _deck.cards.Clear();
            RenderEditor();   // deste boş + koleksiyon rozetleri 0/limit
            ApiClient.Instance.ClearDeck(Token, _deck.id,
                _   => { },
                err => { SetError(ParseError(err)); LoadEditorData(); });
        }

        // ── Local deste mutasyonu (optimistic; sunucu doğrulaması yine kaynak-of-truth) ──
        DeckCardData FindInDeck(string id)
        {
            if (_deck?.cards == null) return null;
            foreach (var c in _deck.cards) if (c.id == id) return c;
            return null;
        }
        DeckCardData FindCollection(string id)
        {
            if (_collection == null) return null;
            foreach (var c in _collection) if (c.id == id) return c;
            return null;
        }
        int InDeckCount(string id) => FindInDeck(id)?.quantity ?? 0;
        int DeckTotal()
        {
            int t = 0;
            if (_deck?.cards != null) foreach (var c in _deck.cards) t += c.quantity;
            return t;
        }
        void LocalAdd(DeckCardData card)
        {
            var c = FindInDeck(card.id);
            if (c != null) c.quantity++;
            else
            {
                var nc = JsonUtility.FromJson<DeckCardData>(JsonUtility.ToJson(card));  // klon (_collection'ı bozma)
                nc.quantity = 1;
                _deck.cards.Add(nc);
            }
        }
        void LocalRemove(string id)
        {
            var c = FindInDeck(id);
            if (c == null) return;
            c.quantity--;
            if (c.quantity <= 0) _deck.cards.Remove(c);
        }

        // ── Yardımcılar ───────────────────────────────
        int CopyLimit(string rarity) => COPY_LIMIT.TryGetValue(rarity ?? "", out var v) ? v : 1;

        void SetError(string m) { if (errorText) errorText.text = m; }

        string ParseError(string json)
        {
            try { var r = JsonUtility.FromJson<DeckOpResult>(json); return string.IsNullOrEmpty(r?.error) ? json : r.error; }
            catch { return json; }
        }

        // KURAL: menüdeki her buton click sesi çalar. Kodla bağlanan butonlar RemoveAllListeners ile
        // UISoundManager'ın sesini kaybettiği için, sesi burada tekrar ekliyoruz.
        static void WireButton(Button b, UnityEngine.Events.UnityAction action)
        {
            if (b == null) return;
            b.onClick.RemoveAllListeners();
            b.onClick.AddListener(() => UISoundManager.Instance?.PlayClick());
            b.onClick.AddListener(action);
        }

        static void ClearChildren(Transform t)
        {
            if (t == null) return;
            for (int i = t.childCount - 1; i >= 0; i--) Destroy(t.GetChild(i).gameObject);
        }
    }
}

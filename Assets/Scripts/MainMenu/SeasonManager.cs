using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ForgeOfMagic.Core;
using ForgeOfMagic.Network;
using ForgeOfMagic.Cards;

namespace ForgeOfMagic.MainMenu
{
    // Sezon/lig ekranı controller (Clash Royale trophy road). seasonPanel root'una ekle; kupa butonunun OnClick'i → Open().
    // Trophy road: her milestone için nodePrefab instantiate edilir (nodeContainer = ScrollRect Content).
    // Ödül al = tıkla-al; kart ödülü market reveal'iyle, gold ödülü basit popup ile gösterilir.
    public class SeasonManager : MonoBehaviour
    {
        [Header("Panel")]
        public GameObject seasonPanel;      // ekran kökü (Open/Close ile aç/kapa)
        public GameObject mainMenuPanel;    // açılışta gizlenecek ana menü paneli (market/deckbuilder gibi)
        public Button     closeButton;

        [Header("Header")]
        public TextMeshProUGUI leagueNameText;    // lig adı ("League I", "Elite", "Legend"...)
        public TextMeshProUGUI rankPointsText;    // "1234"
        public TextMeshProUGUI daysRemainingText; // "42 days left"
        public GameObject      noSeasonMessage;   // aktif sezon yoksa göster
        public GameObject      loadingIndicator;  // opsiyonel

        [Header("League visuals")]
        // Lig rozetleri (ÜST katman = icon) — sırayla bağla: [0]League I [1]League II [2]League III [3]Elite [4]Champion [5]Master [6]Legend
        public Sprite[] leagueSprites;
        // Lig rozetleri ALT katman = glow. leagueSprites ile AYNI sırada (7 glow). Yeni ikonlar 2 katmanlı (glow altta, icon üstte).
        public Sprite[] leagueGlowSprites;
        public Image    headerLeagueImage;      // opsiyonel — header'daki lig rozeti ÜST (icon) katmanı
        public Image    headerLeagueGlowImage;  // opsiyonel — header'daki lig rozeti ALT (glow) katmanı (icon'un ARKASINA koy)

        [Header("Trophy road")]
        // İKİ mod (nodeSlots doluysa MERDİVEN, boşsa DÜZ LİSTE):
        //  • Merdiven: nodeSlots[]'a arka plan sanatının üstüne elle koyduğun boş RectTransform slot'ları bağla
        //    (milestone sırasıyla: index 0 = rank 150, 1 = 300, ... 17 = 3000). Her düğüm ilgili slot'a oturur.
        //  • Düz liste: nodeSlots boş → düğümler nodeContainer (ScrollRect Content + Layout Group) içine dizilir.
        public RectTransform[] nodeSlots;      // MERDİVEN modu (18 slot, rank sırasıyla) — doluysa bu kullanılır
        public RectTransform   nodeContainer;  // DÜZ LİSTE modu — ScrollRect Content
        public SeasonNodeView  nodePrefab;     // her milestone için instantiate
        public ScrollRect      scrollRect;     // opsiyonel — açılışta kullanıcının mevcut aşamasına otomatik kaydır

        [Header("Progress line (opsiyonel — trophy road doluluk çizgisi)")]
        // Dikey ilerleme çubuğu: rank'e göre ALTTAN yukarı dolar, node'ların (ve league ikonlarının) ARKASINDA.
        // Root = gri arka çubuk (tam yükseklik = node kolonu boyu). Fill = yeşil doluluk, root'un child'ı, ALT-ankraj
        // (pivot Y=0), yüksekliği kodda rank'e göre set edilir. Node'larla hizalanır (milestone'lar arası interpolasyon).
        public RectTransform progressBarRoot;  // gri arka çubuk (tam yükseklik referansı)
        public RectTransform progressBarFill;  // yeşil doluluk (alt-ankraj, height kodda)

        [Header("Reveal")]
        public MarketRewardView cardRewardView;      // kart ödülü reveal (market reveal'i yeniden kullan)
        public GameObject       goldRewardPopup;     // gold ödülü basit popup
        public TextMeshProUGUI  goldRewardText;      // "+100 Gold"
        public Image            goldRewardCardImage; // SADECE kart→gold dönüşümünde (kart max) görünür — dönen kartın art'ı
        public Button           goldRewardDismiss;
        public AudioClip        goldRewardClip;      // gold panel açılınca çalan coin sesi (Inspector'dan bağla)
        [Range(0f, 1f)] public float goldRewardVolume = 1f;

        [Header("Leaderboard")]
        // Season panelinin İÇİNDE; 10 kişi Diamond'a ulaşınca (leaderboardAvailable) otomatik gösterilir, yoksa gizli. Button yok.
        public LeaderboardView leaderboardView;

        readonly List<SeasonNodeView> _nodes = new();
        Dictionary<string, CardData>  _cardsById;   // specific_card ödüllerini + reveal'i çözmek için (bir kez fetch, cache)
        bool _busy;

        // Lig sırası (7 lig) — node + header GÖSTERİMİ bununla. leagueSprites + leagueGlowSprites de bu sırada bağlanmalı (7'şer).
        //   [0]League I(0-499) [1]League II(500-999) [2]League III(1000-1499) [3]Elite(1500-1999) [4]Champion(2000-2499) [5]Master(2500-2999) [6]Legend(3000+)
        // Header: rankPoints/500 (clamp 0..6). Node (leagueUp): rank/500 → 500=League II..3000=Legend (Legend header-only, 3000 üstü node yok).
        static readonly string[] LEAGUE_NAMES = { "League I", "League II", "League III", "Elite", "Champion", "Master", "Legend" };

        string Token => PlayerSession.Instance?.Token;

        AudioSource _sfx;

        void Awake()
        {
            if (closeButton)       closeButton.onClick.AddListener(Close);
            if (goldRewardDismiss) goldRewardDismiss.onClick.AddListener(() => { if (goldRewardPopup) goldRewardPopup.SetActive(false); });
            // Gold coin sesi için AudioSource (SFX seviyesine bağlı).
            _sfx = gameObject.AddComponent<AudioSource>();
            _sfx.playOnAwake = false;
            ForgeOfMagic.Core.AudioSettings.RegisterSfx(_sfx);   // UnityEngine.AudioSettings ile çakışmasın → tam nitelikli
            // NOT: paneli burada SetActive(false) YAPMA — panel Inspector'da kapalı başlar; Awake ilk AÇILIŞTA (aktifleşince)
            // çalışır, burada kapatmak paneli hemen geri gizlerdi.
        }

        // Panel aktifleşince çalışır (kupa butonu SeasonPanel'i SetActive(true) yapınca) — market/deckbuilder ile aynı akış.
        void OnEnable()
        {
            if (mainMenuPanel)   mainMenuPanel.SetActive(false);   // diğer paneller gibi ana menüyü gizle
            if (goldRewardPopup) goldRewardPopup.SetActive(false);
            LoadSeason();
        }

        // Programatik açmak için (AKTİF bir nesneden çağrılırsa). Kupa butonu ise doğrudan SeasonPanel.SetActive(true)
        // yapmalı — panel kapalıyken bu bileşenin metodu Button OnClick'ten tetiklenemez.
        public void Open()
        {
            if (seasonPanel) seasonPanel.SetActive(true);   // gerisini OnEnable halleder
        }

        public void Close()
        {
            if (seasonPanel) seasonPanel.SetActive(false);
            // Ana menüyü geri getir + bar/gold tazele (claim sonrası güncel görünsün) — market/settings ile aynı akış.
            var mm = FindFirstObjectByType<MainMenuManager>();
            if (mm != null) mm.ShowMainMenu();
            else if (mainMenuPanel) mainMenuPanel.SetActive(true);
        }

        void LoadSeason()
        {
            if (string.IsNullOrEmpty(Token)) return;
            if (loadingIndicator) loadingIndicator.SetActive(true);
            if (noSeasonMessage)  noSeasonMessage.SetActive(false);

            // specific_card çözümü + kart reveal'i için tüm kart listesini bir kez çek (cache). Sonra sezonu getir.
            if (_cardsById == null)
                ApiClient.Instance?.GetCards("", cards =>
                {
                    _cardsById = new Dictionary<string, CardData>();
                    foreach (var c in cards) if (c != null && !string.IsNullOrEmpty(c.id)) _cardsById[c.id] = c;
                    FetchSeason();
                }, _ => { _cardsById = new Dictionary<string, CardData>(); FetchSeason(); });
            else
                FetchSeason();
        }

        void FetchSeason()
        {
            ApiClient.Instance?.GetSeason(Token, season =>
            {
                if (loadingIndicator) loadingIndicator.SetActive(false);
                Render(season);
            }, err =>
            {
                if (loadingIndicator) loadingIndicator.SetActive(false);
                Debug.LogWarning($"[Season] load failed: {err}");
            });
        }

        void Render(SeasonProgress s)
        {
            if (s == null) return;

            // İlerleme çubuğunu GİZLE — layout oturmadan yanlış konumu göstermesin. Doğru değer hesaplanınca
            // (UpdateProgressLineDeferred) koddan tekrar açılır. Her (yeniden) açılışta eski değer flash'ı da önlenir.
            if (progressBarRoot != null) progressBarRoot.gameObject.SetActive(false);

            // Header: mevcut lig = rankPoints/500 (0..5). Sunucu s.league yerine 6'lı sıramızı kullan (Platinum yok).
            int hi = Mathf.Clamp(s.rankPoints / 500, 0, LEAGUE_NAMES.Length - 1);
            if (leagueNameText) leagueNameText.text = LEAGUE_NAMES[hi];   // isim self-contained ("League I", "Elite"...) → " League" suffix'i yok
            if (headerLeagueImage != null && leagueSprites != null && hi < leagueSprites.Length)
                headerLeagueImage.sprite = leagueSprites[hi];
            // Glow katmanı (yeni ikonlar: alt=glow, üst=icon) — header glow'unu da doldur.
            if (headerLeagueGlowImage != null && leagueGlowSprites != null && hi < leagueGlowSprites.Length)
                headerLeagueGlowImage.sprite = leagueGlowSprites[hi];
            if (rankPointsText)    rankPointsText.text    = s.rankPoints.ToString();
            // Dinamik (sayı içerir) → format'lı çeviri. Anahtar "{0} days left"; {0} sayıyla doldurulur (loc/*.json).
            if (daysRemainingText) daysRemainingText.text = s.hasSeason
                ? string.Format(ForgeOfMagic.Core.Loc.T("{0} days left"), s.daysRemaining) : "";
            if (noSeasonMessage)   noSeasonMessage.SetActive(!s.hasSeason);
            // Leaderboard: 10 Diamond'a ulaşıldıysa otomatik yükle+göster, yoksa gizle (button/mesaj yok).
            if (s.leaderboardAvailable) leaderboardView?.Open();
            else                        leaderboardView?.Close();

            // Düğümleri (yeniden) kur.
            foreach (var n in _nodes) if (n) Destroy(n.gameObject);
            _nodes.Clear();

            if (s.milestones == null || nodePrefab == null) return;

            bool useSlots = nodeSlots != null && nodeSlots.Length > 0;
            if (!useSlots && nodeContainer == null) return;
            if (useSlots && nodeSlots.Length < s.milestones.Length)
                Debug.LogWarning($"[Season] {nodeSlots.Length} slot var ama {s.milestones.Length} milestone — fazlası gösterilmez.");

            for (int i = 0; i < s.milestones.Length; i++)
            {
                var m = s.milestones[i];

                RectTransform parent = useSlots ? (i < nodeSlots.Length ? nodeSlots[i] : null) : nodeContainer;
                if (parent == null) continue;   // merdiven: eksik slot → o düğümü atla

                var node = Instantiate(nodePrefab, parent);
                if (useSlots)
                {
                    // Slot'un merkezine otur (slot'un sahnedeki pozisyonu düğümün merdivendeki yerini belirler).
                    var rt = (RectTransform)node.transform;
                    rt.anchoredPosition = Vector2.zero;
                    rt.localScale       = Vector3.one;
                }

                CardData resolved = null;
                if (m.reward != null && m.reward.type == "specific_card" && _cardsById != null && !string.IsNullOrEmpty(m.reward.cardId))
                    _cardsById.TryGetValue(m.reward.cardId, out resolved);

                // Lig-atlama node'u → o basamakta GEÇİLEN (girilen) lig. index = rank/500 (Bronze başlangıç, node'u yok):
                //   500→Silver(1), 1000→Gold(2), 1500→Platinum(3), 2000→Emerald(4), 2500→Ruby(5), 3000→Diamond(6).
                Sprite leagueSprite     = null;
                Sprite leagueGlowSprite = null;
                string leagueName       = null;
                if (m.leagueUp)
                {
                    int li = m.rank / 500;
                    if (li >= 0 && li < LEAGUE_NAMES.Length)                                    leagueName       = LEAGUE_NAMES[li];
                    if (leagueSprites     != null && li >= 0 && li < leagueSprites.Length)     leagueSprite     = leagueSprites[li];
                    if (leagueGlowSprites != null && li >= 0 && li < leagueGlowSprites.Length) leagueGlowSprite = leagueGlowSprites[li];
                }

                node.Setup(m, resolved, Claim, leagueSprite, leagueName, leagueGlowSprite);
                _nodes.Add(node);
            }

            // Trophy-road ilerleme çizgisi (dikey doluluk) — rank'e göre alttan yukarı dolar.
            // Layout (ContentSizeFitter/VerticalLayoutGroup) bir frame sonra oturur → deferred (ScrollToNode ile aynı).
            StartCoroutine(UpdateProgressLineDeferred(s));

            // Açılışta kullanıcının mevcut aşamasına kaydır (en tepeden başlamasın). Sadece düz-liste (ScrollRect) modunda.
            if (scrollRect != null && !useSlots && _nodes.Count > 0)
            {
                // Mevcut aşama = ulaşmaya çalıştığın ilk milestone (rank >= rankPoints); hepsini geçtiysen en yüksek.
                var target = _nodes.Find(n => n.Rank >= s.rankPoints) ?? _nodes[_nodes.Count - 1];
                StartCoroutine(ScrollToNode((RectTransform)target.transform));
            }
        }

        // Dikey ilerleme çizgisi: fill, GERÇEK node pozisyonlarını kullanır → padding/half-node/koordinat offset'i yok.
        // node[0] (en düşük rank, alt) → fill dibi; rank'e göre node'lar arası interpolasyonla yukarı (node[last]=en yüksek).
        System.Collections.IEnumerator UpdateProgressLineDeferred(SeasonProgress s)
        {
            yield return null;              // düğümler bu frame üretildi; layout hesaplansın (node pozisyonları doğru olsun)
            // Root'u ForceUpdateCanvases'ten ÖNCE aç → rect'i güncel olsun; fill aynı frame'de doğru değere set edilir (flash yok).
            if (progressBarRoot != null) progressBarRoot.gameObject.SetActive(true);
            Canvas.ForceUpdateCanvases();
            UpdateProgressLine(s);
        }

        void UpdateProgressLine(SeasonProgress s)
        {
            if (progressBarFill == null || _nodes.Count < 2) return;
            if (progressBarFill.parent is not RectTransform parent) return;

            int rank = s.rankPoints;
            int last = _nodes.Count - 1;   // _nodes milestone sırasında: [0]=en düşük rank (alt), [last]=en yüksek (üst)
            // Her node'un KART merkezini (ProgressAnchor = backgroundImage, node kökü değil → Claim butonu kaymasını önler)
            // rect.center ile al, fill'in PARENT local space'ine çevir (koordinat/scroll/pivot bağımsız).
            float NY(int i)
            {
                var rt = _nodes[i].ProgressAnchor;
                return parent.InverseTransformPoint(rt.TransformPoint(rt.rect.center)).y;
            }

            float y0 = NY(0);
            float yTop;
            if      (rank <= _nodes[0].Rank)    yTop = y0;
            else if (rank >= _nodes[last].Rank) yTop = NY(last);
            else
            {
                yTop = NY(last);
                for (int i = 0; i < last; i++)
                    if (rank < _nodes[i + 1].Rank)
                    {
                        float t = (float)(rank - _nodes[i].Rank) / (_nodes[i + 1].Rank - _nodes[i].Rank);
                        yTop = Mathf.Lerp(NY(i), NY(i + 1), t);
                        break;
                    }
            }

            // Fill: track'in EN DİBİNDEN (parent bottom) yTop'a (rank pozisyonu) kadar → dipte beyaz boşluk kalmaz.
            // Üst kenar yTop'ta (node interpolasyonu) → rank hizası doğru. Alt-ankraj + yatay stretch (height sizeDelta.y ile).
            progressBarFill.anchorMin        = new Vector2(0f, 0f);
            progressBarFill.anchorMax        = new Vector2(1f, 0f);
            progressBarFill.pivot            = new Vector2(0.5f, 0f);
            progressBarFill.anchoredPosition = new Vector2(0f, 0f);                          // dip = parent'ın dibi
            progressBarFill.sizeDelta        = new Vector2(0f, yTop - parent.rect.yMin);     // yükseklik = parent dibi → rank
        }

        // Layout (VerticalLayoutGroup + ContentSizeFitter) oturduktan sonra hedef düğümü viewport ortasına getir.
        System.Collections.IEnumerator ScrollToNode(RectTransform target)
        {
            yield return null;                         // düğümler bu frame üretildi; layout'un hesaplanması için bir frame bekle
            if (scrollRect == null || target == null) yield break;
            Canvas.ForceUpdateCanvases();

            RectTransform content  = scrollRect.content;
            RectTransform viewport = scrollRect.viewport != null ? scrollRect.viewport : (RectTransform)scrollRect.transform;
            if (content == null) yield break;

            float contentH   = content.rect.height;
            float viewportH  = viewport.rect.height;
            float scrollable = contentH - viewportH;
            if (scrollable <= 0f) yield break;         // içerik viewport'a sığıyor → kaydırma gereksiz

            // Hedef merkezinin içerik-tepesinden mesafesi (dünya→content-local; anchor/pivot bağımsız).
            Vector3 targetWorld     = target.TransformPoint(target.rect.center);
            Vector3 targetInContent = content.InverseTransformPoint(targetWorld);
            float distFromTop = content.rect.yMax - targetInContent.y;
            float offset      = Mathf.Clamp(distFromTop - viewportH * 0.5f, 0f, scrollable);
            scrollRect.verticalNormalizedPosition = 1f - offset / scrollable;   // hedefi viewport ortasına
        }

        void Claim(int rank)
        {
            if (_busy || string.IsNullOrEmpty(Token)) return;
            _busy = true;
            ApiClient.Instance?.ClaimSeasonReward(Token, rank, res =>
            {
                _busy = false;
                var node = _nodes.Find(n => n && n.Rank == rank);
                node?.MarkClaimed();                                  // yeniden fetch beklemeden "alındı"
                RevealReward(res?.reward);
                UnityEngine.Object.FindFirstObjectByType<PlayerInfoBar>()?.Refresh();   // kalıcı bar gold/score tazele
            }, err =>
            {
                _busy = false;
                Debug.LogWarning($"[Season] claim failed: {err}");
                FetchSeason();   // kilit/çift-alım → sezonu tazele
            });
        }

        void RevealReward(ClaimReward reward)
        {
            if (reward == null) return;

            if (reward.type == "card" && reward.card != null && cardRewardView != null)
            {
                cardRewardView.Play(BuildRevealCard(reward.card));   // market reveal'i yeniden kullan
            }
            else if (reward.type == "gold" && goldRewardPopup != null)
            {
                if (goldRewardText) goldRewardText.text = $"+{reward.amount} Gold";
                // Kart→gold dönüşümü (kart max) ise dönen kartın art'ını göster; normal gold ödülde gizle.
                if (goldRewardCardImage != null)
                {
                    // Kart→gold dönüşümü SADECE gerçek kart geldiyse (id dolu). JsonUtility, card gelmese bile BOŞ nesne
                    // oluşturur (id="") → salt null kontrolü yetmez, id'ye bak. Normal gold ödülünde resim GİZLİ kalır.
                    bool hasCard = reward.card != null && !string.IsNullOrEmpty(reward.card.id);
                    goldRewardCardImage.gameObject.SetActive(hasCard);
                    if (hasCard)
                    {
                        var url = !string.IsNullOrEmpty(reward.card.thumb_image_url) ? reward.card.thumb_image_url : reward.card.image_url;
                        // Yüklenene kadar Image'i KAPAT (sprite=null beyaz kutu yapıyordu; eski art da görünmesin) → yüklenince aç.
                        goldRewardCardImage.enabled = false;
                        if (!string.IsNullOrEmpty(url))
                            ImageLoader.Instance?.LoadImage(url, goldRewardCardImage, () => { if (goldRewardCardImage) goldRewardCardImage.enabled = true; });
                    }
                }
                goldRewardPopup.SetActive(true);
                if (goldRewardClip != null && _sfx != null) _sfx.PlayOneShot(goldRewardClip, goldRewardVolume);   // coin sesi
            }
        }

        // ClaimCard (id/name/rarity/art) → MarketCard. Tam stat'lar için cache'teki kartı kullan (reveal doğru mana/atk/hp göstersin).
        MarketCard BuildRevealCard(ClaimCard cc)
        {
            CardData full = (_cardsById != null && !string.IsNullOrEmpty(cc.id) && _cardsById.TryGetValue(cc.id, out var c)) ? c : null;
            var mc = new MarketCard
            {
                id              = cc.id,
                name            = full != null ? full.name   : cc.name,
                rarity          = full != null ? full.rarity : cc.rarity,
                image_url       = full != null ? full.image_url : cc.image_url,
                thumb_image_url = cc.thumb_image_url,
            };
            if (full != null)
            {
                mc.description       = full.description;
                mc.mana_cost         = full.mana_cost;
                mc.card_type         = full.card_type;
                mc.attack            = full.attack;
                mc.health            = full.health;
                mc.durability        = full.durability;
                mc.race              = full.race;
                mc.play_sound        = full.play_sound;
                mc.art_offset_x      = full.art_offset_x;
                mc.art_offset_y      = full.art_offset_y;
                mc.sacrifice         = full.sacrifice;
                mc.special_abilities = full.special_abilities;
            }
            return mc;
        }
    }
}

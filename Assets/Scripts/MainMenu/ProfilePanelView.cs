using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ForgeOfMagic.Core;
using ForgeOfMagic.Network;

namespace ForgeOfMagic.MainMenu
{
    // Profil paneli: main menu profileOpen → OpenProfilePanel, Back → CloseProfilePanel (MainMenuManager).
    // OnEnable'da GET /profile çeker ve alanları doldurur. Kurulum: paneldeki alanları Inspector'dan bağla.
    public class ProfilePanelView : MonoBehaviour
    {
        // Bir sezon slotu (current/previous/best): lig ikonu (2 katman glow+icon, SeasonManager gibi) + lig adı + rank.
        [Serializable]
        public class LeagueSlot
        {
            public Image           icon;      // ÜST icon katmanı (opsiyonel)
            public Image           glow;      // ALT glow katmanı (opsiyonel)
            public TextMeshProUGUI nameText;  // "League II"
            public TextMeshProUGUI rankText;  // rank_points
        }

        // Irk id → badge sprite eşlemesi (Inspector'dan; sıra-bağımsız). race örn: "human", "undead"…
        [Serializable]
        public class RaceBadge
        {
            public string race;
            public Sprite sprite;
        }

        // Rozet id → görsel + ad. Kazanılan rozetler badgeContainer'a bu tanımdan üretilir (dinamik, kaç tane olursa).
        [Serializable]
        public class BadgeIcon
        {
            public string id;            // first_season | commander | critical_win | mythic | (gelecekte yeni)
            public Sprite sprite;
            public string label;         // gösterilecek ad (opsiyonel)
            [TextArea] public string description;   // hover'da gösterilecek açıklama (İngilizce; Loc.T ile lokalize)
        }

        [Header("Başlık (opsiyonel)")]
        public TextMeshProUGUI usernameText;

        [Header("Lig sprite'ları (7, SIRAYLA: [0]League I … [6]Legend — SeasonManager ile aynı)")]
        public Sprite[] leagueSprites;
        public Sprite[] leagueGlowSprites;

        [Header("Sezon slotları")]
        public LeagueSlot currentSeason;
        public LeagueSlot previousSeason;
        public LeagueSlot bestSeason;

        [Header("İstatistik")]
        public TextMeshProUGUI winsText;
        public TextMeshProUGUI collectionText;   // "owned / total"

        [Header("Favori kart (en çok oynanan)")]
        public Image           favoriteCardImage;
        public TextMeshProUGUI favoriteCardNameText;

        [Header("Favori civilization (en çok oynanan ırk)")]
        public Image           favoriteRaceImage;
        public TextMeshProUGUI favoriteRaceNameText;
        // Irk badge sprite'ları — server görseli yerine bunlar kullanılır. Her ırk için bir giriş.
        public RaceBadge[]     raceBadges;

        [Header("Rozetler (dinamik — kazanılan her rozet için bir prefab üretilir)")]
        public Transform   badgeContainer;    // Layout Group (Horizontal/Grid) + ContentSizeFitter olan parent
        public GameObject  badgeItemPrefab;   // üstünde BadgeItemView olan tek rozet prefab'ı
        public BadgeIcon[] badgeIcons;        // rozet id → görsel + ad + açıklama (bilinen rozetler; sadece kazanılanlar üretilir)

        [Header("Rozet açıklama tooltip'i (TIKLA-aç — paylaşımlı)")]
        public GameObject      badgeTooltipRoot;   // başta gizli; rozete tıklayınca açılır
        public TextMeshProUGUI badgeTooltipText;
        [Tooltip("Tam-ekran şeffaf Image+Button; rozet seçilince aktifleşir, tıklanınca seçimi kapatır (dışarı-tıkla). Rozetlerin ALTINDA render edilmeli.")]
        public Button          badgeBackdrop;
        [Tooltip("Seçili rozetin hedef scale'i (1 = %100). Rozetler normalde daha küçükse tıklayınca %100'e büyür.")]
        public float           selectedScale = 1f;
        [Tooltip("Scale up/down animasyon süresi (saniye).")]
        public float           scaleDuration = 0.3f;

        [Header("Durum (opsiyonel)")]
        public GameObject loadingRoot;   // fetch sırasında göster
        public GameObject contentRoot;   // veri gelince göster

        [Header("Rename (kullanıcı adı değiştir)")]
        public Button          renameButton;     // username altına koyulan düğme
        public GameObject      renameCostGroup;  // gold ikon + tutar — SADECE ücretli durumda göster (ücretsiz hak bitince)
        public TextMeshProUGUI renameCostText;   // "100"

        [Header("Logout (ana menüden taşındı — sadece kendi profilinde)")]
        public Button          logoutButton;     // giriş yapan kullanıcıyı çıkışa götürür (MainMenuManager.OnLogoutClicked)
        public RenamePanelView renamePanel;      // tıklayınca açılan input popup'ı

        [Header("Başka oyuncu profili (leaderboard'dan — opsiyonel; SADECE target kopyasında bağla)")]
        [Tooltip("Target modda başlıkta oyuncunun adı yazar. Kendi panelinde boş bırak (PROFILE grafiği kullanılır).")]
        public TextMeshProUGUI titleText;
        [Tooltip("Target overlay kökü (backdrop + panel). Close/backdrop basınca bu kapanır. Kendi panelinde boş.")]
        public GameObject      overlayRoot;
        [Tooltip("Sağ üst köşe close düğmesi (target modda). Kendi panelinde boş.")]
        public Button          closeButton;
        [Tooltip("Tam-ekran backdrop Button'u; profil dışına basınca overlay'i kapatır. Kendi panelinde boş.")]
        public Button          overlayBackdrop;

        const int FREE_RENAMES = 3;
        const int RENAME_COST  = 100;
        int _renameCount, _gold;

        string Token => PlayerSession.Instance?.Token;
        bool _busy;
        string _targetUserId;                                 // dolu → başka oyuncunun profili (GET /profile/:userId); boş → kendi profilin
        bool IsTarget => !string.IsNullOrEmpty(_targetUserId);
        ProfileResponse _prefetched;                          // başka oyuncu: panel AÇILMADAN önce çekilen veri (stale flash olmasın)
        BadgeItemView _selectedBadge;
        Vector3       _selectedOrigScale = Vector3.one;
        readonly Dictionary<Transform, Coroutine> _scaleCos = new();

        void OnEnable()
        {
            if (loadingRoot) loadingRoot.SetActive(true);
            if (contentRoot) contentRoot.SetActive(false);
            CloseBadge();
            if (badgeBackdrop) { badgeBackdrop.onClick.RemoveListener(CloseBadge); badgeBackdrop.onClick.AddListener(CloseBadge); }

            // Başka oyuncunun profilinde rename yok; close + backdrop ile kapanır.
            if (renameButton) renameButton.gameObject.SetActive(!IsTarget);
            if (renameButton && !IsTarget) { renameButton.onClick.RemoveListener(OpenRename); renameButton.onClick.AddListener(OpenRename); }
            // Logout sadece kendi profilinde (başka oyuncunun profilinde anlamsız).
            if (logoutButton) logoutButton.gameObject.SetActive(!IsTarget);
            if (logoutButton && !IsTarget) { logoutButton.onClick.RemoveListener(OnLogout); logoutButton.onClick.AddListener(OnLogout); }
            if (closeButton)     { closeButton.onClick.RemoveListener(CloseOverlay);     closeButton.onClick.AddListener(CloseOverlay); }
            if (overlayBackdrop) { overlayBackdrop.onClick.RemoveListener(CloseOverlay); overlayBackdrop.onClick.AddListener(CloseOverlay); }

            if (_prefetched != null) ShowPrefetched();   // başka oyuncu: veri açılıştan önce geldi → direkt göster (network yok)
            else                     Fetch();            // kendi profilin: enable'da çek
        }

        // Leaderboard'dan: başka oyuncunun profilini aç. Panel SADECE veri geldikten sonra açılır (önceki oyuncunun bilgisi flash etmesin).
        // Başlık = oyuncu adı; rename gizli; close/backdrop ile kapanır.
        public void OpenForUser(string userId, string username)
        {
            if (_busy) return;
            var token = Token;
            if (string.IsNullOrEmpty(token)) return;
            _targetUserId = userId;
            _busy = true;
            ApiClient.Instance?.GetProfileFor(token, userId, profile =>
            {
                _busy = false;
                _prefetched = profile;
                if (titleText) titleText.text = username ?? "";
                if (overlayRoot) overlayRoot.SetActive(true);
                gameObject.SetActive(true);   // inaktifken OnEnable → ShowPrefetched; zaten aktifse (no-op) alttaki çağrı tüketir
                ShowPrefetched();
            }, _ => { _busy = false; });
        }

        // Önceden çekilmiş profili göster (başka oyuncu akışı). Idempotent: tüketince _prefetched temizlenir.
        void ShowPrefetched()
        {
            if (_prefetched == null) return;
            var p = _prefetched;
            _prefetched = null;
            Populate(p);
            if (loadingRoot) loadingRoot.SetActive(false);
            if (contentRoot) contentRoot.SetActive(true);
        }

        // Target overlay'i kapat (close düğmesi + backdrop). overlayRoot varsa onu kapat, yoksa kendi panelini.
        void CloseOverlay()
        {
            if (overlayRoot) overlayRoot.SetActive(false);
            else gameObject.SetActive(false);
        }

        // Logout: mevcut, test edilmiş akış (PlayerSession.Logout + auth ekranı). ShowAuthPanel profil panelini de kapatır.
        void OnLogout() => FindFirstObjectByType<MainMenuManager>()?.OnLogoutClicked();

        // Kendi profilin: enable'da GET /profile. (Başka oyuncu akışı OpenForUser → prefetch → ShowPrefetched kullanır.)
        void Fetch()
        {
            if (_busy) return;
            var token = Token;
            if (string.IsNullOrEmpty(token)) return;   // guest — profil yok
            _busy = true;
            ApiClient.Instance?.GetProfile(token,
                profile =>
                {
                    _busy = false;
                    Populate(profile);
                    if (loadingRoot) loadingRoot.SetActive(false);
                    if (contentRoot) contentRoot.SetActive(true);
                },
                _ => { _busy = false; });
        }

        void Populate(ProfileResponse p)
        {
            if (p == null) return;
            if (usernameText) usernameText.text = p.username ?? "";

            if (!IsTarget)
            {
                _renameCount = p.renameCount;
                _gold        = p.gold;
                UpdateRenameButton();
            }

            SetLeague(currentSeason,  p.current);
            SetLeague(previousSeason, p.previous);
            SetLeague(bestSeason,     p.best);

            if (winsText) winsText.text = p.wins.ToString();
            if (collectionText && p.collection != null) collectionText.text = $"{p.collection.owned} / {p.collection.total}";

            if (p.favoriteCard != null)
            {
                if (favoriteCardNameText) favoriteCardNameText.text = Loc.T(p.favoriteCard.name ?? "");
                if (favoriteCardImage && !string.IsNullOrEmpty(p.favoriteCard.imageUrl))
                    ImageLoader.Instance?.LoadImage(p.favoriteCard.imageUrl, favoriteCardImage);
            }

            if (p.favoriteRace != null)
            {
                if (favoriteRaceNameText) favoriteRaceNameText.text = Loc.T(p.favoriteRace.name ?? "");
                var badge = RaceBadgeFor(p.favoriteRace.race);
                if (favoriteRaceImage && badge) favoriteRaceImage.sprite = badge;
            }

            BuildBadges(p.badges);
        }

        // Kazanılan rozetleri container'a üret (dinamik). badgeIcons sırasına göre → tutarlı düzen. Önce eskileri temizle.
        void BuildBadges(string[] earned)
        {
            if (badgeContainer == null || badgeItemPrefab == null || badgeIcons == null) return;
            CloseBadge();   // yeniden kurulmadan önce seçim/tooltip sıfırla
            for (int i = badgeContainer.childCount - 1; i >= 0; i--) Destroy(badgeContainer.GetChild(i).gameObject);
            foreach (var b in badgeIcons)
            {
                if (b == null || !HasBadge(earned, b.id)) continue;
                var go = Instantiate(badgeItemPrefab, badgeContainer);
                go.SetActive(true);
                var item = go.GetComponent<BadgeItemView>();
                if (item)
                {
                    item.Set(b.sprite, b.label);
                    item.description = b.description;
                    item.onClick = OnBadgeClicked;
                }
            }
        }

        // Rozete tıkla: aynıysa kapat (toggle); farklıysa öncekini eski scale'e döndür, bunu %100'e büyüt + tooltip aç + backdrop.
        void OnBadgeClicked(BadgeItemView item)
        {
            if (item == null) return;
            if (_selectedBadge == item) { CloseBadge(); return; }
            if (_selectedBadge != null) AnimateScale(_selectedBadge.transform, _selectedOrigScale);   // öncekini eski scale'e indir

            _selectedBadge     = item;
            _selectedOrigScale = item.transform.localScale;   // eski scale'i sakla (dönüş için)
            AnimateScale(item.transform, Vector3.one * selectedScale);   // %100'e büyüt (0.3s)

            if (badgeTooltipText) badgeTooltipText.text = Loc.T(item.description);
            if (badgeTooltipRoot)
            {
                ((RectTransform)badgeTooltipRoot.transform).position = item.transform.position;
                badgeTooltipRoot.SetActive(true);
            }
            if (badgeBackdrop) badgeBackdrop.gameObject.SetActive(true);
        }

        // Seçimi kapat: seçili rozeti eski scale'ine döndür, tooltip + backdrop'u gizle.
        void CloseBadge()
        {
            if (_selectedBadge != null) AnimateScale(_selectedBadge.transform, _selectedOrigScale);   // eski scale'e in (0.3s)
            _selectedBadge = null;
            if (badgeTooltipRoot) badgeTooltipRoot.SetActive(false);
            if (badgeBackdrop) badgeBackdrop.gameObject.SetActive(false);
        }

        // Bir transform'u hedef scale'e 0.3s'de yumuşakça götür; aynı transform'un önceki animasyonunu durdur.
        void AnimateScale(Transform t, Vector3 target)
        {
            if (t == null) return;
            if (_scaleCos.TryGetValue(t, out var co) && co != null) StopCoroutine(co);
            _scaleCos[t] = StartCoroutine(ScaleTo(t, target));
        }

        IEnumerator ScaleTo(Transform t, Vector3 target)
        {
            Vector3 start = t.localScale;
            float e = 0f, dur = Mathf.Max(0.01f, scaleDuration);
            while (e < dur)
            {
                if (t == null) yield break;   // rozet yeniden-kurulumda yok edildiyse çık
                e += Time.unscaledDeltaTime;
                t.localScale = Vector3.LerpUnclamped(start, target, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(e / dur)));
                yield return null;
            }
            if (t != null) t.localScale = target;
        }

        // Rename buton durumu: ücretsiz hak varsa sade "Rename"; bitince yanında 100 gold; gold yetmiyorsa disable.
        void UpdateRenameButton()
        {
            if (renameButton == null) return;
            int freeLeft = Mathf.Max(0, FREE_RENAMES - _renameCount);
            bool paid = freeLeft == 0;
            if (renameCostGroup) renameCostGroup.SetActive(paid);   // gold ikon+tutar sadece ücretli durumda
            if (renameCostText)  renameCostText.text = RENAME_COST.ToString();
            renameButton.interactable = !paid || _gold >= RENAME_COST;   // ücretsiz hep açık; ücretli ise gold yetiyorsa
        }

        void OpenRename()
        {
            if (renamePanel != null) renamePanel.Open(_renameCount, _gold, OnRenamed);
        }

        // Rename başarılı → username + sayaç + gold güncelle, butonu yenile, üst bar gold'u tazele.
        void OnRenamed(RenameResponse r)
        {
            if (r == null) return;
            _renameCount = r.renameCount;
            _gold        = r.gold;
            if (usernameText) usernameText.text = r.username ?? "";
            UpdateRenameButton();
            PlayerInfoBar.Instance?.Refresh();   // kalıcı bardaki username/gold'u tazele
        }

        void SetLeague(LeagueSlot slot, ProfileLeague league)
        {
            if (slot == null || league == null) return;
            if (slot.nameText) slot.nameText.text = league.name ?? "";
            if (slot.rankText) slot.rankText.text = league.rank.ToString();
            int i = Mathf.Clamp(league.index, 0, 6);
            if (slot.icon && leagueSprites != null && i < leagueSprites.Length && leagueSprites[i] != null)
                slot.icon.sprite = leagueSprites[i];
            if (slot.glow && leagueGlowSprites != null && i < leagueGlowSprites.Length && leagueGlowSprites[i] != null)
                slot.glow.sprite = leagueGlowSprites[i];
        }

        Sprite RaceBadgeFor(string race)
        {
            if (raceBadges == null || string.IsNullOrEmpty(race)) return null;
            foreach (var rb in raceBadges) if (rb != null && rb.race == race) return rb.sprite;
            return null;
        }

        static bool HasBadge(string[] earned, string id)
        {
            if (earned == null || string.IsNullOrEmpty(id)) return false;
            foreach (var e in earned) if (e == id) return true;
            return false;
        }
    }
}

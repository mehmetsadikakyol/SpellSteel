using System;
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

        // Bir rozet: kazanılınca 'earned' göster, değilse 'locked' (opsiyonel greyed ikon).
        [Serializable]
        public class BadgeSlot
        {
            public string     id;       // first_season | commander | critical_win | mythic
            public GameObject earned;   // kazanıldıysa aktif
            public GameObject locked;   // kazanılmadıysa aktif (opsiyonel)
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

        [Header("Rozetler")]
        public BadgeSlot[] badges;

        [Header("Durum (opsiyonel)")]
        public GameObject loadingRoot;   // fetch sırasında göster
        public GameObject contentRoot;   // veri gelince göster

        string Token => PlayerSession.Instance?.Token;
        bool _busy;

        void OnEnable()
        {
            if (loadingRoot) loadingRoot.SetActive(true);
            if (contentRoot) contentRoot.SetActive(false);
            Fetch();
        }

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

            SetLeague(currentSeason,  p.current);
            SetLeague(previousSeason, p.previous);
            SetLeague(bestSeason,     p.best);

            if (winsText) winsText.text = p.wins.ToString();
            if (collectionText && p.collection != null) collectionText.text = $"{p.collection.owned} / {p.collection.total}";

            if (p.favoriteCard != null)
            {
                if (favoriteCardNameText) favoriteCardNameText.text = p.favoriteCard.name ?? "";
                if (favoriteCardImage && !string.IsNullOrEmpty(p.favoriteCard.imageUrl))
                    ImageLoader.Instance?.LoadImage(p.favoriteCard.imageUrl, favoriteCardImage);
            }

            if (p.favoriteRace != null)
            {
                if (favoriteRaceNameText) favoriteRaceNameText.text = p.favoriteRace.name ?? "";
                var badge = RaceBadgeFor(p.favoriteRace.race);
                if (favoriteRaceImage && badge) favoriteRaceImage.sprite = badge;
            }

            if (badges != null)
                foreach (var b in badges)
                {
                    bool has = HasBadge(p.badges, b.id);
                    if (b.earned) b.earned.SetActive(has);
                    if (b.locked) b.locked.SetActive(!has);
                }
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

using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ForgeOfMagic.Network;
using ForgeOfMagic.Cards;

namespace ForgeOfMagic.MainMenu
{
    // Trophy road'daki TEK milestone düğümü. SeasonManager her milestone için bir tane instantiate eder.
    // Prefab kur: rank text, ödül görseli (Image), ödül etiketi (text), lock/claimed/glow/league işaretleri, buton (tüm düğüm tıklanır).
    public class SeasonNodeView : MonoBehaviour
    {
        [Header("Content")]
        public TextMeshProUGUI rankText;       // "150"
        public Image           rewardImage;    // gold ikonu VEYA kart küçük görseli
        public TextMeshProUGUI rewardLabel;    // "100 Gold" / "Random Epic" / kart adı
        public Sprite          goldSprite;     // gold ödülleri için sabit ikon (prefab'da bağla)

        [Header("State markers (opsiyonel — GameObject aç/kapa)")]
        public GameObject  lockOverlay;    // kilitli (season_peak < rank) → grileşmiş + kilit
        public GameObject  claimedOverlay; // alındı → tik
        public GameObject  claimGlow;      // alınabilir → parıltı/vurgu
        public GameObject  leagueMark;     // leagueUp → "yeni lig" işareti/banner (aç/kapa)
        public Image           leagueImage;    // leagueUp → o ligin rozeti (opsiyonel; leagueMark altına koy)
        public TextMeshProUGUI leagueNameText; // leagueUp → lig adı ("Silver" vb.) (opsiyonel)
        public CanvasGroup dim;            // opsiyonel — kilitliyken alpha düşür

        [Header("Interaction")]
        public Button button;              // tüm düğüm; alınabilirse claim tetikler

        public int Rank { get; private set; }

        Action<int> _onClaim;

        public void Setup(SeasonMilestone m, CardData resolvedCard, Action<int> onClaim,
                          Sprite leagueSprite = null, string leagueName = null)
        {
            Rank     = m.rank;
            _onClaim = onClaim;

            if (rankText)   rankText.text = m.rank.ToString();
            if (leagueMark) leagueMark.SetActive(m.leagueUp);
            if (m.leagueUp)
            {
                if (leagueImage != null && leagueSprite != null) leagueImage.sprite = leagueSprite;
                if (leagueNameText != null) leagueNameText.text = leagueName ?? "";
            }

            // Ödül görseli + etiketi
            var r = m.reward;
            if (r == null)
            {
                if (rewardLabel) rewardLabel.text = "—";
                if (rewardImage) rewardImage.enabled = false;
            }
            else if (r.type == "gold")
            {
                if (rewardLabel) rewardLabel.text = $"{r.amount} Gold";
                if (rewardImage) { rewardImage.enabled = true; if (goldSprite) rewardImage.sprite = goldSprite; }
            }
            else if (r.type == "specific_card" && resolvedCard != null)
            {
                if (rewardLabel) rewardLabel.text = resolvedCard.name;
                LoadCardArt(!string.IsNullOrEmpty(resolvedCard.image_url) ? resolvedCard.image_url : null);
            }
            else if (r.type == "specific_card")
            {
                if (rewardLabel) rewardLabel.text = "Card";
                if (rewardImage) rewardImage.enabled = true;   // görsel yoksa prefab placeholder sprite'ı kalır
            }
            else // random_card
            {
                if (rewardLabel) rewardLabel.text = $"Random {Capitalize(r.rarity)}";
                if (rewardImage) rewardImage.enabled = true;   // rastgele kart — prefab placeholder (kart arkası) sprite'ı
            }

            // Durum
            bool claimable = m.unlocked && !m.claimed && r != null;
            if (lockOverlay)    lockOverlay.SetActive(!m.unlocked);
            if (claimedOverlay) claimedOverlay.SetActive(m.claimed);
            if (claimGlow)      claimGlow.SetActive(claimable);
            if (dim)            dim.alpha = m.unlocked ? 1f : 0.5f;

            if (button)
            {
                button.onClick.RemoveAllListeners();
                button.interactable = claimable;
                if (claimable) button.onClick.AddListener(() => _onClaim?.Invoke(Rank));
            }
        }

        // Claim başarılı → düğümü "alındı" durumuna çevir (yeniden fetch beklemeden).
        public void MarkClaimed()
        {
            if (claimedOverlay) claimedOverlay.SetActive(true);
            if (claimGlow)      claimGlow.SetActive(false);
            if (button)         button.interactable = false;
        }

        void LoadCardArt(string url)
        {
            if (rewardImage == null) return;
            rewardImage.enabled = true;
            if (!string.IsNullOrEmpty(url)) ImageLoader.Instance?.LoadImage(url, rewardImage);
        }

        static string Capitalize(string s) =>
            string.IsNullOrEmpty(s) ? "Card" : char.ToUpper(s[0]) + s.Substring(1);
    }
}

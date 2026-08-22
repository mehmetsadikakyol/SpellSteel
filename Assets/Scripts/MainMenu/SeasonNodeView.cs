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
        [Header("Background")]
        public Image    backgroundImage;    // basamağın arka plan Image'i
        // 2 sprite: [0] = normal basamak, [1] = lig (leagueUp) basamağı. Setup leagueUp'a göre seçer.
        public Sprite[] backgroundSprites;

        [Header("Content")]
        public TextMeshProUGUI rankText;       // "150"
        public Image           rewardImage;    // gold ikonu VEYA kart küçük görseli
        public TextMeshProUGUI rewardLabel;    // "100 Gold" / kart adı
        public Image           rarityImage;    // SADECE random_card'da görünür — rarity sprite'ı (rewardImage'e dokunulmaz)
        public Sprite          goldSprite;     // gold ödülleri için sabit ikon (prefab'da bağla)
        // random_card ödülünde rewardImage bu rarity sprite'ını gösterir (text yerine). Sıra: [0]common [1]rare [2]epic [3]legendary [4]mythic
        public Sprite[]        raritySprites;

        [Header("State markers (opsiyonel — GameObject aç/kapa)")]
        public GameObject  lockOverlay;    // kilitli (season_peak < rank) → grileşmiş + kilit
        public GameObject  claimedOverlay; // alındı → tik
        public GameObject  claimGlow;      // alınabilir → parıltı/vurgu
        public GameObject  leagueMark;     // leagueUp → "yeni lig" işareti/banner (aç/kapa)
        public Image           leagueImage;     // leagueUp → o ligin rozeti ÜST (icon) katmanı (leagueMark altına koy)
        public Image           leagueGlowImage; // leagueUp → o ligin rozeti ALT (glow) katmanı (icon'un ARKASINA koy; opsiyonel)
        public TextMeshProUGUI leagueNameText;  // leagueUp → lig adı ("Elite" vb.) (opsiyonel)
        public CanvasGroup dim;            // opsiyonel — kilitliyken alpha düşür

        [Header("Interaction")]
        public Button button;              // tüm düğüm; alınabilirse claim tetikler

        public int Rank { get; private set; }

        // İlerleme çizgisi hizası için görsel referans = KART kutusu (backgroundImage). Kök RectTransform kartın altındaki
        // Claim butonunu da kapsar → merkezi kartın merkezinden aşağıda; o yüzden root değil kart merkezi kullanılır.
        public RectTransform ProgressAnchor => backgroundImage != null ? (RectTransform)backgroundImage.transform : (RectTransform)transform;

        Action<int> _onClaim;

        public void Setup(SeasonMilestone m, CardData resolvedCard, Action<int> onClaim,
                          Sprite leagueSprite = null, string leagueName = null, Sprite leagueGlowSprite = null)
        {
            Rank     = m.rank;
            _onClaim = onClaim;

            if (rankText)   rankText.text = m.rank.ToString();
            if (leagueMark) leagueMark.SetActive(m.leagueUp);

            // Arka plan: lig basamağı → [1], normal → [0].
            if (backgroundImage != null && backgroundSprites != null && backgroundSprites.Length >= 2)
                backgroundImage.sprite = m.leagueUp ? backgroundSprites[1] : backgroundSprites[0];
            if (m.leagueUp)
            {
                if (leagueImage     != null && leagueSprite     != null) leagueImage.sprite     = leagueSprite;
                if (leagueGlowImage != null && leagueGlowSprite != null) leagueGlowImage.sprite = leagueGlowSprite;   // alt glow katmanı
                if (leagueNameText != null) leagueNameText.text = leagueName ?? "";
            }

            // Ödül görseli + etiketi
            var r = m.reward;
            if (rarityImage) rarityImage.gameObject.SetActive(false);   // varsayılan gizli; sadece random_card açar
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
                if (rewardLabel) rewardLabel.text = "";   // kart adı gizli (uzun olabilir); görsel yeterli
                // Node küçük → full yerine thumb yükle (deck builder gibi); thumb yoksa full'a düş.
                LoadCardArt(!string.IsNullOrEmpty(resolvedCard.thumb_image_url) ? resolvedCard.thumb_image_url : resolvedCard.image_url);
            }
            else if (r.type == "specific_card")
            {
                if (rewardLabel) rewardLabel.text = "";
                if (rewardImage) rewardImage.enabled = true;   // görsel yoksa prefab placeholder sprite'ı kalır
            }
            else // random_card
            {
                if (rewardLabel) rewardLabel.text = "";        // text yerine rarity sprite (ayrı image)
                if (rewardImage) rewardImage.enabled = true;   // rewardImage'e DOKUNMA — prefab placeholder'ı kalsın
                if (rarityImage != null)
                {
                    var rs = RaritySprite(r.rarity);
                    rarityImage.gameObject.SetActive(rs != null);
                    if (rs != null) rarityImage.sprite = rs;
                }
            }

            // Ödül görselinin dikey konumu: specific_card → 0, gold/random_card → 15.
            if (rewardImage != null && r != null)
            {
                var rp = rewardImage.rectTransform.anchoredPosition;
                rp.y = r.type == "specific_card" ? 0f : 15f;
                rewardImage.rectTransform.anchoredPosition = rp;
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
                button.gameObject.SetActive(claimable);   // sadece alınabilirken görün; kilitli/alınmış → gizli
                if (claimable)
                {
                    button.interactable = true;
                    button.onClick.AddListener(() =>
                    {
                        UISoundManager.Instance?.PlayClick();   // dinamik buton → Start oto-hook'una yakalanmaz, elle çal (deck-builder gibi)
                        _onClaim?.Invoke(Rank);
                    });
                }
            }
        }

        // Claim başarılı → düğümü "alındı" durumuna çevir (yeniden fetch beklemeden).
        public void MarkClaimed()
        {
            if (claimedOverlay) claimedOverlay.SetActive(true);
            if (claimGlow)      claimGlow.SetActive(false);
            if (button)         button.gameObject.SetActive(false);   // alındı → butonu gizle
        }

        void LoadCardArt(string url)
        {
            if (rewardImage == null) return;
            rewardImage.enabled = true;
            if (!string.IsNullOrEmpty(url)) ImageLoader.Instance?.LoadImage(url, rewardImage);
        }

        // rarity string → raritySprites indeksi (CardData.Rarity ile aynı sıra).
        Sprite RaritySprite(string rarity)
        {
            if (raritySprites == null || raritySprites.Length == 0) return null;
            int i = rarity switch { "rare" => 1, "epic" => 2, "legendary" => 3, "mythic" => 4, _ => 0 };
            return (i >= 0 && i < raritySprites.Length) ? raritySprites[i] : null;
        }
    }
}

using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ForgeOfMagic.Cards;
using ForgeOfMagic.Network;

namespace ForgeOfMagic.MainMenu
{
    // Deck-builder için HAFİF kart görünümü. In-game Board/CardView'dan bağımsızdır
    // (seçim/saber/hand-layout/kart-oynama mantığı YOK). Hem koleksiyon hem deste grid'inde kullanılır.
    // Prefab'a ekle; alanları Inspector'da bağla.
    public class DeckCardView : MonoBehaviour
    {
        [Header("UI")]
        public TextMeshProUGUI nameText;
        public TextMeshProUGUI manaText;
        public TextMeshProUGUI attackText;
        public TextMeshProUGUI healthText;
        public Image           artImage;
        public TextMeshProUGUI countBadge;   // "1/2" (koleksiyon: destede/limit) veya "x2" (deste) — opsiyonel
        public GameObject      dimOverlay;    // maxlanmış kartı soluklaştıran overlay — opsiyonel
        public Button          button;        // alttaki Add/Remove butonu
        public TextMeshProUGUI buttonLabel;   // butonun içindeki Text (TMP) — "Add"/"Remove"
        public Button          artButton;     // art image üzerindeki buton → tıklayınca büyük preview açılır
        public Material        grayscaleMaterial;  // sahip OLUNMAYAN kart art'ı için siyah-beyaz material (UI/Grayscale)

        [Header("Rarity gem (opsiyonel)")]
        public Image  rarityGem;
        public Sprite commonGem;
        public Sprite rareGem;
        public Sprite epicGem;
        public Sprite legendaryGem;
        public Sprite mythicGem;

        [Header("Rarity gem glow (opsiyonel — additive)")]
        public Image  rarityGemGlow;   // gem'in ARKASINA additive-blend glow; Image'e additive material ata
        public Sprite commonGemGlow;
        public Sprite rareGemGlow;
        public Sprite epicGemGlow;
        public Sprite legendaryGemGlow;
        public Sprite mythicGemGlow;

        [Header("Fade")]
        [Range(0.05f, 1f)] public float fadeDuration = 0.2f;   // art yüklenince tüm kart bu sürede belirir

        DeckCardData _card;
        public DeckCardData Card => _card;
        CanvasGroup _cg;   // tüm kartı (art+buton+count) birlikte fade etmek için (auto-eklenir)

        public void Setup(DeckCardData card, string badge, bool dimmed, Action<DeckCardData> onClick,
                          string actionLabel = "", Action<DeckCardData> onPreview = null, bool owned = true)
        {
            if (buttonLabel) buttonLabel.text = ForgeOfMagic.Core.Loc.T(actionLabel);
            _card = card;

            if (nameText) nameText.text = ForgeOfMagic.Core.Loc.T(card.name);
            if (manaText) manaText.text = card.mana_cost.ToString();

            bool minion = card.CardType == CardType.Minion;
            if (attackText) { attackText.gameObject.SetActive(minion); attackText.text = card.attack.ToString(); }
            if (healthText) { healthText.gameObject.SetActive(minion); healthText.text = card.health.ToString(); }

            // Tüm kartı (art + Add/Remove butonu + count) 0 alpha'dan başlat; art yüklenince fade-in.
            if (_cg == null && !TryGetComponent(out _cg)) _cg = gameObject.AddComponent<CanvasGroup>();
            _cg.alpha = 0f;
            if (artImage) artImage.color = Color.white;   // reused view'da eski alpha kalmasın

            // Hızlı yüklensin diye 256px thumbnail'i tercih et; yoksa tam görsele düş.
            var imgUrl = !string.IsNullOrEmpty(card.thumb_image_url) ? card.thumb_image_url : card.image_url;
            if (artImage != null && !string.IsNullOrEmpty(imgUrl))
                ImageLoader.Instance?.LoadImage(imgUrl, artImage, FadeIn);   // yüklenince (cache'liyse anında) fade
            else
                FadeIn();   // görsel yoksa yine de göster

            // Sahip OLUNMAYAN kart → art'ı siyah-beyaz (grayscale material); sahip olunan → normal.
            if (artImage != null && grayscaleMaterial != null)
                artImage.material = owned ? null : grayscaleMaterial;

            ApplyGem(card.Rarity);

            if (countBadge)
            {
                countBadge.enableWordWrapping = false;   // "1/2" slash'ta satır kaydırıp yığılmasın (tek satır kalsın)
                countBadge.text = badge ?? "";
            }
            if (dimOverlay) dimOverlay.SetActive(dimmed);

            if (button)
            {
                button.gameObject.SetActive(owned);   // sahip OLUNMAYAN kartta Add butonu GİZLİ
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(() => onClick?.Invoke(_card));
            }
            if (artButton)
            {
                artButton.onClick.RemoveAllListeners();
                artButton.onClick.AddListener(() => onPreview?.Invoke(_card));
            }
        }

        // Incremental güncelleme — tüm Setup'ı (görsel yükleme dahil) tekrar çalıştırmadan sadece rozet/dim değişir.
        public void SetBadge(string badge) { if (countBadge) countBadge.text = badge ?? ""; }
        public void SetDimmed(bool dimmed) { if (dimOverlay) dimOverlay.SetActive(dimmed); }

        // Art yüklenince tüm kartı (art+buton+count) 0→1 fade et.
        void FadeIn()
        {
            if (_cg == null) return;
            if (!isActiveAndEnabled) { _cg.alpha = 1f; return; }   // inaktifse coroutine başlatma
            StopCoroutine("FadeCo");
            StartCoroutine("FadeCo");
        }
        IEnumerator FadeCo()
        {
            float t = 0f;
            while (t < fadeDuration)
            {
                t += Time.unscaledDeltaTime;
                if (_cg) _cg.alpha = Mathf.Clamp01(t / fadeDuration);
                yield return null;
            }
            if (_cg) _cg.alpha = 1f;
        }

        void ApplyGem(Rarity r)
        {
            if (rarityGem == null) return;
            rarityGem.sprite = r switch
            {
                Rarity.Rare      => rareGem,
                Rarity.Epic      => epicGem,
                Rarity.Legendary => legendaryGem,
                Rarity.Mythic    => mythicGem,
                _                => commonGem,
            };

            // Glow katmanı (opsiyonel): glow sprite'ı varsa additive blend ile gem'in ARKASINDA göster; yoksa gizle.
            if (rarityGemGlow != null)
            {
                var glow = r switch
                {
                    Rarity.Rare      => rareGemGlow,
                    Rarity.Epic      => epicGemGlow,
                    Rarity.Legendary => legendaryGemGlow,
                    Rarity.Mythic    => mythicGemGlow,
                    _                => commonGemGlow,
                };
                rarityGemGlow.sprite  = glow;
                rarityGemGlow.enabled = glow != null;
            }
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace ForgeOfMagic.Board
{
    /// <summary>
    /// El kartlarını dinamik overlap ile yerleştirir.
    /// Az kart: aralarında boşluk. Çok kart: overlap artar.
    /// </summary>
    public class HandLayoutController : MonoBehaviour
    {
        [Header("Layout")]
        public float cardWidth     = 160f;   // kartın EKRANDAKİ genişliği (spacing + scale bundan türer)
        public float cardHeight    = 240f;   // kartın ekrandaki yüksekliği (aspect için ~ cardWidth * 1.5 tut)
        public float normalSpacing = 20f;    // az kartta boşluk
        public float yOffset       = 0f;     // dikey offset (board için kullan)

        // Kart ölçekleme: CardPrefab sabit-tasarım (kökü 160×240, children kenar-anchor'lı → sizeDelta değişirse KAYAR).
        // Bu yüzden sizeDelta'ya HİÇ dokunmayız; kartı SADECE localScale ile büyütürüz. Native boyut prefab'dan otomatik
        // okunur (rt.rect.width). scaleCards=true → localScale = cardWidth / native. Tek ayar: cardWidth/cardHeight.
        [Header("Card scale")]
        public bool scaleCards = false;      // el kartları için TRUE (board/opponent için false → klasik davranış)

        // Overlap'te hangi kart üstte çizilir. El = FALSE → sağdaki üstte (mana sol-üstte okunur kalır).
        // Board = TRUE → soldaki üstte (her birimin SAĞ tarafı: HP + durum ikonları overlap'te görünür kalır).
        [Header("Z-order")]
        public bool reverseZOrder = false;

        // Mobil override: useMobileLayout=TRUE ise iOS/Android'de Awake'te yukarıdaki 4 değer bunlarla değiştirilir
        // (üstteki Layout değerleri = editor/desktop). Değiştirmek yerine üstüne yazdığımız için tüm okuyucular
        // (spacing, CardScaleFor, uçuşlar) otomatik mobil değeri kullanır.
        [Header("Mobile overrides")]
        public bool  useMobileLayout      = false;
        public float mobileCardWidth      = 160f;
        public float mobileCardHeight     = 240f;
        public float mobileNormalSpacing  = 20f;
        public float mobileYOffset        = 0f;

        RectTransform _rt;

        // Uçuş animasyonları için taban ölçek: kartın kendi native genişliğine göre (sizeDelta'ya dokunmadan).
        public float CardScaleFor(RectTransform rt)
            => (scaleCards && rt != null && rt.rect.width > 0f) ? cardWidth / rt.rect.width : 1f;

        // Overlap z-order kuralı tek yer: i = soldan-sağa pozisyon indexi, n = toplam. Yüksek sibling index üstte.
        public int SiblingIndexFor(int i, int n) => reverseZOrder ? n - 1 - i : i;

        void Awake()
        {
            _rt = GetComponent<RectTransform>();

            if (useMobileLayout && Application.isMobilePlatform)
            {
                cardWidth     = mobileCardWidth;
                cardHeight    = mobileCardHeight;
                normalSpacing = mobileNormalSpacing;
                yOffset       = mobileYOffset;
            }
        }

        public Vector2[] CalculatePositions(int n)
        {
            if (n == 0) return new Vector2[0];
            float zoneWidth  = _rt != null ? _rt.rect.width : 1200f;
            float spacing    = CalculateSpacing(n, zoneWidth);
            float totalWidth = cardWidth + (n - 1) * (cardWidth + spacing);
            float startX     = -totalWidth / 2f + cardWidth / 2f;
            var   positions  = new Vector2[n];
            for (int i = 0; i < n; i++)
                positions[i] = new Vector2(startX + i * (cardWidth + spacing), -cardHeight / 2f + yOffset);
            return positions;
        }

        public void ArrangeCards(List<GameObject> cards)
        {
            int n = cards.Count;
            if (n == 0) return;

            float zoneWidth = _rt != null ? _rt.rect.width : 1200f;
            float spacing   = CalculateSpacing(n, zoneWidth);
            float totalWidth = cardWidth + (n - 1) * (cardWidth + spacing);
            float startX    = -totalWidth / 2f + cardWidth / 2f;

            for (int i = 0; i < n; i++)
            {
                var rt = cards[i].GetComponent<RectTransform>();
                if (rt == null) continue;

                if (scaleCards)
                {
                    // sizeDelta'ya DOKUNMA (prefab native kalsın → children yerinde). Sadece localScale ile büyüt.
                    float scale = rt.rect.width > 0f ? cardWidth / rt.rect.width : 1f;
                    var   cv    = cards[i].GetComponent<CardView>();
                    if (cv != null) cv.SetScaleImmediate(scale);            // baseScale + localScale (hover/select buna döner)
                    else            rt.localScale = new Vector3(scale, scale, 1f);
                }
                else
                {
                    rt.sizeDelta  = new Vector2(cardWidth, cardHeight);
                    rt.localScale = Vector3.one;
                }

                rt.anchoredPosition = new Vector2(startX + i * (cardWidth + spacing), -cardHeight / 2f + yOffset);

                // Overlap z-order: reverseZOrder'a göre (el=sağdaki üstte, board=soldaki üstte).
                cards[i].transform.SetSiblingIndex(SiblingIndexFor(i, n));
            }
        }

        float CalculateSpacing(int n, float zoneWidth)
        {
            // Tüm kartlar sığıyorsa normal spacing kullan
            float totalWithNormal = cardWidth + (n - 1) * (cardWidth + normalSpacing);
            if (totalWithNormal <= zoneWidth) return normalSpacing;

            // Sığmıyorsa: zone genişliğine tam sığacak spacing hesapla
            // totalWidth = cardWidth + (n-1) * (cardWidth + spacing) = zoneWidth
            // spacing = (zoneWidth - cardWidth) / (n-1) - cardWidth
            float spacing = (zoneWidth - cardWidth) / (n - 1) - cardWidth;
            return spacing; // negatif olabilir (overlap)
        }
    }
}

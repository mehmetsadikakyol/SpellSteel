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
        public float cardWidth     = 160f;
        public float cardHeight    = 240f;
        public float normalSpacing = 20f;   // az kartta boşluk
        public float yOffset       = 0f;    // dikey offset (board için kullan)

        RectTransform _rt;

        void Awake()
        {
            _rt = GetComponent<RectTransform>();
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

                rt.sizeDelta        = new Vector2(cardWidth, cardHeight);
                rt.anchoredPosition = new Vector2(startX + i * (cardWidth + spacing), -cardHeight / 2f + yOffset);
                rt.localScale       = Vector3.one;

                // SOLDAKİ kart üstte olsun (ters sıra) → her kart sağındaki komşusunun üstüne biner
                cards[i].transform.SetSiblingIndex(n - 1 - i);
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

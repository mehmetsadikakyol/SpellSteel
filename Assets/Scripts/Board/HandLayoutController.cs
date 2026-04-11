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
        public float cardWidth       = 220f;
        public float cardHeight      = 310f;
        public float maxTotalWidth   = 1400f; // PlayerHand zone genişliği
        public float minSpacing      = -80f;  // maksimum overlap
        public float normalSpacing   = 20f;   // az kartta boşluk

        public void ArrangeCards(List<GameObject> cards)
        {
            int n = cards.Count;
            if (n == 0) return;

            // Toplam genişliği hesapla
            float spacing   = CalculateSpacing(n);
            float totalWidth = cardWidth + (n - 1) * (cardWidth + spacing);
            float startX    = -totalWidth / 2f + cardWidth / 2f;

            for (int i = 0; i < n; i++)
            {
                var rt = cards[i].GetComponent<RectTransform>();
                if (rt == null) continue;

                rt.sizeDelta        = new Vector2(cardWidth, cardHeight);
                rt.anchoredPosition = new Vector2(startX + i * (cardWidth + spacing), 0);
                rt.localScale       = Vector3.one;

                // Hover için z-order — seçili kart üste çıksın
                cards[i].transform.SetSiblingIndex(i);
            }
        }

        float CalculateSpacing(int n)
        {
            if (n <= 5) return normalSpacing;

            // n=5'ten n=10'a doğru spacing lineer azalır
            float t = Mathf.Clamp01((n - 5) / 5f);
            return Mathf.Lerp(normalSpacing, minSpacing, t);
        }
    }
}

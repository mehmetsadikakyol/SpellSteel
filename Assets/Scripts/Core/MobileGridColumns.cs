using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace ForgeOfMagic.Core
{
    // Mobilde (Android/iOS) bir GridLayoutGroup'un SÜTUN sayısını + cell boyutunu değiştirir. Ör. desktop 3 sütun,
    // mobil 2 sütun → kartlar satıra sığacak şekilde BÜYÜR (üst üste binmez). Desktop/WebGL/editörde HİÇ etkisi yok.
    //
    // NEDEN localScale değil: GridLayoutGroup hücreleri cellSize'a göre dizer, çocuk localScale'ini YOK SAYAR →
    // kartı scale etmek hücreyi büyütmez, kartlar taşar/biner. Bunun yerine cellSize'ı büyütürüz; kart hücreyi
    // doldurduğu için (grid child boyutunu kontrol eder) kart da büyür.
    //
    // Cell genişliği = (içerik genişliği - padding - spacing) / sütun; yükseklik desktop cell'in en-boy oranıyla korunur.
    // Kullanım: deck-builder CollectionScroll'ün GridLayoutGroup'una ekle, Mobile Columns = 2. Kart prefabından
    // MobileUIScaler'ı KALDIR (grid item'da scale gereksiz + bindirir).
    [RequireComponent(typeof(GridLayoutGroup))]
    [DisallowMultipleComponent]
    public class MobileGridColumns : MonoBehaviour
    {
        [Tooltip("Mobilde satır başına kart sayısı (desktop grid'in constraintCount'unu ezmez, yalnız mobilde).")]
        [Min(1)] public int mobileColumns = 2;

        IEnumerator Start()
        {
            // İlk layout otursun ki içerik genişliği (rect.width) doğru okunsun.
            yield return null;
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            var grid = GetComponent<GridLayoutGroup>();
            if (grid == null) yield break;
            Canvas.ForceUpdateCanvases();
            var   rt     = (RectTransform)transform;
            float aspect = grid.cellSize.y / Mathf.Max(1f, grid.cellSize.x);   // desktop kart en-boy oranını koru
            float avail  = rt.rect.width - grid.padding.left - grid.padding.right - grid.spacing.x * (mobileColumns - 1);
            if (avail <= 0f) yield break;   // genişlik henüz geçersizse dokunma (güvenli)
            float cellW  = avail / mobileColumns;
            grid.constraint      = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = mobileColumns;
            grid.cellSize        = new Vector2(cellW, cellW * aspect);
#endif
        }
    }
}

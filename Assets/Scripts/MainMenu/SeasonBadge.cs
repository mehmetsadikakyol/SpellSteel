using UnityEngine;
using TMPro;
using ForgeOfMagic.Core;
using ForgeOfMagic.Network;

namespace ForgeOfMagic.MainMenu
{
    // Ana menüdeki season butonunun köşesinde TikTok-stili bildirim rozeti: ALINABİLİR (unlocked + alınmamış) ödül sayısı.
    // Sıfırsa gizli. Ana menü her göründüğünde (OnEnable) otomatik güncellenir — season panelini kapatıp menüye
    // dönünce de (ShowMainMenu → mainMenuPanel aktif → OnEnable) taze sayı gösterir.
    //
    // Kur: bu bileşeni season butonuna ekle. Butonun köşesine kırmızı yuvarlak rozet (Image) + içine sayı (TMP) koy;
    // badgeRoot = kırmızı yuvarlak kök, countText = sayı. Sayı 0 olunca badgeRoot kapatılır.
    public class SeasonBadge : MonoBehaviour
    {
        [Tooltip("Kırmızı yuvarlak rozet kökü (sayı sıfırsa kapatılır).")]
        public GameObject badgeRoot;
        [Tooltip("Rozet içindeki sayı (TMP).")]
        public TMP_Text   countText;

        string Token => PlayerSession.Instance?.Token;

        void OnEnable() => Refresh();

        public void Refresh()
        {
            if (badgeRoot) badgeRoot.SetActive(false);   // veri gelene kadar gizli (yanıp sönmesin)
            if (string.IsNullOrEmpty(Token)) return;
            ApiClient.Instance?.GetSeason(Token, s =>
            {
                int count = 0;
                if (s != null && s.milestones != null)
                    foreach (var m in s.milestones)
                        if (m.unlocked && !m.claimed && m.reward != null) count++;
                Show(count);
            }, _ => { /* hata → rozet gizli kalsın */ });
        }

        void Show(int count)
        {
            if (badgeRoot) badgeRoot.SetActive(count > 0);
            if (countText) countText.text = count > 99 ? "99+" : count.ToString();
        }
    }
}

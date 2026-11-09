using UnityEngine;

namespace ForgeOfMagic.Core
{
    // Oyun-içi davranış tercihleri (ekran/ses değil). PlayerPrefs'e kaydedilir; Settings menüsü buradan okur/yazar.
    public static class GameplaySettings
    {
        const string AUTO_END_TURN_KEY = "auto_end_turn";

        // Oynayacak hamle kalmayınca turu 3-2-1 geri sayımıyla otomatik bitir. VARSAYILAN KAPALI
        // (bazı oyuncular geri sayımı "çıkış" sanıp karışıyordu). Açıkken eski davranış birebir çalışır.
        public static bool AutoEndTurn
        {
            get => PlayerPrefs.GetInt(AUTO_END_TURN_KEY, 0) == 1;
            set { PlayerPrefs.SetInt(AUTO_END_TURN_KEY, value ? 1 : 0); PlayerPrefs.Save(); }
        }
    }
}

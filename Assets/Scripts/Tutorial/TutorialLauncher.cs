using UnityEngine;
using UnityEngine.SceneManagement;
using ForgeOfMagic.Core;

namespace ForgeOfMagic.Tutorial
{
    // Tutorial'ı başlatır. İki yol: (1) OTO-tetik — yeni oyuncu Play'e basınca (BattleMenuManager.OnEnable → ShouldAutoLaunch),
    // (2) manuel buton (dev; gizli). Launch() → TutorialMode açıp GameScene'i yükler; GameScene'deki TutorialDirector otomatik başlatır.
    public class TutorialLauncher : MonoBehaviour
    {
        public string gameSceneName = "GameScene";

        // Bu CİHAZDA tutorial daha önce açıldı mı — LOCAL (PlayerPrefs, DB değil). Guest'in her seferinde oynamasını da önler.
        const string SeenKey = "tutorial_seen";
        public static bool AutoLaunched => PlayerPrefs.GetInt(SeenKey, 0) == 1;

        // Oto-tetik koşulu: bu cihazda hiç açılmamış + oyuncu hiç maç oynamamış.
        // Guest (IsLoggedIn=false) → games_played hep 0, sadece local flag tekrarı önler. Logged-in → GetMe değeri gelmiş olmalı.
        public static bool ShouldAutoLaunch()
        {
            if (AutoLaunched) return false;
            var s = PlayerSession.Instance;
            if (s == null) return false;
            if (!s.IsLoggedIn) return true;             // guest → hiç maç oynamaz (0); local flag tekrarı engeller
            if (!s.GamesPlayedKnown) return false;      // logged-in ama veri gelmedi → tetikleme (false-positive önle)
            return s.GamesPlayed == 0;
        }

        // markSeen=true → "açıldı" flag'ini yaz (oto-tetik yolu; 2. Play'de tekrar açılmasın). Manuel/dev replay: false.
        public static void LaunchTutorial(bool markSeen, string sceneName = "GameScene")
        {
            if (ForgeOfMagic.Network.NetworkGameManager.IsActive)
                ForgeOfMagic.Network.NetworkGameManager.Instance?.Disconnect();
            if (markSeen) { PlayerPrefs.SetInt(SeenKey, 1); PlayerPrefs.Save(); }
            GameManager.TutorialMode = true;
            SceneManager.LoadScene(sceneName);
        }

        // Manuel buton (dev; gizli) — replay için flag YAZMAZ.
        public void Launch() => LaunchTutorial(markSeen: false, sceneName: gameSceneName);
    }
}

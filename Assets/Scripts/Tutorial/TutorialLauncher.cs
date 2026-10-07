using UnityEngine;
using UnityEngine.SceneManagement;
using ForgeOfMagic.Core;

namespace ForgeOfMagic.Tutorial
{
    // Ana menüdeki "How to Play / Tutorial" butonuna bağlanır. Launch() → TutorialMode açıp GameScene'i yükler.
    // GameScene'deki TutorialDirector (autoStartIfTutorialMode) otomatik başlatır (sabit deste + pasif rakip, server yok).
    public class TutorialLauncher : MonoBehaviour
    {
        public string gameSceneName = "GameScene";

        public void Launch()
        {
            // Client-only: ağ oturumu varsa kapat (tutorial yerel motorla çalışır).
            if (ForgeOfMagic.Network.NetworkGameManager.IsActive)
                ForgeOfMagic.Network.NetworkGameManager.Instance?.Disconnect();
            GameManager.TutorialMode = true;
            SceneManager.LoadScene(gameSceneName);
        }
    }
}

using UnityEngine;
using UnityEngine.SceneManagement;
using ForgeOfMagic.Core;
using ForgeOfMagic.Network;

namespace ForgeOfMagic.MainMenu
{
    public class MainMenuManager : MonoBehaviour
    {
        [Header("Panels")]
        public GameObject authPanel;
        public GameObject mainMenuPanel;
        public GameObject loadingPanel;

        void Start()
        {
            authPanel?.SetActive(false);
            mainMenuPanel?.SetActive(false);
            loadingPanel?.SetActive(true);

            var session = PlayerSession.Instance;
            if (session == null || !session.IsLoggedIn)
            {
                ShowAuthPanel();
                return;
            }

            // Token var — sunucuda doğrula
            ApiClient.Instance.GetMe(session.Token,
                onSuccess: _ => ShowMainMenu(),
                onError:   _ => ShowAuthPanel()   // token geçersiz
            );
        }

        public void ShowAuthPanel()
        {
            loadingPanel?.SetActive(false);
            authPanel?.SetActive(true);
            mainMenuPanel?.SetActive(false);
        }

        public void ShowMainMenu()
        {
            loadingPanel?.SetActive(false);
            authPanel?.SetActive(false);
            mainMenuPanel?.SetActive(true);
        }

        // ── Main Menu Buton Aksiyonları ───────────────────

        public void OnBattleClicked()
        {
            SceneManager.LoadScene("GameScene");
        }

        public void OnMarketClicked()
        {
            // TODO: Market sahnesi
        }

        public void OnDecksClicked()
        {
            // TODO: Deck builder sahnesi
        }

        public void OnCreditsClicked()
        {
            // TODO: Credits paneli
        }

        public void OnSettingsClicked()
        {
            // TODO: Settings paneli
        }

        public void OnLogoutClicked()
        {
            PlayerSession.Instance?.Logout();
            ShowAuthPanel();
        }
    }
}

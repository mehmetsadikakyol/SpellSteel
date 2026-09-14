using UnityEngine;

namespace ForgeOfMagic.MainMenu
{
    // Info paneli: Settings panelinden açılır, "Back" ile Settings'e döner (panel geçişi MainMenuManager'da:
    // OpenInfoPanel / CloseInfoPanel). Bu script sadece 4 web-linkini açar (Application.OpenURL).
    //
    // KURULUM: Info paneline bu script'i ekle. Button'lar oluştur, onClick → ilgili metod:
    //   Civilizations → OpenCivilizations, Skills → OpenSkills, Cards → OpenCards, Credits → OpenCredits,
    //   Delete Account → OpenDeleteAccount (Apple 5.1.1(v): hesap silmeye uygulama içinden erişim).
    //   "Back" düğmesini MainMenuManager.CloseInfoPanel'e bağla.
    public class InfoPanelView : MonoBehaviour
    {
        [Tooltip("Web sitesi kök adresi (sonda / OLMADAN).")]
        public string baseUrl = "https://www.spellsteel.com";

        [Tooltip("Uygulama içi hesap silme onay paneli (Apple 5.1.1(v)). Delete Account bunu açar; JWT ile her hesap tipinde çalışır.")]
        public DeleteAccountPanelView deleteAccountPanel;

        public void OpenCivilizations() => Open("/races");
        public void OpenSkills()        => Open("/keywords");
        public void OpenCards()         => Open("/cards");
        public void OpenCredits()       => Open("/credits");
        // Uygulama içi silme paneli (in-app, JWT). Panel bağlı değilse son çare web sayfasına düşer (buton ölü kalmasın).
        public void OpenDeleteAccount()
        {
            if (deleteAccountPanel != null) deleteAccountPanel.Open();
            else Open("/delete-account.html");
        }

        void Open(string path) => Application.OpenURL(baseUrl + path);
    }
}

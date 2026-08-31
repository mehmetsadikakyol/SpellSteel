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

        public void OpenCivilizations() => Open("/races");
        public void OpenSkills()        => Open("/keywords");
        public void OpenCards()         => Open("/cards");
        public void OpenCredits()       => Open("/credits");
        public void OpenDeleteAccount() => Open("/delete-account.html");   // self-servis kalıcı hesap silme sayfası

        void Open(string path) => Application.OpenURL(baseUrl + path);
    }
}

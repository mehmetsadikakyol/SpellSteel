using UnityEngine;

namespace ForgeOfMagic.MainMenu
{
    // Info paneli: Settings panelinden açılır, "Back" ile Settings'e döner (panel geçişi MainMenuManager'da:
    // OpenInfoPanel / CloseInfoPanel). Bu script sadece 4 web-linkini açar (Application.OpenURL).
    //
    // KURULUM: Info paneline bu script'i ekle. 4 Button oluştur, onClick → ilgili metod:
    //   Civilizations → OpenCivilizations, Skills → OpenSkills, Cards → OpenCards, Credits → OpenCredits.
    //   "Back" düğmesini MainMenuManager.CloseInfoPanel'e bağla.
    public class InfoPanelView : MonoBehaviour
    {
        [Tooltip("Web sitesi kök adresi (sonda / OLMADAN).")]
        public string baseUrl = "https://www.spellsteel.com";

        public void OpenCivilizations() => Open("/races");
        public void OpenSkills()        => Open("/keywords");
        public void OpenCards()         => Open("/cards");
        public void OpenCredits()       => Open("/credits");

        void Open(string path) => Application.OpenURL(baseUrl + path);
    }
}

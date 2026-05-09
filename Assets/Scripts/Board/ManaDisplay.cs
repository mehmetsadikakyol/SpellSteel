using UnityEngine;
using TMPro;

namespace ForgeOfMagic.Board
{
    public class ManaDisplay : MonoBehaviour
    {
        public TextMeshProUGUI manaText;

        public void Refresh(int current, int max)
        {
            if (manaText) manaText.text = $"{current}/{max}";
        }
    }
}

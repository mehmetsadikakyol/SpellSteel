using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace ForgeOfMagic.Board
{
    public class ManaDisplay : MonoBehaviour
    {
        public TextMeshProUGUI        manaText;
        public SaberSimpleController  saber;

        public void Refresh(int current, int max)
        {
            if (manaText) manaText.text = $"{current}/{max}";
            saber?.SetActive(current > 0);
        }
    }
}

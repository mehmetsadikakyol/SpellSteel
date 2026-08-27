using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;

namespace ForgeOfMagic.MainMenu
{
    // Profil panelindeki tek bir rozet öğesi (prefab). ProfilePanelView her kazanılan rozet için bir kopya yaratır.
    // TIKLANINCA seçilir (ProfilePanelView tooltip'i açar + rozeti büyütür). Hover yok.
    public class BadgeItemView : MonoBehaviour, IPointerClickHandler
    {
        public Image           icon;    // rozet görseli
        public TextMeshProUGUI label;   // rozet adı (opsiyonel)

        [HideInInspector] public string description;   // tıklanınca gösterilecek açıklama (ProfilePanelView setler)
        [HideInInspector] public Action<BadgeItemView> onClick;

        public void Set(Sprite sprite, string text)
        {
            if (icon)  icon.sprite = sprite;
            if (label) label.text  = text ?? "";
        }

        public void OnPointerClick(PointerEventData e) => onClick?.Invoke(this);
    }
}

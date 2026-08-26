using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;

namespace ForgeOfMagic.MainMenu
{
    // Profil panelindeki tek bir rozet öğesi (prefab). ProfilePanelView her kazanılan rozet için bir kopya yaratır.
    // Üzerine gelince açıklamasını gösterir (paylaşımlı tooltip → onHover/onExit ile ProfilePanelView yönetir).
    public class BadgeItemView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public Image           icon;    // rozet görseli
        public TextMeshProUGUI label;   // rozet adı (opsiyonel)

        [HideInInspector] public string description;   // hover'da gösterilecek açıklama (ProfilePanelView setler)
        [HideInInspector] public Action<BadgeItemView> onHover;
        [HideInInspector] public Action onExit;

        public void Set(Sprite sprite, string text)
        {
            if (icon)  icon.sprite = sprite;
            if (label) label.text  = text ?? "";
        }

        public void OnPointerEnter(PointerEventData e) => onHover?.Invoke(this);
        public void OnPointerExit(PointerEventData e)  => onExit?.Invoke();
    }
}

using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using ForgeOfMagic.Cards;
using ForgeOfMagic.Network;

namespace ForgeOfMagic.Board
{
    public class HeroView : MonoBehaviour
    {
        [Header("UI")]
        public TextMeshProUGUI       nameText;
        public TextMeshProUGUI       healthText;
        public TextMeshProUGUI       armorText;
        public Image                 portrait;       // mask container
        public Image                 portraitImage;  // gerçek görsel (Portrait'in child'ı)
        public Button                heroButton;
        public DamageBadgeController damageBadge;
        public DamageBadgeController healBadge;

        [Header("Hero Power")]
        public Button            heroPowerButton;
        public TextMeshProUGUI   heroPowerNameText;
        public GameObject        heroPowerTooltipPanel;
        public TextMeshProUGUI   heroPowerDescText;

        string                _lastImageUrl;
        SaberGlowController   _saberGlow;
        SaberSimpleController _saberSimple;
        float                 _nameTextOriginalSize;

        void Awake()
        {
            _saberGlow            = GetComponent<SaberGlowController>();
            _saberSimple          = GetComponent<SaberSimpleController>();
            _nameTextOriginalSize = nameText != null ? nameText.fontSize : 24f;
        }

        public void Refresh(HeroData hero, int health, int armor)
        {
            if (nameText)
            {
                nameText.text             = hero?.name ?? "—";
                nameText.enableAutoSizing = true;
                nameText.fontSizeMax      = _nameTextOriginalSize;
                nameText.fontSizeMin      = 6f;
            }
            if (healthText) healthText.text = health.ToString();

            if (armorText)
            {
                armorText.gameObject.SetActive(armor > 0);
                armorText.text = armor.ToString();
            }

            // Görseli yalnızca URL değişince yükle
            var targetImage = portraitImage != null ? portraitImage : portrait;
            if (targetImage != null && hero?.image_url != _lastImageUrl)
            {
                _lastImageUrl = hero?.image_url;
                if (!string.IsNullOrEmpty(hero?.image_url))
                    ImageLoader.Instance?.LoadImage(hero.image_url, targetImage);
            }
        }

        public void ShowDamage(int amount)
        {
            if (damageBadge == null || amount <= 0) return;
            damageBadge.gameObject.SetActive(true);
            damageBadge.StopAllCoroutines();
            damageBadge.StartCoroutine(damageBadge.Show(amount));
        }

        public void ShowHeal(int amount)
        {
            if (healBadge == null || amount <= 0) return;
            healBadge.gameObject.SetActive(true);
            healBadge.StopAllCoroutines();
            healBadge.StartCoroutine(healBadge.ShowHeal(amount));
        }

        public void SetAttackTarget(bool isTarget)
        {
            if (heroButton)
                heroButton.targetGraphic.color = isTarget
                    ? new Color(1f, 0.2f, 0.2f)
                    : Color.white;
        }

        // Friendly spell hedefi: saber glow
        public void SetFriendlySpellTarget(bool isTarget)
        {
            if (_saberSimple != null)
            {
                if (isTarget) _saberSimple.ApplyReadyToAttackPreset();
                _saberSimple.SetActive(isTarget);
            }
            else if (_saberGlow != null)
            {
                if (isTarget) _saberGlow.SetPreset(SaberPreset.Neon);
                _saberGlow.SetActive(isTarget);
            }
        }

        bool _heroPowerBindingDone = false;

        public void SetupHeroPower(HeroPower hp, bool interactable)
        {
            if (heroPowerNameText)  heroPowerNameText.text  = hp?.name        ?? "";
            if (heroPowerDescText)  heroPowerDescText.text  = hp?.description ?? "";
            if (heroPowerTooltipPanel) heroPowerTooltipPanel.SetActive(false);

            if (heroPowerButton != null)
            {
                heroPowerButton.interactable = interactable;

                // Hover binding sadece bir kez yapılır
                if (!_heroPowerBindingDone)
                {
                    _heroPowerBindingDone = true;
                    var trigger = heroPowerButton.GetComponent<EventTrigger>()
                                  ?? heroPowerButton.gameObject.AddComponent<EventTrigger>();
                    trigger.triggers.Clear();

                    var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
                    enter.callback.AddListener(_ => { if (heroPowerTooltipPanel) heroPowerTooltipPanel.SetActive(true); });
                    trigger.triggers.Add(enter);

                    var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
                    exit.callback.AddListener(_ => { if (heroPowerTooltipPanel) heroPowerTooltipPanel.SetActive(false); });
                    trigger.triggers.Add(exit);
                }
            }
        }

        // BoardController her tur başında interactability'yi günceller
        public void SetHeroPowerInteractable(bool interactable)
        {
            if (heroPowerButton) heroPowerButton.interactable = interactable;
        }

        public void SetGlowActive(bool active, SaberPreset preset = SaberPreset.Burning)
        {
            if (_saberSimple != null)
            {
                if (active) _saberSimple.ApplyHeroAttackablePreset();
                _saberSimple.SetActive(active);
                return;
            }
            if (_saberGlow == null) return;
            if (active) _saberGlow.SetPreset(preset);
            _saberGlow.SetActive(active);
        }
    }
}

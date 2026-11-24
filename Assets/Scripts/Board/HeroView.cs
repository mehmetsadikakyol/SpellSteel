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
        public HeroVideoController   heroVideo;      // atanmışsa portre (statik/video) buna devredilir
        public Button                heroButton;
        public DamageBadgeController damageBadge;
        public DamageBadgeController healBadge;

        [Header("Hero Power")]
        public Button                 heroPowerButton;
        public Image                  heroPowerButtonImage;
        public SaberSimpleController  heroPowerSaber;
        public TextMeshProUGUI        heroPowerNameText;
        public GameObject             heroPowerTooltipPanel;
        public TextMeshProUGUI        heroPowerDescText;

        [Header("Hero Power Sprites")]
        public Sprite heroPowerSprite_human_001;
        public Sprite heroPowerSprite_undead_001;
        public Sprite heroPowerSprite_order_001;
        public Sprite heroPowerSprite_chaos_001;
        public Sprite heroPowerSprite_nature_001;
        public Sprite heroPowerSprite_inferno_001;

        string                _lastImageUrl;
        string                _lastHeroId;
        string                _lastVideoHeroId;
        SaberGlowController   _saberGlow;
        SaberSimpleController _saberSimple;
        float                 _nameTextOriginalSize;

        void Awake()
        {
            _saberGlow            = GetComponent<SaberGlowController>();
            _saberSimple          = GetComponent<SaberSimpleController>();
            _nameTextOriginalSize = nameText != null ? nameText.fontSize : 24f;

        }

        public void Refresh(HeroData hero, int health, int armor, string overrideName = null)
        {
            // İsmi SADECE açıkça verildiğinde değiştir. Animasyon/HP güncelleme yollarındaki
            // pek çok Refresh çağrısı name parametresini geçmiyor (overrideName=null); o durumda
            // mevcut ismi koru — yoksa username yerine arada sırada hero sınıf adına düşüyordu.
            if (nameText && overrideName != null)
            {
                nameText.text             = overrideName;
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

            // Hero power sprite — hero değişince bir kez güncelle
            if (hero?.id != _lastHeroId && heroPowerButtonImage != null)
            {
                _lastHeroId = hero?.id;
                var sprite = hero?.id switch
                {
                    "hero_human_001"   => heroPowerSprite_human_001,
                    "hero_undead_001"  => heroPowerSprite_undead_001,
                    "hero_tower_001"   => heroPowerSprite_order_001,   // id tower oldu; sprite field adı korundu (inspector ref)
                    "hero_chaos_001"   => heroPowerSprite_chaos_001,
                    "hero_nature_001"  => heroPowerSprite_nature_001,
                    "hero_inferno_001" => heroPowerSprite_inferno_001,
                    _                  => null,
                };
                if (sprite != null) heroPowerButtonImage.sprite = sprite;
            }

            // Portre — controller atanmışsa ona devret (statik/video); yoksa eski davranış (local sprite → network).
            if (heroVideo != null)
            {
                if (hero != null && hero.id != _lastVideoHeroId)
                {
                    _lastVideoHeroId = hero.id;
                    heroVideo.ApplyHeroId(hero.id);
                }
            }
            else
            {
                var targetImage = portraitImage != null ? portraitImage : portrait;
                if (targetImage != null && hero != null)
                {
                    var localSprite = ForgeOfMagic.Core.HeroSpriteLibrary.ForHeroId(hero.id);
                    if (localSprite != null)
                    {
                        if (targetImage.sprite != localSprite) targetImage.sprite = localSprite;
                        _lastImageUrl = hero.image_url;   // network yüklemeyi atla
                    }
                    else if (hero.image_url != _lastImageUrl)   // local yoksa network fallback
                    {
                        _lastImageUrl = hero.image_url;
                        if (!string.IsNullOrEmpty(hero.image_url))
                            ImageLoader.Instance?.LoadImage(hero.image_url, targetImage);
                    }
                }
            }
        }

        // Spell hasar VFX'inin spawn olacağı gerçek anchor (portre merkezi)
        public RectTransform VfxAnchor
        {
            get { var img = portraitImage != null ? portraitImage : portrait; return img != null ? img.rectTransform : null; }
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

        // Maç sonu: kazanan victory, kaybeden defeat videosu oynatır (heroVideo atanmışsa; statik modda no-op).
        public void PlayResult(bool won)
        {
            if (won) heroVideo?.PlayVictory();
            else     heroVideo?.PlayDefeat();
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
                if (BlockFlashSaberOff(_saberSimple, isTarget)) return;  // flash sürerken kesme
                if (isTarget) _saberSimple.ApplyReadyToAttackPreset();
                _saberSimple.SetActive(isTarget);
            }
            else if (_saberGlow != null)
            {
                if (isTarget) _saberGlow.SetPreset(SaberPreset.Neon);
                _saberGlow.SetActive(isTarget);
            }
        }

        bool      _heroPowerBindingDone = false;
        Transform _tooltipOriginalParent;
        Vector3   _tooltipOriginalPosition;

        public void SetupHeroPower(HeroPower hp, bool interactable)
        {
            if (heroPowerNameText)     heroPowerNameText.text  = ForgeOfMagic.Core.Loc.T(hp?.name        ?? "");
            if (heroPowerDescText)     heroPowerDescText.text  = ForgeOfMagic.Core.Loc.T(hp?.description ?? "");
            if (heroPowerTooltipPanel) heroPowerTooltipPanel.SetActive(false);

            if (heroPowerButton != null)
            {
                // Disabled'da transparan olmasın — tüm state'lerde full opak
                var colors          = heroPowerButton.colors;
                colors.disabledColor = new Color(1f, 1f, 1f, 1f);
                heroPowerButton.colors = colors;

heroPowerButton.interactable = interactable;
                SetHeroPowerSaber(interactable);

                // Hover binding sadece bir kez yapılır
                if (!_heroPowerBindingDone)
                {
                    _heroPowerBindingDone = true;

                    var trigger = heroPowerButton.GetComponent<EventTrigger>()
                                  ?? heroPowerButton.gameObject.AddComponent<EventTrigger>();
                    trigger.triggers.Clear();

                    var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
                    enter.callback.AddListener(_ => ShowTooltip());
                    trigger.triggers.Add(enter);

                    var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
                    exit.callback.AddListener(_ => HideTooltip());
                    trigger.triggers.Add(exit);
                }
            }
        }

        void ShowTooltip()
        {
            if (heroPowerTooltipPanel == null) return;
            var rootCanvas = FindObjectOfType<Canvas>();
            if (rootCanvas != null && _tooltipOriginalParent == null)
            {
                _tooltipOriginalParent   = heroPowerTooltipPanel.transform.parent;
                _tooltipOriginalPosition = heroPowerTooltipPanel.transform.position;
                heroPowerTooltipPanel.transform.SetParent(rootCanvas.transform, true);
                heroPowerTooltipPanel.transform.SetAsLastSibling();
            }
            heroPowerTooltipPanel.SetActive(true);
        }

        void HideTooltip()
        {
            if (heroPowerTooltipPanel == null) return;
            heroPowerTooltipPanel.SetActive(false);
            if (_tooltipOriginalParent != null)
            {
                heroPowerTooltipPanel.transform.SetParent(_tooltipOriginalParent, true);
                heroPowerTooltipPanel.transform.position = _tooltipOriginalPosition;
                _tooltipOriginalParent = null;
            }
        }

        // BoardController her tur başında interactability'yi günceller
        public void SetHeroPowerInteractable(bool interactable)
        {
            if (heroPowerButton) heroPowerButton.interactable = interactable;
            SetHeroPowerSaber(interactable);
        }

        void SetHeroPowerSaber(bool active)
        {
            if (BlockFlashSaberOff(heroPowerSaber, active)) return;  // flash sürerken kesme
            if (heroPowerSaber == null) return;
            heroPowerSaber.SetActive(active);
        }

        public void SetGlowActive(bool active, SaberPreset preset = SaberPreset.Burning)
        {
            if (_saberSimple != null)
            {
                if (BlockFlashSaberOff(_saberSimple, active)) return;  // flash sürerken kesme
                if (active) _saberSimple.ApplyHeroAttackablePreset();
                _saberSimple.SetActive(active);
                return;
            }
            if (_saberGlow == null) return;
            if (active) _saberGlow.SetPreset(preset);
            _saberGlow.SetActive(active);
        }

        bool _heroArtFlashing;                 // hero-art flash animasyonu sürüyor mu
        SaberSimpleController _flashingSaber;  // flash'ın kullandığı saber (_saberSimple ?? heroPowerSaber)

        // Flash sürerken, flash'ın kullandığı saber'ı kapatmaya çalışan çağrıları engelle —
        // yoksa UpdateGlows (SetFriendlySpellTarget/SetHeroPowerSaber) glow'u yarıda keser.
        // (Network modda server Refresh'i flash sürerken geldiği için editörde değil sunucuda kesiliyordu.)
        bool BlockFlashSaberOff(SaberSimpleController s, bool turningOn)
            => _heroArtFlashing && !turningOn && _flashingSaber != null && _flashingSaber == s;

        public void FlashGlow(SaberPreset preset, float duration = 1.0f)
        {
            StartCoroutine(DelayedFlashGlow(preset, duration));
        }

        System.Collections.IEnumerator DelayedFlashGlow(SaberPreset preset, float duration)
        {
            _flashingSaber   = _saberSimple ?? heroPowerSaber;
            _heroArtFlashing = true;
            yield return null; // UpdateGlows geçsin
            yield return null; // bir frame daha bekle
            yield return StartCoroutine(FlashGlowRoutine(preset, duration));
            _heroArtFlashing = false;
            _flashingSaber   = null;
        }

        System.Collections.IEnumerator FlashGlowRoutine(SaberPreset preset, float duration)
        {
            var img = portraitImage ?? portrait;
            if (img == null) yield break;
            Color tint = preset switch
            {
                SaberPreset.SpellDamage => new Color(1f, 0.310f, 0.275f),
                SaberPreset.SpellBuff   => new Color(0.275f, 0.878f, 1f),
                SaberPreset.SpellDebuff => new Color(1f, 0.310f, 0.275f),
                SaberPreset.SpellRegen  => new Color(0.553f, 1f, 0.275f),
                _                       => Color.white,
            };
            Color original = Color.white;

            // Guard ile aynı saber'ı kullan (DelayedFlashGlow'da set edildi: _saberSimple ?? heroPowerSaber)
            var saber = _flashingSaber ?? _saberSimple ?? heroPowerSaber;
            if (saber != null)
            {
                switch (preset)
                {
                    case SaberPreset.SpellDamage: saber.ApplySpellDamagePreset(); break;
                    case SaberPreset.SpellBuff:   saber.ApplySpellBuffPreset();   break;
                    case SaberPreset.SpellDebuff: saber.ApplySpellDebuffPreset(); break;
                    case SaberPreset.SpellRegen:  saber.ApplySpellRegenPreset();  break;
                }
                saber.SetActive(true);
            }

            float elapsed = 0f;
            while (elapsed < duration)
            {
                float factor = Mathf.Sin((elapsed / duration) * Mathf.PI);
                img.color = Color.Lerp(original, tint, factor);
                if (saber != null) saber.glowAlpha = factor;
                elapsed += Time.deltaTime;
                yield return null;
            }
            img.color = original;
            if (saber != null) { saber.SetActive(false); saber.glowAlpha = 1f; }
        }
    }
}

using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using ForgeOfMagic.Cards;
using ForgeOfMagic.Core;
using ForgeOfMagic.Network;

namespace ForgeOfMagic.Board
{
    [System.Serializable]
    public struct AbilityIconEntry
    {
        public string type;   // "shadow" | "guard" | "aegis" | "dirge" | "frenzy" | "rush" | "warcry"
        public Sprite icon;
    }

    public class MinionView : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        [Header("UI")]
        public TextMeshProUGUI      attackText;
        public TextMeshProUGUI      healthText;
        public Image                artImage;
        public Image                minionFrame;
        public Sprite               opponentFrameSprite;
        public Image                divineShieldGlow;
        public Image                tauntBorder;
        public Button               minionButton;
        public DamageBadgeController damageBadge;
        public DamageBadgeController healBadge;
        public DamageBadgeController statBadge;
        public GameObject           minionFrameShadow;

        [Header("Sleep")]
        public TMP_FontAsset sleepFont;

        [Header("Ability Tooltip")]
        [Tooltip("Keyword tooltip yazı fontu (TMP FontAsset, ör. Inter_24pt-Medium SDF). Boşsa TMP default.")]
        public TMP_FontAsset tooltipFont;

        [Header("Rarity Crystal")]
        public Image  rarityGem;
        public Sprite commonGem;
        public Sprite rareGem;
        public Sprite epicGem;
        public Sprite legendaryGem;
        public Sprite mythicGem;

        [Header("Rarity Gem Glow (opsiyonel — additive)")]
        public Image  rarityGemGlow;   // gem'in ARKASINA additive-blend glow; Image'e additive material ata
        public Sprite commonGemGlow;
        public Sprite rareGemGlow;
        public Sprite epicGemGlow;
        public Sprite legendaryGemGlow;
        public Sprite mythicGemGlow;

        [Header("Ability Icons")]
        public AbilityIconEntry[] abilityIcons;
        public float   abilityIconSize    = 18f;
        public Sprite  tooltipBackground;
        public float   abilityIconSpacing = 2f;
        public Vector2 abilityIconOffset  = new Vector2(-2f, -2f);
        public float   abilityIconTapPadding = 14f;   // sadece mobil: dokunma alanını her yönde bu kadar px büyütür (görsel aynı kalır)

        BoardMinion           _minion;
        bool                  _isOpponent;
        SaberGlowController   _saberGlow;
        SaberSimpleController _saberSimple;
        int                   _originalSiblingIndex;
        Vector3               _originalLocalPos;
        public Vector3        OriginalLocalPos => _originalLocalPos;
        bool                  _isSelected;
        Canvas                _overrideCanvas;
        GraphicRaycaster      _overrideRaycaster;
        Coroutine             _longPressCoroutine;
        Coroutine             _scaleCoroutine;
        GameObject            _cardPreview;
        bool                  _suppressNextClick;
        bool                  _flashing;  // FlashGlow sürerken UpdateGlows saber'e dokunmasın (preset/aç-kapa)

        // Aynı anda yalnızca bir preview açık olabilir — başkası açarsa eskisi kapanır
        static MinionView     _activePreviewOwner;

        int _shadowSpawnHealth = -1; // HP at the moment shadow was played; -1 = not set

        public string MinionId        => _minion?.InstanceId;
        public string RarityStr       => _minion?.Card?.rarity;   // raw string; 'Rarity' enum tipiyle çakışmasın diye Str
        public BoardMinion GetMinion() => _minion;
        public void ClearAegisVisual() { if (divineShieldGlow) divineShieldGlow.gameObject.SetActive(false); }
        public int    Attack          => _minion?.Attack ?? 0;
        public bool   IsOpponentShadow => _isOpponent && (_minion?.Shadow == true);
        public bool   CanAttack       => _minion != null && !_minion.HasAttacked && !_minion.IsFrozen && _minion.Attack > 0;
        public int    ShadowSpawnHealth => _shadowSpawnHealth;

        void Awake()
        {
            _saberGlow   = GetComponent<SaberGlowController>();
            _saberSimple = GetComponent<SaberSimpleController>();
        }

        static readonly Color ColDefault = Color.white;
        static readonly Color ColBuffed  = new Color(0f, 208f / 255f, 1f);  // #00D0FF
        static readonly Color ColReduced = new Color(1f, 0.6f, 0.68f);  // pudra pembe
        static readonly Color ColShadow  = new Color(0.35f, 0.2f, 0.5f, 0.85f);  // koyu mor

        static Color StatColor(int current, int baseVal)
        {
            if (current > baseVal) return ColBuffed;
            if (current < baseVal) return ColReduced;
            return ColDefault;
        }

        static void ApplyStat(TextMeshProUGUI tmp, int current, int baseVal)
        {
            if (tmp == null) return;
            tmp.text  = current.ToString();
            tmp.color = StatColor(current, baseVal);
        }

        // Kare art dikey minion frame'inde sol/sağ kırpılır. Merkez-dışı odaklı kartlar için Card.art_offset_x (yatay)
        // ve art_offset_y (dikey) ile art kaydırılır. Prefab base pozisyonu BİR KEZ yakalanır → base + offset (birikmeyen, idempotent).
        Vector2 _artBasePos;
        bool    _artBaseCaptured;

        void ApplyArtOffset()
        {
            if (artImage == null || _minion?.Card == null) return;
            var rt = artImage.rectTransform;
            if (!_artBaseCaptured) { _artBasePos = rt.anchoredPosition; _artBaseCaptured = true; }
            rt.anchoredPosition = _artBasePos + new Vector2(_minion.Card.art_offset_x, _minion.Card.art_offset_y);
        }

        public void Setup(BoardMinion minion, bool isOpponent)
        {
            _minion     = minion;
            _isOpponent = isOpponent;

            if (isOpponent && opponentFrameSprite != null && minionFrame != null)
                minionFrame.sprite = opponentFrameSprite;
            // Record HP at play time for shadow minions so Reveal shows correct pre-damage stats
            if (isOpponent && minion.Shadow)
                _shadowSpawnHealth = minion.Health;
            else
                _shadowSpawnHealth = -1;

            bool hiddenByShadow = isOpponent && minion.Shadow;

            if (hiddenByShadow)
                ApplyShadowHide();
            else
                ApplyShadowReveal();

            if (divineShieldGlow) divineShieldGlow.gameObject.SetActive(!hiddenByShadow && minion.DivineShield);
            if (tauntBorder)      tauntBorder.gameObject.SetActive(!hiddenByShadow && minion.Taunt);

            // Player kendi shadow minyonunu görmeli ama hafif mor tint alır
            if (!isOpponent && minion.Shadow && artImage != null)
                artImage.color = new Color(0.75f, 0.6f, 1f);

            ApplyShadowTint(minion.Shadow);

            if (!hiddenByShadow && artImage != null && !string.IsNullOrEmpty(minion.Card.image_url))
                ImageLoader.Instance?.LoadImage(DeviceProfile.CardArtUrl(minion.Card.image_url, minion.Card.thumb_image_url), artImage);

            ApplyArtOffset();   // art'ı Card.art_offset_x kadar yatay kaydır (crop odağı)

            if (!isOpponent)
                minionButton?.onClick.AddListener(OnPlayerMinionClicked);
            else
                minionButton?.onClick.AddListener(OnOpponentMinionClicked);

            // Summoning sickness: charge yoksa uyku animasyonu
            if (!isOpponent && minion.HasAttacked)
                StartCoroutine(SleepLoop());

            ApplyRarityGem(minion.Card.Rarity);
            RefreshAbilityIcons(hiddenByShadow);
        }

        void OnPlayerMinionClicked()
        {
            if (_suppressNextClick) { _suppressNextClick = false; return; }
            if (BoardController.Instance != null && BoardController.Instance.IsInputLocked) return;

            var selCard = GameManager.Instance?.GetSelectedHandCard();

            // Friendly spell seçiliyse büyüyü animasyonla uygula
            if (selCard?.IsFriendlySpell == true)
            {
                var rt = GetComponent<RectTransform>();
                Vector3 tw = rt.TransformPoint(new Vector3(rt.rect.center.x, rt.rect.center.y, 0));
                BoardController.Instance?.TriggerPlayerSpellCast(selCard, tw);
                return;
            }

            // Herhangi bir spell seçiliyse minyon seçimine izin verme
            if (selCard?.CardType == CardType.Spell) return;

            GameManager.Instance?.SelectBoardMinion(_minion.InstanceId);
        }

        void OnOpponentMinionClicked()
        {
            if (_suppressNextClick) { _suppressNextClick = false; return; }
            if (BoardController.Instance != null && BoardController.Instance.IsInputLocked) return;

            // Hero power targeting mode (e.g. Arcane Bolt targeting a minion)
            if (BoardController.Instance != null && BoardController.Instance.IsHeroPowerTargeting && !IsOpponentShadow)
            {
                BoardController.Instance.UseHeroPowerOnMinion(_minion.InstanceId);
                return;
            }

            var selCard = GameManager.Instance?.GetSelectedHandCard();

            // Targeted debuff spell (e.g. Curse): click opponent minion to apply
            if (selCard?.RequiresEnemyMinionTarget == true)
            {
                if (!IsOpponentShadow)
                {
                    var rt = GetComponent<RectTransform>();
                    Vector3 tw = rt.TransformPoint(new Vector3(rt.rect.center.x, rt.rect.center.y, 0));
                    BoardController.Instance?.TriggerPlayerSpellCast(selCard, tw, _minion.InstanceId);
                }
                return;
            }

            // Tüm düşman minyonları hedef alan büyü (AoE hasar VEYA AoE atak-debuff, ör. Cursed Flames) → düşman minyona tıklanınca cast
            if (selCard?.TargetsAllEnemyMinions == true)
            {
                if (!IsOpponentShadow)
                {
                    var rt = GetComponent<RectTransform>();
                    Vector3 tw = rt.TransformPoint(new Vector3(rt.rect.center.x, rt.rect.center.y, 0));
                    BoardController.Instance?.TriggerPlayerSpellCast(selCard, tw);
                }
                return;
            }
            // Sadece hero hedef alan spell seçiliyse minyon tıklaması bir şey yapmaz
            if (selCard?.IsDamageSpell == true) return;

            if (GameManager.Instance?.HasMinionSelection() != true) return;
            if (!GameManager.Instance.GetValidAttackTargetIds().Contains(_minion.InstanceId)) return;

            var bc       = BoardController.Instance;
            var attacker = bc?.GetSelectedPlayerMinionView();
            if (attacker != null)
            {
                var     rt       = GetComponent<RectTransform>();
                Vector3 target   = rt.TransformPoint(new Vector3(rt.rect.center.x, rt.rect.yMin, 0));
                string  minionId = _minion.InstanceId;
                bc.StartAttackAnimation(attacker.GetComponent<RectTransform>(), target,
                    () => GameManager.Instance?.AttackTarget(minionId),
                    targetMinionView: this);
            }
            else
            {
                GameManager.Instance?.AttackTarget(_minion.InstanceId);
            }
        }

        // ── Long press: kart önizleme ─────────────────────
        [Header("Card Preview")]
        [Tooltip("Minyona basılı tutunca açıklama kartının açılması için gereken süre (s). Kısalt = daha hızlı önizleme. İleride settings menüsüne bağlanabilir.")]
        public float holdPreviewDelay = 0.4f;

        public void OnPointerDown(PointerEventData eventData)
        {
            _suppressNextClick = false;
            // SADECE RAKİP shadow minyonun kartı gizli (bilgi saklı). Kendi shadow minyonumuzun kartını görebiliriz.
            if (IsOpponentShadow) return;
            if (_longPressCoroutine != null) StopCoroutine(_longPressCoroutine);
            _longPressCoroutine = StartCoroutine(LongPressRoutine());
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (_longPressCoroutine != null) { StopCoroutine(_longPressCoroutine); _longPressCoroutine = null; }
            if (_cardPreview != null) { _suppressNextClick = true; HideCardPreview(); }
        }

        void OnDestroy()
        {
            if (_longPressCoroutine != null) StopCoroutine(_longPressCoroutine);
            HideCardPreview();
        }

        IEnumerator LongPressRoutine()
        {
            yield return new WaitForSeconds(Mathf.Max(0f, holdPreviewDelay));
            _longPressCoroutine = null;
            ShowCardPreview();
        }

        void ShowCardPreview()
        {
            // Rakip shadow minyonun kartını gösterme
            if (_isOpponent && _minion?.Shadow == true) return;

            // Başka bir MinionView'ın açık preview'ını kapat
            if (_activePreviewOwner != null && _activePreviewOwner != this)
                _activePreviewOwner.HideCardPreview();

            if (_minion == null || _cardPreview != null) return;
            _activePreviewOwner = this;
            var bc = BoardController.Instance;
            if (bc == null || bc.cardPrefab == null) return;
            var canvas = bc.GetComponentInParent<Canvas>();
            if (canvas == null) return;

            _cardPreview = Instantiate(bc.cardPrefab, canvas.transform);
            _cardPreview.transform.SetAsLastSibling();

            var cv = _cardPreview.GetComponent<CardView>();
            if (cv != null)
            {
                cv.Setup(_minion.Card, -1);
                cv.StopAllCoroutines();
                cv.cardButton?.onClick.RemoveAllListeners();
            }

            var hl    = bc.handLayout;
            float w   = hl != null ? hl.cardWidth  : 180f;
            float s   = bc.cardPreviewScale;
            var rt    = _cardPreview.GetComponent<RectTransform>();
            // sizeDelta'ya DOKUNMA (prefab native kalsın → art/stats yerinde). Aynı görsel boyutu (w*s) localScale ile ver.
            float native = rt.rect.width;
            float scale  = native > 0f ? s * w / native : s;
            rt.pivot            = new Vector2(0.5f, 0.5f);
            // MERKEZ anchor → Expand scaler'da canvas genişliği ekran oranına göre değişse bile önizleme
            // board'a göre AYNI yerde kalır. Eskiden sol-kenar anchor'lıydı (0, 0.5) + x=250 → "sol kenardan
            // 250px" mobil/desktop'ta board'a göre farklı yerdeydi (kullanıcı bunu fark etti).
            rt.anchorMin        = new Vector2(0.5f, 0.5f);
            rt.anchorMax        = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = bc.cardPreviewOffset;
            rt.localScale       = new Vector3(scale, scale, 1f);

            bc.SetFullScreenDim(0.45f);
        }

        void HideCardPreview()
        {
            if (_cardPreview != null) { Destroy(_cardPreview); _cardPreview = null; }
            if (_activePreviewOwner == this) _activePreviewOwner = null;
            BoardController.Instance?.SetFullScreenDim(0f);
        }

        // Animasyon olmadan anında deselect — attack animasyonu race condition'ını önler
        // Sadece HP sayısını günceller — MinionView'ı yeniden oluşturmadan
        public void UpdateHealth(int hp)
        {
            ApplyStat(healthText, hp, _minion.Card.health);
        }

        // ATK ve HP'yi günceller — MinionView'ı yeniden oluşturmadan (spell buff sonrası stat gösterimi için)
        public void UpdateStats(BoardMinion updated)
        {
            // Ability değişti mi (ör. warcry/saldırı Aegis'i kırdı, Taunt kalktı, Frenzy tetiklendi)? Değiştiyse keyword
            // ikonlarını da YENİDEN kur — yoksa glow gizlenip ability ikonu (aegis vb.) ekranda kalıyordu ("kırılmadı").
            bool abilitiesChanged = _minion == null
                || _minion.DivineShield != updated.DivineShield
                || _minion.Taunt        != updated.Taunt
                || _minion.Frenzy       != updated.Frenzy;

            _minion = updated;
            ApplyStat(attackText, updated.Attack, updated.Card.attack);
            ApplyStat(healthText, updated.Health, updated.Card.health);
            if (divineShieldGlow) divineShieldGlow.gameObject.SetActive(updated.DivineShield);
            if (tauntBorder)      tauntBorder.gameObject.SetActive(updated.Taunt);
            if (abilitiesChanged) RefreshAbilityIcons(_isOpponent && (_minion?.Shadow ?? false));
        }

        // Sadece ATK'yi günceller (HP'ye dokunmaz) — rakip warcry debuff'ı saldırı animasyonundan
        // önce yansıtırken erken HP göstermemek için. (Debuff yalnız attack düşürür; combat ATK'yi değiştirmez.)
        public void UpdateAttackOnly(int attack)
        {
            if (_minion != null) _minion.Attack = attack;
            ApplyStat(attackText, attack, _minion?.Card.attack ?? attack);
        }

        // Spell hasar VFX'inin spawn olacağı gerçek anchor (kart görseli merkezi)
        // FX anchor'ı: artImage'a Card.art_offset_x/y uygulanıp kaydığı için onu KULLANMA; minionFrame sabit kart
        // merkezi (offset'siz) → FX kaymaz. Frame yoksa artImage'a düş.
        public RectTransform VfxAnchor => minionFrame != null ? minionFrame.rectTransform
                                        : (artImage != null ? artImage.rectTransform : null);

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

        public void ShowStatChange(int value)
        {
            if (statBadge == null) return;
            statBadge.gameObject.SetActive(true);
            statBadge.StopAllCoroutines();
            statBadge.StartCoroutine(statBadge.ShowStatChange(value));
        }

        public void ForceDeselect()
        {
            if (!_isSelected) return;
            _isSelected = false;
            if (_scaleCoroutine != null) { StopCoroutine(_scaleCoroutine); _scaleCoroutine = null; }
            GetComponent<RectTransform>().localScale = Vector3.one;
            // Pozisyon: Phase 3 zaten originLocal'e (layout pozisyonu) döner, burada sıfırlamaya gerek yok
        }

        public void SetSelected(bool selected)
        {
            if (selected == _isSelected) return;
            _isSelected = selected;

            var rt = GetComponent<RectTransform>();
            if (selected)
            {
                _originalSiblingIndex = transform.GetSiblingIndex();
                _originalLocalPos     = rt.localPosition;

                // Canvas override ile her şeyin üstüne çık
                if (_overrideCanvas == null)
                {
                    _overrideCanvas = gameObject.AddComponent<Canvas>();
                    _overrideRaycaster = gameObject.AddComponent<GraphicRaycaster>();
                }
                _overrideCanvas.overrideSorting = true;
                _overrideCanvas.sortingOrder    = 200;

                AnimateScaleAndMove(new Vector3(1.6f, 1.6f, 1f), _originalLocalPos + Vector3.down * 100f);
            }
            else
            {
                // Override'ı kapat
                if (_overrideCanvas != null)
                    _overrideCanvas.overrideSorting = false;

                AnimateScaleAndMove(Vector3.one, _originalLocalPos);
            }
        }

        void AnimateScaleAndMove(Vector3 targetScale, Vector3 targetLocalPos)
        {
            if (_scaleCoroutine != null) StopCoroutine(_scaleCoroutine);
            _scaleCoroutine = StartCoroutine(ScaleRoutine(targetScale, targetLocalPos));
        }

        IEnumerator ScaleRoutine(Vector3 targetScale, Vector3 targetLocalPos)
        {
            var     rt        = GetComponent<RectTransform>();
            Vector3 fromScale = rt.localScale;
            Vector3 fromPos   = rt.localPosition;
            float   elapsed   = 0f;
            float   duration  = 0.35f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t    = Mathf.Clamp01(elapsed / duration);
                float ease = 1f - Mathf.Pow(1f - t, 3f);
                rt.localScale    = Vector3.LerpUnclamped(fromScale, targetScale, ease);
                rt.localPosition = Vector3.LerpUnclamped(fromPos, targetLocalPos, ease);
                yield return null;
            }

            rt.localScale    = targetScale;
            rt.localPosition = targetLocalPos;
        }

        // Shadow görsel: frame'i koyu mora boyar; shadow kalktığında beyaza döner
        public void ApplyShadowTint(bool inShadow)
        {
            if (minionFrame == null) return;
            minionFrame.color = inShadow ? ColShadow : Color.white;
        }

        // Rakip shadow minyonu: art koyu mor, stat metinleri gizli
        void ApplyShadowHide()
        {
            if (artImage != null) artImage.color = new Color(0.18f, 0.06f, 0.4f);
            if (attackText != null) attackText.gameObject.SetActive(false);
            if (healthText != null) healthText.gameObject.SetActive(false);
        }

        // Normal görünüm: art beyaz (resim yüklenir), stat metinleri açık
        void ApplyShadowReveal()
        {
            if (artImage != null) artImage.color = Color.white;
            if (attackText != null)
            {
                attackText.gameObject.SetActive(true);
                if (_minion != null) ApplyStat(attackText, _minion.Attack, _minion.Card.attack);
            }
            if (healthText != null)
            {
                healthText.gameObject.SetActive(true);
                if (_minion != null)
                {
                    // Show spawn-time HP if recorded (pre-damage reveal), not post-dirge HP
                    int displayHealth = _shadowSpawnHealth > 0 ? _shadowSpawnHealth : _minion.Health;
                    ApplyStat(healthText, displayHealth, _minion.Card.health);
                }
            }
        }

        // Saldırı animasyonundan önce rakip shadow minyonunu görünür hale getirir
        public void Reveal()
        {
            if (_minion == null) return;
            _minion.Shadow = false;
            ApplyShadowTint(false);
            ApplyShadowReveal();
            if (divineShieldGlow) divineShieldGlow.gameObject.SetActive(_minion.DivineShield);
            if (tauntBorder)      tauntBorder.gameObject.SetActive(_minion.Taunt);
            if (artImage != null && !string.IsNullOrEmpty(_minion.Card.image_url))
                ImageLoader.Instance?.LoadImage(DeviceProfile.CardArtUrl(_minion.Card.image_url, _minion.Card.thumb_image_url), artImage);
            ApplyArtOffset();
            RefreshAbilityIcons(false);
        }

        // ── Rarity Crystal ────────────────────────────────

        void ApplyRarityGem(Rarity rarity)
        {
            if (rarityGem == null) return;
            var sprite = rarity switch
            {
                Rarity.Rare      => rareGem,
                Rarity.Epic      => epicGem,
                Rarity.Legendary => legendaryGem,
                Rarity.Mythic    => mythicGem,
                _                => commonGem,
            };
            if (sprite != null) rarityGem.sprite = sprite;

            // Glow katmanı (opsiyonel): glow sprite'ı varsa additive blend ile gem'in ARKASINDA göster; yoksa gizle.
            if (rarityGemGlow != null)
            {
                var glow = rarity switch
                {
                    Rarity.Rare      => rareGemGlow,
                    Rarity.Epic      => epicGemGlow,
                    Rarity.Legendary => legendaryGemGlow,
                    Rarity.Mythic    => mythicGemGlow,
                    _                => commonGemGlow,
                };
                rarityGemGlow.sprite  = glow;
                rarityGemGlow.enabled = glow != null;
            }
        }

        // ── Ability Icons ─────────────────────────────────

        // Keyword kısa açıklamaları (yeni oyuncular anlasın). Kısa + net tut.
        static string AbilityDesc(string type)
        {
            switch (type)
            {
                case "rush":      return "Can attack the turn it's played.";
                case "guard":     return "Enemies must attack this first.";
                case "shadow":    return "Hidden and untargetable until it attacks.";
                case "aegis":     return "Blocks the first hit it takes, then breaks.";
                case "dirge":     return "Triggers an effect when it dies.";
                case "frenzy":    return "Can attack twice each turn.";
                case "warcry":    return "Triggers an effect when played from hand.";
                case "lifesteal": return "Heals your unit for the damage it deals.";
                case "regen":     return "Heals at the start of your turn.";
                default:          return "";
            }
        }

        // "Rush: Can attack the turn it's played." — label bold, açıklama normal (rich text).
        static string AbilityTooltipText(string type, string label)
        {
            string d = AbilityDesc(type);
            return string.IsNullOrEmpty(d) ? label : $"<b>{label}:</b> {d}";
        }

        // warcry / dirge / regen: kartın SPESİFİK effect metnini kullan ("Dirge: Deal 3 damage to a random enemy.")
        // → kullanıcı kart görselini açmadan tüm bilgiye ulaşır. Diğer keyword'ler tüm kartlarda AYNI → genel metin.
        static readonly System.Collections.Generic.HashSet<string> CardSpecificKeywords =
            new System.Collections.Generic.HashSet<string> { "warcry", "dirge", "regen" };

        string AbilityTooltipTextFor(string type, string label)
        {
            string d = null;
            if (CardSpecificKeywords.Contains(type)) d = CardAbilityEffect(type);   // kart-spesifik
            if (string.IsNullOrEmpty(d))             d = AbilityDesc(type);          // fallback: genel açıklama
            string loc = Loc.T(label);   // keyword etiketi + açıklaması aktif dile çevrilir (tabloda yoksa İngilizce kalır)
            return string.IsNullOrEmpty(d) ? loc : $"<b>{loc}:</b> {Loc.T(d)}";
        }

        // Minyon kartındaki verilen tipteki ability'nin kart-spesifik effect metni. Yoksa null.
        string CardAbilityEffect(string type)
        {
            var abilities = _minion?.Card?.special_abilities;
            if (abilities == null) return null;
            foreach (var a in abilities)
                if (a != null && a.type == type && !string.IsNullOrEmpty(a.effect))
                    return a.effect;
            return null;
        }

        void RefreshAbilityIcons(bool hiddenByShadow)
        {
            // Önceki ikonları temizle
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var c = transform.GetChild(i);
                if (c.name.StartsWith("AbilityIcon_")) Destroy(c.gameObject);
            }

            if (_minion == null) return;

            // Hangi özellikler gösterilecek?
            var slots = new List<(string type, string label)>();

            if (hiddenByShadow)
            {
                // Rakip gizli minyon: sadece shadow ikonu
                if (_minion.Shadow) slots.Add(("shadow", "Shadow"));
            }
            else
            {
                if (_minion.Shadow)                  slots.Add(("shadow", "Shadow"));
                if (_minion.Taunt)                   slots.Add(("guard",  "Guard"));
                if (_minion.DivineShield)            slots.Add(("aegis",  "Aegis"));
                if (_minion.Card.HasAbility("dirge"))     slots.Add(("dirge",     "Dirge"));
                if (_minion.Frenzy)                      slots.Add(("frenzy",    "Frenzy"));
                if (_minion.Card.HasAbility("rush"))      slots.Add(("rush",      "Rush"));
                if (_minion.Card.HasAbility("warcry"))    slots.Add(("warcry",    "Warcry"));
                if (_minion.Card.HasAbility("lifesteal")) slots.Add(("lifesteal", "Lifesteal"));
                if (_minion.Card.HasAbility("regen"))     slots.Add(("regen",     "Regen"));
            }

            float sz  = abilityIconSize;
            float gap = abilityIconSpacing;

            for (int i = 0; i < slots.Count; i++)
            {
                var (type, label) = slots[i];
                var sprite = GetAbilitySprite(type);
                if (sprite == null) continue;   // sprite atanmamışsa gösterme

                var go = new GameObject($"AbilityIcon_{type}");
                go.transform.SetParent(transform, false);
                go.transform.SetAsLastSibling();

                var img            = go.AddComponent<Image>();
                img.sprite         = sprite;
                img.preserveAspect = true;
                img.raycastTarget  = true;
                if (Application.isMobilePlatform && abilityIconTapPadding > 0f)
                {
                    float p = -abilityIconTapPadding;   // negatif = raycast alanını büyüt (sol, alt, sağ, üst)
                    img.raycastPadding = new Vector4(p, p, p, p);
                }

                var iconShadow             = go.AddComponent<Shadow>();
                iconShadow.effectDistance  = new Vector2(5f, -5f);
                iconShadow.effectColor     = new Color(0f, 0f, 0f, 0.75f);

                var rt              = go.GetComponent<RectTransform>();
                rt.sizeDelta        = new Vector2(sz, sz);
                rt.pivot            = new Vector2(1f, 1f);
                rt.anchorMin        = new Vector2(1f, 1f);
                rt.anchorMax        = new Vector2(1f, 1f);
                rt.anchoredPosition = abilityIconOffset + new Vector2(0f, -i * (sz + gap));

                AddIconTooltip(go, AbilityTooltipTextFor(type, label));
            }
        }

        Sprite GetAbilitySprite(string type)
        {
            if (abilityIcons == null) return null;
            foreach (var e in abilityIcons)
                if (e.type == type) return e.icon;
            return null;
        }

        void AddIconTooltip(GameObject iconGO, string label)
        {
            // Tooltip container (gizli, hover'da açılır). "Her zaman üstte" davranışı TooltipHover.Show'da override
            // Canvas ile sağlanır — tooltip AKTİF + RectTransform hazırken kurulur (SetSelected ile aynı kanıtlı desen;
            // pasif/RectTransform'suz GO'ya canvas eklenince sorting override sessizce uygulanmıyordu).
            var tipGO = new GameObject("Tooltip");
            tipGO.transform.SetParent(iconGO.transform, false);
            tipGO.SetActive(false);

            var bg           = tipGO.AddComponent<Image>();
            bg.raycastTarget = false;
            if (tooltipBackground != null)
            {
                bg.sprite = tooltipBackground;
                bg.type   = Image.Type.Simple;
                bg.color  = new Color(1f, 1f, 1f, 128f / 255f);
            }
            else
            {
                bg.color = new Color(0.05f, 0.05f, 0.05f, 0.82f);
            }

            var tipRT           = tipGO.GetComponent<RectTransform>();
            tipRT.pivot         = new Vector2(1f, 0.5f);
            tipRT.anchorMin     = new Vector2(0f, 0.5f);
            tipRT.anchorMax     = new Vector2(0f, 0.5f);
            tipRT.anchoredPosition = new Vector2(-6f, 0f);
            tipRT.sizeDelta     = new Vector2(440f, 110f);   // açıklama sığsın (label: desc)

            var textGO        = new GameObject("Label");
            textGO.transform.SetParent(tipGO.transform, false);
            var tmp           = textGO.AddComponent<TextMeshProUGUI>();
            tmp.text          = label;   // artık "Label: açıklama" (rich text)
            if (tooltipFont != null) tmp.font = tooltipFont;
            tmp.richText      = true;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin   = 16f;
            tmp.fontSizeMax   = 24f;
            tmp.fontStyle     = FontStyles.Normal;   // label <b> ile bold; açıklama normal
            tmp.alignment     = TextAlignmentOptions.MidlineLeft;
            tmp.color         = Color.white;
            tmp.raycastTarget = false;
            var trt           = textGO.GetComponent<RectTransform>();
            trt.anchorMin     = Vector2.zero;
            trt.anchorMax     = Vector2.one;
            trt.offsetMin     = new Vector2(4f, 0f);
            trt.offsetMax     = new Vector2(-4f, 0f);

            // Hover: PointerEnter'da aç, kapatmayı imleç-poll ile yap (kırılgan PointerExit'e güvenme — rakip minyonlarda
            // imleç ikondayken bile tetiklenip tooltip'i 1 frame'de kapatıyordu). Bkz. TooltipHover.
            var hover     = iconGO.AddComponent<TooltipHover>();
            hover.tooltip = tipGO;
        }

        public void SetAttackTarget(bool isTarget)
        {
            if (minionFrame == null) return;
            if (isTarget)
                minionFrame.color = Color.red;
            else
                ApplyShadowTint(_minion?.Shadow ?? false);
        }

        public void SetGlowActive(bool active, SaberPreset preset = SaberPreset.Electric)
        {
            // Flash sürerken dış glow değişimlerini yok say (UpdateGlows preset'i ezmesin/söndürmesin).
            // Flash kendi saber'ini kontrol eder; bitince doğru durumu yeniden kurar.
            if (_flashing) return;
            if (_saberSimple != null)
            {
                if (active)
                {
                    switch (preset)
                    {
                        case SaberPreset.Electric:    _saberSimple.ApplyMinionSelectedPreset();   break;
                        case SaberPreset.Burning:     _saberSimple.ApplyMinionAttackablePreset(); break;
                        case SaberPreset.Neon:        _saberSimple.ApplyReadyToAttackPreset();    break;
                        case SaberPreset.SpellDamage: _saberSimple.ApplySpellDamagePreset();      break;
                        case SaberPreset.SpellBuff:   _saberSimple.ApplySpellBuffPreset();        break;
                        case SaberPreset.SpellDebuff: _saberSimple.ApplySpellDebuffPreset();      break;
                        case SaberPreset.SpellRegen:  _saberSimple.ApplySpellRegenPreset();       break;
                        default:                      _saberSimple.ApplyMinionSelectedPreset();   break;
                    }
                }
                _saberSimple.SetActive(active);
                return;
            }
            if (_saberGlow == null) return;
            if (active) _saberGlow.SetPreset(preset);
            _saberGlow.SetActive(active);
        }

        public void FlashGlow(SaberPreset preset, float duration = 1.0f)
        {
            StartCoroutine(FlashGlowRoutine(preset, duration));
        }

        static Color PresetToColor(SaberPreset preset) => preset switch
        {
            SaberPreset.SpellDamage => new Color(1f, 0.310f, 0.275f),
            SaberPreset.SpellBuff   => new Color(0.275f, 0.878f, 1f),
            SaberPreset.SpellDebuff => new Color(1f, 0.310f, 0.275f),
            SaberPreset.SpellRegen  => new Color(0.553f, 1f, 0.275f),
            _                       => Color.white,
        };

        IEnumerator FlashGlowRoutine(SaberPreset preset, float duration)
        {
            if (artImage == null) yield break;
            Color tint     = PresetToColor(preset);
            Color original = artImage.color; // mevcut rengi kaydet (shadow mor tinti dahil)

            // Saber glow'u hazırla (alpha=0 ile başlar, animate edeceğiz). Preset'i guard'dan ÖNCE uygula.
            SetGlowActive(true, preset);
            _flashing = true;  // bundan sonra UpdateGlows bu minyonun saber'ine dokunamaz (yeşili ezmesin)

            float elapsed = 0f;
            while (elapsed < duration)
            {
                float factor = Mathf.Sin((elapsed / duration) * Mathf.PI);
                artImage.color = Color.Lerp(original, tint, factor);
                if (_saberSimple != null) _saberSimple.glowAlpha = factor;
                elapsed += Time.deltaTime;
                yield return null;
            }
            artImage.color = original;
            if (_saberSimple != null) _saberSimple.glowAlpha = 1f;
            _flashing = false;  // guard kalk

            // Flash bitince saber'i zorla söndürme: minyon hâlâ saldırabilir/oynanabilirse yeşil "hazır"
            // glow geri gelmeli. Önce güvenli varsayılan (kapalı), sonra UpdateGlows doğru durumu kurar
            // (saldırabilir → yeşil Neon, değilse kapalı). Aynı frame → görünür flicker yok.
            SetGlowActive(false, preset);
            if (BoardController.Instance != null) BoardController.Instance.UpdateGlows();
        }

        IEnumerator SleepLoop()
        {
            yield return new WaitForSeconds(0.4f); // kart yerleşsin
            while (true)
            {
                StartCoroutine(FloatZ("Z", 0f,    28f, 76f));
                StartCoroutine(FloatZ("z", 0.35f,  8f, 58f));
                StartCoroutine(FloatZ("z", 0.65f, -6f, 40f));
                yield return new WaitForSeconds(2.8f);
            }
        }

        IEnumerator FloatZ(string letter, float delay, float xOffset, float yOffset = 40f)
        {
            yield return new WaitForSeconds(delay);

            var go  = new GameObject("Zzz");
            go.transform.SetParent(transform, false);
            var tmp            = go.AddComponent<TextMeshProUGUI>();
            tmp.text           = letter;
            tmp.fontSize       = 42f;
            tmp.fontStyle      = FontStyles.Bold;
            if (sleepFont != null) tmp.font = sleepFont;
            tmp.color          = Color.white;
            tmp.alignment      = TextAlignmentOptions.Center;

            var rt         = go.GetComponent<RectTransform>();
            rt.sizeDelta   = new Vector2(36f, 36f);
            rt.pivot       = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(xOffset, yOffset);

            float    duration = 2.2f;
            float    elapsed  = 0f;
            Vector2  startPos = rt.anchoredPosition;
            Vector2  endPos   = startPos + Vector2.up * 55f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / duration;
                rt.anchoredPosition = Vector2.Lerp(startPos, endPos, t);
                tmp.color = new Color(1f, 1f, 1f, 1f - t);
                yield return null;
            }

            Destroy(go);
        }

    }
}

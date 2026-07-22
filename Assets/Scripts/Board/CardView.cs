using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ForgeOfMagic.Cards;
using ForgeOfMagic.Core;
using ForgeOfMagic.Network;

namespace ForgeOfMagic.Board
{
    public class CardView : MonoBehaviour,
        UnityEngine.EventSystems.IPointerEnterHandler,
        UnityEngine.EventSystems.IPointerExitHandler
    {
        [Header("UI")]
        public TextMeshProUGUI nameText;
        public TextMeshProUGUI descText;
        public TextMeshProUGUI manaCostText;
        public TextMeshProUGUI attackText;
        public TextMeshProUGUI healthText;
        public Image           artImage;
        public Image           cardFrame;
        public Button          cardButton;
        public GameObject      minionFrameShadow;

        [Header("Card Frame")]
        public Sprite minionFrameSprite;
        public Sprite spellFrameSprite;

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

        static readonly Color ColDefault = Color.white;
        static readonly Color ColBuffed  = new Color(0f, 208f / 255f, 1f);  // #00D0FF
        static readonly Color ColReduced = new Color(1f, 0.6f, 0.68f);  // pudra pembe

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

        static CardView _currentSelected;

        CardData             _card;
        int                  _handIndex;
        public int           HandIndex          => _handIndex;
        public bool          IsCurrentlySelected => _currentSelected == this;
        public int           CardManaCost        => _card?.mana_cost ?? 999;
        int                  _originalSiblingIndex;
        RectTransform        _rt;
        SaberSimpleController _saberSimple;

        void Awake()
        {
            _rt          = GetComponent<RectTransform>();
            _saberSimple = GetComponent<SaberSimpleController>();
            if (_rt) _rt.pivot = new Vector2(0.5f, 0f);
        }

        public void Setup(CardData card, int handIndex)
        {
            _card      = card;
            _handIndex = handIndex;

            if (nameText)
            {
                nameText.enableAutoSizing = true;
                nameText.fontSizeMin      = 9;
                nameText.fontSizeMax      = 16;
                nameText.text             = card.name;
            }
            if (descText)     descText.text     = card.description ?? "";
            ApplyStat(manaCostText, card.mana_cost, card.base_mana_cost);

            if (attackText) attackText.gameObject.SetActive(card.CardType == CardType.Minion);
            if (healthText) healthText.gameObject.SetActive(card.CardType == CardType.Minion);
            ApplyStat(attackText, card.attack, card.base_attack);
            ApplyStat(healthText, card.health, card.base_health);

            if (artImage != null && !string.IsNullOrEmpty(card.image_url))
                ImageLoader.Instance?.LoadImage(card.image_url, artImage);

            ApplyCardFrame(card.CardType);
            ApplyRarityGem(card.Rarity);

            _originalSiblingIndex = transform.GetSiblingIndex();
            AnimateScale(Vector3.one);
            cardButton?.onClick.AddListener(OnClicked);
        }

        void ApplyCardFrame(CardType cardType)
        {
            if (cardFrame == null) return;
            var sprite = cardType == CardType.Spell ? spellFrameSprite : minionFrameSprite;
            if (sprite != null) cardFrame.sprite = sprite;
        }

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

            // Glow katmanı (opsiyonel): rarity'nin glow sprite'ı varsa additive blend (material Inspector'da)
            // ile gem'in ARKASINDA göster; yoksa glow'u gizle. Gem sprite'ı zaten üstte.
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

        public static void ClearCurrentSelected(bool animateScaleDown = true)
        {
            if (_currentSelected == null) return;
            // animateScaleDown=false: kartı yere oynarken küçültme animasyonu OYNATMA — kart
            // selected ölçeğinde (1.8) kalsın, PlayMinionCardAnimation onu gizleyip aynı pozisyon/
            // ölçekteki uçan kartla değiştirsin (deselect "geri zıplama" hissi olmasın).
            if (animateScaleDown) _currentSelected.DeselectVisual();   // scale-down + pozisyonu geri al
            _currentSelected._saberSimple?.SetActive(false);
            _currentSelected = null;
        }

        public static Sprite GetCurrentSelectedArtSprite() => _currentSelected?.artImage?.sprite;

        public static Vector3 GetCurrentSelectedWorldCenter()
        {
            if (_currentSelected == null) return Vector3.zero;
            var rt = _currentSelected.GetComponent<RectTransform>();
            if (rt == null) return _currentSelected.transform.position;
            // pivot (0.5,0) → merkez local'de (0, height/2, 0)
            return rt.TransformPoint(new Vector3(0f, rt.rect.height / 2f, 0f));
        }

        void OnClicked()
        {
            if (BoardController.Instance != null && BoardController.Instance.IsInputLocked) return;
            var gm = GameManager.Instance;
            if (gm == null) return;

            CancelHover();   // hover yukarı-kaymasını iptal et → seçim gerçek yuva pozisyonunu yakalasın

            if (_currentSelected == this)
            {
                Deselect();
                return;
            }

            if (_currentSelected != null && _currentSelected != this)
                _currentSelected.Deselect();

            gm.SelectHandCard(_handIndex);

            // SelectHandCard sessizce fail edebilir (mana yetersiz vb.)
            if (!gm.IsHandCardSelected(_handIndex))
            {
                // Debug.Log($"[CardView] Card {_handIndex} cannot be played (mana/board full?)");
                return;
            }

            // Üste çık
            _originalSiblingIndex = transform.GetSiblingIndex();
            transform.SetAsLastSibling();

            var bc = BoardController.Instance;
            if (bc?.audioSource != null && bc.cardSelectClip != null)
                bc.audioSource.PlayOneShot(bc.cardSelectClip);

            // Scale-up + aynı anda sabit X'e kay + Y offset (board'u kapatmasın). Deselect'te orijinaline döner.
            if (!_posStored) { _origAnchoredPos = _rt.anchoredPosition; _posStored = true; }
            AnimateScalePos(new Vector3(selectedScale, selectedScale, 1f), new Vector2(selectedX, _origAnchoredPos.y + selectedY));
            _currentSelected = this;
            minionFrameShadow?.SetActive(false);

            if ((_card.CardType == CardType.Minion || _card.CardType == CardType.Spell) && _saberSimple != null)
            {
                _saberSimple.ApplyMinionSelectedPreset();
                _saberSimple.SetActive(true);
            }
        }

        void SetAlpha(float a)
        {
            foreach (var img in GetComponentsInChildren<Image>(true))
            {
                var c = img.color;
                img.color = new Color(c.r, c.g, c.b, a);
            }
        }

        public void Deselect()
        {
            GameManager.Instance?.ClearHandSelection();
            // sibling'i BURADA restore ETME — kart yerine yerleşene kadar üstte kalsın; DeselectVisual animasyon bitince restore eder.
            var bc = BoardController.Instance;
            if (bc?.audioSource != null && bc.cardSelectClip != null)
                bc.audioSource.PlayOneShot(bc.cardSelectClip);
            DeselectVisual();   // scale-down + pozisyonu geri al (sağa kayıp yerine gelir)
            _saberSimple?.SetActive(false);
            minionFrameShadow?.SetActive(true);
            if (_currentSelected == this) _currentSelected = null;
            BoardController.Instance?.UpdateGlows();
        }

        public void SetScaleImmediate(float s)
        {
            StopAllCoroutines();
            if (_rt != null) _rt.localScale = new Vector3(s, s, 1f);
        }

        void AnimateScale(Vector3 target)
        {
            StopAllCoroutines();
            StartCoroutine(ScaleRoutine(target));
        }

        System.Collections.IEnumerator ScaleRoutine(Vector3 target)
        {
            Vector3 from    = _rt.localScale;
            float   elapsed = 0f;
            float   duration = 0.35f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t  = Mathf.Clamp01(elapsed / duration);
                // Ease out cubic: hızlı başla, yumuşak bitir
                float ease = 1f - Mathf.Pow(1f - t, 3f);
                _rt.localScale = Vector3.LerpUnclamped(from, target, ease);
                yield return null;
            }

            _rt.localScale = target;
        }

        // ── Seçilince kayma (scale-up + pozisyon birlikte animasyon) ──
        [Header("Seçilince pozisyon (board'u kapatmasın)")]
        public float selectedX = -450f;   // seçili kart bu SABİT X'e gider (tüm kartlar aynı). Inspector'dan tune et.
        public float selectedY = 0f;      // orijinal Y'ye OFFSET (0 = mevcut Y'de kal; +yukarı / −aşağı ince ayar). Inspector'dan tune et.
        public float selectDuration = 0.35f;   // select/deselect (scale + pozisyon) animasyon süresi (s). Büyüt = yavaşlar.
        public float selectedScale  = 2.4f;     // seçili kart ölçeği. Inspector'dan tune et.
        Vector2 _origAnchoredPos;
        bool    _posStored;

        void DeselectVisual()   // scale-down + orijinal pozisyona dön; ANİMASYON BİTİNCE sibling'i restore et (yerleşene kadar ÜSTTE kalır)
        {
            int restoreIdx = _originalSiblingIndex;
            AnimateScalePos(Vector3.one, _posStored ? _origAnchoredPos : _rt.anchoredPosition,
                            () => transform.SetSiblingIndex(restoreIdx));
        }

        void AnimateScalePos(Vector3 targetScale, Vector2 targetPos, System.Action onComplete = null)
        {
            StopAllCoroutines();
            StartCoroutine(ScalePosRoutine(targetScale, targetPos, onComplete));
        }

        System.Collections.IEnumerator ScalePosRoutine(Vector3 targetScale, Vector2 targetPos, System.Action onComplete)
        {
            Vector3 fromScale = _rt.localScale;
            Vector2 fromPos   = _rt.anchoredPosition;
            float elapsed = 0f, duration = Mathf.Max(0.01f, selectDuration);
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t    = Mathf.Clamp01(elapsed / duration);
                float ease = 1f - Mathf.Pow(1f - t, 3f);
                _rt.localScale       = Vector3.LerpUnclamped(fromScale, targetScale, ease);
                _rt.anchoredPosition = Vector2.LerpUnclamped(fromPos, targetPos, ease);
                yield return null;
            }
            _rt.localScale       = targetScale;
            _rt.anchoredPosition = targetPos;
            onComplete?.Invoke();   // deselect'te: sibling'i burada restore et (kart yerine oturunca), önce değil
        }

        // ── Hover: el kartının üzerine gelince hafif yukarı kayması, çıkınca yerine inmesi (seçili değilken) ──
        [Header("Hover")]
        public float hoverLift     = 30f;     // hover'da yukarı kayma (px). Inspector'dan tune et.
        public float hoverDuration = 0.12f;   // hover animasyon süresi (s)
        bool      _hovered;
        Vector2   _hoverHome;
        Coroutine _hoverCo;

        public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData e)
        {
            // Hover SADECE oyun ekranında (BoardController var). Menüde deck-builder/market preview CardView'ında hover yok.
            if (BoardController.Instance == null) return;
            if (_rt == null || _currentSelected == this || _hovered) return;   // seçiliyken hover yok
            _hovered   = true;
            _hoverHome = _rt.anchoredPosition;   // mevcut layout yuvası = ev pozisyonu
            StartHover(_hoverHome + new Vector2(0f, hoverLift));
        }

        public void OnPointerExit(UnityEngine.EventSystems.PointerEventData e)
        {
            if (!_hovered) return;
            _hovered = false;
            StartHover(_hoverHome);
        }

        // Seçim başlamadan hover'ı iptal et → kart gerçek yuvasına insin (seçim _origAnchoredPos'u doğru yakalasın).
        void CancelHover()
        {
            if (!_hovered && _hoverCo == null) return;
            if (_hoverCo != null) { StopCoroutine(_hoverCo); _hoverCo = null; }
            if (_hovered && _rt != null) _rt.anchoredPosition = _hoverHome;
            _hovered = false;
        }

        void StartHover(Vector2 target)
        {
            if (_hoverCo != null) StopCoroutine(_hoverCo);
            _hoverCo = StartCoroutine(HoverRoutine(target));
        }

        System.Collections.IEnumerator HoverRoutine(Vector2 target)
        {
            Vector2 from = _rt.anchoredPosition;
            float elapsed = 0f, dur = Mathf.Max(0.01f, hoverDuration);
            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                float t    = Mathf.Clamp01(elapsed / dur);
                float ease = 1f - Mathf.Pow(1f - t, 3f);
                _rt.anchoredPosition = Vector2.LerpUnclamped(from, target, ease);
                yield return null;
            }
            _rt.anchoredPosition = target;
            _hoverCo = null;
        }
    }
}

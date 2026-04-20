using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using ForgeOfMagic.Core;
using ForgeOfMagic.Network;

namespace ForgeOfMagic.Board
{
    public class MinionView : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        [Header("UI")]
        public TextMeshProUGUI      attackText;
        public TextMeshProUGUI      healthText;
        public Image                artImage;
        public Image                minionFrame;
        public Image                divineShieldGlow;
        public Image                tauntBorder;
        public Button               minionButton;
        public DamageBadgeController damageBadge;
        public GameObject           minionFrameShadow;

        [Header("Sleep")]
        public TMP_FontAsset sleepFont;

        BoardMinion           _minion;
        bool                  _isOpponent;
        SaberGlowController   _saberGlow;
        SaberSimpleController _saberSimple;
        int                   _originalSiblingIndex;
        Vector2               _originalPosition;
        bool                  _isSelected;
        Canvas                _overrideCanvas;
        GraphicRaycaster      _overrideRaycaster;
        Coroutine             _longPressCoroutine;
        GameObject            _cardPreview;
        bool                  _suppressNextClick;
        GameObject            _shadowIndicatorGO;

        public string MinionId  => _minion?.InstanceId;
        public int    Attack    => _minion?.Attack ?? 0;
        public bool   CanAttack => _minion != null && !_minion.HasAttacked && !_minion.IsFrozen && _minion.Attack > 0;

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

        public void Setup(BoardMinion minion, bool isOpponent)
        {
            _minion     = minion;
            _isOpponent = isOpponent;

            bool hiddenByShadow = isOpponent && minion.Shadow;

            if (hiddenByShadow)
                ApplyShadowHide();
            else
                ApplyShadowReveal();

            if (divineShieldGlow) divineShieldGlow.gameObject.SetActive(!hiddenByShadow && minion.DivineShield);
            if (tauntBorder)      tauntBorder.gameObject.SetActive(!hiddenByShadow && minion.Taunt);

            // Player kendi shadow minyonunu görmeli ama hafif mor tint alır + 👁 ikonu
            if (!isOpponent && minion.Shadow)
            {
                if (artImage != null) artImage.color = new Color(0.75f, 0.6f, 1f);
                CreateShadowIndicator();
            }

            ApplyShadowTint(minion.Shadow);

            if (!hiddenByShadow && artImage != null && !string.IsNullOrEmpty(minion.Card.image_url))
                ImageLoader.Instance?.LoadImage(minion.Card.image_url, artImage);

            if (!isOpponent)
                minionButton?.onClick.AddListener(OnPlayerMinionClicked);
            else
                minionButton?.onClick.AddListener(OnOpponentMinionClicked);

            // Summoning sickness: charge yoksa uyku animasyonu
            if (!isOpponent && minion.HasAttacked)
                StartCoroutine(SleepLoop());
        }

        void OnPlayerMinionClicked()
        {
            if (_suppressNextClick) { _suppressNextClick = false; return; }
            if (BoardController.Instance != null && BoardController.Instance.IsInputLocked) return;
            GameManager.Instance?.SelectBoardMinion(_minion.InstanceId);
        }

        void OnOpponentMinionClicked()
        {
            if (_suppressNextClick) { _suppressNextClick = false; return; }
            if (BoardController.Instance != null && BoardController.Instance.IsInputLocked) return;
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

        public void OnPointerDown(PointerEventData eventData)
        {
            _suppressNextClick = false;
            if (_longPressCoroutine != null) StopCoroutine(_longPressCoroutine);
            _longPressCoroutine = StartCoroutine(LongPressRoutine());
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (_longPressCoroutine != null) { StopCoroutine(_longPressCoroutine); _longPressCoroutine = null; }
            if (_cardPreview != null) { _suppressNextClick = true; HideCardPreview(); }
        }

        IEnumerator LongPressRoutine()
        {
            yield return new WaitForSeconds(1.2f);
            _longPressCoroutine = null;
            ShowCardPreview();
        }

        void ShowCardPreview()
        {
            if (_minion == null || _cardPreview != null) return;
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
            float h   = hl != null ? hl.cardHeight : 270f;
            float s   = 2.0f;
            var rt    = _cardPreview.GetComponent<RectTransform>();
            rt.sizeDelta        = new Vector2(w, h);
            rt.pivot            = new Vector2(0.5f, 0.5f);
            rt.anchorMin        = new Vector2(0f, 0.5f);
            rt.anchorMax        = new Vector2(0f, 0.5f);
            rt.anchoredPosition = new Vector2(250f, 0f);
            rt.localScale       = new Vector3(s, s, 1f);

            bc.SetFullScreenDim(0.45f);
        }

        void HideCardPreview()
        {
            if (_cardPreview != null) { Destroy(_cardPreview); _cardPreview = null; }
            BoardController.Instance?.SetFullScreenDim(0f);
        }

        // Animasyon olmadan anında deselect — attack animasyonu race condition'ını önler
        // Sadece HP sayısını günceller — MinionView'ı yeniden oluşturmadan
        public void UpdateHealth(int hp)
        {
            ApplyStat(healthText, hp, _minion.Card.health);
        }

        public void ShowDamage(int amount)
        {
            if (damageBadge == null || amount <= 0) return;
            damageBadge.gameObject.SetActive(true);
            damageBadge.StopAllCoroutines();
            damageBadge.StartCoroutine(damageBadge.Show(amount));
        }

        public void ForceDeselect()
        {
            if (!_isSelected) return;
            _isSelected = false;
            StopCoroutine("ScaleRoutine");
            GetComponent<RectTransform>().localScale = Vector3.one;
        }

        public void SetSelected(bool selected)
        {
            if (selected == _isSelected) return;
            _isSelected = selected;

            var rt = GetComponent<RectTransform>();
            if (selected)
            {
                _originalSiblingIndex = transform.GetSiblingIndex();
                _originalPosition     = rt.anchoredPosition;

                // Canvas override ile her şeyin üstüne çık
                if (_overrideCanvas == null)
                {
                    _overrideCanvas = gameObject.AddComponent<Canvas>();
                    _overrideRaycaster = gameObject.AddComponent<GraphicRaycaster>();
                }
                _overrideCanvas.overrideSorting = true;
                _overrideCanvas.sortingOrder    = 200;

                AnimateScaleAndMove(new Vector3(1.6f, 1.6f, 1f), _originalPosition + Vector2.down * 100f);
            }
            else
            {
                // Override'ı kapat
                if (_overrideCanvas != null)
                    _overrideCanvas.overrideSorting = false;

                AnimateScaleAndMove(Vector3.one, _originalPosition);
            }
        }

        void AnimateScaleAndMove(Vector3 targetScale, Vector2 targetPos)
        {
            StopCoroutine("ScaleRoutine");
            StartCoroutine(ScaleRoutine(targetScale, targetPos));
        }

        IEnumerator ScaleRoutine(Vector3 targetScale, Vector2 targetPos)
        {
            var     rt       = GetComponent<RectTransform>();
            Vector3 fromScale = rt.localScale;
            Vector2 fromPos   = rt.anchoredPosition;
            float   elapsed   = 0f;
            float   duration  = 0.35f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t    = Mathf.Clamp01(elapsed / duration);
                float ease = 1f - Mathf.Pow(1f - t, 3f);
                rt.localScale       = Vector3.LerpUnclamped(fromScale, targetScale, ease);
                rt.anchoredPosition = Vector2.LerpUnclamped(fromPos, targetPos, ease);
                yield return null;
            }

            rt.localScale       = targetScale;
            rt.anchoredPosition = targetPos;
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
                if (_minion != null) ApplyStat(healthText, _minion.Health, _minion.Card.health);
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
                ImageLoader.Instance?.LoadImage(_minion.Card.image_url, artImage);
        }

        // Oyuncunun kendi shadow minyonunda sol üstte mor rozet oluşturur (emoji font gerekmez)
        void CreateShadowIndicator()
        {
            if (_shadowIndicatorGO != null) return;
            _shadowIndicatorGO = new GameObject("ShadowIndicator");
            _shadowIndicatorGO.transform.SetParent(transform, false);
            _shadowIndicatorGO.transform.SetAsLastSibling();

            // Mor arka plan (Image — font atlas gerekmez, her zaman görünür)
            var bg = _shadowIndicatorGO.AddComponent<Image>();
            bg.color = new Color(0.5f, 0.15f, 0.85f, 0.92f);
            bg.raycastTarget = false;

            var rt = _shadowIndicatorGO.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(20f, 20f);
            rt.pivot     = new Vector2(0f, 1f);
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(3f, -3f);

            // "S" harfi — temel Latin, tüm TMP fontlarında mevcuttur
            var textGO = new GameObject("ShadowLabel");
            textGO.transform.SetParent(_shadowIndicatorGO.transform, false);
            var tmp           = textGO.AddComponent<TextMeshProUGUI>();
            tmp.text          = "S";
            tmp.fontSize      = 13f;
            tmp.fontStyle     = FontStyles.Bold;
            tmp.alignment     = TextAlignmentOptions.Center;
            tmp.color         = Color.white;
            tmp.raycastTarget = false;
            var trt           = textGO.GetComponent<RectTransform>();
            trt.anchorMin     = Vector2.zero;
            trt.anchorMax     = Vector2.one;
            trt.offsetMin     = Vector2.zero;
            trt.offsetMax     = Vector2.zero;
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
            if (_saberSimple != null)
            {
                if (active)
                {
                    switch (preset)
                    {
                        case SaberPreset.Electric: _saberSimple.ApplyMinionSelectedPreset();   break;
                        case SaberPreset.Burning:  _saberSimple.ApplyMinionAttackablePreset(); break;
                        case SaberPreset.Neon:     _saberSimple.ApplyReadyToAttackPreset();    break;
                        default:                   _saberSimple.ApplyMinionSelectedPreset();   break;
                    }
                }
                _saberSimple.SetActive(active);
                return;
            }
            if (_saberGlow == null) return;
            if (active) _saberGlow.SetPreset(preset);
            _saberGlow.SetActive(active);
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

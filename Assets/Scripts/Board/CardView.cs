using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ForgeOfMagic.Cards;
using ForgeOfMagic.Core;
using ForgeOfMagic.Network;

namespace ForgeOfMagic.Board
{
    public class CardView : MonoBehaviour
    {
        [Header("UI")]
        public TextMeshProUGUI nameText;
        public TextMeshProUGUI descText;
        public TextMeshProUGUI manaCostText;
        public TextMeshProUGUI attackText;
        public TextMeshProUGUI healthText;
        public Image           manaFrame;
        public Image           attackFrame;
        public Image           healthFrame;
        public Image           artImage;
        public Image           cardFrame;
        public Button          cardButton;

        static readonly Color ColDefault = Color.white;
        static readonly Color ColBuffed  = new Color(0f, 208f / 255f, 1f);  // #00D0FF
        static readonly Color ColReduced = new Color(1f, 0.45f, 0.45f);      // açık kırmızı

        static Color StatColor(int current, int baseVal)
        {
            if (current > baseVal) return ColBuffed;
            if (current < baseVal) return ColReduced;
            return ColDefault;
        }

        static Color FrameColor(int current, int baseVal)
        {
            return current < baseVal ? Color.white : Color.black;
        }

        static CardView _currentSelected;

        CardData             _card;
        int                  _handIndex;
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

            if (nameText)     nameText.text     = card.name;
            if (descText)     descText.text     = card.description ?? "";
            if (manaCostText) { manaCostText.text = card.mana_cost.ToString(); manaCostText.color = StatColor(card.mana_cost, card.base_mana_cost); }
            if (manaFrame) manaFrame.color = FrameColor(card.mana_cost, card.base_mana_cost);

            if (attackText) attackText.gameObject.SetActive(card.CardType == CardType.Minion);
            if (healthText) healthText.gameObject.SetActive(card.CardType == CardType.Minion);
            if (attackText) { attackText.text = card.attack.ToString(); attackText.color = StatColor(card.attack, card.base_attack); }
            if (attackFrame) attackFrame.color = FrameColor(card.attack, card.base_attack);
            if (healthText) { healthText.text = card.health.ToString(); healthText.color = StatColor(card.health, card.base_health); }
            if (healthFrame) healthFrame.color = FrameColor(card.health, card.base_health);

            if (artImage != null && !string.IsNullOrEmpty(card.image_url))
                ImageLoader.Instance?.LoadImage(card.image_url, artImage);

            _originalSiblingIndex = transform.GetSiblingIndex();
            AnimateScale(Vector3.one);
            cardButton?.onClick.AddListener(OnClicked);
        }

        public static void ClearCurrentSelected()
        {
            if (_currentSelected == null) return;
            _currentSelected.AnimateScale(Vector3.one);
            _currentSelected._saberSimple?.SetActive(false);
            _currentSelected = null;
        }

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
                Debug.Log($"[CardView] Card {_handIndex} cannot be played (mana/board full?)");
                return;
            }

            // Üste çık
            _originalSiblingIndex = transform.GetSiblingIndex();
            transform.SetAsLastSibling();

            AnimateScale(new Vector3(1.8f, 1.8f, 1f));
            _currentSelected = this;

            if (_card.CardType == CardType.Minion && _saberSimple != null)
            {
                _saberSimple.ApplyMinionSelectedPreset();
                _saberSimple.glowRadius    = 0.035f;
                _saberSimple.coreIntensity = 18.0f;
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
            // Orijinal z-order'a dön
            transform.SetSiblingIndex(_originalSiblingIndex);
            AnimateScale(Vector3.one);
            _saberSimple?.SetActive(false);
            if (_currentSelected == this) _currentSelected = null;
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
    }
}

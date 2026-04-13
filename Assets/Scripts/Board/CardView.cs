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
        public Image           artImage;
        public Image           cardFrame;
        public Button          cardButton;

        static CardView _currentSelected;

        CardData      _card;
        int           _handIndex;
        int           _originalSiblingIndex;
        RectTransform _rt;

        void Awake()
        {
            _rt = GetComponent<RectTransform>();
            if (_rt) _rt.pivot = new Vector2(0.5f, 0f);
        }

        public void Setup(CardData card, int handIndex)
        {
            _card      = card;
            _handIndex = handIndex;

            if (nameText)     nameText.text     = card.name;
            if (descText)     descText.text     = card.description ?? "";
            if (manaCostText) manaCostText.text = card.mana_cost.ToString();

            if (attackText) attackText.gameObject.SetActive(card.CardType == CardType.Minion);
            if (healthText) healthText.gameObject.SetActive(card.CardType == CardType.Minion);
            if (attackText) attackText.text = card.attack.ToString();
            if (healthText) healthText.text = card.health.ToString();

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
            _currentSelected = null;
        }

        void OnClicked()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;

            if (_currentSelected == this)
            {
                // 2. tıklamada oyna (Minion veya Spell)
                AnimateScale(Vector3.one);
                _currentSelected = null;
                gm.PlaySelectedCard();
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

            // DEBUG: z-order testi için %50 opacity
            var cg = GetComponent<CanvasGroup>() ?? gameObject.AddComponent<CanvasGroup>();
            cg.alpha = 0.5f;

            AnimateScale(new Vector3(1.8f, 1.8f, 1f));
            _currentSelected = this;
        }

        public void Deselect()
        {
            var cg = GetComponent<CanvasGroup>();
            if (cg != null) cg.alpha = 1f;
            GameManager.Instance?.ClearHandSelection();
            // Orijinal z-order'a dön
            transform.SetSiblingIndex(_originalSiblingIndex);
            AnimateScale(Vector3.one);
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

using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ForgeOfMagic.Cards;
using ForgeOfMagic.Network;

namespace ForgeOfMagic.Board
{
    public class HeroView : MonoBehaviour
    {
        [Header("UI")]
        public TextMeshProUGUI nameText;
        public TextMeshProUGUI healthText;
        public TextMeshProUGUI armorText;
        public Image           portrait;       // mask container
        public Image           portraitImage;  // gerçek görsel (Portrait'in child'ı)
        public Button          heroButton;

        [Header("Glow")]
        public Image glowOverlay;

        string    _lastImageUrl;
        Coroutine _glowCoroutine;

        public void Refresh(HeroData hero, int health, int armor)
        {
            if (nameText)   nameText.text   = hero?.name ?? "—";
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

        public void SetAttackTarget(bool isTarget)
        {
            if (heroButton)
                heroButton.targetGraphic.color = isTarget
                    ? new Color(1f, 0.2f, 0.2f)
                    : Color.white;
        }

        public void SetGlowActive(bool active)
        {
            if (glowOverlay == null) return;
            glowOverlay.gameObject.SetActive(active);
            if (_glowCoroutine != null) StopCoroutine(_glowCoroutine);
            _glowCoroutine = active ? StartCoroutine(PulseGlow()) : null;
        }

        IEnumerator PulseGlow()
        {
            float t = 0f;
            while (true)
            {
                t += Time.deltaTime * 3f;
                float alpha = Mathf.Lerp(0.25f, 0.85f, (Mathf.Sin(t) + 1f) * 0.5f);
                var c = glowOverlay.color;
                glowOverlay.color = new Color(c.r, c.g, c.b, alpha);
                yield return null;
            }
        }
    }
}

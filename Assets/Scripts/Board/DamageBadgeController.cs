using System.Collections;
using UnityEngine;
using TMPro;

namespace ForgeOfMagic.Board
{
    public class DamageBadgeController : MonoBehaviour
    {
        public TextMeshProUGUI damageText;

        public IEnumerator Show(int damage)
        {
            if (damageText)
            {
                damageText.text  = $"-{damage}";
                damageText.color = Color.white;
            }

            // Sibling order'ın en üstüne çık — parent içinde en son = en üstte render
            transform.SetAsLastSibling();

            var rt = GetComponent<RectTransform>();

            // Scale up: ~4 frame
            float elapsed    = 0f;
            float scaleUpDur = 0.07f;
            while (elapsed < scaleUpDur)
            {
                elapsed += Time.deltaTime;
                float t    = Mathf.Clamp01(elapsed / scaleUpDur);
                float ease = 1f - Mathf.Pow(1f - t, 2f);
                rt.localScale = Vector3.one * Mathf.Lerp(0f, 1.2f, ease);
                yield return null;
            }
            rt.localScale = Vector3.one * 1.2f;

            // Küçük geri çekme: 1.2 → 1.0
            elapsed = 0f;
            float settleDur = 0.04f;
            while (elapsed < settleDur)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / settleDur);
                rt.localScale = Vector3.one * Mathf.Lerp(1.2f, 1f, t);
                yield return null;
            }
            rt.localScale = Vector3.one;

            // Bekle
            yield return new WaitForSeconds(1.2f);

            // Scale down: ~4 frame
            elapsed = 0f;
            float scaleDownDur = 0.07f;
            while (elapsed < scaleDownDur)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / scaleDownDur);
                rt.localScale = Vector3.one * Mathf.Lerp(1f, 0f, t * t);
                yield return null;
            }

            rt.localScale = Vector3.zero;
            gameObject.SetActive(false);
        }

        // Stat değişimi: pozitif → turuncu "+N", negatif → kırmızı "-N"
        public IEnumerator ShowStatChange(int value)
        {
            if (damageText)
            {
                damageText.text  = value >= 0 ? $"+{value}" : $"{value}";
                damageText.color = value >= 0
                    ? new Color(1f, 0.55f, 0.1f)   // turuncu (pozitif)
                    : new Color(1f, 0.15f, 0.15f);  // kırmızı (negatif)
            }

            transform.SetAsLastSibling();
            var rt = GetComponent<RectTransform>();

            float elapsed    = 0f;
            float scaleUpDur = 0.07f;
            while (elapsed < scaleUpDur)
            {
                elapsed += Time.deltaTime;
                float t    = Mathf.Clamp01(elapsed / scaleUpDur);
                float ease = 1f - Mathf.Pow(1f - t, 2f);
                rt.localScale = Vector3.one * Mathf.Lerp(0f, 1.2f, ease);
                yield return null;
            }
            rt.localScale = Vector3.one * 1.2f;

            elapsed = 0f;
            float settleDur = 0.04f;
            while (elapsed < settleDur)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / settleDur);
                rt.localScale = Vector3.one * Mathf.Lerp(1.2f, 1f, t);
                yield return null;
            }
            rt.localScale = Vector3.one;

            yield return new WaitForSeconds(1.2f);

            elapsed = 0f;
            float scaleDownDur = 0.07f;
            while (elapsed < scaleDownDur)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / scaleDownDur);
                rt.localScale = Vector3.one * Mathf.Lerp(1f, 0f, t * t);
                yield return null;
            }
            rt.localScale = Vector3.zero;
            gameObject.SetActive(false);
        }

        public IEnumerator ShowHeal(int amount)
        {
            if (damageText)
            {
                damageText.text  = $"+{amount}";
                damageText.color = new Color(0.2f, 1f, 0.4f); // yeşil
            }

            transform.SetAsLastSibling();
            var rt = GetComponent<RectTransform>();

            float elapsed    = 0f;
            float scaleUpDur = 0.07f;
            while (elapsed < scaleUpDur)
            {
                elapsed += Time.deltaTime;
                float t    = Mathf.Clamp01(elapsed / scaleUpDur);
                float ease = 1f - Mathf.Pow(1f - t, 2f);
                rt.localScale = Vector3.one * Mathf.Lerp(0f, 1.2f, ease);
                yield return null;
            }
            rt.localScale = Vector3.one * 1.2f;

            elapsed = 0f;
            float settleDur = 0.04f;
            while (elapsed < settleDur)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / settleDur);
                rt.localScale = Vector3.one * Mathf.Lerp(1.2f, 1f, t);
                yield return null;
            }
            rt.localScale = Vector3.one;

            yield return new WaitForSeconds(1.2f);

            elapsed = 0f;
            float scaleDownDur = 0.07f;
            while (elapsed < scaleDownDur)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / scaleDownDur);
                rt.localScale = Vector3.one * Mathf.Lerp(1f, 0f, t * t);
                yield return null;
            }

            rt.localScale = Vector3.zero;
            gameObject.SetActive(false);
        }
    }
}

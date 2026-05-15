using System.Collections;
using UnityEngine;

namespace ForgeOfMagic.Effects
{
    public class CameraShake : MonoBehaviour
    {
        public static CameraShake Instance { get; private set; }

        [Tooltip("Shake uygulanacak Canvas RectTransform")]
        public RectTransform canvasRT;

        void Awake()
        {
            Instance = this;
        }

        public void ShakeLight()  => StartCoroutine(DoShake(2f,  0.2f));
        public void ShakeMedium() => StartCoroutine(DoShake(4f,  0.3f));
        public void ShakeHeavy()  => StartCoroutine(DoShake(7f,  0.45f));
        public void ShakeEpic()   => StartCoroutine(DoShake(12f, 0.8f));

        IEnumerator DoShake(float magnitude, float duration)
        {
            if (canvasRT == null) yield break;

            Vector3 original = canvasRT.localPosition;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                float dampen = 1f - (elapsed / duration);
                float x = Random.Range(-1f, 1f) * magnitude * dampen;
                float y = Random.Range(-1f, 1f) * magnitude * dampen;
                canvasRT.localPosition = original + new Vector3(x, y, 0f);
                elapsed += Time.deltaTime;
                yield return null;
            }

            canvasRT.localPosition = original;
        }
    }
}

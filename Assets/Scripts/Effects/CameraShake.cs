using System.Collections;
using UnityEngine;

namespace ForgeOfMagic.Effects
{
    public class CameraShake : MonoBehaviour
    {
        public static CameraShake Instance { get; private set; }

        [Tooltip("Sallanacak tüm objeler — Battlefield, Board, HUD, EndTurnButton vb.")]
        public RectTransform[] targets;

        void Awake() => Instance = this;

        public void ShakeLight()  => StartCoroutine(DoShake(2f,  0.2f));
        public void ShakeMedium() => StartCoroutine(DoShake(4f,  0.3f));
        public void ShakeHeavy()  => StartCoroutine(DoShake(7f,  0.45f));
        public void ShakeEpic()   => StartCoroutine(DoShake(12f, 0.8f));          // legendary
        public void ShakeMythic() => StartCoroutine(DoShake(12f * 3.2f, 1.25f));   // mythic: legendary'nin 2.5× şiddeti

        IEnumerator DoShake(float magnitude, float duration)
        {
            if (targets == null || targets.Length == 0) yield break;

            var originals = new Vector3[targets.Length];
            for (int i = 0; i < targets.Length; i++)
                if (targets[i] != null) originals[i] = targets[i].localPosition;

            float elapsed = 0f;
            while (elapsed < duration)
            {
                float dampen = 1f - (elapsed / duration);
                float x = Random.Range(-1f, 1f) * magnitude * dampen;
                float y = Random.Range(-1f, 1f) * magnitude * dampen;
                for (int i = 0; i < targets.Length; i++)
                    if (targets[i] != null)
                        targets[i].localPosition = originals[i] + new Vector3(x, y, 0f);
                elapsed += Time.deltaTime;
                yield return null;
            }

            for (int i = 0; i < targets.Length; i++)
                if (targets[i] != null)
                    targets[i].localPosition = originals[i];
        }
    }
}

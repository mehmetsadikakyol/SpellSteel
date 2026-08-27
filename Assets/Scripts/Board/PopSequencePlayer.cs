using System.Collections;
using UnityEngine;

namespace ForgeOfMagic.Board
{
    // OnEnable'da bir dizi RectTransform'u SIRAYLA overshoot (bam-bam-bam) pop'lar — LeaguePromotionView'daki sıralı-pop
    // mantığının yeniden kullanılabilir hali. SetActive ile açılan panellere (victory/defeat) ekle, elemanları sırayla ata.
    public class PopSequencePlayer : MonoBehaviour
    {
        [Tooltip("Sırayla pop'lanacak elemanlar (bam-bam-bam sırası). Boşlar atlanır.")]
        public RectTransform[] popSequence;
        public float popStagger   = 0.16f;   // bam→bam arası gecikme
        public float popEach      = 0.42f;   // her elemanın pop süresi
        public float popOvershoot = 1.7f;    // salınım/overshoot (0=düz, ~1.7 juice)

        void OnEnable()
        {
            if (popSequence == null || popSequence.Length == 0) return;
            foreach (var rt in popSequence) if (rt) rt.localScale = Vector3.zero;   // gizle → sırayla pop
            StopAllCoroutines();
            StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            foreach (var rt in popSequence)
            {
                if (!rt) continue;
                StartCoroutine(PopOne(rt));   // bounce'lar üst üste binsin
                yield return new WaitForSecondsRealtime(popStagger);
            }
        }

        IEnumerator PopOne(RectTransform rt)
        {
            float t = 0f, dur = Mathf.Max(0.01f, popEach);
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                rt.localScale = Vector3.one * EaseOutBack(Mathf.Clamp01(t / dur));
                yield return null;
            }
            rt.localScale = Vector3.one;
        }

        // Overshoot (back) ease: 0 → 1'i biraz aşıp geri oturur (juice/salınım). popOvershoot=0'da düz.
        float EaseOutBack(float x)
        {
            float c1 = popOvershoot, c3 = c1 + 1f, p = x - 1f;
            return 1f + c3 * p * p * p + c1 * p * p;
        }
    }
}

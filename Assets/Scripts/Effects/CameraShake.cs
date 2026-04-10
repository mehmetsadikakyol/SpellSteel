using System.Collections;
using UnityEngine;
using Cinemachine;

namespace ForgeOfMagic.Effects
{
    public class CameraShake : MonoBehaviour
    {
        public static CameraShake Instance { get; private set; }

        [SerializeField] CinemachineImpulseSource impulseSource;

        void Awake()
        {
            Instance = this;
            if (impulseSource == null)
                impulseSource = GetComponent<CinemachineImpulseSource>();
        }

        // ── Public API ───────────────────────────────────

        /// <summary>Hafif — kart oynamak, minyon yerleştirmek</summary>
        public void ShakeLight()  => Shake(0.1f);

        /// <summary>Orta — saldırı</summary>
        public void ShakeMedium() => Shake(0.3f);

        /// <summary>Güçlü — büyü, ölüm</summary>
        public void ShakeHeavy()  => Shake(0.6f);

        /// <summary>Deprem — epic/legendary büyüler</summary>
        public void ShakeEpic()   => Shake(1.2f);

        // ── Internal ─────────────────────────────────────

        void Shake(float force)
        {
            impulseSource?.GenerateImpulse(force);
        }
    }
}

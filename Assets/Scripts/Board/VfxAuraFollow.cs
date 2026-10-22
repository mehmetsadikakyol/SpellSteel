using UnityEngine;

namespace ForgeOfMagic.Board
{
    // Kalıcı rarity aura'sının davranışı (BoardController._auras tarafından yönetilir). Overlay'de yaşar, bir minyon
    // anchor'ını takip eder. Board her hard-refresh'te minyon GO'sunu yıkıp yeniden kurduğu için anchor sürekli değişir
    // → Retarget ile yeni anchor'a bağlanır (aura KORUNUR, titremez). Emisyon startDelay sonra başlar (güçlü yere-koyma
    // VFX'i bitince devreye girsin). Minyon board'dan ayrılınca BoardController Despawn çağırır.
    public class VfxAuraFollow : MonoBehaviour
    {
        RectTransform    _target;
        float            _startDelay;
        float            _elapsed;
        bool             _started;
        ParticleSystem[] _systems;

        public void Init(RectTransform target, float startDelay)
        {
            _target     = target;
            _startDelay = startDelay;
            _systems    = GetComponentsInChildren<ParticleSystem>(true);
            // playOnAwake prefab gecikmeyi atlamasın → başta temizle; emisyonu startDelay sonra Play ile açacağız.
            foreach (var ps in _systems)
                if (ps != null) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        // Yeni minyon GO'sunun anchor'ına yönlendir (hard-refresh sonrası). null gelirse eski hedefi koru.
        public void Retarget(RectTransform target)
        {
            if (target != null) _target = target;
        }

        void LateUpdate()
        {
            if (_target != null) transform.position = _target.position;

            if (!_started)
            {
                _elapsed += Time.deltaTime;
                if (_elapsed >= _startDelay)
                {
                    _started = true;
                    foreach (var ps in _systems)
                        if (ps != null) ps.Play();
                }
            }
        }

        // Emisyonu kes, mevcut particle'lar sönene kadar yaşat, sonra yok et.
        public void Despawn(float lifetime)
        {
            enabled = false;   // takibi/Play'i durdur
            foreach (var ps in _systems)
                if (ps != null) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            Destroy(gameObject, lifetime);
        }
    }
}

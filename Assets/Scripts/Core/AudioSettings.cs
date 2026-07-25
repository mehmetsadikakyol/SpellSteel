using System;
using System.Collections.Generic;
using UnityEngine;

namespace ForgeOfMagic.Core
{
    // Merkezi ses ayarı: iki bağımsız seviye — MUSIC ve SFX (her biri 0..1, varsayılan 1 = %100, 0 = mute).
    // PlayerPrefs'e kaydedilir (oyunlar arası kalıcı). DontDestroyOnLoad → menü ve oyun sahnesinde tek örnek.
    //
    // FORMÜL: son ses = kaynağın BASE volume'u × ilgili seviye. Örn menü müziği base 0.15, MUSIC 0.5 → 0.075.
    //   - Music: kaynak base'i × Music (owner'lar Changed event'inde yeniden hesaplar; BgMusic/menuMusic).
    //   - SFX: RegisterSfx ile kaydedilen AudioSource'ların base'i × Sfx. PlayOneShot kaynağın .volume'uyla
    //     çarptığı için tek AudioSource'a set etmek o kaynaktan çalan TÜM SFX'leri ölçekler (33 çağrıya dokunmadan).
    public class AudioSettings : MonoBehaviour
    {
        public static AudioSettings Instance { get; private set; }

        const string MUSIC_KEY = "audio_music_vol01";
        const string SFX_KEY   = "audio_sfx_vol01";

        static float _music = 1f, _sfx = 1f;
        static bool  _loaded;

        // Seviye değişince tetiklenir → music owner'ları (menü/oyun BG) kendi base × Music'i yeniden uygular.
        public static event Action Changed;

        static void EnsureLoaded()
        {
            if (_loaded) return;
            _music  = PlayerPrefs.GetFloat(MUSIC_KEY, 1f);
            _sfx    = PlayerPrefs.GetFloat(SFX_KEY,   1f);
            _loaded = true;
        }

        // 0..1 seviyeler (UI 0..100'ü 100'e böler). EnsureLoaded → manager sahnede olmasa bile kayıtlı değer okunur.
        public static float Music { get { EnsureLoaded(); return _music; } }
        public static float Sfx   { get { EnsureLoaded(); return _sfx; } }

        // Kayıtlı SFX kaynakları → base volume (ilk register anındaki .volume). Değişince base × Sfx uygulanır.
        readonly Dictionary<AudioSource, float> _sfxBase = new Dictionary<AudioSource, float>();

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            EnsureLoaded();
        }

        // Manager sahnede yoksa (ör. editörde doğrudan oyun sahnesi) otomatik oluştur → her yerden güvenli erişim.
        public static AudioSettings Ensure()
        {
            if (Instance == null)
            {
                var go = new GameObject("AudioSettings");
                Instance = go.AddComponent<AudioSettings>();   // Awake: Instance + DontDestroyOnLoad
            }
            return Instance;
        }

        public void SetMusic01(float v)
        {
            EnsureLoaded();
            _music = Mathf.Clamp01(v);
            PlayerPrefs.SetFloat(MUSIC_KEY, _music);
            Changed?.Invoke();   // music owner'ları yeniden uygular
        }

        public void SetSfx01(float v)
        {
            EnsureLoaded();
            _sfx = Mathf.Clamp01(v);
            PlayerPrefs.SetFloat(SFX_KEY, _sfx);
            ApplySfx();          // kayıtlı SFX kaynaklarına base × Sfx
            Changed?.Invoke();
        }

        // Bir SFX AudioSource'unu kaydet: base volume'unu yakalar, hemen base × Sfx uygular. Sonraki değişimlerde ApplySfx tazeler.
        public static void RegisterSfx(AudioSource s)
        {
            if (s == null) return;
            var mgr = Ensure();
            if (!mgr._sfxBase.ContainsKey(s)) mgr._sfxBase[s] = s.volume;   // base = register anındaki .volume
            s.volume = mgr._sfxBase[s] * Sfx;
        }

        void ApplySfx()
        {
            List<AudioSource> dead = null;
            foreach (var kv in _sfxBase)
            {
                if (kv.Key == null) { (dead ??= new List<AudioSource>()).Add(kv.Key); continue; }
                kv.Key.volume = kv.Value * _sfx;
            }
            if (dead != null) foreach (var d in dead) _sfxBase.Remove(d);
        }
    }
}

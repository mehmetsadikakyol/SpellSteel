using System;
using UnityEngine;
using UnityEngine.Video;

namespace ForgeOfMagic.Board
{
    // Oyun boyunca SABİT 2 VideoPlayer havuzu — bir kez yaratılır (ilk kiralamada, lazy), DontDestroyOnLoad, ASLA silinmez.
    // HeroVideoController'lar kendi VideoPlayer'ını yaratmaz; buradan round-robin kiralar → en fazla 2 HW decoder yaşar
    // (Android 1024² H264 limiti). Create/destroy churn olmadığı için decoder sızıntısı da olmaz (sahneler-arası birikme yok).
    // loopPointReached/errorReceived'e havuz BİR KEZ abone olur ve o anki kiracıya yönlendirir → bayat cross-controller
    // callback yok. Düşük cihazda video hiç oynamadığı için kiralama olmaz → havuz hiç yaratılmaz.
    public class HeroVideoPool : MonoBehaviour
    {
        const int PoolSize = 2;

        static HeroVideoPool _instance;
        public static HeroVideoPool Instance
        {
            get
            {
                if (_instance == null)
                    _instance = new GameObject("HeroVideoPool").AddComponent<HeroVideoPool>();
                return _instance;
            }
        }

        class Slot
        {
            public VideoPlayer vp;
            public object      owner;
            public Action<VideoPlayer>         onEnded;
            public Action<VideoPlayer, string> onError;
        }

        Slot[] _slots;
        int    _next;

        void Awake()
        {
            if (_instance != null && _instance != this) { Destroy(gameObject); return; }
            _instance = this;
            DontDestroyOnLoad(gameObject);

            _slots = new Slot[PoolSize];
            for (int i = 0; i < PoolSize; i++)
            {
                var child = new GameObject($"VideoPlayer_{i}");
                child.transform.SetParent(transform, false);

                var vp = child.AddComponent<VideoPlayer>();
                vp.playOnAwake       = false;
                vp.isLooping         = false;
                vp.waitForFirstFrame = true;
                vp.renderMode        = VideoRenderMode.RenderTexture;
                vp.audioOutputMode   = VideoAudioOutputMode.None;

                var slot = new Slot { vp = vp };
                _slots[i] = slot;
                vp.loopPointReached += v      => slot.onEnded?.Invoke(v);       // o anki kiracıya yönlendir
                vp.errorReceived    += (v, m) => slot.onError?.Invoke(v, m);
            }
        }

        // Round-robin sıradaki VideoPlayer'ı kirala. Önceki kiracının durumunu temizler (stop + targetTexture=null).
        // Event'ler verilen callback'lere yönlenir. (≤2 eşzamanlı kiracı olduğundan 2 slot yeterli; 3. olursa en eskiyi alır.)
        public VideoPlayer Acquire(object owner, Action<VideoPlayer> onEnded, Action<VideoPlayer, string> onError)
        {
            var slot = _slots[_next];
            _next = (_next + 1) % PoolSize;
            ResetSlot(slot);
            slot.owner   = owner;
            slot.onEnded = onEnded;
            slot.onError = onError;
            return slot.vp;
        }

        // owner'ın kiraladığı slot'u (varsa) boşalt. Başkası o slot'u çoktan kiraladıysa dokunmaz.
        public void Release(object owner)
        {
            if (_slots == null || owner == null) return;
            foreach (var s in _slots)
                if (s.owner == owner) ResetSlot(s);
        }

        // Havuzu YARATMADAN boşalt (controller OnDestroy / uygulama kapanışı için — Instance getter'ı tetikleyip
        // kapanırken yeni GameObject yaratmasın).
        public static void ReleaseOwner(object owner)
        {
            if (_instance != null) _instance.Release(owner);
        }

        void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        static void ResetSlot(Slot s)
        {
            if (s.vp != null)
            {
                if (s.vp.isPlaying) s.vp.Stop();
                s.vp.targetTexture = null;
            }
            s.owner   = null;
            s.onEnded = null;
            s.onError = null;
        }
    }
}

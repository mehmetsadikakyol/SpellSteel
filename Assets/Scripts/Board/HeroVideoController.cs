using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;
using ForgeOfMagic.Core;

namespace ForgeOfMagic.Board
{
    // Board hero görseli. useVideo açıksa ırka göre video oynatır (rastgele idle playlist + victory/defeat),
    // kapalıysa sabit sprite gösterir. Bir hero slotuna takılır; ırkı maçtan ApplyHeroId(hero.id) ile alır
    // (per-side doğru kaynak — NetworkGameManager.OpponentRace CPU maçında yanlış olabilir).
    //
    // Idle: klip bitince (loopPointReached) listeden arka arkaya aynısı gelmeden yeni rastgele idle.
    // Victory/Defeat: tek sefer oynar, son karede durur. Statik sprite boşsa HeroSpriteLibrary.ForRace'e düşer.
    [RequireComponent(typeof(VideoPlayer))]
    public class HeroVideoController : MonoBehaviour
    {
        [System.Serializable]
        public class RaceVisuals
        {
            public string      race;          // human | undead | tower | chaos | nature | inferno
            public Sprite      staticSprite;  // video kapalıyken; boşsa HeroSpriteLibrary.ForRace(race)
            public VideoClip[] idleClips;     // rastgele idle playlist (hepsi aynı çözünürlük)
            public VideoClip   victoryClip;
            public VideoClip   defeatClip;
        }

        [Header("Mod")]
        public bool useVideo;                 // açık: video; kapalı: sabit sprite

        [Header("Hedefler")]
        public Image    staticImage;          // video kapalıyken görünür
        public RawImage videoImage;           // video açıkken görünür (RenderTexture'a çizilir)

        [Header("Irk görselleri (6 ırk)")]
        public RaceVisuals[] races;

        [Header("Editör önizleme (opsiyonel)")]
        public string previewRace;            // doluysa Start'ta uygulanır; maç ApplyHeroId ile ezer

        enum Mode { Idle, Victory, Defeat }

        VideoPlayer   _vp;
        RenderTexture _rt;
        RaceVisuals   _current;
        Mode          _mode;
        int           _lastIdle = -1;

        void Awake()
        {
            _vp = GetComponent<VideoPlayer>();
            _vp.playOnAwake       = false;
            _vp.isLooping         = false;   // bitişte loopPointReached → Idle'da sıradaki random; victory/defeat'te durur
            _vp.waitForFirstFrame = true;    // ilk kare hazır olmadan gösterme (siyah/atlanan kare yok)
            _vp.renderMode        = VideoRenderMode.RenderTexture;
            _vp.audioOutputMode   = VideoAudioOutputMode.None;
            _vp.loopPointReached += OnClipEnded;
            Debug.Log($"[HVC] Awake on '{name}' useVideo={useVideo} previewRace='{previewRace}' races={(races?.Length ?? 0)}");
        }

        void Start()
        {
            Debug.Log($"[HVC] Start on '{name}' previewRace='{previewRace}'");
            if (!string.IsNullOrEmpty(previewRace)) ApplyRace(previewRace);
        }

        // "hero_undead_001" → "undead" → ApplyRace
        public void ApplyHeroId(string heroId)
        {
            if (string.IsNullOrEmpty(heroId)) return;
            var parts = heroId.Split('_');
            if (parts.Length >= 2) ApplyRace(parts[1]);
        }

        public void ApplyRace(string race)
        {
            _current = EntryFor(race);
            _mode    = Mode.Idle;

            Debug.Log($"[HVC] ApplyRace race='{race}' entryFound={_current != null} useVideo={useVideo} idleCount={(_current?.idleClips?.Length ?? 0)} staticImg={(staticImage!=null)} videoImg={(videoImage!=null)}");

            if (useVideo && _current != null && _current.idleClips != null && _current.idleClips.Length > 0)
                ShowVideoIdle();
            else
                ShowStatic(race);
        }

        public void PlayVictory() => PlayOneShot(Mode.Victory, _current?.victoryClip);
        public void PlayDefeat()  => PlayOneShot(Mode.Defeat,  _current?.defeatClip);

        void PlayOneShot(Mode mode, VideoClip clip)
        {
            if (!useVideo || clip == null) return;   // sabit modda veya klip yoksa dokunma
            _mode = mode;
            _vp.clip = clip;
            _vp.Play();
        }

        void ShowStatic(string race)
        {
            StopVideo();
            if (videoImage) videoImage.gameObject.SetActive(false);
            if (staticImage)
            {
                var sprite = _current?.staticSprite != null ? _current.staticSprite : HeroSpriteLibrary.ForRace(race);
                if (sprite != null) staticImage.sprite = sprite;
                staticImage.gameObject.SetActive(true);
            }
        }

        void ShowVideoIdle()
        {
            if (staticImage) staticImage.gameObject.SetActive(false);
            EnsureRenderTexture();
            if (videoImage) videoImage.gameObject.SetActive(true);
            _lastIdle = -1;
            PlayNextIdle();
        }

        void PlayNextIdle()
        {
            var clips = _current.idleClips;
            int i;
            if (clips.Length == 1 || _lastIdle < 0) i = Random.Range(0, clips.Length);
            else { i = Random.Range(0, clips.Length - 1); if (i >= _lastIdle) i++; }   // arka arkaya aynısı gelmesin
            _lastIdle = i;
            _vp.clip = clips[i];
            _vp.Play();
            Debug.Log($"[HVC] PlayNextIdle i={i} clip={(clips[i]!=null?clips[i].name:"NULL")} rt={(_rt!=null)} videoActive={(videoImage!=null && videoImage.gameObject.activeSelf)}");
        }

        void OnClipEnded(VideoPlayer vp)
        {
            if (_mode == Mode.Idle) PlayNextIdle();   // victory/defeat: son karede durur
        }

        // RenderTexture'ı ilk klibin boyutuna göre kur (idle'lar aynı çözünürlükte olmalı).
        void EnsureRenderTexture()
        {
            var clip = FirstClip();
            Debug.Log($"[HVC] EnsureRT firstClip={(clip!=null?clip.name:"NULL")} size={(clip!=null?clip.width+"x"+clip.height:"-")}");
            if (clip == null) return;
            int w = (int)clip.width, h = (int)clip.height;
            if (_rt != null && (_rt.width != w || _rt.height != h)) { _rt.Release(); _rt = null; }
            if (_rt == null)
            {
                _rt = new RenderTexture(w, h, 0);
                _vp.targetTexture = _rt;
                if (videoImage) videoImage.texture = _rt;
            }
        }

        VideoClip FirstClip()
        {
            if (_current == null) return null;
            if (_current.idleClips != null && _current.idleClips.Length > 0 && _current.idleClips[0] != null)
                return _current.idleClips[0];
            return _current.victoryClip != null ? _current.victoryClip : _current.defeatClip;
        }

        void StopVideo()
        {
            if (_vp != null && _vp.isPlaying) _vp.Stop();
        }

        RaceVisuals EntryFor(string race)
        {
            if (races == null || string.IsNullOrEmpty(race)) return null;
            foreach (var r in races) if (r != null && r.race == race) return r;
            return null;
        }

        void OnDestroy()
        {
            if (_vp) _vp.loopPointReached -= OnClipEnded;
            if (_rt) _rt.Release();
        }
    }
}

using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace ForgeOfMagic.MainMenu
{
    // POC: bir hero'nun idle klip listesinden rastgele birini oynatır; biten klibin ardından listeden
    // (arka arkaya aynısı gelmeden) yine rastgele biri başlar → kesintisiz random idle zinciri.
    // Tüm idle klipleri aynı çözünürlükte olmalı (RenderTexture ilk klibe göre kurulur).
    [RequireComponent(typeof(VideoPlayer))]
    public class HeroVideoPoc : MonoBehaviour
    {
        public RawImage    targetImage;   // videonun gösterileceği UI RawImage
        public VideoClip[] idleClips;     // idle klipleri (Assets/Sprites/Heroes/ içinden sürükle)

        VideoPlayer   _vp;
        RenderTexture _rt;
        int           _last = -1;

        void Awake()
        {
            _vp = GetComponent<VideoPlayer>();
            _vp.playOnAwake       = false;
            _vp.isLooping         = false;   // tek klip loop etmez; bitince loopPointReached → sıradaki random
            _vp.waitForFirstFrame = true;    // ilk kare hazır olmadan gösterme (siyah/atlanan kare yok)
            _vp.renderMode        = VideoRenderMode.RenderTexture;
            _vp.audioOutputMode   = VideoAudioOutputMode.None;   // sessiz
            _vp.loopPointReached += OnClipEnded;
        }

        void Start()
        {
            if (idleClips == null || idleClips.Length == 0 || targetImage == null)
            {
                Debug.LogWarning("[HeroVideoPoc] idleClips boş veya targetImage atanmamış.");
                return;
            }

            _rt = new RenderTexture((int)idleClips[0].width, (int)idleClips[0].height, 0);
            _vp.targetTexture   = _rt;
            targetImage.texture = _rt;

            PlayRandom();
        }

        void OnClipEnded(VideoPlayer vp) => PlayRandom();

        void PlayRandom()
        {
            _vp.clip = NextClip();
            _vp.Play();   // klip değişti → VideoPlayer kendi hazırlar; waitForFirstFrame ilk kareyi bekletir
        }

        // Rastgele klip seç; birden fazla varsa arka arkaya aynısını seçme.
        VideoClip NextClip()
        {
            int i;
            if (idleClips.Length == 1 || _last < 0) i = Random.Range(0, idleClips.Length);
            else { i = Random.Range(0, idleClips.Length - 1); if (i >= _last) i++; }
            _last = i;
            return idleClips[i];
        }

        void OnDestroy()
        {
            if (_vp) _vp.loopPointReached -= OnClipEnded;
            if (_rt) _rt.Release();
        }
    }
}

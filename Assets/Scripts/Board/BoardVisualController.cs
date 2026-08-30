using System;
using UnityEngine;
using UnityEngine.UI;
using ForgeOfMagic.Network;

namespace ForgeOfMagic.Board
{
    // Random battlefield: server maça bir board seçer (NetworkGameManager.MatchBoardId), iki oyuncu da AYNI id'yi alır.
    // Board id'ye göre 3 şeyi değiştirir: arka plan sprite'ı, hero çerçeveleri, efekt GameObject'i.
    // Scene yüklenince bir kez uygulanır (VS panel board'u kapatırken → görsel geçiş görünmez).
    public class BoardVisualController : MonoBehaviour
    {
        [Serializable]
        public struct BoardTheme
        {
            public Sprite     background;      // board arka planı
            public Sprite     heroFrame;       // hero çerçevesi (aşağıdaki heroFrames Image'lerinin hepsine uygulanır)
            public float      heroFramePosX;   // çerçeve RectTransform anchoredPosition.x
            public float      heroFramePosY;   // çerçeve RectTransform anchoredPosition.y
            public float      heroFrameWidth;  // çerçeve genişliği (mevcut anchor'lara göre)
            public float      heroFrameHeight; // çerçeve yüksekliği
            public GameObject effects;         // bu board'un efekt objesi (scene'de kapalı durur; sadece seçilen aktif olur)
        }

        [Header("Scene targets")]
        public Image   background;      // tam ekran board arka plan Image'i
        public Image[] heroFrames;      // player + opponent hero çerçeve Image'leri

        [Header("Boards (index = board id)")]
        public BoardTheme[] boards;

        void Start() => Apply(NetworkGameManager.MatchBoardId);

        void Apply(int id)
        {
            if (boards == null || boards.Length == 0) return;
            if (id < 0 || id >= boards.Length) id = 0;   // server id client'tan fazlaysa güvenli fallback
            var theme = boards[id];

            if (background != null && theme.background != null) background.sprite = theme.background;

            if (heroFrames != null)
                foreach (var frame in heroFrames)
                {
                    if (frame == null) continue;
                    if (theme.heroFrame != null) frame.sprite = theme.heroFrame;
                    var rt = frame.rectTransform;
                    rt.anchoredPosition = new Vector2(theme.heroFramePosX, theme.heroFramePosY);
                    rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, theme.heroFrameWidth);
                    rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,   theme.heroFrameHeight);
                }

            for (int i = 0; i < boards.Length; i++)
                if (boards[i].effects != null) boards[i].effects.SetActive(i == id);
        }
    }
}

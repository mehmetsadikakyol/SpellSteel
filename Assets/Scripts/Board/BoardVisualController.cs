using System;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;
using ForgeOfMagic.Network;

namespace ForgeOfMagic.Board
{
    // Random battlefield: server maça bir board seçer (NetworkGameManager.MatchBoardId), iki oyuncu da AYNI id'yi alır.
    // Board id'ye göre 3 şeyi değiştirir: arka plan sprite'ı, hero çerçeveleri (player + opponent AYRI), efekt GameObject'i.
    // Scene yüklenince bir kez uygulanır (VS panel board'u kapatırken → görsel geçiş görünmez).
    public class BoardVisualController : MonoBehaviour
    {
        [Serializable]
        public struct BoardTheme
        {
            public Sprite background;   // board arka planı

            // Eski tek-frame alanları player'a taşındı (FormerlySerializedAs → boards 0/1 verisi korunur).
            [Header("Player hero frame")]
            [FormerlySerializedAs("heroFrame")]       public Sprite playerHeroFrame;
            [FormerlySerializedAs("heroFramePosX")]   public float  playerHeroFramePosX;
            [FormerlySerializedAs("heroFramePosY")]   public float  playerHeroFramePosY;
            [FormerlySerializedAs("heroFrameWidth")]  public float  playerHeroFrameWidth;
            [FormerlySerializedAs("heroFrameHeight")] public float  playerHeroFrameHeight;

            // Opponent frame SET EDİLMEMİŞSE (sprite boş) player değerlerine düşer → eski boardlarda (ikisi aynı) re-entry gerekmez.
            [Header("Opponent hero frame (sprite boşsa player'a düşer)")]
            public Sprite opponentHeroFrame;
            public float  opponentHeroFramePosX;
            public float  opponentHeroFramePosY;
            public float  opponentHeroFrameWidth;
            public float  opponentHeroFrameHeight;

            public GameObject effects;   // bu board'un efekt objesi (scene'de kapalı durur; sadece seçilen aktif olur)
        }

        [Header("Scene targets")]
        public Image background;          // tam ekran board arka plan Image'i
        public Image playerHeroFrame;     // player hero çerçeve Image'i
        public Image opponentHeroFrame;   // opponent hero çerçeve Image'i

        [Header("Boards (index = board id)")]
        public BoardTheme[] boards;

        void Start() => Apply(NetworkGameManager.MatchBoardId);

        void Apply(int id)
        {
            if (boards == null || boards.Length == 0) return;
            if (id < 0 || id >= boards.Length) id = 0;   // server id client'tan fazlaysa güvenli fallback
            var theme = boards[id];

            if (background != null && theme.background != null) background.sprite = theme.background;

            ApplyFrame(playerHeroFrame, theme.playerHeroFrame,
                       theme.playerHeroFramePosX, theme.playerHeroFramePosY, theme.playerHeroFrameWidth, theme.playerHeroFrameHeight);

            bool hasOpp = theme.opponentHeroFrame != null;
            ApplyFrame(opponentHeroFrame,
                       hasOpp ? theme.opponentHeroFrame       : theme.playerHeroFrame,
                       hasOpp ? theme.opponentHeroFramePosX   : theme.playerHeroFramePosX,
                       hasOpp ? theme.opponentHeroFramePosY   : theme.playerHeroFramePosY,
                       hasOpp ? theme.opponentHeroFrameWidth  : theme.playerHeroFrameWidth,
                       hasOpp ? theme.opponentHeroFrameHeight : theme.playerHeroFrameHeight);

            for (int i = 0; i < boards.Length; i++)
                if (boards[i].effects != null) boards[i].effects.SetActive(i == id);
        }

        static void ApplyFrame(Image frame, Sprite sprite, float posX, float posY, float width, float height)
        {
            if (frame == null) return;
            if (sprite != null) frame.sprite = sprite;
            var rt = frame.rectTransform;
            rt.anchoredPosition = new Vector2(posX, posY);
            rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,   height);
        }
    }
}

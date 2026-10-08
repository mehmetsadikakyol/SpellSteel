using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using ForgeOfMagic.Network;

namespace ForgeOfMagic.Board
{
    // Emote sistemi (Clash Royale tarzı, güvenli iletişim). Preset emote'lar → SADECE id relay (server whitelist+rate-limit,
    // engine'e DOKUNMAZ). Kendi emote'unu basınca hemen kendi tarafında oynatır + server'a yollar; rakipten gelince rakip
    // tarafında oynatır. Görsel = single PNG + pop-in/fade tween + ses (ileride sprite-sheet/Spine ile animasyona yükseltilebilir).
    public class EmoteManager : MonoBehaviour
    {
        [Serializable]
        public class EmoteEntry
        {
            public string     id;      // server whitelist deseni: emote_[a-z0-9_] (ör. emote_1, emote_laugh)
            public Sprite     sprite;  // single PNG
            public AudioClip  sound;   // opsiyonel
            public Button     button;  // picker'daki buton (onClick otomatik bağlanır)
        }

        [Header("Emotes (id + sprite + ses + picker butonu)")]
        public EmoteEntry[] emotes;

        [Header("Picker")]
        public GameObject pickerPanel;         // emote seçim paneli (başta KAPALI); toggle butonu açar/kapar
        public Button     pickerToggleButton;  // emote panelini aç/kapa
        public Button     pickerCloseButton;   // emote panelini KAPAT (emote göndermeden vazgeçince)

        [Header("Bubble (hero yanına yerleştir — kendi ve rakip)")]
        public Image playerEmoteBubble;    // kendi hero'nun yanı (başta gizli)
        public Image opponentEmoteBubble;  // rakip hero'nun yanı (başta gizli)

        [Header("Zamanlama")]
        public float popTime  = 0.18f;   // 0→1.15 ölçek (overshoot)
        public float holdTime = 1.2f;    // tam görünür bekleme
        public float fadeTime = 0.3f;    // kaybolma

        [Header("Mute")]
        public bool   muteOpponent;      // rakip emote'larını görme (opsiyonel toggle)
        public Button muteToggleButton;  // opsiyonel

        Coroutine _playerAnim, _oppAnim;
        AudioSource _audio;   // emote sesi — UISoundManager oyun sahnesinde YOK, kendi kaynağımızı kullan (SFX seviyesine kayıtlı)

        void Start()
        {
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false;
            ForgeOfMagic.Core.AudioSettings.RegisterSfx(_audio);

            // Picker butonlarını bağla (her emote → SendEmote(id)).
            if (emotes != null)
                foreach (var e in emotes)
                {
                    if (e?.button == null || string.IsNullOrEmpty(e.id)) continue;
                    var id = e.id;   // closure kopyası
                    e.button.onClick.AddListener(() => SendEmote(id));
                }
            if (pickerToggleButton) pickerToggleButton.onClick.AddListener(TogglePicker);
            if (pickerCloseButton)  pickerCloseButton.onClick.AddListener(ClosePicker);
            if (muteToggleButton)   muteToggleButton.onClick.AddListener(() => muteOpponent = !muteOpponent);

            if (pickerPanel) pickerPanel.SetActive(false);
            if (playerEmoteBubble)   playerEmoteBubble.gameObject.SetActive(false);
            if (opponentEmoteBubble) opponentEmoteBubble.gameObject.SetActive(false);

            if (NetworkGameManager.Instance != null)
                NetworkGameManager.Instance.OnEmoteReceived += OnOpponentEmote;
        }

        void OnDestroy()
        {
            if (NetworkGameManager.Instance != null)
                NetworkGameManager.Instance.OnEmoteReceived -= OnOpponentEmote;
        }

        public void TogglePicker()
        {
            if (pickerPanel) pickerPanel.SetActive(!pickerPanel.activeSelf);
        }

        public void ClosePicker()
        {
            if (pickerPanel) pickerPanel.SetActive(false);
        }

        const float EMOTE_COOLDOWN = 3f;    // iki emote arası min süre (spam önleme)
        float _lastEmoteAt = -999f;

        // Kendi emote'un: hemen kendi tarafında oynat + server'a yolla (rakibe relay olur). Picker'ı kapat.
        public void SendEmote(string id)
        {
            // 3s cooldown: süre dolmadan ikinci basışta HİÇBİR ŞEY olmaz (gönderme/oynatma/picker yok). Server'ın kendi guard'ı ayrı.
            if (Time.unscaledTime - _lastEmoteAt < EMOTE_COOLDOWN) return;
            _lastEmoteAt = Time.unscaledTime;

            NetworkGameManager.Instance?.SendEmote(id);
            PlayEmote(id, playerSide: true);   // ses PlayEmote içinde (kendi AudioSource'umuzdan)
            if (pickerPanel) pickerPanel.SetActive(false);
        }

        void OnOpponentEmote(string id) => PlayEmote(id, playerSide: false);

        void PlayEmote(string id, bool playerSide)
        {
            if (!playerSide && muteOpponent) return;
            var e = Find(id);
            if (e == null) return;
            var bubble = playerSide ? playerEmoteBubble : opponentEmoteBubble;
            if (bubble == null) return;

            if (e.sound && _audio) _audio.PlayOneShot(e.sound);
            bubble.sprite = e.sprite;

            if (playerSide)
            {
                if (_playerAnim != null) StopCoroutine(_playerAnim);
                _playerAnim = StartCoroutine(AnimateBubble(bubble));
            }
            else
            {
                if (_oppAnim != null) StopCoroutine(_oppAnim);
                _oppAnim = StartCoroutine(AnimateBubble(bubble));
            }
        }

        // Pop-in (overshoot) → hold → fade. Single PNG'yi "canlı" gösterir; ileride sprite-sheet/Spine ile değiştirilebilir.
        IEnumerator AnimateBubble(Image bubble)
        {
            var rt = (RectTransform)bubble.transform;
            var cg = bubble.GetComponent<CanvasGroup>();
            if (cg == null) cg = bubble.gameObject.AddComponent<CanvasGroup>();

            bubble.gameObject.SetActive(true);
            cg.alpha = 1f;

            // pop-in: 0.6 → 1.15 → 1.0
            float t = 0f;
            while (t < popTime)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / popTime);
                float scale = Mathf.LerpUnclamped(0.6f, 1.15f, k);
                rt.localScale = Vector3.one * scale;
                yield return null;
            }
            t = 0f;
            float settle = popTime * 0.5f;
            while (t < settle)
            {
                t += Time.deltaTime;
                rt.localScale = Vector3.one * Mathf.Lerp(1.15f, 1f, Mathf.Clamp01(t / settle));
                yield return null;
            }
            rt.localScale = Vector3.one;

            yield return new WaitForSeconds(holdTime);

            t = 0f;
            while (t < fadeTime)
            {
                t += Time.deltaTime;
                cg.alpha = Mathf.Lerp(1f, 0f, Mathf.Clamp01(t / fadeTime));
                yield return null;
            }
            cg.alpha = 0f;
            bubble.gameObject.SetActive(false);
        }

        EmoteEntry Find(string id)
        {
            if (emotes == null) return null;
            foreach (var e in emotes) if (e != null && e.id == id) return e;
            return null;
        }
    }
}

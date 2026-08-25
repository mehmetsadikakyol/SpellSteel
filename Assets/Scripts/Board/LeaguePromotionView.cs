using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace ForgeOfMagic.Board
{
    // Lig-atlama paneli: kazanıp yeni lige geçince BoardController.OnGameOverReturnToMenu açar. Market kart reveal
    // efektinin AYNISI (o VFX prefab'ının ParticleSystem'lerini vfx[]'e koy) + açılış sesi + pop → effectDuration (5sn)
    // sonra "OK" butonu görünür → onOk (menüye dön). Kullanıcıya "başardın" hissi. Sadece kod; wiring Inspector'dan.
    public class LeaguePromotionView : MonoBehaviour
    {
        [Header("Panel")]
        public GameObject    panelRoot;       // gösterilecek kök (başta KAPALI); boşsa bu GameObject kullanılır
        public CanvasGroup   canvasGroup;     // opsiyonel — fade-in
        public RectTransform popRoot;         // opsiyonel — pop-scale edilen görsel kök (ikon+isim)

        [Header("League visual (2 katman: glow altta, icon üstte — SeasonManager gibi)")]
        public Image           leagueIcon;      // ÜST (icon) katmanı
        public Image           leagueGlowIcon;  // ALT (glow) katmanı — icon'un ARKASINA koy (opsiyonel)
        // 7 lig ikonu SIRAYLA (SeasonManager.leagueSprites ile AYNI sıra): [0]League I … [6]Legend
        public Sprite[]        leagueSprites;
        // 7 lig glow'u AYNI sırada (SeasonManager.leagueGlowSprites ile aynı; opsiyonel)
        public Sprite[]        leagueGlowSprites;
        public TextMeshProUGUI leagueNameText;  // yeni lig adı

        [Header("Effect (market reveal VFX prefab'ının ParticleSystem'leri)")]
        public ParticleSystem[] vfx;

        [Header("Sound (Inspector'dan bağla)")]
        public AudioSource audioSource;
        public AudioClip   openSound;         // panel açılınca çalar
        [Range(0f, 1f)] public float volume = 1f;

        [Header("OK / zamanlama")]
        public Button okButton;               // başta gizli; effectDuration sonra görünür → onOk
        public float  effectDuration = 5f;    // açılıştan OK'in görünmesine kadar
        public float  popDuration    = 0.5f;  // fade + pop-in süresi

        // SeasonManager.LEAGUE_NAMES ile AYNI (7 lig). İsim değişirse İKİSİNİ de güncelle.
        static readonly string[] LEAGUE_NAMES = { "League I", "League II", "League III", "Elite", "Champion", "Master", "Legend" };

        Action _onOk;

        // leagueIndex = yeni lig (rank/500, 0..6). onOk = OK'e basınca (menüye dönüş).
        public void Play(int leagueIndex, Action onOk)
        {
            _onOk = onOk;
            var root = panelRoot != null ? panelRoot : gameObject;
            root.SetActive(true);

            leagueIndex = Mathf.Clamp(leagueIndex, 0, LEAGUE_NAMES.Length - 1);
            if (leagueNameText) leagueNameText.text = LEAGUE_NAMES[leagueIndex];
            if (leagueIcon && leagueSprites != null && leagueIndex < leagueSprites.Length && leagueSprites[leagueIndex] != null)
                leagueIcon.sprite = leagueSprites[leagueIndex];
            if (leagueGlowIcon && leagueGlowSprites != null && leagueIndex < leagueGlowSprites.Length && leagueGlowSprites[leagueIndex] != null)
                leagueGlowIcon.sprite = leagueGlowSprites[leagueIndex];

            if (audioSource && openSound) audioSource.PlayOneShot(openSound, volume);
            if (vfx != null) foreach (var v in vfx) if (v) { v.Clear(); v.Play(); }

            if (okButton)
            {
                okButton.gameObject.SetActive(false);
                okButton.onClick.RemoveListener(OnOkClicked);
                okButton.onClick.AddListener(OnOkClicked);
            }

            StopAllCoroutines();
            StartCoroutine(Sequence());
        }

        IEnumerator Sequence()
        {
            if (canvasGroup) canvasGroup.alpha = 0f;
            if (popRoot)     popRoot.localScale = Vector3.one * 0.6f;

            float t = 0f;
            while (t < popDuration)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / popDuration);
                if (canvasGroup) canvasGroup.alpha = k;
                if (popRoot)     popRoot.localScale = Vector3.one * Mathf.SmoothStep(0.6f, 1f, k);
                yield return null;
            }
            if (canvasGroup) canvasGroup.alpha = 1f;
            if (popRoot)     popRoot.localScale = Vector3.one;

            // Açılıştan toplam effectDuration sonra OK görünür (pop bunun İÇİNDE).
            yield return new WaitForSecondsRealtime(Mathf.Max(0f, effectDuration - popDuration));
            if (okButton) okButton.gameObject.SetActive(true);
        }

        void OnOkClicked()
        {
            var cb = _onOk; _onOk = null;
            if (vfx != null) foreach (var v in vfx) if (v) v.Stop();
            if (audioSource) audioSource.Stop();   // açılış müziği hâlâ çalıyorsa kes
            cb?.Invoke();
        }
    }
}

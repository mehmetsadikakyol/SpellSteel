using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using ForgeOfMagic.Core;

namespace ForgeOfMagic.Tutorial
{
    // Tutorial senaryosunu adım adım yürütür: diyalog + spotlight gösterir, Tap adımlarında "Devam"ı bekler,
    // Action adımlarında oyuncunun gerekli aksiyonu yapmasını GameManager snapshot'ından tespit eder.
    // Gating'i overlay spotlight'ı yapar (BoardController'a DOKUNULMAZ). Rakip-scriptleme Faz 2'de genişletilir.
    public class TutorialDirector : MonoBehaviour
    {
        public TutorialScenario scenario;
        public TutorialOverlayView overlay;
        public float stepGapSeconds = 0.35f;

        // highlightKey → RectTransform (statik UI: "mana","endTurn","heroPlayer","heroOpponent","heroPower","sacrificeButton"…).
        // Dinamik hedefler (el kartı "handCard:N") Faz 2'de BoardController erişimiyle çözülecek.
        [System.Serializable] public class NamedTarget { public string key; public RectTransform target; }
        public NamedTarget[] namedTargets;

        [Header("Launch")]
        public bool       autoStartIfTutorialMode = true;   // GameScene TutorialMode'da açıldıysa Start'ta otomatik başlat
        public string     returnScene = "MainMenuScene";    // tutorial bitince/atlanınca dönülecek sahne
        public GameObject loadingScreen;                     // bg + "Preparing..." metni; kart görselleri cache'lenene kadar board'u örter

        ForgeOfMagic.Board.BoardController _board;
        bool _advance;
        bool _skipped;
        TutorialStep _current;
        Baseline _baseline;

        struct Baseline
        {
            public int handCount; public List<string> handIds;
            public bool sacrificed; public int mana; public int turn;
            public int oppHealth; public int oppBoardCount;
        }

        void Awake()
        {
            // Loading screen'i board'dan ÖNCE (ilk render'dan önce) aç → yükleme boyunca placeholder/pop-in görünmez.
            // Sahnede inaktif durur; yalnız tutorial modunda açılır → normal oyunda GameScene'i etkilemez.
            if (autoStartIfTutorialMode && GameManager.TutorialMode && loadingScreen != null)
                loadingScreen.SetActive(true);
        }

        void Start()
        {
            if (!autoStartIfTutorialMode || !GameManager.TutorialMode) return;
            StartCoroutine(LaunchCoroutine());
        }

        IEnumerator LaunchCoroutine()
        {
            // VS panelini HEMEN gizle (local tutorial'da ShowAndPreloadUrls çağrılmaz → boş "New Text"/portre ile görünürdü).
            // Awake tüm Start'lardan önce çalıştığı için panel burada zaten aktif → ilk render'dan ÖNCE gizlenir, flash olmaz.
            HideVsPanel();

            // GameManager + ApiClient hazır olana kadar bekle (sahne yüklenirken sıra garanti değil).
            float t = 0f;
            while ((GameManager.Instance == null || ForgeOfMagic.Network.ApiClient.Instance == null) && t < 8f)
            { t += Time.unscaledDeltaTime; yield return null; }
            if (GameManager.Instance == null) { Debug.LogError("[Tutorial] GameManager yok"); yield break; }
            if (scenario == null) { Debug.LogError("[Tutorial] scenario atanmadı"); yield break; }

            GameManager.TutorialPlayerName = scenario.playerName;   // hero adı display override'ı — ilk Publish/Refresh'ten ÖNCE set edilmeli

            // Sabit deste/pasif-rakip yerel oyunu başlat → hazır olunca adımları yürüt.
            GameManager.Instance.StartLocalTutorialGame(
                scenario.playerHeroId, scenario.playerDeckCardIds,
                scenario.opponentHeroId, scenario.opponentDeckCardIds,
                onReady: () => StartTutorial());
        }

        public void StartTutorial(TutorialScenario s = null)
        {
            if (s != null) scenario = s;
            if (scenario == null || scenario.steps == null || scenario.steps.Length == 0) { Debug.LogWarning("[Tutorial] scenario empty"); return; }
            if (overlay == null) { Debug.LogError("[Tutorial] overlay not assigned"); return; }

            _skipped = false;
            overlay.OnSkip -= Skip; overlay.OnSkip += Skip;
            if (GameManager.Instance != null) { GameManager.Instance.OnSnapshotChanged -= OnSnapshot; GameManager.Instance.OnSnapshotChanged += OnSnapshot; }

            HideVsPanel();   // emniyet: StartTutorial doğrudan çağrılırsa da VS paneli gizli kalsın
            if (loadingScreen != null) loadingScreen.SetActive(false);   // görseller cache'lendi (onReady) → kapağı kaldır
            overlay.SetVisible(true);
            StartCoroutine(RunSteps());
        }

        public void Skip()
        {
            _skipped = true;
            _advance = true;
        }

        // VS panelini gizle (local tutorial'da ShowAndPreloadUrls doldurmadığı için boş görünür). Sadece Tutorial → Board.
        void HideVsPanel()
        {
            var vs = FindFirstObjectByType<ForgeOfMagic.Board.MatchVSPanel>();
            if (vs != null && vs.contentRoot != null) vs.contentRoot.SetActive(false);
        }

        IEnumerator RunSteps()
        {
            foreach (var step in scenario.steps)
            {
                if (_skipped) break;
                _current = step;
                _advance = false;

                ApplyStepRestriction(step);   // yalnız istenen kart + istenen aksiyon serbest → yanlış hamle akışı bozmasın

                bool tap = step.advance == TutorialAdvance.Tap || step.require == TutorialRequire.None;
                string speaker = string.IsNullOrEmpty(step.speaker) ? scenario.mentorName : step.speaker;
                overlay.ShowDialogue(speaker, step.dialogue, step.voice, tap, OnNext);
                var target = step.freeInteraction ? null : Resolve(step);
                // Action adımında spotlight hedefi çözülemezse (namedTargets eksik) BLOKLAMA → gerekli aksiyon/buton kilitli kalmasın.
                bool spotlighting = !step.freeInteraction && !(!tap && target == null);
                if (spotlighting) { overlay.SetBlocking(true); overlay.SetSpotlight(target); }
                else { overlay.SetBlocking(false); overlay.SetSpotlight(null); }

                if (!tap) _baseline = Capture(GameManager.Instance?.CurrentSnapshot);

                // Faz 2 extension point: rakip scriptli hamle burada tetiklenecek (step.opponentScriptNote'a göre).

                // Her frame spotlight'ı yeniden hizala → kart çekme/kayma animasyonu sırasında doğru yeri takip etsin (donup kaymasın).
                while (!_advance)
                {
                    if (spotlighting) { var t = Resolve(step); if (t != null) overlay.SetSpotlight(t); }
                    yield return null;
                }
                if (_skipped) break;

                overlay.HideDialogue();
                if (stepGapSeconds > 0f) yield return new WaitForSeconds(stepGapSeconds);
            }

            EndTutorial();
        }

        void OnNext() => _advance = true;   // Tap adımında "Devam"

        // Action adımında: her snapshot değişiminde tamamlanmayı kontrol et + spotlight'ı tazele (UI kaymışsa).
        void OnSnapshot(GameSnapshot snap)
        {
            if (_current == null || snap == null) return;
            if (_current.advance == TutorialAdvance.Action && _current.require != TutorialRequire.None)
            {
                if (RequireMet(_current.require, _current.requireCardId, _baseline, snap)) _advance = true;
                else if (!_current.freeInteraction) overlay.SetSpotlight(Resolve(_current));   // kaymış hedefi yeniden hizala
            }
        }

        static bool RequireMet(TutorialRequire req, string cardId, Baseline b, GameSnapshot s)
        {
            var hand = s.Player?.Hand;
            int handCount = hand?.Count ?? 0;
            switch (req)
            {
                case TutorialRequire.PlayAnyCard: return handCount < b.handCount;
                case TutorialRequire.PlayCardId:  return b.handIds.Contains(cardId) && (hand == null || !hand.Any(c => c.id == cardId));
                case TutorialRequire.SacrificeAny:return (s.Player?.HasSacrificedThisTurn ?? false) && !b.sacrificed;
                case TutorialRequire.UseHeroPower:return (s.Player?.Mana ?? 0) < b.mana && handCount == b.handCount && !((s.Player?.HasSacrificedThisTurn ?? false) && !b.sacrificed);
                case TutorialRequire.AttackAny:   return (OppTotalHp(s)) < b.oppHealth || (s.Opponent?.Board?.Count ?? 0) < b.oppBoardCount;
                case TutorialRequire.EndTurn:     return s.Turn > b.turn;
                default: return false;
            }
        }

        static Baseline Capture(GameSnapshot s)
        {
            var hand = s?.Player?.Hand;
            return new Baseline
            {
                handCount    = hand?.Count ?? 0,
                handIds      = hand?.Select(c => c.id).ToList() ?? new List<string>(),
                sacrificed   = s?.Player?.HasSacrificedThisTurn ?? false,
                mana         = s?.Player?.Mana ?? 0,
                turn         = s?.Turn ?? 0,
                oppHealth    = OppTotalHp(s),   // health+armor: armor'a giden hasar da "saldırı oldu" saysın (hero'da armor varsa Health hemen düşmez)
                oppBoardCount= s?.Opponent?.Board?.Count ?? 0,
            };
        }

        // Düşman hero'nun toplam efektif canı (armor + health). AttackAny bunu kullanır → ilk saldırılar armor'u yesede adım ilerler.
        static int OppTotalHp(GameSnapshot s) => (s?.Opponent?.Health ?? 0) + (s?.Opponent?.Armor ?? 0);

        // Rehberli kart adımlarında el etkileşimini kısıtla: PlayCardId → yalnız o kartı oyna; SacrificeAny → yalnız o kartı feda et;
        // diğer adımlar (attack/endTurn/tap) el-aksiyonu içermez → play+sacrifice kapalı. Yanlış kart/aksiyon akışı bozmasın.
        static void ApplyStepRestriction(TutorialStep step)
        {
            bool isPlay = step.require == TutorialRequire.PlayCardId;
            bool isSac  = step.require == TutorialRequire.SacrificeAny;
            GameManager.TutorialLockCardId     = (isPlay || isSac) ? step.requireCardId : null;
            GameManager.TutorialAllowPlay      = isPlay;
            GameManager.TutorialAllowSacrifice = isSac;
            GameManager.TutorialAllowHeroPower = step.require == TutorialRequire.UseHeroPower;   // sadece hero-power adımında açık
            GameManager.TutorialAllowEndTurn   = step.require == TutorialRequire.EndTurn;        // sadece end-turn adımında açık
            GameManager.TutorialAllowAttack    = step.require == TutorialRequire.AttackAny;      // sadece attack adımında açık
        }

        RectTransform Resolve(TutorialStep step)
        {
            if (step.highlight != null) return step.highlight;
            if (string.IsNullOrEmpty(step.highlightKey)) return null;
            // Dinamik: "handCard:N" → BoardController el kartı RectTransform'u
            if (step.highlightKey.StartsWith("handCard:"))
            {
                if (!int.TryParse(step.highlightKey.Substring("handCard:".Length), out int n)) return null;
                if (_board == null) _board = FindFirstObjectByType<ForgeOfMagic.Board.BoardController>();
                return _board != null ? _board.GetHandCardRect(n) : null;
            }
            var nt = namedTargets?.FirstOrDefault(t => t != null && t.key == step.highlightKey);
            return nt?.target;
        }

        void EndTutorial()
        {
            if (GameManager.Instance != null) GameManager.Instance.OnSnapshotChanged -= OnSnapshot;
            if (overlay != null) { overlay.OnSkip -= Skip; overlay.HideDialogue(); overlay.SetVisible(false); }
            _current = null;
            GameManager.TutorialMode = false;
            GameManager.TutorialLockCardId = null;            // rehberli-adım kısıtını temizle (normal oyuna sızmasın)
            GameManager.TutorialAllowPlay = true;
            GameManager.TutorialAllowSacrifice = true;
            GameManager.TutorialAllowHeroPower = true;
            GameManager.TutorialAllowEndTurn = true;
            GameManager.TutorialAllowAttack = true;
            GameManager.TutorialPlayerName = null;
            // Yerel tutorial oyununun state'ini (engine + snapshot + seçili kart) temizle — normal oyunun menüye-dönüş
            // teardown'ıyla AYNI. Aksi halde DontDestroyOnLoad GameManager'da kalıp sonraki PvP maçına sızar (VS panelde
            // yüzen seçili kart + gerçek snapshot gelene kadar elde tutorial kartları).
            if (GameManager.Instance != null) GameManager.Instance.ResetState();
            if (!string.IsNullOrEmpty(returnScene))
                UnityEngine.SceneManagement.SceneManager.LoadScene(returnScene);
            // (İleride: ilk-kullanıcı "tutorial tamamlandı" flag'ini işaretle.)
        }

        void OnDestroy()
        {
            if (GameManager.Instance != null) GameManager.Instance.OnSnapshotChanged -= OnSnapshot;
            if (overlay != null) overlay.OnSkip -= Skip;
        }
    }
}

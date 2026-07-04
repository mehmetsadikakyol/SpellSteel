using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.SceneManagement;
using ForgeOfMagic.Core;
using ForgeOfMagic.Board;   // SaberSimpleController (seçili race highlight)

namespace ForgeOfMagic.MainMenu
{
    public class BattleMenuManager : MonoBehaviour
    {
        [Header("Panels")]
        public GameObject raceSelectPanel;
        public GameObject matchmakingPanel;

        [Header("Matchmaking UI")]
        public TextMeshProUGUI matchmakingStatusText;
        public TextMeshProUGUI estimatedTimeText;

        [Header("Race Buttons")]
        public Button humanButton;
        public Button undeadButton;
        public Button chaosButton;
        public Button towerButton;
        public Button natureButton;
        public Button infernoButton;

        [Header("Selected Race Hero (opsiyonel)")]
        public Image heroPreviewImage;   // ırk seçilince o ırkın hero portresini (local sprite) gösterir

        [Header("Race Voice (ırk seçilince kısa hero sesi)")]
        public AudioSource voiceSource;   // yoksa otomatik oluşturulur
        [Range(0f, 1f)] public float heroVolume = 1f;   // ırk sesi volume — Inspector'dan ayarla
        [System.Serializable] public class RaceVoice { public string race; public AudioClip clip; }
        public RaceVoice[] raceVoices;    // her ırk için kısa ses (ör. human "For honor")

        [Header("Settings")]
        public float matchmakingDelay = 45f;  // CPU ile eşleşme süresi (saniye)

        static readonly Dictionary<string, string> RaceToHero = new()
        {
            { "human",   "hero_human_001"   },
            { "undead",  "hero_undead_001"  },
            { "chaos",   "hero_chaos_001"   },
            { "tower",   "hero_tower_001"   },
            { "nature",  "hero_nature_001"  },
            { "inferno", "hero_inferno_001" },
        };

        string _selectedRace = "human";

        void OnEnable()
        {
            ShowRaceSelect();
            SelectRace("human", false);   // menü açılışında ses ÇALMA (sadece kullanıcı ırk seçince)
        }

        void ShowRaceSelect()
        {
            raceSelectPanel?.SetActive(true);
            matchmakingPanel?.SetActive(false);
        }

        // ── Race Seçimi ───────────────────────────────────

        public void OnHumanClicked()   => SelectRace("human");
        public void OnUndeadClicked()  => SelectRace("undead");
        public void OnChaosClicked()   => SelectRace("chaos");
        public void OnTowerClicked()   => SelectRace("tower");
        public void OnNatureClicked()  => SelectRace("nature");
        public void OnInfernoClicked() => SelectRace("inferno");

        void SelectRace(string race, bool playVoice = true)
        {
            _selectedRace = race;
            UpdateRaceSabers();
            if (heroPreviewImage != null)
            {
                var s = ForgeOfMagic.Core.HeroSpriteLibrary.ForRace(race);
                if (s != null) heroPreviewImage.sprite = s;
            }
            if (playVoice) PlayRaceVoice(race);
        }

        // Irk seçilince o ırkın kısa hero sesini çal (önceki sesi keserek — hızlı değişimde üst üste binmesin).
        void PlayRaceVoice(string race)
        {
            AudioClip clip = null;
            if (raceVoices != null)
                foreach (var v in raceVoices)
                    if (v != null && v.race == race) { clip = v.clip; break; }
            if (clip == null) return;

            if (voiceSource == null)
            {
                voiceSource = gameObject.AddComponent<AudioSource>();
                voiceSource.playOnAwake = false;
            }
            voiceSource.Stop();
            voiceSource.spatialBlend = 0f;     // 2D — 3D mesafe-kısması olmasın (asıl "kısık" sebebi bu olabilir)
            voiceSource.volume = heroVolume;   // Inspector'daki hero volume
            voiceSource.clip = clip;
            voiceSource.Play();
        }

        void UpdateRaceSabers()
        {
            SetButtonSaber(humanButton,   _selectedRace == "human");
            SetButtonSaber(undeadButton,  _selectedRace == "undead");
            SetButtonSaber(chaosButton,   _selectedRace == "chaos");
            SetButtonSaber(towerButton,   _selectedRace == "tower");
            SetButtonSaber(natureButton,  _selectedRace == "nature");
            SetButtonSaber(infernoButton, _selectedRace == "inferno");
        }

        // Seçili race → saber açık, diğerleri kapalı. (Renk highlight KALDIRILDI; sadece saber.)
        void SetButtonSaber(Button btn, bool selected)
        {
            if (btn == null) return;
            var saber = btn.GetComponentInChildren<SaberSimpleController>(true);
            if (saber) saber.SetActive(selected);
        }

        // ── Start Battle ──────────────────────────────────

        public void OnStartClicked()
        {
            raceSelectPanel?.SetActive(false);
            matchmakingPanel?.SetActive(true);

            var heroId = RaceToHero.TryGetValue(_selectedRace, out var h) ? h : "hero_human_001";

            // NetworkGameManager varsa server matchmaking kullan
            var nwm = ForgeOfMagic.Network.NetworkGameManager.Instance;
            if (nwm != null)
            {
                nwm.OnStatusChanged += OnNetworkStatus;
                nwm.OnWaitTick      += OnWaitTick;
                nwm.Connect(heroId, _selectedRace);
                if (matchmakingStatusText) matchmakingStatusText.text = "Finding opponent...";
            }
            else
            {
                // Fallback: local CPU (editor test)
                GameManager.PendingRace   = _selectedRace;
                GameManager.PendingHeroId = heroId;
                StartCoroutine(LocalCpuDelay());
            }
        }

        void OnNetworkStatus(string status)
        {
            var nwm = ForgeOfMagic.Network.NetworkGameManager.Instance;
            if (status == "found")
            {
                if (nwm != null) { nwm.OnStatusChanged -= OnNetworkStatus; nwm.OnWaitTick -= OnWaitTick; }
                if (matchmakingStatusText) matchmakingStatusText.text = "Opponent found!";
                if (estimatedTimeText)     estimatedTimeText.text     = "";
                // GameScene NetworkGameManager tarafından yükleniyor
            }
            else if (status == "error")
            {
                if (nwm != null) { nwm.OnStatusChanged -= OnNetworkStatus; nwm.OnWaitTick -= OnWaitTick; }
                if (matchmakingStatusText) matchmakingStatusText.text = "Connection error.";
            }
        }

        void OnWaitTick(int remaining)
        {
            if (estimatedTimeText) estimatedTimeText.text = $"Estimated wait: {remaining}s";
        }

        public void OnCancelClicked()
        {
            StopAllCoroutines();
            var nwm = ForgeOfMagic.Network.NetworkGameManager.Instance;
            if (nwm != null) { nwm.OnStatusChanged -= OnNetworkStatus; nwm.OnWaitTick -= OnWaitTick; nwm.Disconnect(); }
            ShowRaceSelect();
        }

        IEnumerator LocalCpuDelay()
        {
            if (matchmakingStatusText) matchmakingStatusText.text = "Finding opponent...";
            for (int i = (int)matchmakingDelay; i >= 0; i--)
            {
                if (estimatedTimeText) estimatedTimeText.text = $"Estimated wait: {i}s";
                yield return new WaitForSeconds(1f);
            }
            if (matchmakingStatusText) matchmakingStatusText.text = "Opponent found!";
            if (estimatedTimeText)     estimatedTimeText.text     = "";
            yield return new WaitForSeconds(0.8f);
            SceneManager.LoadScene("GameScene");
        }

        public void OnBackClicked()
        {
            gameObject.SetActive(false);
            FindFirstObjectByType<MainMenuManager>()?.ShowMainMenu();
        }
    }
}

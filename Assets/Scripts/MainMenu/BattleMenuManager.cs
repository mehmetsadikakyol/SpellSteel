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
        public Button startButton;   // Start'a basınca gizlenir; cancel'da geri gelir
        public Button backButton;    // "back to main menu" — Start'ta gizlenir; cancel'da geri gelir

        [Header("Deck Slot (multi-deck 1-3)")]
        [Tooltip("Irk seçildikten sonra hangi desteyle oynanacağı. OnClick: OnDeck1Clicked / OnDeck2Clicked / OnDeck3Clicked. Battle'da varsayılan slot 1 seçili gelir. Play'e basınca disabled + alpha 128 (Sprite Swap için elle).")]
        public GameObject deckSlotView;   // opsiyonel container — ırk seçilince görünür (battle'da ırk hep seçili → hep görünür)
        public Button deck1Button;
        public Button deck2Button;
        public Button deck3Button;
        [Tooltip("<20 kartlık (savaşa hazır olmayan) deste seçilmeye çalışılınca gösterilen uyarı (race-select panelinde). Opsiyonel.")]
        public TextMeshProUGUI deckWarningText;

        [Header("Selected Race Hero (opsiyonel)")]
        public Image heroPreviewImage;   // ırk seçilince o ırkın hero portresini (local sprite) gösterir
        public Image heroFrameImage;     // portrenin frame'i — portreyle birlikte görünür/gizlenir
        public HeroVideoController heroVideo;   // atanmışsa portre (statik/video) buna devredilir; frame ayrı kalır

        [Header("Race Voice (ırk seçilince kısa hero sesi)")]
        public AudioSource voiceSource;   // yoksa otomatik oluşturulur
        [Range(0f, 1f)] public float heroVolume = 1f;   // ırk sesi volume — Inspector'dan ayarla

        [Header("Battle Start (opponent found sesi)")]
        public AudioClip opponentFoundSound;                    // opponent found olunca çalan kısa savaş-başlama sesi
        [Range(0f, 1f)] public float opponentFoundVolume = 1f;  // Inspector'dan ayarla
        // Ses klipleri HeroSpriteLibrary'de (Resources) — sprite'la aynı yerde, iki menü de oradan çalar.

        [Header("Matchmaking")]
        public float minMatchTime = 35f;            // rakip bulunamazsa CPU eşleşme MIN süresi (saniye)
        public float maxMatchTime = 55f;            // CPU eşleşme MAX süresi (gerçek süre bu aralıkta random)
        public int   estimatedDisplaySeconds = 45;  // ekranda gösterilen tahmini süre (sabit); 0'da durur, negatife düşmez
        public float matchmakingTimeoutSeconds = 75f;  // bu süre içinde maç/CPU gelmezse (ör. VPN/ağ WS'i sessizce bozar) → otomatik iptal + hata mesajı

        static readonly Dictionary<string, string> RaceToHero = new()
        {
            { "human",   "hero_human_001"   },
            { "undead",  "hero_undead_001"  },
            { "chaos",   "hero_chaos_001"   },
            { "tower",   "hero_tower_001"   },
            { "nature",  "hero_nature_001"  },
            { "inferno", "hero_inferno_001" },
        };

        // static → menüden çıkıp tekrar girince son seçili ırk KORUNUR (ilk açılışta "human").
        static string _selectedRace = "human";
        int _selectedDeckSlot = 1;   // battle'da her açılışta varsayılan slot 1 (kullanıcı istеrse 2/3 seçer)

        // race → slot(1-3) → savaşa-hazır mı (server valid = 20-30 kart). Eksik (guest/destesiz/henüz yüklenmedi) → hazır say.
        readonly Dictionary<string, Dictionary<int, bool>> _slotReady = new();
        // Slot butonu tint'i: hazır beyaz, <20 kırmızı (deck builder ile aynı). Mevcut alpha korunur.
        static readonly Color SlotReadyTint    = Color.white;
        static readonly Color SlotNotReadyTint = new Color(0.88f, 0.26f, 0.26f);

        void OnEnable()
        {
            // TUTORIAL oto-tetik: yeni oyuncu (hiç maç oynamamış + bu cihazda tutorial hiç açılmamış) → race select yerine tutorial.
            if (ForgeOfMagic.Tutorial.TutorialLauncher.ShouldAutoLaunch())
            {
                gameObject.SetActive(false);   // play menüsü HİÇ görünmesin → 1-2 frame flash önle (sahne LoadScene frame sonunda takas olur)
                ForgeOfMagic.Tutorial.TutorialLauncher.LaunchTutorial(markSeen: true);
                return;
            }
            ShowRaceSelect();
            LoadDeckValidity();   // /decks çek → slot kırmızı-tint + <20 seçim engeli için (async; gelince tint güncellenir)
            // Son seçili ırkı geri getir. Menü açılışında ses ÇALMA (playVoice=false) — sadece kullanıcı
            // ırk butonuna basınca çalsın. Böylece görsel seçim ile ses her zaman AYNI ırkta olur.
            SelectRace(_selectedRace, false);
            SelectDeckSlot(1, userInitiated: false);   // varsayılan: 1. deste seçili gelir (geçersizse Start'ta engellenir)
        }

        void OnDisable()
        {
            // Menüden çıkarken çalan hero sesini durdur. Yoksa GO tekrar aktifleşince Unity o sesi devam
            // ettiriyor → eski ırkın sesi yeni görselle çelişiyordu ("human seçili ama nature sesi").
            if (voiceSource != null) voiceSource.Stop();
        }

        void ShowRaceSelect()
        {
            raceSelectPanel?.SetActive(true);
            matchmakingPanel?.SetActive(false);
            SetRaceButtonsInteractable(true);                          // butonları tekrar aktif et
            if (startButton) startButton.gameObject.SetActive(true);   // Start'ı geri göster
            if (backButton)  backButton.gameObject.SetActive(true);    // back to main menu'yü geri göster
            ClearDeckWarning();
            RefreshSlotTints();                                        // iptal/geri dönüşte seçili ırkın slot tint'lerini geri getir
        }

        // Race butonlarını aç/kapa — Start'ta disabled (deck builder gibi; disabled sprite Transition'dan gelir).
        void SetRaceButtonsInteractable(bool on)
        {
            if (humanButton)   humanButton.interactable   = on;
            if (undeadButton)  undeadButton.interactable  = on;
            if (chaosButton)   chaosButton.interactable   = on;
            if (towerButton)   towerButton.interactable   = on;
            if (natureButton)  natureButton.interactable  = on;
            if (infernoButton) infernoButton.interactable = on;
            // Slot butonları Sprite Swap transition kullanıyor → disabled'da alpha DÜŞMEZ (race butonları Color Tint ile 128).
            // Aynı görünüm için image alpha'yı elle ayarla: aktif 255, pasif 128.
            SetSlotButtonEnabled(deck1Button, on);
            SetSlotButtonEnabled(deck2Button, on);
            SetSlotButtonEnabled(deck3Button, on);
        }

        static void SetSlotButtonEnabled(Button b, bool on)
        {
            if (b == null) return;
            b.interactable = on;
            if (b.image != null) { var c = b.image.color; c.a = on ? 1f : 128f / 255f; b.image.color = c; }
        }

        // ── Race Seçimi ───────────────────────────────────

        public void OnHumanClicked()   => SelectRace("human");
        public void OnUndeadClicked()  => SelectRace("undead");
        public void OnChaosClicked()   => SelectRace("chaos");
        public void OnTowerClicked()   => SelectRace("tower");
        public void OnNatureClicked()  => SelectRace("nature");
        public void OnInfernoClicked() => SelectRace("inferno");

        public void OnDeck1Clicked()   => SelectDeckSlot(1);
        public void OnDeck2Clicked()   => SelectDeckSlot(2);
        public void OnDeck3Clicked()   => SelectDeckSlot(3);

        void SelectDeckSlot(int slot, bool userInitiated = true)
        {
            int s = (slot >= 1 && slot <= 3) ? slot : 1;
            // <20 kartlık (savaşa hazır olmayan) desteyi seçtirme → uyarı göster, seçimi değiştirme.
            if (userInitiated && !IsSlotReady(_selectedRace, s)) { ShowDeckWarning(); return; }
            _selectedDeckSlot = s;
            SetButtonSaber(deck1Button, _selectedDeckSlot == 1);
            SetButtonSaber(deck2Button, _selectedDeckSlot == 2);
            SetButtonSaber(deck3Button, _selectedDeckSlot == 3);
            ClearDeckWarning();
        }

        void SelectRace(string race, bool playVoice = true)
        {
            _selectedRace = race;
            UpdateRaceSabers();
            ShowHero(race);
            if (deckSlotView) deckSlotView.SetActive(true);   // ırk seçilince slot butonları görünür
            RefreshSlotTints();                                // bu ırkın slotları için kırmızı/beyaz tint
            ClearDeckWarning();
            if (playVoice) PlayRaceVoice(race);
        }

        // Irkın hero portresini + frame'ini göster (sprite varsa ikisi görünür, yoksa ikisi gizli).
        // heroVideo atanmışsa portre (statik/video) ona devredilir — frame hep açık kalır (6 ırkın hepsinde var).
        void ShowHero(string race)
        {
            if (heroVideo != null)
            {
                heroVideo.ApplyRace(race);
                if (heroFrameImage != null) heroFrameImage.enabled = true;
                return;
            }
            var s = ForgeOfMagic.Core.HeroSpriteLibrary.ForRace(race);
            bool has = s != null;
            if (heroPreviewImage != null) { if (has) heroPreviewImage.sprite = s; heroPreviewImage.enabled = has; }
            if (heroFrameImage   != null) heroFrameImage.enabled = has;
        }

        // Irk seçilince o ırkın kısa hero sesini çal (önceki sesi keserek — hızlı değişimde üst üste binmesin).
        void PlayRaceVoice(string race)
        {
            var clip = ForgeOfMagic.Core.HeroSpriteLibrary.SelectVoiceForRace(race);
            if (clip == null) return;

            if (voiceSource == null)
            {
                voiceSource = gameObject.AddComponent<AudioSource>();
                voiceSource.playOnAwake = false;
            }
            voiceSource.Stop();
            voiceSource.spatialBlend = 0f;     // 2D — 3D mesafe-kısması olmasın
            voiceSource.volume = heroVolume * ForgeOfMagic.Core.AudioSettings.Sfx;   // base hero volume × SFX seviyesi
            voiceSource.clip = clip;
            voiceSource.Play();
        }

        // Opponent found anında kısa savaş-başlama sesini çal.
        // Hemen ardından sahne GameScene'e geçtiği için (bu GameObject yok olur) sesi DontDestroyOnLoad bir
        // objede çalarız → sahne geçişinde kesilmez; klip bitince obje kendini yok eder.
        void PlayOpponentFoundSound()
        {
            if (opponentFoundSound == null) return;
            var go = new GameObject("BattleStartSfx");
            Object.DontDestroyOnLoad(go);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake  = false;
            src.spatialBlend = 0f;   // 2D — mesafe-kısması olmasın
            src.volume       = opponentFoundVolume * ForgeOfMagic.Core.AudioSettings.Sfx;   // base × SFX seviyesi (0 iken mute)
            src.clip         = opponentFoundSound;
            src.Play();
            Object.Destroy(go, opponentFoundSound.length + 0.1f);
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

        // ── Deste geçerliliği (savaşa-hazır = 20-30 kart) ─────────────────
        // /decks çek → race/slot bazında valid'i sakla. Guest/destesiz/hata → map boş → hep hazır say (server starter verir).
        void LoadDeckValidity()
        {
            var token = ForgeOfMagic.Core.PlayerSession.Instance?.Token;
            var api   = ForgeOfMagic.Network.ApiClient.Instance;
            if (string.IsNullOrEmpty(token) || api == null) return;
            api.GetDecks(token, decks =>
            {
                _slotReady.Clear();
                foreach (var d in decks)
                {
                    if (!_slotReady.TryGetValue(d.race, out var m)) { m = new(); _slotReady[d.race] = m; }
                    m[d.slot] = d.valid;   // server: valid = 20-30 kart
                }
                RefreshSlotTints();   // veri gelince mevcut ırkın tint'lerini güncelle
            }, _ => { });   // hata → map boş → engelleme yok
        }

        // Veri yoksa veya hazırsa true; SADECE açıkça valid=false (o ırk/slot <20) ise false.
        bool IsSlotReady(string race, int slot)
            => !(_slotReady.TryGetValue(race, out var m) && m.TryGetValue(slot, out var ok) && !ok);

        void RefreshSlotTints()
        {
            ApplySlotTint(deck1Button, IsSlotReady(_selectedRace, 1));
            ApplySlotTint(deck2Button, IsSlotReady(_selectedRace, 2));
            ApplySlotTint(deck3Button, IsSlotReady(_selectedRace, 3));
        }

        // Slot butonu RGB tint'i (hazır beyaz, <20 kırmızı). Mevcut alpha (enable/disable) korunur.
        static void ApplySlotTint(Button b, bool ready)
        {
            if (b == null || b.image == null) return;
            var c = ready ? SlotReadyTint : SlotNotReadyTint;
            c.a = b.image.color.a;
            b.image.color = c;
        }

        void ShowDeckWarning()
        {
            if (deckWarningText) deckWarningText.text = ForgeOfMagic.Core.Loc.T("This deck doesn't have enough cards to battle.");
        }

        void ClearDeckWarning()
        {
            if (deckWarningText) deckWarningText.text = "";
        }

        // ── Start Battle ──────────────────────────────────

        public void OnStartClicked()
        {
            // Seçili deste savaşa hazır değilse (varsayılan slot 1 <20 ya da bir şekilde geçersiz seçildiyse) → başlatma.
            if (!IsSlotReady(_selectedRace, _selectedDeckSlot)) { ShowDeckWarning(); return; }
            ClearDeckWarning();
            // Irk seçimi + hero KAYBOLMASIN — race butonları disabled (deck builder gibi), sadece Start gizlensin.
            SetRaceButtonsInteractable(false);
            if (startButton) startButton.gameObject.SetActive(false);
            if (backButton)  backButton.gameObject.SetActive(false);
            matchmakingPanel?.SetActive(true);

            var heroId = RaceToHero.TryGetValue(_selectedRace, out var h) ? h : "hero_human_001";

            // Rakip bulunamazsa CPU eşleşme süresi: min-max arası RANDOM (gerçek bekleme). Server'a iletilir.
            int cpuDelay = UnityEngine.Random.Range((int)minMatchTime, (int)maxMatchTime + 1);

            // NetworkGameManager varsa server matchmaking kullan
            var nwm = ForgeOfMagic.Network.NetworkGameManager.Instance;
            if (nwm != null)
            {
                nwm.OnStatusChanged += OnNetworkStatus;
                nwm.OnWaitTick      += OnWaitTick;
                nwm.Connect(heroId, _selectedRace, cpuDelay, _selectedDeckSlot);
                if (matchmakingStatusText) matchmakingStatusText.text = ForgeOfMagic.Core.Loc.T("Finding opponent...");
                StopCountdown();
                _countdownCo = StartCoroutine(DisplayCountdown());   // ekranda sabit 45'ten geri sayım (0'da durur)
                StopTimeout();
                _timeoutCo = StartCoroutine(MatchmakingTimeout());   // timeout içinde çözülmezse (ör. VPN/ağ) → iptal + hata
            }
            else
            {
                // Fallback: local CPU (editor test)
                GameManager.PendingRace   = _selectedRace;
                GameManager.PendingHeroId = heroId;
                StartCoroutine(LocalCpuDelay(cpuDelay));
            }
        }

        void OnNetworkStatus(string status)
        {
            var nwm = ForgeOfMagic.Network.NetworkGameManager.Instance;
            if (status == "found")
            {
                if (nwm != null) { nwm.OnStatusChanged -= OnNetworkStatus; nwm.OnWaitTick -= OnWaitTick; }
                StopTimeout();
                StopCountdown();
                if (matchmakingStatusText) matchmakingStatusText.text = ForgeOfMagic.Core.Loc.T("Opponent found!");
                if (estimatedTimeText)     estimatedTimeText.text     = "";
                PlayOpponentFoundSound();
                // GameScene NetworkGameManager tarafından yükleniyor
            }
            else if (status == "error")
            {
                if (nwm != null) { nwm.OnStatusChanged -= OnNetworkStatus; nwm.OnWaitTick -= OnWaitTick; }
                StopTimeout();
                StopCountdown();
                if (matchmakingStatusText) matchmakingStatusText.text = ForgeOfMagic.Core.Loc.T("Connection error.");
            }
            else if (status == "locked")
            {
                // Yeni sezon publish ediliyor → matchmaking kilitli. Arama durdur, mesaj göster, ırk seçimine dön.
                if (nwm != null) { nwm.OnStatusChanged -= OnNetworkStatus; nwm.OnWaitTick -= OnWaitTick; }
                StopTimeout();
                StopCountdown();
                if (matchmakingStatusText)
                    matchmakingStatusText.text = nwm != null ? nwm.LastMatchmakingMessage
                                                             : "The game is updating for a new season. Please try again in a moment.";
                // Start/Back butonlarını geri getir ki kullanıcı takılıp kalmasın.
                SetRaceButtonsInteractable(true);
                if (startButton) startButton.gameObject.SetActive(true);
                if (backButton)  backButton.gameObject.SetActive(true);
            }
        }

        void OnWaitTick(int remaining)
        {
            // Ekrandaki sayı artık client-side DisplayCountdown'dan (sabit 45→0 clamp). Server tick'i kullanılmıyor.
        }

        public void OnCancelClicked()
        {
            var nwm = ForgeOfMagic.Network.NetworkGameManager.Instance;
            // Race guard: tam cancel anında maç bulunduysa (game_start geldi → InMatch) iptal ETME. Disconnect,
            // sürmekte olan LoadGameScene'i StopAllCoroutines ile öldürüp VS panelini boş/takılı bırakıyordu
            // ("New Text" + boş kare). Maç bulunduysa normal yüklensin (event'ler "found"da zaten unsubscribe edildi).
            if (nwm != null && nwm.InMatch) return;
            StopAllCoroutines();
            if (nwm != null) { nwm.OnStatusChanged -= OnNetworkStatus; nwm.OnWaitTick -= OnWaitTick; nwm.Disconnect(); }
            ShowRaceSelect();
        }

        Coroutine _countdownCo;
        Coroutine _timeoutCo;

        // Ekranda tahmini süre: sabit estimatedDisplaySeconds'tan (45) geri say, 0'da DUR (negatife düşme, eşleşene kadar 0 kalır).
        IEnumerator DisplayCountdown()
        {
            int t = Mathf.Max(0, estimatedDisplaySeconds);
            while (t > 0)
            {
                if (estimatedTimeText) estimatedTimeText.text = $"{ForgeOfMagic.Core.Loc.T("Estimated wait:")} {t}s";
                yield return new WaitForSeconds(1f);
                t--;
            }
            if (estimatedTimeText) estimatedTimeText.text = $"{ForgeOfMagic.Core.Loc.T("Estimated wait:")} 0s";
        }

        void StopCountdown()
        {
            if (_countdownCo != null) { StopCoroutine(_countdownCo); _countdownCo = null; }
        }

        void StopTimeout()
        {
            if (_timeoutCo != null) { StopCoroutine(_timeoutCo); _timeoutCo = null; }
        }

        // matchmakingTimeoutSeconds içinde maç/CPU gelmezse (ör. VPN/ağ WS'i sessizce bozar → sonsuz "Finding opponent...")
        // otomatik iptal: aramayı durdur + hata mesajı + Start/Back'i geri getir (kullanıcı takılmasın, tekrar denesin).
        IEnumerator MatchmakingTimeout()
        {
            yield return new WaitForSeconds(matchmakingTimeoutSeconds);
            _timeoutCo = null;
            var nwm = ForgeOfMagic.Network.NetworkGameManager.Instance;
            if (nwm != null && nwm.InMatch) yield break;   // son anda maç bulunduysa dokunma (race guard)
            if (nwm != null) { nwm.OnStatusChanged -= OnNetworkStatus; nwm.OnWaitTick -= OnWaitTick; nwm.Disconnect(); }
            StopCountdown();
            if (matchmakingStatusText) matchmakingStatusText.text = ForgeOfMagic.Core.Loc.T("A problem occurred, please try again later.");
            if (estimatedTimeText)     estimatedTimeText.text     = "";
            SetRaceButtonsInteractable(true);
            if (startButton) startButton.gameObject.SetActive(true);
            if (backButton)  backButton.gameObject.SetActive(true);
        }

        // Editor fallback (server yok): gerçek bekleme cpuDelay (random min-max); ekran sabit 45'ten 0'a sayar.
        IEnumerator LocalCpuDelay(int cpuDelay)
        {
            if (matchmakingStatusText) matchmakingStatusText.text = ForgeOfMagic.Core.Loc.T("Finding opponent...");
            float elapsed = 0f;
            while (elapsed < cpuDelay)
            {
                int shown = Mathf.Max(0, estimatedDisplaySeconds - Mathf.FloorToInt(elapsed));   // 45→0 clamp
                if (estimatedTimeText) estimatedTimeText.text = $"{ForgeOfMagic.Core.Loc.T("Estimated wait:")} {shown}s";
                yield return new WaitForSeconds(1f);
                elapsed += 1f;
            }
            if (matchmakingStatusText) matchmakingStatusText.text = ForgeOfMagic.Core.Loc.T("Opponent found!");
            if (estimatedTimeText)     estimatedTimeText.text     = "";
            PlayOpponentFoundSound();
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

using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using ForgeOfMagic.Cards;
using ForgeOfMagic.Core;

namespace ForgeOfMagic.Board
{
    [System.Serializable]
    public struct BgMusicEntry
    {
        public AudioClip clip;
        [Range(0f, 1f)]
        public float volume;
    }

    public class BoardController : MonoBehaviour
    {
        [Header("Zones")]
        public Transform            opponentBoardZone;
        public Transform            playerBoardZone;
        public Transform            playerHandZone;
        public Transform            opponentHandZone;
        public HandLayoutController handLayout;
        public HandLayoutController opponentHandLayout;
        public HandLayoutController playerBoardLayout;
        public HandLayoutController opponentBoardLayout;

        [Tooltip("Rakip uçan kartların (deste→el ve el→board) parent'ı. RectMask2D'li Board objesini ata " +
                 "(Canvas'ın çocuğu, 1920×1080, scale 1) → uçuş board üst çizgisinde kesilir. Boşsa Canvas'a " +
                 "parent'lanır (maske yok, eski davranış).")]
        public RectTransform opponentFlyRoot;

        [Header("Hero UI")]
        public HeroView playerHeroView;
        public HeroView opponentHeroView;

        [Header("HUD")]
        public EndTurnButtonView    endTurnButton;

        [Header("Auto End Turn")]
        // Oyuncu bir hamle yaptıktan SONRA hamlesi kalmayınca End Turn'ün sağında beliren scale-down 3,2,1,0 sayacı.
        // Turn başına 1 kez; board'a herhangi bir dokunuş kalıcı iptal eder. Inspector'da bağla (boş → sadece oto-geçiş, görsel yok).
        public TextMeshProUGUI      autoEndCountdownText;
        public AudioClip            autoEndTickClip;   // her sayımda tick sesi

        [Header("Center Toast")]
        // Ekran ortasında geçici hata mesajı (Not enough mana / Board is full). Inspector'da bağla (boş → sadece ses).
        public TextMeshProUGUI      centerToastText;
        public float                toastHoldSeconds = 2f;      // tam görünür kalma süresi
        public float                toastFadeSeconds = 0.6f;    // fade-out süresi
        Coroutine                   _toastCo;

        [Header("Debug")]
        public bool                    debugExportEnabled = true;   // release'de false yap
        public UnityEngine.UI.Button   debugExportButton;           // savaş logunu .txt indirir
        public ManaDisplay          manaDisplay;
        public TextMeshProUGUI      battleLogText;
        public TurnTimerController  turnTimer;

        [Header("CPU Timing")]
        public float cpuMinDelay = 5f;
        public float cpuMaxDelay = 10f;

        [Header("Play Zone")]
        public Button playerBoardDropZone;
        public Image  playerBoardGlowOverlay;
        public Image  playerSideDimOverlay;
        public Image  fullScreenDimOverlay;

        [Header("Deck")]
        public RectTransform   playerDeckPileRect;
        public RectTransform   opponentDeckPileRect;
        public TextMeshProUGUI playerDeckCountText;
        public TextMeshProUGUI opponentDeckCountText;
        public Sprite          cardBackSprite;
        public Sprite          opponentCardBackSprite;
        // Irk-bazlı kapalı-kart arkası (rol/player-opponent farkı YOK): angelic = human/tower/nature,
        // demonic = chaos/undead/inferno. Her deste KENDİ ırkına göre seçer; ırk çözülemezse cardBackSprite'a düşer.
        public Sprite          angelicCardBackSprite;
        public Sprite          demonicCardBackSprite;

        [Header("Audio")]
        public AudioSource audioSource;

        [Header("Background Music")]
        public BgMusicEntry[] backgroundMusic;

        AudioSource      _bgSource;
        BgMusicEntry[]   _bgShuffled;
        int              _bgIndex;
        Coroutine        _bgMusicCoroutine;
        public AudioClip   minionAttackClip;
        public AudioClip   minionHitClip;
        public AudioClip   spellDamageClip;
        public AudioClip   spellHealClip;
        public AudioClip   spellBuffClip;
        public AudioClip   spellDebuffClip;
        public AudioClip   spellTacticClip;
        public AudioClip   summonClip;
        public AudioClip   cardDrawClip;
        public AudioClip   minionDeathClip;
        public AudioClip   cardSelectClip;
        public AudioClip   warcryClip;
        public AudioClip   dirgeClip;
        public AudioClip   victoryClip;
        public AudioClip   defeatClip;
        public AudioClip   aegisAbsorbClip;
        public AudioClip   cardPlayNormalClip;
        public AudioClip   cardPlayEpicClip;
        public AudioClip   sacrificeClip;   // kart feda edilince (player VEYA opponent) çalar — Inspector'dan bağla

        [Header("Spell / Hero Power VFX (Inspector'dan bağla)")]
        [Tooltip("Tower hero power'ı (2 mana / 2 hasar, hero VEYA minion) hedefe inince oynatılan efekt prefab'ı. Prefab'da Play On Awake KAPALI olsun.")]
        public GameObject    heroPowerDamageVfx;
        [Tooltip("Human hero power'ı (kendine armor) kullanılınca kendi hero'nda oynatılan efekt prefab'ı.")]
        public GameObject    heroPowerArmorVfx;
        [Tooltip("Nature hero power'ı (kendini heal) kullanılınca kendi hero'nda oynatılan efekt prefab'ı.")]
        public GameObject    heroPowerHealVfx;
        [Tooltip("Hasar büyüsü kart-id → efekt prefab eşlemesi. Sadece buradaki kartlar hasar indirince efekt oynar (hero + minion hedefleri). Aynı prefab birden çok karta atanabilir.")]
        public SpellVfxEntry[] spellVfxTable;
        [Tooltip("Efektlerin spawn olacağı tam-ekran RectTransform — canvas'ta EN SON child (üstte render). Boşsa efekt oynatılmaz.")]
        public RectTransform vfxOverlay;
        [Tooltip("SADECE mesh (SkinnedMesh/MeshRenderer) içeren efektler için: kameradan bu uzaklığa konulur (3B mesh derinliği kamera-arkasına taşıp kesilmesin). Küçült = daha büyük görünür ama clip riski; büyüt = daha küçük ama güvenli. Particle-only efektlere dokunmaz.")]
        public float meshVfxCameraDepth = 4f;
        [Tooltip("Tüm VFX için global boyut çarpanı (TÜM platform/aspect, tek değer). 1 = 1920×1080 tasarım boyutu. Aspect-bağımsız ölçek zaten uygulanıyor → bu sadece mutlak boyutu ayarlar, oranı her ekranda korur. Free Aspect görünümü için ~1.16.")]
        [Min(0.1f)] public float vfxSizeScale = 1f;
        [Tooltip("Mythic + Legendary minyon sahaya inince altında oynatılan particle efekti. Prefab Order in Layer'ını 'unit altı' katmana (ör. -5) ayarla ki minyonun ALTINDA çıksın.")]
        public GameObject summonVfxEpic;
        [Tooltip("Diğer tüm rarity'ler için summon particle efekti (minyon altı).")]
        public GameObject summonVfxNormal;

        [Tooltip("Legendary minyon board'dayken SÜREKLI oynayan aura efekti (loop'lu particle prefab). Minyonu takip eder, minyon ölünce/ayrılınca söner.")]
        public GameObject legendaryAuraVfx;
        [Tooltip("Mythic minyon board'dayken SÜREKLI oynayan aura efekti (loop'lu particle prefab).")]
        public GameObject mythicAuraVfx;
        [Tooltip("Aura, minyon board'da ilk belirdikten bu kadar saniye SONRA emisyona başlar → güçlü yere-koyma (summon) VFX'i bitince devreye girer. Prefab süresine göre ayarla.")]
        [Min(0f)] public float auraStartDelay = 1f;
        [Tooltip("Aura particle'larının Order in Layer'ı — minyonun ARKASINDA kalsın diye negatif (summon VFX ile aynı konvansiyon). Prefab'ın kendi order'ını spawn'da ezer → her aura prefab'ı otomatik minyon altında.")]
        public int auraSortingOrder = -5;

        [System.Serializable]
        public struct SpellVfxEntry
        {
            public string     cardId;   // ör. card_tower_s10
            public GameObject prefab;   // o kart hasar indirince hedefte oynatılacak efekt
            public AudioClip  clip;     // opsiyonel karta-özel ses; boşsa varsayılan spell damage sesi çalar
            [Tooltip("Efekt süresi (saniye). ≤ 0 = otomatik (particle süresinden hesaplanır + 5sn tavan). Pozitif girersen TAM o süre kullanılır (tavansız).")]
            public float      duration; // ≤0 = otomatik, >0 = manuel saniye
        }

        bool _gameOverSoundPlayed;
        bool _gameOverPanelShown;

        [Header("Game Over")]
        public GameObject      victoryPanel;
        public GameObject      defeatPanel;
        public GameObject      victoryOpponentLeftInfo;  // victory panelinde "Opponent left" bilgisi (sadece terk durumunda)

        [Header("Connection Problem (reconnect — 12s)")]
        [Tooltip("Bağlantı sorununda gösterilen MODAL panel (UI'ı SEN kur, KAPALI başlat, TAM-EKRAN → input'u bloklar). İçine Reconnect butonu koy → OnClick: OnReconnectClicked. Maç hâlâ ayakta; 35s'de reconnect olmazsa Connection Lost paneline geçer.")]
        public GameObject            connectionProblemPanel;
        public TMPro.TextMeshProUGUI connectionProblemText;   // opsiyonel — kod localize mesajı yazar

        [Header("Connection Lost (final — 35s)")]
        [Tooltip("Reconnect başarısız olunca gösterilecek panel (UI'ı SEN kur, KAPALI başlat). OK butonu → OnConnectionLostReturnToMenu")]
        public GameObject            connectionLostPanel;
        public TMPro.TextMeshProUGUI connectionLostText;   // opsiyonel — kod localize mesajı yazar

        [Header("Game Over — Reward (maç sonu score/gold delta)")]
        public GameObject            victoryRewardGroup; // victory'de score+gold ikon+text container — GUEST'te gizlenir
        public GameObject            defeatRewardGroup;  // defeat'te score ikon+text container — GUEST'te gizlenir
        public TMPro.TextMeshProUGUI victoryScoreText;   // kazanınca "+25"
        public TMPro.TextMeshProUGUI victoryGoldText;    // kazanınca "+5"
        public TMPro.TextMeshProUGUI defeatScoreText;    // kaybedince "-25"
        [Tooltip("Lig-atlama paneli (opsiyonel). Kazanınca yeni lige geçildiyse victory 'return' basınca bu açılır (efekt+ses, 5sn, OK→menü).")]
        public LeaguePromotionView   leaguePromotionView;
        bool _rewardReceived;
        int  _rewardScore, _rewardGold;
        int  _newRank;   // kazananın YENİ rank_points'i (server match_reward'dan); lig-atlama tespiti için

        [Header("Prefabs")]
        public GameObject cardPrefab;
        public GameObject minionPrefab;

        [Header("Kart Önizleme (minion basılı-tut → soldaki büyük kart)")]
        public float   cardPreviewScale  = 2.4f;                    // önizleme kartı ölçeği. Inspector'dan tune et.
        public Vector2 cardPreviewOffset = new Vector2(-550f, 0f);  // MERKEZE göre konum (sol = negatif x). Anchor 0.5,0.5 → mobil/desktop AYNI yer.

        [Header("Mulligan")]
        public GameObject      mulliganPanel;
        public Transform       mulliganCardZone;
        public Button          mulliganConfirmButton;
        public TextMeshProUGUI mulliganTitleText;

        bool            _mulliganPanelReady = false;
        HashSet<int>    _mulliganSelected   = new();
        List<(GameObject go, GameObject cross, Image artImage, SaberSimpleController saber)> _mulliganCards = new();

        public static BoardController Instance { get; private set; }

        public bool IsHeroPowerTargeting => _heroPowerTargeting;

        public void UseHeroPowerOnMinion(string minionId)
        {
            _heroPowerTargeting = false;
            var hp = GameManager.Instance?.CurrentSnapshot?.Player?.Hero?.hero_power;
            TriggerPlayerHeroPower(hp, targetMinionId: minionId, targetIsHero: false);
            GameManager.Instance.UseHeroPower(minionId);
        }

        // ── Input lock ───────────────────────────────────────────────────
        // Locked when: animation is running, OR not the player's turn, OR bir aksiyon gönderildi ama snapshot gelmedi
        // (PlayerActionInFlight = gönderim-penceresi). Sonuncusu KRİTİK: kart-koyma/spell'de local animasyon snapshot
        // gelince başlar; o aralıkta _animLocked henüz false → başka aksiyon tetiklenip yarış yaratabilirdi. Bu onu kapatır.
        public bool IsInputLocked => _animLocked || _turnLocked || (GameManager.Instance != null && GameManager.Instance.PlayerActionInFlight);
        // Tutorial'da oyuncu hero'sunun ekran adı override'ı (ör. "Commander"); yoksa hero data adı ("War Commander").
        static string TutorialPlayerNameOr(string heroName)
            => (GameManager.TutorialMode && !string.IsNullOrEmpty(GameManager.TutorialPlayerName)) ? GameManager.TutorialPlayerName : heroName;
        // Oyun bitti (victory/defeat/league-promotion ekranı) → el kartları hover-lift ETMESİN.
        public bool IsGameOver => _gameOverPanelShown || GameManager.Instance?.CurrentSnapshot?.Status == "finished";
        bool _animLocked = false;
        bool _turnLocked = true; // safe default until first snapshot

        void SetAnimLocked(bool v) { _animLocked = v; }
        void SetTurnLocked(bool v) { _turnLocked = v; }


        int       _prevPlayerDeckCount    = -1;
        int       _prevOpponentDeckCount  = -1;
        int       _prevPlayerHandCount    = -1;
        int       _prevOpponentHandCount  = -1;
        int       _prevOpponentBoardCount = -1;
        int       _prevTurn               = -1;
        bool      _reconnectResync         = false;  // reconnect: sıradaki Refresh temiz resync (animasyonsuz, isNewTurn=false)
        int       _timerStartedForTurn    = -1;  // timer'ın son başlatıldığı tur
        bool      _wasInMulligan          = false; // mulligan'dan çıkış geçişini bir kez işlemek için
        bool      _heroPowerTargeting     = false;
        bool      _pendingPlayAnimation   = false;
        Vector3   _pendingPlayStartWorld  = Vector3.zero;
        int       _pendingPlayHandIndex   = -1;
        // Player kendi sacrifice'ı: kart oynama gibi kalan eli kaydır + feda kartını yerinde fade et (teleport fix).
        bool      _pendingSacrificeAnimation = false;
        int       _pendingSacrificeHandIndex  = -1;
        // Player büyü cast'i çalışırken TRUE → ana Refresh handler'ı player board'u HARD refresh ETMEZ
        // (badge'leri CastPlayerSpell gösterip SONRA board'u kendi yeniler; anim-önce-stat). Minyon oynamadaki
        // _pendingPlayAnimation ile aynı deferral mantığı — spell'de eksikti, buff badge'i erken siliniyordu.
        bool      _pendingSpellAnimation  = false;
        // Büyü sonucu snapshot'ı: ana Refresh (playingSpellAnim=true) tanıdığı anda YAKALANIR; CastPlayerSpell bunu
        // render eder. Global CurrentSnapshot yerine bunu kullanmak, büyü animasyonu sürerken gelen CPU-turn snapshot'ının
        // (IsOpponentAction=true) büyü board sonucunu (ölümler/stat) EZMESİNİ önler (ölümler eskiden CPU turnuna kayıyordu).
        GameSnapshot _spellResultSnap;
        // Player hero power deferral: damage hero power'da badge → 0.5s → ölüm/HP (anim-önce-stat);
        // buff hero power'da refresh → diff badge. armor/heal/summon/hero-damage instant kalır.
        bool      _pendingHeroPowerAnim   = false;
        ForgeOfMagic.Cards.HeroPower _pendingHpData = null;
        string    _pendingHpTargetMinion  = null;
        Dictionary<string, Vector2Int> _pendingHpBuffBefore = null;
        Coroutine     _overlayPulse           = null;
        Coroutine     _dimFade                = null;
        bool          _attackAnimating        = false;
        GameSnapshot  _pendingBoardRefreshSnap = null;
        // Saldırı (kuyruk-dışı) sürerken gelen rakip-turu snapshot'ları. Server rakip turunu PER-ACTION çoklu game_state
        // olarak yollar → TÜM step'leri sırayla topla, saldırı bitince aynı sırada replay et (tek slot ara adımları kaybederdi).
        readonly List<GameSnapshot> _pendingOpponentTurnSnaps = new List<GameSnapshot>();
        bool          _pendingEndTurn         = false;   // End Turn animasyon sürerken basıldı → güvenli olunca Update gönderir
        int           _pendingEndTurnTurn     = -1;      // ertelenen End Turn hangi tur için (tur değişirse iptal → sonraki turu bitirmesin)

        // ── Auto End Turn (idle sayacı) ──
        bool          _movedThisTurn          = false;   // bu turn en az bir hamle (kart/saldırı/hero-power/sacrifice) yapıldı mı
        bool          _autoEndArmed           = false;   // sayaç bu turn kuruldu mu (tek-seferlik; cancel sonrası re-arm yok)
        bool          _nothingLeftToPlay      = false;   // UpdateGlows'un son değeri (sayaç coroutine'i tekrar-kontrol eder)
        int           _autoEndTurn            = -1;       // auto-state hangi tura ait (tur değişince sıfırla)
        Coroutine     _autoEndCo              = null;
#if UNITY_EDITOR
        float         _lastLockDiagAt         = -1f;     // teşhis logu throttle (reconnect stuck-turn kök-sebep avı)
        string        _runningAnimName        = "-";     // o an DrainAnimQueue'da işlenen kuyruk animasyonu (stuck tespiti)
#endif

        // ── Teşhis: BOARD MUTASYON AUDIT TRAIL ──────────────────────────────────
        // Her board mutasyonunu (create/destroy/refresh) + içinde bulunulan fazı (_mutCtx) +
        // frame + zaman + her iki board'ın o anki minyon id'lerini yazar. Böylece bir minyonun
        // tam olarak NE ZAMAN, HANGİ fonksiyon/faz tarafından board'dan düştüğü tek bakışta görülür
        // (erken refresh / sıra bozukluğu / eşzamanlılık dahil).
        readonly System.Collections.Generic.List<string> _animDiag = new System.Collections.Generic.List<string>();
        string _mutCtx = "-";
        void SetMutCtx(string c) { _mutCtx = c; AnimDiag("CTX→" + c); }
        void AnimDiag(string label)
        {
            // debugExportEnabled kapalıyken (release) hiç çalışma — ağır iş (StringBuilder +
            // iki board zone iterasyonu + List) atlanır → yük yok. Açıkken tam audit trail.
            if (!debugExportEnabled) return;
            var sb = new System.Text.StringBuilder();
            sb.Append(System.DateTime.Now.ToString("HH:mm:ss.fff")).Append(" f").Append(Time.frameCount)
              .Append(" [").Append(_mutCtx).Append("] ").Append(label).Append(" | OPP[");
            if (opponentBoardZone != null)
                foreach (Transform c in opponentBoardZone)
                {
                    var mv = c.GetComponent<MinionView>();
                    sb.Append(mv != null ? (mv.MinionId ?? "nullId") : "noMV");
                    if (!c.gameObject.activeSelf) sb.Append('!');   // ! = inactive
                    sb.Append(',');
                }
            sb.Append("] PLR[");
            if (playerBoardZone != null)
                foreach (Transform c in playerBoardZone)
                {
                    var mv = c.GetComponent<MinionView>();
                    sb.Append(mv != null ? (mv.MinionId ?? "nullId") : "noMV");
                    if (!c.gameObject.activeSelf) sb.Append('!');
                    sb.Append(',');
                }
            sb.Append(']');
            _animDiag.Add(sb.ToString());
            if (_animDiag.Count > 800) _animDiag.RemoveAt(0);
        }
        static string Ids(System.Collections.Generic.List<ForgeOfMagic.Core.BoardMinion> b)
            => b == null ? "null" : string.Join(",", b.ConvertAll(m => m.InstanceId));


        readonly Queue<IEnumerator> _animQueue = new Queue<IEnumerator>();
        Coroutine _animProcessor;

        // ── Lifecycle ────────────────────────────────────

        void Awake() { Instance = this; }

        void InitDimOverlay()
        {
            if (playerSideDimOverlay == null) return;

            // En altta alpha=1, en üstte alpha=0 gradient texture oluştur
            const int h = 64;
            var tex = new Texture2D(1, h, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            for (int y = 0; y < h; y++)
            {
                float t = (float)y / (h - 1); // 0=alt, 1=üst
                tex.SetPixel(0, y, new Color(0f, 0f, 0f, 1f - t));
            }
            tex.Apply();

            playerSideDimOverlay.sprite = Sprite.Create(tex, new Rect(0, 0, 1, h), new Vector2(0.5f, 0.5f));
            playerSideDimOverlay.color  = new Color(0f, 0f, 0f, 0f);
            playerSideDimOverlay.gameObject.SetActive(false);
        }

        void Start()
        {
            InitDimOverlay();
            StartBgMusic();
            ForgeOfMagic.Core.AudioSettings.RegisterSfx(audioSource);   // oyun SFX'leri bu kaynaktan → SFX seviyesine bağla
            ForgeOfMagic.Core.AudioSettings.Changed += ApplyBgMusicVolume;   // slider değişince BG müzik sesini tazele
            if (centerToastText != null) centerToastText.gameObject.SetActive(false);   // başta gizli
            GameManager.Instance.OnSnapshotChanged  += Refresh;
            GameManager.Instance.OnSelectionChanged += OnSelectionChangedHandler;
            GameManager.Instance.OnNotEnoughMana    += OnNotEnoughManaHandler;
            endTurnButton.AddClickListener(() =>
            {
                if (GameManager.TutorialMode && !GameManager.TutorialAllowEndTurn) return;   // tutorial: bu adımda tur bitirilemez (buton+klavye E)
#if UNITY_EDITOR
                var _ds = GameManager.Instance?.CurrentSnapshot;
                Debug.LogWarning($"[EndClick] clicked → canEnd={CanEndTurnNow()} active={_ds?.Active} turn={_ds?.Turn} status={_ds?.Status} " +
                    $"animLocked={_animLocked} turnLocked={_turnLocked} attackAnim={_attackAnimating} proc={(_animProcessor != null)} running='{_runningAnimName}' " +
                    $"actionInFlight={GameManager.Instance?.PlayerActionInFlight} netActive={ForgeOfMagic.Network.NetworkGameManager.IsActive}");
#endif
                if (_gameOverPanelShown) return;  // oyun bitti → end-turn yok (savunma amaçlı)
                // Animasyon/aksiyon sürerken End Turn GÖNDERME (yoksa server saldırıyı çözüp rakip turunu oynar,
                // snapshot'lar benim attack animasyonumla yarışır → ölümler yansımaz, kartlar kalır). Bunun yerine
                // ERTELE: güvenli olunca (animasyonlar bitince) Update otomatik gönderir. Klasik "end turn mid-anim" bug fix.
                if (!CanEndTurnNow())
                {
                    _pendingEndTurn = true;
                    _pendingEndTurnTurn = GameManager.Instance?.CurrentSnapshot?.Turn ?? -1;   // bu tur için ertele
                    return;
                }
                DoEndTurn();
            });
            opponentHeroView?.heroButton?.onClick.AddListener(OnOpponentHeroClicked);
            playerHeroView?.heroButton?.onClick.AddListener(OnPlayerHeroClicked);
            playerHeroView?.heroPowerButton?.onClick.AddListener(OnHeroPowerClicked);
            // Süre dolunca gong'u timer'ın audioSource'undan değil (HideTimer onu kapatınca
            // kesiliyor) BoardController'ın KALICI audioSource'undan çal.
            if (turnTimer != null) turnTimer.OnTimeout = PlayTurnTimeoutGong;
            // Debug: savaş logunu .txt olarak export et (release'de debugExportEnabled=false)
            if (debugExportButton != null)
            {
                debugExportButton.gameObject.SetActive(debugExportEnabled);
                if (debugExportEnabled) debugExportButton.onClick.AddListener(ExportBattleLog);
            }
            if (playerBoardDropZone != null)
            {
                var oc = playerBoardDropZone.gameObject.GetComponent<Canvas>();
                if (oc != null) { oc.overrideSorting = true; oc.sortingOrder = 100; }
                playerBoardDropZone.onClick.AddListener(OnPlayerBoardDropZoneClicked);
                playerBoardDropZone.gameObject.SetActive(false);
            }
            Refresh(GameManager.Instance.CurrentSnapshot);
        }

        void OnDestroy()
        {
            ForgeOfMagic.Core.AudioSettings.Changed -= ApplyBgMusicVolume;
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnSnapshotChanged  -= Refresh;
                GameManager.Instance.OnSelectionChanged -= OnSelectionChangedHandler;
                GameManager.Instance.OnNotEnoughMana    -= OnNotEnoughManaHandler;
            }
        }

        // End Turn ŞU AN güvenli mi: hiçbir animasyon/aksiyon sürmüyor. Bu doğruyken End Turn göndermek yarış yaratmaz.
        // Kapsanan pencereler: _attackAnimating (saldırı anim), IsInputLocked (_animLocked), animasyon kuyruğu,
        // ve GameManager.PlayerActionInFlight (aksiyon gönderildi ama snapshot gelmedi = gönderim-penceresi).
        bool CanEndTurnNow()
        {
            if (IsInputLocked || _attackAnimating) return false;
            if (_animQueue.Count > 0 || _animProcessor != null) return false;
            if (GameManager.Instance?.PlayerActionInFlight == true) return false;
            return true;
        }

        void DoEndTurn()
        {
            _pendingEndTurn = false;
            endTurnButton.SetInteractable(false);
            turnTimer?.StopTimer();
            GameManager.Instance.EndTurn();
        }

        // Oyun BG müziği sesi = o an çalan şarkının base volume'u × MUSIC seviyesi. Slider değişince Changed ile tetiklenir.
        float _bgBaseVolume;   // o an çalan şarkının base volume'u (BgMusicLoop her şarkı başında set eder)
        void ApplyBgMusicVolume()
        {
            if (_bgSource != null) _bgSource.volume = _bgBaseVolume * ForgeOfMagic.Core.AudioSettings.Music;
        }

        // Mana yetersizken kart oynanmaya çalışılınca (GameManager.OnNotEnoughMana) → player ırkının "not enough mana" sesi.
        void OnNotEnoughManaHandler()
        {
            var heroId = GameManager.Instance?.CurrentSnapshot?.Player?.Hero?.id;
            if (string.IsNullOrEmpty(heroId)) return;
            var parts = heroId.Split('_');
            var race  = parts.Length >= 2 ? parts[1] : null;   // hero_<race>_001 → <race>
            PlayErrorVoice(ForgeOfMagic.Core.HeroSpriteLibrary.NotEnoughManaVoiceForRace(race));
            ShowCenterToast("Not enough mana");
        }

        // Board doluyken (7 minion) minion konulmaya çalışılınca → player ırkının "Board is full" hero sesi.
        void OnBoardFullHandler()
        {
            var heroId = GameManager.Instance?.CurrentSnapshot?.Player?.Hero?.id;
            if (string.IsNullOrEmpty(heroId)) return;
            var parts = heroId.Split('_');
            var race  = parts.Length >= 2 ? parts[1] : null;   // hero_<race>_001 → <race>
            PlayErrorVoice(ForgeOfMagic.Core.HeroSpriteLibrary.BoardFullVoiceForRace(race));
            ShowCenterToast("Board is full");
        }

        // Hata hero sesi — echo önleme: son hatadan 1 sn geçmeden tekrar çalma (peşpeşe spam'de üst üste binmesin).
        float _lastErrorVoiceTime = -999f;
        void PlayErrorVoice(AudioClip clip)
        {
            if (clip == null || audioSource == null) return;
            if (Time.unscaledTime - _lastErrorVoiceTime < 1f) return;
            _lastErrorVoiceTime = Time.unscaledTime;
            audioSource.PlayOneShot(clip);
        }

        // Ekran ortasında mesajı göster → toastHoldSeconds bekle → toastFadeSeconds içinde fade-out.
        public void ShowCenterToast(string message)
        {
            if (centerToastText == null) return;
            if (_toastCo != null) StopCoroutine(_toastCo);
            _toastCo = StartCoroutine(CenterToastRoutine(message));
        }

        IEnumerator CenterToastRoutine(string message)
        {
            centerToastText.text = message;
            centerToastText.alpha = 1f;
            centerToastText.gameObject.SetActive(true);

            yield return new WaitForSeconds(Mathf.Max(0f, toastHoldSeconds));

            float fade = Mathf.Max(0.01f, toastFadeSeconds);
            float t = 0f;
            while (t < fade)
            {
                t += Time.deltaTime;
                centerToastText.alpha = Mathf.Clamp01(1f - t / fade);
                yield return null;
            }
            centerToastText.alpha = 0f;
            centerToastText.gameObject.SetActive(false);
            _toastCo = null;
        }

        // ── Irk-bazlı kapalı-kart arkası ──────────────────────────────────
        // Hero id'sinden (hero_<race>_001) ırkı çözüp arka sprite'ı seçer:
        // angelic = human/tower/nature, demonic = chaos/undead/inferno. Çözülemezse cardBackSprite (fallback).
        Sprite CardBackForHeroId(string heroId)
        {
            if (!string.IsNullOrEmpty(heroId))
            {
                var parts = heroId.Split('_');
                var race  = parts.Length >= 2 ? parts[1] : null;   // hero_<race>_001 → <race>
                switch (race)
                {
                    case "human": case "tower": case "nature":
                        if (angelicCardBackSprite != null) return angelicCardBackSprite;
                        break;
                    case "chaos": case "undead": case "inferno":
                        if (demonicCardBackSprite != null) return demonicCardBackSprite;
                        break;
                }
            }
            return cardBackSprite;
        }
        Sprite PlayerCardBack()   => CardBackForHeroId(GameManager.Instance?.CurrentSnapshot?.Player?.Hero?.id);
        Sprite OpponentCardBack() => CardBackForHeroId(GameManager.Instance?.CurrentSnapshot?.Opponent?.Hero?.id);
        // Deste-yığını card-back'i pile rect'in İLK child'ındaki Image (ikinci child = DeckCountText, Image yok).
        // Statik scene sprite'ı ırk-bazlı sprite'la runtime'da ez → pile arkası da angelic/demonic olur.
        void UpdateDeckPileBacks(GameSnapshot snap)
        {
            if (snap == null) return;
            var pImg = playerDeckPileRect != null ? playerDeckPileRect.GetComponentInChildren<Image>() : null;
            if (pImg != null) { var s = CardBackForHeroId(snap.Player?.Hero?.id);   if (s != null) pImg.sprite = s; }
            var oImg = opponentDeckPileRect != null ? opponentDeckPileRect.GetComponentInChildren<Image>() : null;
            if (oImg != null) { var s = CardBackForHeroId(snap.Opponent?.Hero?.id); if (s != null) oImg.sprite = s; }
        }

        void OnSelectionChangedHandler()
        {
            // Kart veya minyon seçilince hero power targeting mode'u iptal et
            if (_heroPowerTargeting && (GameManager.Instance.HasHandSelection() || GameManager.Instance.HasMinionSelection()))
                _heroPowerTargeting = false;
            UpdateGlows();
        }

        void OnHeroPowerClicked()
        {
            if (IsInputLocked || !GameManager.Instance.CanUseHeroPower()) return;

            var hp = GameManager.Instance?.CurrentSnapshot?.Player?.Hero?.hero_power;
            if (hp == null) return;

            if (hp.target == "any")
            {
                // Hedef seçimi gerekiyor: targeting mode'a gir
                _heroPowerTargeting = true;
                GameManager.Instance.ClearHandSelection();
                UpdateGlows();
            }
            else
            {
                // Hedef yok: direkt çalıştır
                TriggerPlayerHeroPower(hp, targetMinionId: null, targetIsHero: false);
                GameManager.Instance.UseHeroPower();
            }
        }

        void OnOpponentHeroClicked()
        {
            if (IsInputLocked) return;

            // Hero power targeting mode
            if (_heroPowerTargeting)
            {
                _heroPowerTargeting = false;
                var hpHero = GameManager.Instance?.CurrentSnapshot?.Player?.Hero?.hero_power;
                TriggerPlayerHeroPower(hpHero, targetMinionId: null, targetIsHero: true);
                GameManager.Instance.UseHeroPower("hero");
                return;
            }

            var selCard = GameManager.Instance?.GetSelectedHandCard();
            if (selCard?.SpellHitsEnemyHero == true)
            {
                if (!GameManager.Instance.CanAffordSelected()) { OnNotEnoughManaHandler(); return; }
                var rt = opponentHeroView?.GetComponent<RectTransform>();
                Vector3 t = rt != null ? rt.TransformPoint(new Vector3(rt.rect.center.x, rt.rect.center.y, 0)) : Vector3.zero;
                EnqueueAnim(CastPlayerSpell(selCard, t));
                return;
            }
            // Seçili herhangi bir SPELL (yukarıda SpellHitsEnemyHero zaten cast edildi) → hero'ya çarpmayan büyü,
            // AttackTarget("hero")'a düşmesin (Cursed Flames gibi debuff/friendly büyülerde "no selected minion" hatası olurdu).
            if (selCard?.CardType == CardType.Spell) return;

            if (GameManager.Instance?.HasMinionSelection() == true)
            {
                if (!GameManager.Instance.GetValidAttackTargetIds().Contains("hero")) return;

                var attacker = GetSelectedPlayerMinionView();
                if (attacker != null && opponentHeroView != null)
                {
                    var rt = opponentHeroView.GetComponent<RectTransform>();
                    Vector3 targetWorld = rt.TransformPoint(new Vector3(rt.rect.center.x, rt.rect.yMin, 0));
                    StartAttackAnimation(attacker.GetComponent<RectTransform>(), targetWorld,
                        () => GameManager.Instance?.AttackTarget("hero"),
                        targetHeroView: opponentHeroView);
                    return;
                }
            }
            GameManager.Instance?.AttackTarget("hero");
        }

        void OnPlayerHeroClicked()
        {
            if (IsInputLocked) return;

            var selCard = GameManager.Instance?.GetSelectedHandCard();
            if (selCard?.IsFriendlySpell == true)
            {
                if (!GameManager.Instance.CanAffordSelected()) { OnNotEnoughManaHandler(); return; }
                var rt = playerHeroView?.GetComponent<RectTransform>();
                Vector3 t = rt != null ? rt.TransformPoint(new Vector3(rt.rect.center.x, rt.rect.center.y, 0)) : Vector3.zero;
                EnqueueAnim(CastPlayerSpell(selCard, t));
            }
        }

        // Spell cast animasyonunu BoardController üzerinden tetikler (MinionView'dan çağrılır)
        public void TriggerPlayerSpellCast(CardData card, Vector3 targetWorld, string targetMinionId = null)
        {
            if (IsInputLocked) return;
            if (GameManager.Instance != null && !GameManager.Instance.CanAffordSelected()) { OnNotEnoughManaHandler(); return; }
            EnqueueAnim(CastPlayerSpell(card, targetWorld, targetMinionId));
        }

        void OnPlayerBoardDropZoneClicked()
        {
            if (IsInputLocked) return;
            var gm = GameManager.Instance;
            if (gm == null || !gm.HasHandSelection()) return;
            if (gm.GetSelectedHandCard()?.CardType != CardType.Minion) return;
            // Board dolu (7 minion): minion konulamaz — deselect ETME, oynatma; sadece "Board is full" sesi; kart SEÇİLİ kalır.
            var pBoard = gm.CurrentSnapshot?.Player?.Board;
            if (pBoard != null && pBoard.Count >= 7) { OnBoardFullHandler(); return; }
            // Mana yetmezse: deselect ETME, oynatma — sadece "not enough mana" sesi; kart SEÇİLİ kalır.
            if (!gm.CanAffordSelected()) { OnNotEnoughManaHandler(); return; }
            _pendingPlayHandIndex  = gm.GetSelectedHandIndexValue();
            _pendingPlayStartWorld = CardView.GetCurrentSelectedWorldCenter();
            _pendingPlayAnimation  = true;
            // Deselect küçültme animasyonunu atla — kart selected ölçeğinde kalıp doğrudan
            // uçan karta dönüşsün (önce geri küçülüp sonra uçma hissi olmasın).
            CardView.ClearCurrentSelected(animateScaleDown: false);
            gm.PlaySelectedCard();
        }

        // Player kendi seçili kartını feda eder — kart oynama akışının analoğu: seçili kartın dünya pozisyonunu + index'ini
        // yakala, pending işaretle → snapshot gelince PlaySacrificeCardAnimation (feda kartı yerinde fade + kalan el kaydırılır).
        // SacrificeButtonView.OnClicked bunu çağırır (GameManager'ı doğrudan değil).
        public void SacrificePlayerSelectedCard()
        {
            if (IsInputLocked) return;
            var gm = GameManager.Instance;
            if (gm == null || !gm.CanSacrificeSelected()) return;
            PlaySacrificeSound();
            _pendingSacrificeHandIndex = gm.GetSelectedHandIndexValue();
            _pendingSacrificeAnimation = true;
            CardView.ClearCurrentSelected(animateScaleDown: false);   // seçili kart yerinde kalsın; animasyon onu fade eder
            gm.SacrificeSelectedCard();
        }

        public MinionView GetSelectedPlayerMinionView()
        {
            var gm = GameManager.Instance;
            if (gm == null) return null;
            foreach (Transform child in playerBoardZone)
            {
                var view = child.GetComponent<MinionView>();
                if (view != null && gm.IsMinionSelected(view.MinionId))
                    return view;
            }
            return null;
        }

        public void StartAttackAnimation(RectTransform attacker, Vector3 targetWorld, System.Action onAttack,
                                         MinionView targetMinionView = null, HeroView targetHeroView = null)
        {
            StartCoroutine(AttackAnimCoroutine(attacker, targetWorld, onAttack, targetMinionView, targetHeroView));
        }

        // Hedef world pozisyonunu verilen RectTransform'un parent local space'ine çevirir
        static Vector2 WorldToAnchoredPosition(RectTransform rt, Vector3 worldPos)
        {
            var parentRT = rt.parent as RectTransform;
            if (parentRT == null) return (Vector2)worldPos;
            Vector2 localPoint;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                parentRT,
                RectTransformUtility.WorldToScreenPoint(null, worldPos),
                null,
                out localPoint);
            return localPoint;
        }

        // targetWorld'ü rt'nin parent local space'ine çevirir (localPosition ile aynı space)
        static Vector3 WorldToLocalPosition(RectTransform rt, Vector3 worldPos)
        {
            var parentRT = rt.parent as RectTransform;
            if (parentRT == null) return worldPos;
            return parentRT.InverseTransformPoint(worldPos);
        }

        // Sadece hareket fazları — hem player hem opponent kullanır (localPosition tabanlı)
        // onImpact: saldırgan hedefe ulaşınca (phase 2 sonu) tetiklenir
        IEnumerator PlayAttackMovement(RectTransform attacker, Vector3 targetWorld, float pullDist, bool scaleDown, System.Action onImpact = null, float holdAfterImpact = 0f)
        {
            Vector3 originLocal   = attacker.localPosition;
            Vector3 targetLocal   = WorldToLocalPosition(attacker, targetWorld);
            Vector3 dir           = targetLocal - originLocal;
            float   mag           = dir.magnitude;
            Vector3 normDir       = mag > 0.001f ? dir / mag : Vector3.up;
            Vector3 pullBackLocal = originLocal - normDir * pullDist;

            float p1 = 0.2f, elapsed = 0f;
            while (elapsed < p1)
            {
                if (attacker == null) yield break;
                elapsed += Time.deltaTime;
                float t    = Mathf.Clamp01(elapsed / p1);
                float ease = t < 0.5f ? 2*t*t : -1 + (4 - 2*t)*t;
                attacker.localPosition = Vector3.LerpUnclamped(originLocal, pullBackLocal, ease);
                if (scaleDown) attacker.localScale = Vector3.one * Mathf.Lerp(1.6f, 1f, ease);
                yield return null;
            }
            if (attacker == null) yield break;
            attacker.localPosition = pullBackLocal;
            if (scaleDown) attacker.localScale = Vector3.one;

            float p2 = 0.28f; elapsed = 0f;
            while (elapsed < p2)
            {
                if (attacker == null) yield break;
                elapsed += Time.deltaTime;
                float t    = Mathf.Clamp01(elapsed / p2);
                float ease = t * t * t;
                attacker.localPosition = Vector3.LerpUnclamped(pullBackLocal, targetLocal, ease);
                yield return null;
            }
            if (attacker != null) attacker.localPosition = targetLocal;

            // Impact: saldırgan hedefe ulaştı
            onImpact?.Invoke();

            // Lifesteal (veya başka impact-anı badge'i) süresince HEDEF pozisyonda bekle —
            // player saldırısıyla aynı: badge kaybolana kadar minyon yerine dönmesin.
            if (holdAfterImpact > 0f)
            {
                float h = 0f;
                while (h < holdAfterImpact)
                {
                    if (attacker == null) yield break;
                    attacker.localPosition = targetLocal;   // hedefte sabit kal
                    h += Time.deltaTime;
                    yield return null;
                }
            }

            float p3 = 0.45f; elapsed = 0f;
            while (elapsed < p3)
            {
                if (attacker == null) yield break;
                elapsed += Time.deltaTime;
                float t    = Mathf.Clamp01(elapsed / p3);
                float ease = 1f - Mathf.Pow(1f - t, 3f);
                attacker.localPosition = Vector3.LerpUnclamped(targetLocal, originLocal, ease);
                yield return null;
            }
            if (attacker != null) attacker.localPosition = originLocal;
        }

        IEnumerator AttackAnimCoroutine(RectTransform attacker, Vector3 targetWorld, System.Action onAttack,
                                        MinionView targetMinionView = null, HeroView targetHeroView = null)
        {
            SetMutCtx("PlayerAttackAnim");
            _attackAnimating = true;
            _movedThisTurn   = true;   // saldırı = hamle (auto-end-turn arm koşulu)
            SetAnimLocked(true);

            if (audioSource != null && minionAttackClip != null)
                audioSource.PlayOneShot(minionAttackClip);

            // Saldıran kart animasyon boyunca her şeyin üstünde
            // SetSelected zaten bir Canvas eklemiş olabilir — duplicate ekleme
            Canvas           attackerCanvas    = attacker != null ? attacker.gameObject.GetComponent<Canvas>() : null;
            GraphicRaycaster attackerRaycaster = null;
            bool             addedCanvas       = false;
            if (attacker != null && attackerCanvas == null)
            {
                attackerCanvas    = attacker.gameObject.AddComponent<Canvas>();
                attackerRaycaster = attacker.gameObject.AddComponent<GraphicRaycaster>();
                addedCanvas       = true;
            }
            if (attackerCanvas != null)
            {
                attackerCanvas.overrideSorting = true;
                attackerCanvas.sortingOrder    = 200;
            }

            float   pullDist      = playerBoardLayout != null ? playerBoardLayout.cardHeight : 256f;
            // originLocal: seçim offseti olmadan gerçek layout pozisyonu (Phase 3 buraya döner)
            var     attackerMV0   = attacker.GetComponent<MinionView>();
            Vector3 originLocal   = attackerMV0 != null ? attackerMV0.OriginalLocalPos : attacker.localPosition;
            Vector3 phase1Start   = attacker.localPosition;   // mevcut konum (seçim offseti dahil)
            Vector3 targetLocal   = WorldToLocalPosition(attacker, targetWorld);
            Vector3 dir           = targetLocal - originLocal;
            float   mag           = dir.magnitude;
            Vector3 normDir       = mag > 0.001f ? dir / mag : Vector3.up;
            Vector3 pullBackLocal = originLocal - normDir * pullDist;

            // Phase 1: Mevcut konumdan geri çekilme + scale 1.6→1
            float p1 = 0.2f, elapsed = 0f;
            while (elapsed < p1)
            {
                if (attacker == null) { Debug.LogWarning("[PlayerAttack] Attacker destroyed during pullback (phase 1)"); goto Cleanup; }
                elapsed += Time.deltaTime;
                float t    = Mathf.Clamp01(elapsed / p1);
                float ease = t < 0.5f ? 2*t*t : -1 + (4 - 2*t)*t;
                attacker.localPosition = Vector3.LerpUnclamped(phase1Start, pullBackLocal, ease);
                float s = Mathf.Lerp(1.6f, 1f, ease);
                attacker.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
            if (attacker == null) { Debug.LogWarning("[PlayerAttack] Attacker destroyed after pullback (phase 1 end)"); goto Cleanup; }
            attacker.localPosition = pullBackLocal;
            attacker.localScale    = Vector3.one;

            // Phase 2: Fırlatma
            float p2 = 0.28f; elapsed = 0f;
            while (elapsed < p2)
            {
                if (attacker == null) { Debug.LogWarning("[PlayerAttack] Attacker destroyed during launch (phase 2) — firing onAttack anyway"); onAttack?.Invoke(); goto Cleanup; }
                elapsed += Time.deltaTime;
                float t    = Mathf.Clamp01(elapsed / p2);
                float ease = t * t * t;
                attacker.localPosition = Vector3.LerpUnclamped(pullBackLocal, targetLocal, ease);
                yield return null;
            }
            if (attacker != null) attacker.localPosition = targetLocal;

            // Hedefe ulaşınca saldırıyı tetikle + MinionView race condition'ı önle
            var attackerMV = attacker?.GetComponent<MinionView>();
            attackerMV?.ForceDeselect();
            int atkDamage     = attackerMV?.Attack ?? 0;
            int counterDamage = targetMinionView?.Attack ?? 0;
            // 1) Hedef hasarı göster
            targetMinionView?.ShowDamage(atkDamage);
            targetHeroView?.ShowDamage(atkDamage);

            // 2) Engine'i tetikle (lifesteal/aegis burada hesaplanır).
            // Network modda snapshot server cevabıyla ASENKRON güncellenir; o yüzden tetikledikten
            // sonra YENİ snapshot gelene kadar bekle. Aksi halde lifesteal/aegis BİR ÖNCEKİ saldırıdan
            // okunur (lifesteal badge yanlış/sonraki minyona düşer). Lokalde Publish senkron olduğu için
            // referans hemen değişir, döngü beklemeden çıkar.
            var preAttackSnap = GameManager.Instance?.CurrentSnapshot;
            onAttack?.Invoke();
            if (ForgeOfMagic.Network.NetworkGameManager.IsActive)
            {
                float waited = 0f;
                while (ReferenceEquals(GameManager.Instance?.CurrentSnapshot, preAttackSnap) && waited < 2f)
                {
                    waited += Time.deltaTime;
                    yield return null;
                }
            }

            var atkSnap = GameManager.Instance?.CurrentSnapshot;
            // Opponent hero HP/armor'ı TAZE atkSnap ile tek-sahip olarak uygula (ana Refresh _attackAnimating'de erteledi).
            // Hasar badge yukarıda (ShowDamage) gösterildi → şimdi stat oturur (badge→stat). Hero değişmediyse no-op.
            if (atkSnap != null)
                opponentHeroView?.Refresh(atkSnap.Opponent.Hero, atkSnap.Opponent.Health, atkSnap.Opponent.Armor);
            bool aegisFired = atkSnap?.AegisAbsorbedIds?.Count > 0;
            if (audioSource != null)
            {
                if (aegisFired && aegisAbsorbClip != null) audioSource.PlayOneShot(aegisAbsorbClip);
                else if (minionHitClip != null) audioSource.PlayOneShot(minionHitClip);
            }

            // 3) Lifesteal heal badge (varsa) — animasyon tamamen bitince devam et
            int lifestealHeal = GameManager.Instance?.CurrentSnapshot?.AttackerLifestealHeal ?? 0;
            if (lifestealHeal > 0 && attackerMV?.healBadge != null)
            {
                attackerMV.healBadge.gameObject.SetActive(true);
                attackerMV.healBadge.StopAllCoroutines();
                yield return StartCoroutine(attackerMV.healBadge.ShowHeal(lifestealHeal));
                yield return new WaitForSeconds(0.15f);
            }

            // 4) Karşı hasar
            if (counterDamage > 0)
            {
                yield return new WaitForSeconds(0.15f);
                attackerMV?.ShowDamage(counterDamage);
            }

            // Phase 3: Yerine dön
            float p3 = 0.45f; elapsed = 0f;
            while (elapsed < p3)
            {
                if (attacker == null) { Debug.LogWarning("[PlayerAttack] Attacker destroyed during return (phase 3)"); goto Cleanup; }
                elapsed += Time.deltaTime;
                float t    = Mathf.Clamp01(elapsed / p3);
                float ease = 1f - Mathf.Pow(1f - t, 3f);
                attacker.localPosition = Vector3.LerpUnclamped(targetLocal, originLocal, ease);
                yield return null;
            }
            if (attacker != null) attacker.localPosition = originLocal;

            Cleanup:
            // Canvas override'ı kapat — eklediysek destroy, yoksa sadece override'ı kapat
            if (addedCanvas)
            {
                if (attackerRaycaster != null) Destroy(attackerRaycaster);
                if (attackerCanvas    != null) Destroy(attackerCanvas);
            }
            else if (attackerCanvas != null)
            {
                attackerCanvas.overrideSorting = false;
            }
            _attackAnimating = false;
            SetAnimLocked(false);
            if (_pendingBoardRefreshSnap != null)
            {
                var s = _pendingBoardRefreshSnap;
                _pendingBoardRefreshSnap = null;
                EnqueueAnim(SlideThenRefreshBothBoards(s));
            }
            // Saldırı sürerken ertelenen rakip-turu step'leri → şimdi SIRAYLA yeniden işle. _attackAnimating=false olduğu için
            // gate'e düşmez; her step normal enqueue'ye gider → kuyruk sırası: (board-refresh) → step1 → step2 → ...
            if (_pendingOpponentTurnSnaps.Count > 0)
            {
                var pending = _pendingOpponentTurnSnaps.ToArray();
                _pendingOpponentTurnSnaps.Clear();
                foreach (var os in pending) Refresh(os);
            }
            UpdateGlows();
        }

        // ── Board Slide Animation ─────────────────────────
        // Ölmüş minyonları scale-down ile yok eder; hayatta kalanları yeni pozisyonlarına kaydırır.

        IEnumerator SlideBoardToNewPositions(Transform boardZone, HandLayoutController layout, List<BoardMinion> newBoard)
        {
            if (boardZone == null || layout == null) yield break;

            var survivors = new List<(RectTransform rt, string id)>();
            var deadRTs   = new List<RectTransform>();

            foreach (Transform child in boardZone)
            {
                var mv = child.GetComponent<MinionView>();
                if (mv == null) { Destroy(child.gameObject); continue; }
                bool alive = newBoard.Exists(m => m.InstanceId == mv.MinionId);
                if (alive) survivors.Add(((RectTransform)child, mv.MinionId));
                else       deadRTs.Add((RectTransform)child);
            }

            foreach (var rt in deadRTs)
                StartCoroutine(ScaleDownAndDestroy(rt.gameObject, 0.2f));

            if (deadRTs.Count > 0)
                yield return new WaitForSeconds(0.15f);

            if (survivors.Count == 0) yield break;

            // Snapshot sırasına göre eşleştir
            var ordered = new List<RectTransform>();
            foreach (var m in newBoard)
            {
                var match = survivors.Find(s => s.id == m.InstanceId);
                if (match.rt != null) ordered.Add(match.rt);
            }
            if (ordered.Count == 0) yield break;

            // Render (z) sırası ArrangeCards ile AYNI kuraldan gelsin (layout.reverseZOrder): slide sadece
            // pozisyonu kaydırır, overlap sırası (board=soldaki üstte) bozulmasın diye burada da uygula.
            for (int i = 0; i < ordered.Count; i++)
                ordered[i].SetSiblingIndex(layout.SiblingIndexFor(i, ordered.Count));

            Vector2[] targets = layout.CalculatePositions(ordered.Count);
            var fromPos = ordered.ConvertAll(rt => rt != null ? rt.anchoredPosition : Vector2.zero);

            bool needsSlide = false;
            for (int i = 0; i < ordered.Count; i++)
                if (ordered[i] != null && Vector2.Distance(fromPos[i], targets[i]) > 1f) { needsSlide = true; break; }
            if (!needsSlide) yield break;

            float duration = 0.35f, elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t    = Mathf.Clamp01(elapsed / duration);
                float ease = 1f - Mathf.Pow(1f - t, 3f);
                for (int i = 0; i < ordered.Count; i++)
                {
                    if (ordered[i] == null) continue;
                    ordered[i].anchoredPosition = Vector2.LerpUnclamped(fromPos[i], targets[i], ease);
                }
                yield return null;
            }

            for (int i = 0; i < ordered.Count; i++)
                if (ordered[i] != null)
                    ordered[i].anchoredPosition = targets[i];
        }

        IEnumerator ScaleInBounce(RectTransform rt, float duration)
        {
            if (rt == null) yield break;
            rt.localScale = Vector3.zero;
            float growDur   = duration * 0.65f;
            float settleDir = duration * 0.35f;
            float elapsed   = 0f;

            // 0 → 1.2
            while (elapsed < growDur)
            {
                if (rt == null) yield break;
                elapsed += Time.deltaTime;
                float t   = Mathf.Clamp01(elapsed / growDur);
                float eas = 1f - Mathf.Pow(1f - t, 3f);
                float s   = Mathf.Lerp(0f, 1.2f, eas);
                rt.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
            if (rt != null) rt.localScale = new Vector3(1.2f, 1.2f, 1f);

            // 1.2 → 1.0
            elapsed = 0f;
            while (elapsed < settleDir)
            {
                if (rt == null) yield break;
                elapsed += Time.deltaTime;
                float t   = Mathf.Clamp01(elapsed / settleDir);
                float eas = 1f - Mathf.Pow(1f - t, 3f);
                float s   = Mathf.Lerp(1.2f, 1f, eas);
                rt.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
            if (rt != null) rt.localScale = Vector3.one;
        }

        IEnumerator ScaleDownAndDestroy(GameObject go, float duration)
        {
            if (go == null) yield break;
            var _mvDiag = go.GetComponent<MinionView>();
            if (_mvDiag != null)
            {
                AnimDiag($"ScaleDownDestroy id={_mvDiag.MinionId ?? "nullId"} parent={(go.transform.parent == opponentBoardZone ? "OPP" : go.transform.parent == playerBoardZone ? "PLR" : "?")}");
                // Ölüm animasyonu başlar başlamaz aura'yı anında kaldır — refresh sonrası reconcile'ı (fade bitişini) bekleme.
                if (!string.IsNullOrEmpty(_mvDiag.MinionId)) DespawnAura(_mvDiag.MinionId);
            }
            if (go.GetComponent<MinionView>() != null && audioSource != null && minionDeathClip != null)
                audioSource.PlayOneShot(minionDeathClip);
            var rt = go.GetComponent<RectTransform>();
            if (rt == null) { Destroy(go); yield break; }
            Vector3 startScale = rt.localScale;
            float elapsed = 0f;
            while (elapsed < duration && go != null)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                rt.localScale = Vector3.Lerp(startScale, Vector3.zero, t * t);
                yield return null;
            }
            if (go != null) Destroy(go);
        }

        // Her iki board'ı paralel slide eder, sonra full refresh yapar (stats/sleep doğruluğu için)
        IEnumerator SlideThenRefreshBothBoards(GameSnapshot snap)
        {
            AnimDiag($"SlideRefreshBoth BEGIN finalOpp=[{Ids(snap.Opponent.Board)}] finalPlr=[{Ids(snap.Player.Board)}]");
            // ── Faz A: Doğrudan savaştan ölen minyonlar (dirge öncesi) ──
            var combatDeadOpp    = snap.CombatDeadOpponentIds ?? new List<string>();
            var combatDeadPlayer = snap.CombatDeadPlayerIds   ?? new List<string>();
            bool anyCombatDead   = false;

            foreach (Transform child in opponentBoardZone)
            {
                var mv = child.GetComponent<MinionView>();
                if (mv != null && combatDeadOpp.Contains(mv.MinionId))
                { StartCoroutine(ScaleDownAndDestroy(child.gameObject, 0.2f)); anyCombatDead = true; }
            }
            foreach (Transform child in playerBoardZone)
            {
                var mv = child.GetComponent<MinionView>();
                if (mv != null && combatDeadPlayer.Contains(mv.MinionId))
                { StartCoroutine(ScaleDownAndDestroy(child.gameObject, 0.2f)); anyCombatDead = true; }
            }
            if (anyCombatDead) yield return new WaitForSeconds(0.3f);

            // ── Faz B: Dirge hasar rozeti — hedef minyonlar hâlâ sahada ──
            if (snap.DirgeEvents?.Count > 0 || snap.DirgeStatChanges?.Count > 0 || snap.DirgeHeals?.Count > 0)
            {
                ShowDirgeBadges(snap);
                yield return new WaitForSeconds(0.85f);
                ApplyDirgeHeroHp(snap);   // dirge hero'ya çarptıysa badge SONRASI HP'yi uygula (anim→stat) — tek-sahiplik helper
            }

            if (snap.DirgeSummons?.Count > 0) PlaySummonSound();

            // ── Faz C: Dirge kurbanları + hayatta kalanları kaydır ──
            var c1 = StartCoroutine(SlideBoardToNewPositions(playerBoardZone,   playerBoardLayout,   snap.Player.Board));
            var c2 = StartCoroutine(SlideBoardToNewPositions(opponentBoardZone, opponentBoardLayout, snap.Opponent.Board));
            yield return c1;
            yield return c2;
            RefreshPlayerBoard(snap);
            RefreshOpponentBoard(snap);
            UpdateGlows();
        }

        IEnumerator FadeDim(float targetAlpha)
        {
            if (playerSideDimOverlay == null) yield break;
            playerSideDimOverlay.gameObject.SetActive(true);
            float startAlpha = playerSideDimOverlay.color.a;
            float elapsed    = 0f;
            float duration   = 0.25f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                var c = playerSideDimOverlay.color;
                playerSideDimOverlay.color = new Color(c.r, c.g, c.b, Mathf.Lerp(startAlpha, targetAlpha, t));
                yield return null;
            }
            var fc = playerSideDimOverlay.color;
            playerSideDimOverlay.color = new Color(fc.r, fc.g, fc.b, targetAlpha);
            if (targetAlpha <= 0f) playerSideDimOverlay.gameObject.SetActive(false);
        }

        void PlaySpellSound(CardData card)
        {
            if (audioSource == null || card?.special_abilities == null) return;
            var special = SpellClipFor(card.id);
            if (special != null) { audioSource.PlayOneShot(special); return; }
            bool hasDamage  = card.special_abilities.Exists(a => a.type == "damage");
            bool hasHeal    = card.special_abilities.Exists(a => a.type == "heal" || a.type == "restore_health");
            bool hasDebuff  = card.special_abilities.Exists(a => a.type.StartsWith("debuff"));
            bool hasBuff    = card.special_abilities.Exists(a => a.type.StartsWith("buff"));
            bool hasTactic  = card.special_abilities.Exists(a => a.type == "draw");

            AudioClip clip = hasDamage  ? spellDamageClip  :
                             hasHeal    ? spellHealClip    :
                             hasDebuff  ? spellDebuffClip  :
                             hasBuff    ? spellBuffClip    :
                             hasTactic  ? spellTacticClip  : null;
            if (clip != null) audioSource.PlayOneShot(clip);
        }

        // Player hero power tetikleyicisi. Damage(minyon) ve buff tipleri DEFERRED: animasyon (badge) →
        // SONRA stat/ölüm (anim-önce-stat kuralı). Diğerleri (armor/heal/summon/hero-damage) instant kalır.
        void TriggerPlayerHeroPower(HeroPower hp, string targetMinionId, bool targetIsHero)
        {
            PlayHeroPowerSound(hp);
            bool deferred = hp != null && (
                (hp.type == "damage" && !targetIsHero && !string.IsNullOrEmpty(targetMinionId)) ||
                hp.type == "buff_attack_random" || hp.type == "buff_attack_all");
            if (deferred)
            {
                _pendingHeroPowerAnim  = true;
                _pendingHpData         = hp;
                _pendingHpTargetMinion = targetMinionId;
                _pendingHpBuffBefore   = (hp.type == "buff_attack_random" || hp.type == "buff_attack_all")
                    ? CaptureBoardStats(player: true, opponent: false) : null;
            }
            else
            {
                FlashHeroPowerEffect(hp, targetMinionId, targetIsHero);
            }
        }

        // Deferred player hero power animasyonu (anim kuyruğunda → board kilitli, badge erken stat yok).
        // damage(minyon): badge göster → BadgeAnimDuration → board refresh (ölüm/HP düşüşü badge'den SONRA).
        // buff: board refresh → diff badge (refresh sonrası ki badge silinmesin).
        IEnumerator PlayPlayerHeroPowerAnim(GameSnapshot snap)
        {
            var    hp        = _pendingHpData;
            string type      = hp?.type;
            int    val       = hp?.value ?? 0;
            var    before    = _pendingHpBuffBefore;
            string tgtMinion = _pendingHpTargetMinion;
            _pendingHpData = null; _pendingHpTargetMinion = null; _pendingHpBuffBefore = null;

            if (type == "damage" && !string.IsNullOrEmpty(tgtMinion))
            {
                var mv = FindMinionViewInZone(opponentBoardZone, tgtMinion);
                if (mv != null) { mv.ShowDamage(val); mv.FlashGlow(SaberPreset.SpellDamage); SpawnVfx(heroPowerDamageVfx, mv.VfxAnchor); }
                yield return new WaitForSeconds(BadgeAnimDuration);   // badge → SONRA ölüm/HP düşüşü (spell/opponent ile aynı: 1.38s)
                // Dirge hasar badge'leri — hero power dirge'li minyon öldürdüyse dirge diğer minyonlara hasar verdi.
                if (snap.DirgeEvents?.Count > 0 || snap.DirgeStatChanges?.Count > 0 || snap.DirgeHeals?.Count > 0) { ShowDirgeBadges(snap); yield return new WaitForSeconds(0.85f); ApplyDirgeHeroHp(snap); }
                bool died = snap.Opponent.Board == null || !snap.Opponent.Board.Exists(m => m.InstanceId == tgtMinion);
                if (died)
                {
                    // Animasyonlu ölüm: ölü minyon yavaşça küçülüp kaybolur (death sound) + survivor'lar yavaşça kayar.
                    yield return StartCoroutine(SlideBoardToNewPositions(opponentBoardZone, opponentBoardLayout, snap.Opponent.Board));
                    RefreshOpponentBoardStatsOnly(snap);   // kalan stat'lar (recreate yok → kayma bozulmaz)
                }
                else if (mv != null)
                {
                    // Hayatta kaldı: stat + yetenekleri güncelle (recreate yok → badge/animasyon bozulmaz).
                    // UpdateStats şart: hero power 2 hasar Aegis'i SOĞURURSA health değişmez ama DivineShield
                    // tüketilir → UpdateHealth yeteneği kaçırıp Aegis ikonu ekranda kalırdı ("kırılmadı"). UpdateStats
                    // abilitiesChanged'i yakalayıp ikonu kaldırır (warcry/saldırı yolundaki Aegis-fix'in hero-power karşılığı).
                    var m = snap.Opponent.Board.Find(b => b.InstanceId == tgtMinion);
                    if (m != null) mv.UpdateStats(m);
                }
                RefreshPlayerBoard(snap);
            }
            else   // buff_attack_random / buff_attack_all
            {
                RefreshOpponentBoard(snap);
                RefreshPlayerBoard(snap);
                if (before != null) ShowWarcryStatBadges(playerBoardZone, before);   // refresh SONRASI → badge kalıcı
                yield return new WaitForSeconds(0.4f);
            }
            RefreshOpponentHand(snap);
            RefreshHand(snap);
            // Buton/glow/anim-lock kapanışı DrainAnimQueue sonunda yapılır.
        }

        void FlashHeroPowerEffect(HeroPower hp, string targetMinionId = null, bool targetIsHero = false)
        {
            if (hp == null) return;
            switch (hp.type)
            {
                case "armor":
                case "buff":
                    playerHeroView?.FlashGlow(SaberPreset.SpellBuff);
                    if (hp.type == "armor") SpawnVfx(heroPowerArmorVfx, playerHeroView?.VfxAnchor);
                    if (hp.type == "buff")
                        foreach (Transform c in playerBoardZone)
                            c.GetComponent<MinionView>()?.FlashGlow(SaberPreset.SpellBuff);
                    break;
                case "heal":
                    playerHeroView?.FlashGlow(SaberPreset.SpellRegen);
                    playerHeroView?.ShowHeal(hp.value);   // heal badge (eksikti — kural: stat badge'siz güncellenmez)
                    foreach (Transform c in playerBoardZone)
                        c.GetComponent<MinionView>()?.FlashGlow(SaberPreset.SpellRegen);
                    break;
                case "heal_hero":
                    // Nature hero power: hero'ya +N can. Heal büyüleri gibi: yeşil saber + tint + heal badge.
                    // FlashHeroPowerEffect tıklamada (UseHeroPower'dan ÖNCE) çalışır → badge önce, HP snapshot'la sonra.
                    playerHeroView?.FlashGlow(SaberPreset.SpellRegen);
                    playerHeroView?.ShowHeal(hp.value);
                    SpawnVfx(heroPowerHealVfx, playerHeroView?.VfxAnchor);
                    break;
                case "self_damage_draw":
                    // Inferno hero power: KENDİ hero'na N hasar + 1 kart çek. Damage badge KENDİ hero'nda
                    // (kural: stat badge'siz düşmez). Tıklamada gösterilir → badge önce, HP snapshot'la sonra.
                    playerHeroView?.ShowDamage(hp.value);
                    playerHeroView?.FlashGlow(SaberPreset.SpellDamage);
                    break;
                case "damage":
                    if (targetIsHero)
                    {
                        opponentHeroView?.ShowDamage(hp.value);
                        opponentHeroView?.FlashGlow(SaberPreset.SpellDamage);
                        SpawnVfx(heroPowerDamageVfx, opponentHeroView?.VfxAnchor);
                    }
                    else if (targetMinionId != null)
                        foreach (Transform c in opponentBoardZone)
                        { var mv = c.GetComponent<MinionView>(); if (mv?.MinionId == targetMinionId) { mv.ShowDamage(hp.value); mv.FlashGlow(SaberPreset.SpellDamage); break; } }
                    break;
                case "debuff":
                    foreach (Transform c in opponentBoardZone)
                        c.GetComponent<MinionView>()?.FlashGlow(SaberPreset.SpellDebuff);
                    break;
            }
        }

        void PlayHeroPowerSound(HeroPower hp)
        {
            if (audioSource == null || hp == null) return;
            AudioClip clip = hp.type switch
            {
                "armor"     => spellBuffClip,
                "heal"      => spellHealClip,
                "heal_hero" => spellHealClip,
                "damage"    => spellDamageClip,
                "summon"    => summonClip,
                "buff"      => spellBuffClip,
                "debuff"    => spellDebuffClip,
                _        => spellTacticClip,
            };
            if (clip != null) audioSource.PlayOneShot(clip);
        }

        void Update()
        {
            // volume BgMusicLoop içinde her şarkı başında set ediliyor

            // Güvenlik: gönderilen aksiyona snapshot gelmediyse (server sessiz-red) in-flight flag'ini zaman aşımıyla temizle → input takılmasın.
            GameManager.Instance?.ClearStaleActionInFlight();

            // Auto-end-turn sayacı çalışırken herhangi bir tıklama/dokunuş → KALICI iptal (re-arm yok; oyuncu bir şey yapmak istedi).
            if (_autoEndCo != null && Input.GetMouseButtonDown(0)) CancelAutoEndTurn();

#if UNITY_EDITOR
            // TEŞHİS (reconnect stuck-turn kök-sebep avı — SADECE editor, watchdog DEĞİL, hiçbir şeyi düzeltmez):
            // snapshot "benim aktif turum" diyor ama End Turn yapılamıyor → hangi flag asılı, saniyede bir dök.
            {
                var ds = GameManager.Instance?.CurrentSnapshot;
                bool shouldEnd = ds != null && ds.Status == "active" && ds.Active == "player" && !ds.IsMulliganPhase && !_gameOverPanelShown;
                bool oppIdle   = ds != null && ds.Status == "active" && ds.Active == "opponent" && !ds.IsMulliganPhase && !_gameOverPanelShown
                                 && _animQueue.Count == 0 && _animProcessor == null && !_attackAnimating;
                if (shouldEnd && !CanEndTurnNow())
                {
                    if (Time.unscaledTime - _lastLockDiagAt > 1f)
                    {
                        _lastLockDiagAt = Time.unscaledTime;
                        Debug.LogWarning($"[LockDiag] myTurn but cannot end → animLocked={_animLocked} turnLocked={_turnLocked} " +
                            $"actionInFlight={GameManager.Instance?.PlayerActionInFlight} attackAnim={_attackAnimating} " +
                            $"animQ={_animQueue.Count} proc={(_animProcessor != null)} running='{_runningAnimName}' " +
                            $"pendEnd={_pendingEndTurn} pendRefresh={(_pendingBoardRefreshSnap != null)} pendOppSnaps={_pendingOpponentTurnSnaps.Count} " +
                            $"snapTurn={ds.Turn} prevTurn={_prevTurn}");
                    }
                }
                else if (oppIdle)
                {
                    // rakip turunda idle takılı (turn geri gelmiyor?). Editor testinde iki tarafı da sen kontrol ettiğin için
                    // uzun idle = anormal. 4s throttle → normal "düşünme"yi de gösterir ama spam etmez.
                    if (Time.unscaledTime - _lastLockDiagAt > 4f)
                    {
                        _lastLockDiagAt = Time.unscaledTime;
                        Debug.LogWarning($"[LockDiag] opponent-turn idle → turnLocked={_turnLocked} actionInFlight={GameManager.Instance?.PlayerActionInFlight} " +
                            $"isOppAction={ds.IsOpponentAction} pendOppSnaps={_pendingOpponentTurnSnaps.Count} snapTurn={ds.Turn} prevTurn={_prevTurn}");
                    }
                }
                else _lastLockDiagAt = -1f;
            }
#endif

            // ── Ertelenmiş End Turn: animasyon sürerken basıldıysa, güvenli olunca (her şey idle + hâlâ AYNI turum) gönder ──
            if (_pendingEndTurn && !_gameOverPanelShown)
            {
                var s = GameManager.Instance?.CurrentSnapshot;
                if (s == null || s.Turn != _pendingEndTurnTurn || s.Active != "player" || s.Status != "active")
                {
                    // Tur değişti/bitti (ör. server timer force-end) → kuyruğa alınmış End Turn'ü İPTAL et (sonraki turu bitirmesin).
                    // Not: kendi turum sürerken animasyon beklerken buraya düşmez (Turn/Active aynı kalır).
                    if (s == null || s.Turn != _pendingEndTurnTurn) _pendingEndTurn = false;
                }
                else if (CanEndTurnNow())
                {
                    DoEndTurn();
                }
            }

            // ── Klavye kısayolları ──
            // Esc: seçili el kartı VEYA minyon varsa deselect (karta/başka karta tıklamaya ek).
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (!CardView.DeselectCurrent() && GameManager.Instance?.HasMinionSelection() == true)
                {
                    GameManager.Instance.ClearSelection();
                    UpdateGlows();
                }
            }
            // E: End Turn butonu AKTİF ise turu bitir (buton click'iyle aynı yol — aynı guard'lar).
            if (Input.GetKeyDown(KeyCode.E) && !_gameOverPanelShown
                && endTurnButton?.button != null && endTurnButton.button.interactable)
            {
                endTurnButton.button.onClick.Invoke();
            }
        }

        void StartBgMusic()
        {
            if (backgroundMusic == null || backgroundMusic.Length == 0) return;

            _bgSource = gameObject.AddComponent<AudioSource>();
            _bgSource.loop        = false;
            _bgSource.playOnAwake = false;

            // Tutorial: shuffle yok → her zaman 5. parça (index 4) loop'ta çalar.
            if (GameManager.TutorialMode)
            {
                var entry = backgroundMusic[Mathf.Clamp(4, 0, backgroundMusic.Length - 1)];
                if (entry.clip != null)
                {
                    _bgBaseVolume  = entry.volume;
                    ApplyBgMusicVolume();
                    _bgSource.loop = true;
                    _bgSource.clip = entry.clip;
                    _bgSource.Play();
                }
                return;
            }

            _bgShuffled = Shuffle(backgroundMusic);
            _bgIndex    = 0;
            _bgMusicCoroutine = StartCoroutine(BgMusicLoop());
        }

        IEnumerator BgMusicLoop()
        {
            while (true)
            {
                if (_bgIndex >= _bgShuffled.Length)
                {
                    _bgShuffled = Shuffle(backgroundMusic);
                    _bgIndex    = 0;
                }
                var entry = _bgShuffled[_bgIndex++];
                if (entry.clip == null) continue;
                _bgBaseVolume    = entry.volume;                 // base'i sakla → slider değişince ApplyBgMusicVolume kullanır
                ApplyBgMusicVolume();                            // base × MUSIC seviyesi (0 iken mute)
                _bgSource.clip   = entry.clip;
                _bgSource.Play();
                yield return new WaitForSeconds(entry.clip.length);
            }
        }

        BgMusicEntry[] Shuffle(BgMusicEntry[] src)
        {
            var arr = (BgMusicEntry[])src.Clone();
            for (int i = arr.Length - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                (arr[i], arr[j]) = (arr[j], arr[i]);
            }
            return arr;
        }

        IEnumerator CpuThinkDelay()
        {
            // Gecikme SADECE rakip CPU iken — insan-gibi düşünme süresi. CPU oyunları artık
            // network üzerinden gittiği için "IsActive" ile ayırt edilemez; rakip CPU mu diye
            // bakılır. PVP'de gerçek rakibin kendi temposu var → yapay gecikme YOK.
            bool isNetwork   = ForgeOfMagic.Network.NetworkGameManager.IsActive;
            bool cpuOpponent = !isNetwork || ForgeOfMagic.Network.NetworkGameManager.IsCpuOpponent;
            if (!cpuOpponent) yield break;
            float wait = cpuMinDelay + UnityEngine.Random.value * (cpuMaxDelay - cpuMinDelay);
            yield return new WaitForSeconds(wait);
        }

        IEnumerator DelayedShake(float delay, string rarity, RectTransform focus = null)
        {
            yield return new WaitForSeconds(delay);
            ShakeForRarity(rarity, focus);
        }

        // Sacrifice sesi — player kendi feda edince (SacrificeButtonView) VEYA opponent feda edince (Refresh, aşağıda) çalınır.
        public void PlaySacrificeSound()
        {
            if (audioSource != null && sacrificeClip != null) audioSource.PlayOneShot(sacrificeClip);
        }

        void PlayCardPlaceSound(CardData card, bool shake = true, RectTransform focus = null)
        {
            if (card == null) return;
            bool isEpic = card.rarity == "legendary" || card.rarity == "mythic";
            var clip = isEpic ? cardPlayEpicClip : cardPlayNormalClip;
            if (audioSource != null && clip != null) audioSource.PlayOneShot(clip);
            if (isEpic && shake) StartCoroutine(DelayedShake(0.3f, card.rarity, focus));
        }

        // Epic (legendary/mythic) kart sahaya inince ekranı anında salla (gecikmesiz).
        // Rakip/CPU animasyon kuyruğunda gecikmeli shake güvenilir tetiklenmediği için kullanılır.
        void ShakeIfEpic(CardData card) => ShakeIfEpicRarity(card?.rarity);

        // Rarity string'ine göre epik shake — shadow minyonda kart gizli ama event rarity gönderir.
        void ShakeIfEpicRarity(string rarity, RectTransform focus = null) => ShakeForRarity(rarity, focus);

        // Rarity → shake şiddeti (TEK yer). Legendary = epik; Mythic = 1.8× şiddet (daha kuvvetli).
        void ShakeForRarity(string rarity, RectTransform focus = null)
        {
            if (rarity == "mythic")
            {
                ForgeOfMagic.Effects.CameraShake.Instance?.ShakeMythic();
                ForgeOfMagic.Effects.PowerUpVignette.Instance?.Play(focus);   // mythic: shake + oynanan unit'e oturan altın power-up vignette
            }
            else if (rarity == "legendary") ForgeOfMagic.Effects.CameraShake.Instance?.ShakeEpic();
        }

        void PlayCardSpecificSound(CardData card)
        {
            if (card == null || string.IsNullOrEmpty(card.play_sound) || audioSource == null) return;
            var cardClip = Resources.Load<AudioClip>($"Sounds/Cards/{card.play_sound}");
            if (cardClip == null) return;

            // Legendary/mythic'te güçlü "yere koyma" sesi (cardPlayEpicClip) çalıyor; unit sesi onu bastırmasın diye
            // 1 sn geciktir. Diğer rarity'ler anında çalar (etkilenmez).
            bool isEpic = card.rarity == "legendary" || card.rarity == "mythic";
            if (isEpic) StartCoroutine(PlayClipDelayed(cardClip, 1f));
            else        audioSource.PlayOneShot(cardClip);
        }

        IEnumerator PlayClipDelayed(AudioClip clip, float delay)
        {
            yield return new WaitForSeconds(delay);
            if (audioSource != null) audioSource.PlayOneShot(clip);
        }

        // Tur süresi dolunca timer'ın OnTimeout event'i çağırır. Gong'u KALICI audioSource'tan
        // çalıyoruz; timer objesi HideTimer ile kapansa bile ses kesilmez.
        void PlayTurnTimeoutGong()
        {
            // Oyun bittiyse (victory/defeat) gong çalma — bu turn-timeout değil, oyun sonu.
            // Öldürücü vuruşta turn "otomatik" bittiği için NotifyTurnEnded gong'u tetikliyordu;
            // o casede victory fanfarı çalmalı, gong değil. Normal timeout'ta (oyun active) çalar.
            if (GameManager.Instance?.CurrentSnapshot?.Status == "finished") return;
            if (audioSource != null && turnTimer != null && turnTimer.finishClip != null)
                audioSource.PlayOneShot(turnTimer.finishClip);
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")]
        private static extern void DownloadTextFile(string filename, string content);
#endif

        static string MinionDump(ForgeOfMagic.Core.BoardMinion m)
        {
            if (m == null) return "null";
            string ab = (m.Card?.special_abilities != null && m.Card.special_abilities.Count > 0)
                ? string.Join(",", m.Card.special_abilities.ConvertAll(a => a.type)) : "-";
            string flags = (m.Taunt ? "T" : "") + (m.DivineShield ? "D" : "") + (m.Shadow ? "S" : "")
                         + (m.Frenzy ? "F" : "") + (m.IsFrozen ? "Z" : "");
            return $"[{m.InstanceId}] {m.Card?.name} {m.Attack}/{m.Health} {(flags == "" ? "-" : flags)} ab=[{ab}] atk#={m.AttacksThisTurn}";
        }

        // Debug: mevcut snapshot'ın TÜM state'ini (board stat'ları, hero HP, lifesteal, rakip event'leri)
        // + savaş logunu .txt indirir. WebGL'de download, editörde persistentDataPath + konsol.
        public void ExportBattleLog()
        {
            var snap = GameManager.Instance?.CurrentSnapshot;
            string playerName = !string.IsNullOrEmpty(ForgeOfMagic.Network.NetworkGameManager.PlayerDisplayName)
                ? ForgeOfMagic.Network.NetworkGameManager.PlayerDisplayName : "Player";
            string oppName = ForgeOfMagic.Network.NetworkGameManager.OpponentDisplayName;

            var sb = new System.Text.StringBuilder();
            sb.Append("# Debug Snapshot — ").AppendLine(System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            if (snap == null) { sb.AppendLine("(snapshot yok)"); }
            else
            {
                sb.Append("# ").Append(playerName).Append(" vs ").Append(oppName)
                  .Append("   turn=").Append(snap.Turn).Append("  status=").Append(snap.Status)
                  .Append("  active=").AppendLine(snap.Active);
                sb.Append("# AttackerLifestealHeal=").Append(snap.AttackerLifestealHeal)
                  .Append("  IsOpponentAction=").AppendLine(snap.IsOpponentAction.ToString());
                if (snap.Player != null)
                    sb.Append("# PLAYER hero HP=").Append(snap.Player.Health).Append("/armor ").Append(snap.Player.Armor)
                      .Append("  mana ").Append(snap.Player.Mana).Append("/").Append(snap.Player.MaxMana)
                      .Append("  deck=").Append(snap.Player.DeckCount).AppendLine();
                if (snap.Opponent != null)
                    sb.Append("# OPP    hero HP=").Append(snap.Opponent.Health).Append("/armor ").Append(snap.Opponent.Armor)
                      .Append("  deck=").Append(snap.Opponent.DeckCount).Append("  hand=").Append(snap.Opponent.HandCount).AppendLine();

                sb.AppendLine("# --- PLAYER board ---");
                if (snap.Player?.Board != null) foreach (var m in snap.Player.Board) sb.Append("  ").AppendLine(MinionDump(m));
                sb.AppendLine("# --- OPPONENT board ---");
                if (snap.Opponent?.Board != null) foreach (var m in snap.Opponent.Board) sb.Append("  ").AppendLine(MinionDump(m));

                sb.AppendLine("# --- OpponentEvents (bu snapshot) ---");
                if (snap.OpponentEvents != null && snap.OpponentEvents.Count > 0)
                    foreach (var e in snap.OpponentEvents)
                    {
                        if (e.EventType == "attack")
                            sb.Append("  attack: attacker=").Append(e.AttackerInstanceId).Append(" target=").Append(e.TargetId)
                              .Append(" lifesteal=").Append(e.LifestealHeal).Append(" atkHpAfter=").Append(e.AttackerHealthAfter)
                              .Append(" tgtHpAfter=").Append(e.TargetHealthAfter).AppendLine();
                        else if (e.EventType == "minion")
                            sb.Append("  minion: ").Append(e.Name).Append(" rarity=").Append(e.Rarity).Append(" direct=").AppendLine(e.IsDirectSummon.ToString());
                        else if (e.EventType == "spell")
                            sb.Append("  spell: ").Append(e.Name).Append(" target=").AppendLine(e.SpellTargetId);
                        else
                            sb.Append("  ").Append(e.EventType).Append(": ").AppendLine(e.Name);
                    }
                else sb.AppendLine("  (yok)");

                sb.AppendLine("# --- narrative log (son 12) ---");
                if (snap.Log != null && snap.Log.Count > 0) foreach (var line in snap.Log) sb.AppendLine(line);
                else sb.AppendLine("(bos)");
            }

            // BOARD MUTASYON AUDIT TRAIL — her create/destroy/refresh, faz bağlamı + frame + board id'leri.
            // Bir minyonun (örn. bf675bbe) hangi satırda board'dan düştüğü buradan görülür.
            // Format:  HH:mm:ss.fff f<frame> [faz/ctx] <olay> | OPP[id,id,...] PLR[id,id,...]   (! = inactive)
            sb.AppendLine();
            sb.AppendLine("# ====== BOARD MUTATION AUDIT TRAIL (eski→yeni) ======");
            if (_animDiag.Count > 0) foreach (var d in _animDiag) sb.AppendLine(d);
            else sb.AppendLine("(yok)");

            // Tüm oyunun ham snapshot geçmişi (server'ın gönderdiği her game_state, sırayla).
            // Ölüm/summon/dirge/lifesteal vb. her şeyi buradan izlenebilir.
            sb.AppendLine();
            sb.AppendLine("# ====== FULL SNAPSHOT HISTORY (raw JSON, eski→yeni) ======");
            sb.Append(ForgeOfMagic.Network.NetworkGameManager.GetSnapshotHistoryDump());

            string content  = sb.ToString();
            string filename = "battle-log-" + System.DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".txt";
#if UNITY_WEBGL && !UNITY_EDITOR
            DownloadTextFile(filename, content);
#else
            var path = System.IO.Path.Combine(Application.persistentDataPath, filename);
            System.IO.File.WriteAllText(path, content);
            Debug.Log("[BattleLog] " + path + "\n" + content);
#endif
        }

        void PlayGameOverSound()
        {
            if (_gameOverSoundPlayed || audioSource == null) return;
            var snap = GameManager.Instance?.CurrentSnapshot;
            if (snap?.Status != "finished") return;
            _gameOverSoundPlayed = true;
            if (_bgSource != null) _bgSource.Stop();
            if (_bgMusicCoroutine != null) { StopCoroutine(_bgMusicCoroutine); _bgMusicCoroutine = null; }
            var clip = snap.Winner == "player" ? victoryClip : defeatClip;
            if (clip != null) audioSource.PlayOneShot(clip);
            ShowGameOverPanel(snap.Winner == "player");
        }

        // Rakip oyunu terk etti (sayfayı kapattı) → bu oyuncu kazandı, "ayrıldı" bilgili victory.
        // Server'dan opponent_left mesajıyla tetiklenir (NetworkGameManager).
        public void ShowOpponentLeftVictory()
        {
            if (_gameOverPanelShown) return;
            if (_bgSource != null) _bgSource.Stop();
            _bgMusicCoroutine    = null;
            _gameOverSoundPlayed = true;
            if (audioSource != null && victoryClip != null) audioSource.PlayOneShot(victoryClip);
            StopAllCoroutines();      // devam eden animasyonları durdur (rakip yok)
            _animQueue.Clear();
            _animProcessor   = null;
            _attackAnimating = false;
            _pendingOpponentTurnSnaps.Clear();   // StopAll saldırı completion'ını öldürür → ertelenen step'leri sızdırma
            SetAnimLocked(false);
            ShowGameOverPanel(isVictory: true, opponentLeft: true);  // StopAll SONRASI panel coroutine'i başlar
        }

        // İnternet kopan oyuncuya gösterilir (NetworkGameManager.OnClose → beklenmeyen kopma). Bu oyuncu maçı kaybetti
        // (server rakibe galibiyet verdi) ama bağlantısı olmadığı için game_over alamaz → tek sinyal socket kapanması.
        // 12s (2 heartbeat) bağlantı sorunu — maç HÂLÂ ayakta (server 35s grace). Modal panel input'u bloklar; Reconnect
        // butonu NetworkGameManager.Reconnect'i çağırır (arka planda otomatik de denenir). 35s'de olmazsa ShowConnectionLost.
        public void ShowConnectionProblem()
        {
            if (_gameOverPanelShown) return;   // maç zaten bitti → gösterme
            if (connectionProblemText != null)
                connectionProblemText.text = ForgeOfMagic.Core.Loc.T("Connection problem") + "\n" +
                                             ForgeOfMagic.Core.Loc.T("Trying to reconnect...");
            if (connectionProblemPanel != null) connectionProblemPanel.SetActive(true);
        }

        public void HideConnectionProblem()
        {
            if (connectionProblemPanel != null) connectionProblemPanel.SetActive(false);
        }

        // Reconnect resync: kopup dönünce (scene YENİDEN YÜKLENMEZ) kopmada yarıda kalan animasyon/kuyruk/kilit state'i
        // TAKILI kalıp _animLocked/deferTurnStart üzerinden end-turn'ü ve kart oynamayı kilitliyordu. Bu, takılı state'i
        // TEMİZLER; sıradaki Refresh (reconnected snapshot) temiz/animasyonsuz render eder + tur-kilidini Active'e göre kurar.
        public void BeginReconnectResync()
        {
            StopAllCoroutines();
            // StopAllCoroutines bg müzik loop'unu da durdurdu → mid-game, müzik kesilmesin diye yeniden başlat.
            if (_bgSource != null && backgroundMusic != null && backgroundMusic.Length > 0)
                _bgMusicCoroutine = StartCoroutine(BgMusicLoop());
            _animQueue.Clear();
            _animProcessor             = null;
            _attackAnimating           = false;
            _pendingBoardRefreshSnap   = null;
            _pendingOpponentTurnSnaps.Clear();
            _pendingPlayAnimation      = false;
            _pendingSpellAnimation     = false;
            _pendingHeroPowerAnim      = false;
            _pendingSacrificeAnimation = false;
            _spellResultSnap           = null;
            SetAnimLocked(false);
            CancelAutoEndTurn();       // StopAllCoroutines sayacı öldürdü → ref/text'i temizle
            _reconnectResync = true;   // sıradaki Refresh: _prevTurn=snap.Turn → isNewTurn=false (draw/opp-anim tetikleme yok)
        }

        // Reconnect butonuna bağla → yeniden bağlanmayı elle tetikle (arka plan denemesi zaten sürüyor).
        public void OnReconnectClicked() => ForgeOfMagic.Network.NetworkGameManager.Instance?.Reconnect();

        // TUTORIAL: el kartının RectTransform'u (spotlight highlight için). ArrangeCards sibling index'i hand sırasına
        // ayarladığı için GetChild(index) = hand index'indeki kart. Sadece okuma; stabil durumda (animasyon dışı) doğru.
        public RectTransform GetHandCardRect(int index)
        {
            if (playerHandZone == null || index < 0 || index >= playerHandZone.childCount) return null;
            return playerHandZone.GetChild(index) as RectTransform;
        }

        public void ShowConnectionLost()
        {
            if (connectionProblemPanel != null) connectionProblemPanel.SetActive(false);   // varsa sorun panelini kapat
            if (_gameOverPanelShown) return;   // oyun zaten bitti (victory/defeat gösterildi) → tekrar gösterme
            _gameOverPanelShown = true;        // input kilitle + IsGameOver true (hover/end-turn kapanır, çift-popup önlenir)
            if (_bgSource != null) _bgSource.Stop();
            if (audioSource != null) audioSource.Stop();
            StopAllCoroutines();
            _animQueue.Clear();
            _animProcessor   = null;
            _attackAnimating = false;
            _pendingOpponentTurnSnaps.Clear();
            SetAnimLocked(false);
            endTurnButton?.SetInteractable(false);
            SetTurnLocked(true);
            turnTimer?.HideTimer();
            if (connectionLostText != null)
                connectionLostText.text = ForgeOfMagic.Core.Loc.T("Connection lost") + "\n" +
                                          ForgeOfMagic.Core.Loc.T("The match has been closed.");
            if (connectionLostPanel != null) connectionLostPanel.SetActive(true);
        }

        // Connection-lost panelin OK butonuna bağla → menüye dön (kayıp; ödül/lig mantığı yok).
        public void OnConnectionLostReturnToMenu() => LoadMainMenu();

        void ShowGameOverPanel(bool isVictory, bool opponentLeft = false)
        {
            if (_gameOverPanelShown) return;
            _gameOverPanelShown = true;
            // Hero video (atanmışsa): kazanan victory, kaybeden defeat oynatır — panel gelmeden hero'da görünür.
            playerHeroView?.PlayResult(isVictory);
            opponentHeroView?.PlayResult(!isVictory);
            // Oyun bitti → tüm oyun input'unu kilitle, end-turn'ü kapat, timer'ı gizle.
            // Bu aşamada sadece victory/defeat panelindeki return-to-menu düğmesi basılabilmeli.
            endTurnButton?.SetInteractable(false);
            SetTurnLocked(true);
            turnTimer?.HideTimer();
            StartCoroutine(ShowGameOverPanelDelayed(isVictory, opponentLeft));
        }

        IEnumerator ShowGameOverPanelDelayed(bool isVictory, bool opponentLeft)
        {
            yield return new WaitForSeconds(opponentLeft ? 0.6f : 2f);
            if (isVictory) { victoryPanel?.SetActive(true); defeatPanel?.SetActive(false); }
            else           { defeatPanel?.SetActive(true);  victoryPanel?.SetActive(false); }
            if (victoryOpponentLeftInfo != null) victoryOpponentLeftInfo.SetActive(isVictory && opponentLeft);
            ApplyRewardText();   // ödül geldiyse yaz; gelmediyse SetMatchReward sonra günceller (guest'te boş kalır)
        }

        // Sunucudan maç ödülü (score/gold delta + kazananın YENİ rank'i) gelince çağrılır (NetworkGameManager). Panel açıldıysa hemen yazar.
        public void SetMatchReward(int scoreDelta, int goldDelta, int newRank = 0)
        {
            _rewardReceived = true;
            _rewardScore = scoreDelta;
            _rewardGold  = goldDelta;
            _newRank     = newRank;
            if (_gameOverPanelShown) ApplyRewardText();
        }

        void ApplyRewardText()
        {
            // Guest'te (ödül gelmez) score/gold ikon+text container'ları gizle.
            if (victoryRewardGroup) victoryRewardGroup.SetActive(_rewardReceived);
            if (defeatRewardGroup)  defeatRewardGroup.SetActive(_rewardReceived);
            if (!_rewardReceived) return;

            string g = "+" + _rewardGold;
            // Victory HER ZAMAN +N; Defeat HER ZAMAN -N (rank_floor yüzünden gerçek düşüş 0 olsa bile "-0" gösterilir).
            // _rewardScore = server'ın yolladığı GERÇEK delta (defeat'te ≤ 0, floor-clamp'li).
            if (victoryScoreText) victoryScoreText.text = "+" + Mathf.Abs(_rewardScore);   // "+25"
            if (victoryGoldText)  victoryGoldText.text  = g;                               // "+5"
            if (defeatScoreText)  defeatScoreText.text  = "-" + Mathf.Abs(_rewardScore);   // "-8" / "-0" (floor-clamp'li)
        }

        public void OnGameOverReturnToMenu()
        {
            if (audioSource != null) audioSource.Stop();   // victory/defeat sesi hâlâ çalıyorsa kes (menü/lig paneline temiz geçiş)
            // LİG ATLAMA: kazanınca (score>0) yeni rank yeni 500-lig bandına geçtiyse → önce lig-atlama panelini göster
            // (market reveal efekti + ses + 5sn → OK → menü). "başardın" hissi. Guest/lig-atlamayoksa direkt menüye.
            int oldRank = _newRank - _rewardScore;
            bool leagueUp = _newRank > 0 && _rewardScore > 0 && (_newRank / 500) > (oldRank / 500);
            if (leagueUp && leaguePromotionView != null)
            {
                int newLeagueIndex = Mathf.Clamp(_newRank / 500, 0, 6);
                victoryPanel?.SetActive(false);   // lig paneli temiz açılsın
                leaguePromotionView.Play(newLeagueIndex, LoadMainMenu);   // OK'e basınca LoadMainMenu
                return;
            }
            LoadMainMenu();
        }

        void LoadMainMenu()
        {
            _gameOverSoundPlayed = false;
            _gameOverPanelShown  = false;
            victoryPanel?.SetActive(false);
            defeatPanel?.SetActive(false);
            victoryOpponentLeftInfo?.SetActive(false);
            // Bu sahnedeki tüm animasyon coroutine'lerini durdur
            StopAllCoroutines();
            _animQueue.Clear();
            _animProcessor = null;
            _pendingOpponentTurnSnaps.Clear();   // yeni maça bayat ertelenmiş rakip-turu step'leri sızmasın
            // Önceki maçın state'ini temizle — yeni GameScene'de bayat snapshot render edilmesin
            GameManager.Instance?.ResetState();
            ForgeOfMagic.Network.NetworkGameManager.Instance?.Disconnect();
            // Cache temizliği burada DEĞİL: board hâlâ ekranda → kartların görseli gözümüzün önünde silinirdi.
            // ImageLoader, MainMenuScene yüklenince (board unload olduktan sonra) kendi temizliyor.
            UnityEngine.SceneManagement.SceneManager.LoadScene("MainMenuScene");
        }

        void PlaySummonSound()
        {
            if (audioSource != null && summonClip != null)
                audioSource.PlayOneShot(summonClip);
        }

        void EnableEndTurnButton()
        {
            // Oyun bittiyse end-turn'ü AÇMA — bir coroutine sonu bu fonksiyonu çağırsa bile
            // (DrainAnimQueue/çekme animasyonu) düğme kapalı kalmalı. Sadece return-to-menu basılır.
            if (_gameOverPanelShown || GameManager.Instance?.CurrentSnapshot?.Status == "finished")
            {
                endTurnButton.SetInteractable(false);
                return;
            }
            endTurnButton.SetInteractable(true);
            // Timer'ı sadece yeni turda başlat — aynı turda aksiyonlar timerı sıfırlamasın
            var currentTurn = GameManager.Instance?.CurrentSnapshot?.Turn ?? -1;
            if (currentTurn != _timerStartedForTurn)
            {
                _timerStartedForTurn = currentTurn;
                if (GameManager.TutorialMode)
                {
                    // Tutorial: timer HİÇ çalışmaz → kullanıcı adımları okurken auto-turn devreye girmez.
                    turnTimer?.HideTimer();
                }
                else
                {
                    turnTimer?.StartTimer();
                    // Tüm tur-başı animasyonları bitti, oyuncu aksiyona hazır → server'a bildir.
                    // Server sayımı buradan tam 75s başlatır; animasyon süresi turdan düşmez.
                    if (ForgeOfMagic.Network.NetworkGameManager.IsActive)
                        ForgeOfMagic.Network.NetworkGameManager.Instance?.SendTurnReady(currentTurn);
                }
            }
        }

        // Server'dan gelen authoritative kalan süre. Kendi turumda sayacı senkronlar (eşik aşılınca düzeltir);
        // rakip turunda timer'ı görünür tutup SADECE rakibin kalan süresini ibreyle gösterir (gerisayım yok).
        public void SyncTurnTimer(float serverRemainingSeconds)
        {
            var snap = GameManager.Instance?.CurrentSnapshot;
            if (snap == null || snap.IsMulliganPhase || snap.Status != "active") return;
            if (snap.Active == "player")
                turnTimer?.SyncRemaining(serverRemainingSeconds);
            else
                turnTimer?.ShowOpponentTimer(serverRemainingSeconds);
        }

        IEnumerator PulseOverlay()
        {
            var overlaySaber = playerBoardGlowOverlay != null
                ? playerBoardGlowOverlay.GetComponent<SaberSimpleController>()
                : null;

            while (true)
            {
                float a = Mathf.Lerp(0.1f, 0.25f, (Mathf.Sin(Time.time * 3.5f) + 1f) * 0.5f);
                if (playerBoardGlowOverlay != null)
                {
                    var c = playerBoardGlowOverlay.color;
                    playerBoardGlowOverlay.color = new Color(c.r, c.g, c.b, a);
                }
                overlaySaber?.SetGlowAlpha(a * 3f);
                yield return null;
            }
        }

        public void UpdateGlows()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;

            bool minionAttacking         = gm.HasMinionSelection();
            bool hasHand                 = gm.HasHandSelection();
            var  selCard                 = gm.GetSelectedHandCard();
            bool handMinionReady         = hasHand && selCard?.CardType == CardType.Minion;
            bool handFriendlySpell       = hasHand && (selCard?.IsFriendlySpell          == true);
            bool handHitsEnemyHero       = hasHand && (selCard?.SpellHitsEnemyHero       == true);
            bool handHitsEnemyMinions    = hasHand && (selCard?.TargetsAllEnemyMinions   == true);   // AoE hasar VEYA AoE debuff → düşman minyonlar kırmızı
            bool handTargetsEnemyMinion  = hasHand && (selCard?.RequiresEnemyMinionTarget == true);

            // Player tarafını karart: minyon saldırı seçimi varsa
            if (playerSideDimOverlay != null)
            {
                if (_dimFade != null) StopCoroutine(_dimFade);
                _dimFade = StartCoroutine(FadeDim(minionAttacking ? 0.8f : 0f));
            }

            if (playerBoardDropZone != null)
                playerBoardDropZone.gameObject.SetActive(handMinionReady);

            if (playerBoardGlowOverlay != null)
            {
                playerBoardGlowOverlay.gameObject.SetActive(handMinionReady);
                var overlaySaber = playerBoardGlowOverlay.GetComponent<SaberSimpleController>();
                if (handMinionReady)
                {
                    if (overlaySaber != null)
                    {
                        overlaySaber.ApplyBoardOverlayPreset();
                        overlaySaber.SetActive(true);
                    }
                    if (_overlayPulse == null)
                        _overlayPulse = StartCoroutine(PulseOverlay());
                }
                else
                {
                    overlaySaber?.SetActive(false);
                    if (_overlayPulse != null) { StopCoroutine(_overlayPulse); _overlayPulse = null; }
                    var c = playerBoardGlowOverlay.color;
                    playerBoardGlowOverlay.color = new Color(c.r, c.g, c.b, 1f);
                }
            }

            bool isPlayerTurn = GameManager.Instance?.CurrentSnapshot?.Active == "player"
                             && !IsInputLocked
                             && (endTurnButton?.button?.interactable == true);

            // Player minionları: seçili → Electric, saldırabilir → Neon, friendly spell hedef → Neon, diğer → kapalı
            foreach (Transform child in playerBoardZone)
            {
                var view = child.GetComponent<MinionView>();
                if (view == null) continue;
                bool isSelected = gm.IsMinionSelected(view.MinionId);
                view.SetSelected(isSelected);
                if (isSelected)
                    view.SetGlowActive(true, SaberPreset.Electric);
                else if (handFriendlySpell)
                    view.SetGlowActive(true, SaberPreset.Neon);
                else if (isPlayerTurn && !minionAttacking && view.CanAttack)
                    view.SetGlowActive(true, SaberPreset.Neon);
                else
                    view.SetGlowActive(false, SaberPreset.Neon);
            }

            // Player hero: friendly spell seçiliyse yeşil tint + saber
            playerHeroView?.SetFriendlySpellTarget(handFriendlySpell);

            // Saldırılabilir opponent minyonları → Burning (minion saldırısı, AoE spell veya targeted debuff)
            var targetIds = minionAttacking ? gm.GetValidAttackTargetIds() : new List<string>();
            foreach (Transform child in opponentBoardZone)
            {
                var view = child.GetComponent<MinionView>();
                if (view == null) continue;
                bool isSpellTarget = (handHitsEnemyMinions || handTargetsEnemyMinion) && !view.IsOpponentShadow;
                bool isHeroPowerTarget = _heroPowerTargeting && !view.IsOpponentShadow;
                view.SetGlowActive(targetIds.Contains(view.MinionId) || isSpellTarget || isHeroPowerTarget, SaberPreset.Burning);
            }

            // Opponent hero → Burning (minion saldırısı, hero'ya çarpan spell veya hero power targeting)
            opponentHeroView?.SetGlowActive(
                (minionAttacking && targetIds.Contains("hero")) || handHitsEnemyHero || _heroPowerTargeting,
                SaberPreset.Burning);

            // Hero power button: sadece oyuncunun sırası ve yeterli mana varsa aktif
            playerHeroView?.SetHeroPowerInteractable(gm.CanUseHeroPower() && !IsInputLocked);

            // Hand cards: playable glow — hero power ile aynı koşul
            bool showPlayableGlow = !IsInputLocked && gm.CurrentSnapshot?.Active == "player";
            var  handSnap         = gm.CurrentSnapshot;
            bool anyPlayableCard  = false;
            foreach (Transform child in playerHandZone)
            {
                var cv    = child.GetComponent<CardView>();
                var saber = child.GetComponent<ForgeOfMagic.Board.SaberSimpleController>();
                if (cv == null || saber == null || cv.IsCurrentlySelected) continue;
                if (showPlayableGlow && handSnap != null && cv.CardManaCost <= handSnap.Player.Mana)
                {
                    saber.ApplyCardPlayablePreset();
                    saber.SetActive(true);
                    anyPlayableCard = true;
                }
                else
                {
                    saber.SetActive(false);
                }
            }

            // End turn saber: player sırası, oynayacak kart yok, saldıracak minyon yok, hero power kullanılamıyor
            bool anyAttackableMinion = false;
            foreach (Transform child in playerBoardZone)
            {
                var view = child.GetComponent<MinionView>();
                if (view != null && view.CanAttack) { anyAttackableMinion = true; break; }
            }
            bool canUseHeroPower   = isPlayerTurn && (GameManager.Instance?.CanUseHeroPower() == true);
            bool nothingLeftToPlay = isPlayerTurn && !anyPlayableCard && !anyAttackableMinion && !canUseHeroPower;
            endTurnButton?.UpdateSaber(nothingLeftToPlay);

            // ── Auto End Turn (idle sayacı) ──
            _nothingLeftToPlay = nothingLeftToPlay;
            var autoSnap = GameManager.Instance?.CurrentSnapshot;
            int autoTurn = autoSnap?.Turn ?? -1;
            bool autoPlayerTurn = autoSnap?.Active == "player" && autoSnap?.Status == "active";
            // Yeni tur → hamle/arm bayraklarını sıfırla (tekrar kurulabilir). Rakip turu / tur değişimi → çalışan sayacı iptal.
            if (autoTurn != _autoEndTurn) { _autoEndTurn = autoTurn; _movedThisTurn = false; _autoEndArmed = false; CancelAutoEndTurn(); }
            else if (!autoPlayerTurn) CancelAutoEndTurn();
            // Kur: hamle yapıldı + hamle kalmadı + henüz kurulmadı → tek-seferlik geri sayım.
            // Ayar kapalıysa (varsayılan) hiç kurulmaz: oyuncu turu elle bitirir, geri sayım/oto-geçiş yok.
            // Tutorial'da KURMA: turu kullanıcı elle bitirir (senaryo adımı), idle sayaç araya girmemeli.
            if (GameplaySettings.AutoEndTurn && nothingLeftToPlay && _movedThisTurn && !_autoEndArmed && !_gameOverPanelShown && !GameManager.TutorialMode)
            {
                _autoEndArmed = true;
                _autoEndCo = StartCoroutine(AutoEndTurnCountdown());
            }
        }

        // Board'a herhangi bir dokunuş sayacı KALICI iptal eder (bu turn re-arm yok). Update'ten çağrılır.
        void CancelAutoEndTurn()
        {
            if (_autoEndCo != null) { StopCoroutine(_autoEndCo); _autoEndCo = null; }
            if (autoEndCountdownText != null) autoEndCountdownText.gameObject.SetActive(false);
        }

        // 3→2→1→0, her adımda tick + scale-punch; 0'da otomatik end turn. Cancel Update'te tap ile.
        IEnumerator AutoEndTurnCountdown()
        {
            yield return new WaitForSeconds(0.4f);   // saber blink'ten (0.2sn) sonra sayaç başlasın (stagger)
            for (int n = 3; n >= 0; n--)
            {
                if (!_nothingLeftToPlay || _gameOverPanelShown
                    || GameManager.Instance?.CurrentSnapshot?.Active != "player")
                { CancelAutoEndTurn(); yield break; }

                if (autoEndCountdownText != null)
                {
                    autoEndCountdownText.gameObject.SetActive(true);
                    autoEndCountdownText.text = n.ToString();
                    StartCoroutine(PunchScale(autoEndCountdownText.transform));
                }
                if (audioSource != null && autoEndTickClip != null) audioSource.PlayOneShot(autoEndTickClip);

                if (n == 0) break;
                yield return new WaitForSeconds(1f);
            }

            yield return new WaitForSeconds(0.15f);   // "0" görünsün
            if (autoEndCountdownText != null) autoEndCountdownText.gameObject.SetActive(false);
            _autoEndCo = null;

            // Otomatik end turn — buton tıklamasıyla AYNI güvenli yol.
            if (CanEndTurnNow()) DoEndTurn();
            else { _pendingEndTurn = true; _pendingEndTurnTurn = GameManager.Instance?.CurrentSnapshot?.Turn ?? -1; }
        }

        // Sayı "bam" ile belirsin: 2×'ten 1×'e hızlı scale-down.
        IEnumerator PunchScale(Transform t)
        {
            if (t == null) yield break;
            float e = 0f;
            while (e < 0.22f)
            {
                float k = Mathf.Lerp(2f, 1f, e / 0.22f);
                t.localScale = new Vector3(k, k, 1f);
                e += Time.deltaTime;
                yield return null;
            }
            t.localScale = Vector3.one;
        }

        // ── Refresh ──────────────────────────────────────

        void ShowMulliganPanel(GameSnapshot snap)
        {
            if (mulliganPanel == null) return;
            mulliganPanel.SetActive(true);
            SetFullScreenDim(0.8f);
            if (_mulliganPanelReady) return;
            _mulliganPanelReady = true;
            // Mulligan countdown göster
            if (turnTimer != null) { turnTimer.totalTime = 30f; turnTimer.gameObject.SetActive(true); turnTimer.StartTimer(); }
            _mulliganSelected.Clear();
            _mulliganCards.Clear();

            if (mulliganTitleText != null) mulliganTitleText.text = ForgeOfMagic.Core.Loc.T("Keep or Replace Cards");

            if (mulliganCardZone != null)
            {
                foreach (Transform ch in mulliganCardZone) Destroy(ch.gameObject);
                float baseW = handLayout != null ? handLayout.cardWidth  : 120f;
                float baseH = handLayout != null ? handLayout.cardHeight : 160f;
                const float Scale = 1.8f;

                for (int i = 0; i < snap.Player.Hand.Count; i++)
                {
                    int idx = i;
                    var go  = Instantiate(cardPrefab, mulliganCardZone);

                    // HorizontalLayoutGroup'un spacing'i doğru hesaplaması için
                    var le = go.AddComponent<LayoutElement>();
                    le.preferredWidth  = baseW * Scale;
                    le.preferredHeight = baseH * Scale;

                    var cv = go.GetComponent<CardView>();
                    cv?.Setup(snap.Player.Hand[i], i);
                    // Setup içindeki AnimateScale(Vector3.one) coroutine'ini iptal edip scale'i uygula
                    cv?.SetScaleImmediate(Scale);
                    cv?.cardButton?.onClick.RemoveAllListeners();

                    // X işareti container — siyah arka plan yok, sadece metin
                    var crossContainer = new GameObject("CrossContainer");
                    crossContainer.transform.SetParent(go.transform, false);
                    var ccRT = crossContainer.AddComponent<RectTransform>();
                    ccRT.anchorMin = Vector2.zero;
                    ccRT.anchorMax = Vector2.one;
                    ccRT.offsetMin = Vector2.zero;
                    ccRT.offsetMax = Vector2.zero;

                    var shadowGO = new GameObject("CrossShadow");
                    shadowGO.transform.SetParent(crossContainer.transform, false);
                    shadowGO.transform.SetSiblingIndex(0);
                    var shadowRT = shadowGO.AddComponent<RectTransform>();
                    shadowRT.anchorMin = Vector2.zero;
                    shadowRT.anchorMax = Vector2.one;
                    shadowRT.offsetMin = new Vector2(10f, -10f);
                    shadowRT.offsetMax = new Vector2(10f, -10f);
                    var shadowTMP = shadowGO.AddComponent<TextMeshProUGUI>();
                    shadowTMP.text      = "X";
                    shadowTMP.fontSize  = baseH * 0.45f * 1.25f * 1.25f;
                    shadowTMP.fontStyle = FontStyles.Bold;
                    shadowTMP.alignment = TextAlignmentOptions.Center;
                    shadowTMP.color     = new Color(0f, 0f, 0f, 0.78f);

                    var crossGO = new GameObject("CrossText");
                    crossGO.transform.SetParent(crossContainer.transform, false);
                    var crossRT = crossGO.AddComponent<RectTransform>();
                    crossRT.anchorMin = Vector2.zero;
                    crossRT.anchorMax = Vector2.one;
                    crossRT.offsetMin = Vector2.zero;
                    crossRT.offsetMax = Vector2.zero;
                    var crossTMP = crossGO.AddComponent<TextMeshProUGUI>();
                    crossTMP.text      = "X";
                    crossTMP.fontSize  = baseH * 0.45f * 1.25f * 1.25f;
                    crossTMP.fontStyle = FontStyles.Bold;
                    crossTMP.alignment = TextAlignmentOptions.Center;
                    crossTMP.color     = new Color(1f, 0.22f, 0.22f, 1f);

                    crossContainer.SetActive(false);

                    var saber = go.GetComponent<SaberSimpleController>();
                    if (saber != null) { saber.ApplyCardPlayablePreset(); saber.SetActive(true); }
                    _mulliganCards.Add((go, crossContainer, cv?.artImage, saber));

                    var btn = cv?.cardButton ?? go.GetComponent<Button>();
                    btn?.onClick.AddListener(() => ToggleMulliganCard(idx));
                }
            }

            if (mulliganConfirmButton != null)
            {
                mulliganConfirmButton.onClick.RemoveAllListeners();
                mulliganConfirmButton.onClick.AddListener(ConfirmMulligan);
            }
        }

        static readonly Color MulliganTint   = new Color(0.4f, 0.4f, 0.4f, 1f);
        static readonly Color MulliganNormal = Color.white;

        void ToggleMulliganCard(int idx)
        {
            if (idx < 0 || idx >= _mulliganCards.Count) return;
            bool selecting = !_mulliganSelected.Contains(idx);
            if (selecting) _mulliganSelected.Add(idx); else _mulliganSelected.Remove(idx);

            if (audioSource != null && cardSelectClip != null)
                audioSource.PlayOneShot(cardSelectClip);

            var (go, cross, artImage, saber) = _mulliganCards[idx];
            Color tint = selecting ? MulliganTint : MulliganNormal;
            if (artImage != null) artImage.color = tint;
            cross?.SetActive(selecting);
            saber?.SetActive(!selecting);
        }

        void ConfirmMulligan()
        {
            if (mulliganConfirmButton != null) mulliganConfirmButton.gameObject.SetActive(false);
            GameManager.Instance.SubmitMulligan(new List<int>(_mulliganSelected));
        }

        void HideMulliganPanel()
        {
            if (mulliganPanel != null) mulliganPanel.SetActive(false);
            SetFullScreenDim(0f);
            // Timer temizliğini SADECE mulligan'dan çıkarken bir kez yap. HideMulliganPanel
            // her Refresh'te çağrıldığı için, burada koşulsuz HideTimer çağırmak tur timer'ını
            // her aksiyonda gizlerdi (timer "kayboluyor" bug'ı). Tur timer'ının görünürlüğü
            // aşağıdaki isPlayerTurn / EnableEndTurnButton mantığıyla yönetilir.
            if (_wasInMulligan)
            {
                _wasInMulligan = false;
                // Mulligan timer'ını (30s) kapat ve tur timer'ına (75s) döndür
                if (turnTimer != null) { turnTimer.totalTime = 75f; turnTimer.HideTimer(); }
            }
        }

        // Server mulligan_timeout mesajında çağrılır — panel zorla kapanır
        public void ForceConfirmMulligan()
        {
            HideMulliganPanel();
            if (!ForgeOfMagic.Network.NetworkGameManager.IsActive)
                GameManager.Instance?.SubmitMulligan(new System.Collections.Generic.List<int>(_mulliganSelected));
        }

        // Rakip seçim yapana kadar bekleme durumu
        public void ShowMulliganWaiting()
        {
            // Confirm butonu ve kart seçimi kapat
            if (mulliganConfirmButton != null) mulliganConfirmButton.interactable = false;
            foreach (var (go, cross, art, saber) in _mulliganCards)
            {
                var btn = go?.GetComponent<UnityEngine.UI.Button>();
                if (btn != null) btn.interactable = false;
            }
            // Başlık metnini güncelle
            if (mulliganTitleText != null) mulliganTitleText.text = ForgeOfMagic.Core.Loc.T("Waiting for opponent...");
        }

        void Refresh(GameSnapshot snap)
        {
            if (snap == null) return;

            // Reconnect resync: bu snapshot'ı "yeni tur" sayma → draw/opponent-turn animasyonu enqueue etme (state zaten güncel).
            // isNewTurn=false olur; tur-kilidi/end-turn aşağıda Active'e göre kurulur (BeginReconnectResync kilitleri açtı).
            if (_reconnectResync) { _reconnectResync = false; _prevTurn = snap.Turn; }

            UpdateDeckPileBacks(snap);   // deste-yığını arkalarını ırk-bazlı tut (statik scene sprite'ını ez)

            SetMutCtx($"Refresh(turn={snap.Turn} active={snap.Active} oppAct={snap.IsOpponentAction} oppEv={(snap.OpponentEvents?.Count ?? 0)} oppBoard=[{Ids(snap.Opponent?.Board)}])");

            // PVP modunda hero adı yerine oyuncu username'i göster
            // Player adı: network'te server'dan gelen PlayerDisplayName (authoritative) öncelikli.
            // PlayerSession.Username bazen null/boş gelip oyun boyunca hero sınıf adına düşürüyordu.
            string playerName   = ForgeOfMagic.Network.NetworkGameManager.IsActive
                ? (!string.IsNullOrEmpty(ForgeOfMagic.Network.NetworkGameManager.PlayerDisplayName)
                    ? ForgeOfMagic.Network.NetworkGameManager.PlayerDisplayName
                    : (ForgeOfMagic.Core.PlayerSession.Instance?.Username ?? snap.Player.Hero?.name))
                : ForgeOfMagic.Core.Loc.T(TutorialPlayerNameOr(snap.Player.Hero?.name));
            string opponentName = ForgeOfMagic.Network.NetworkGameManager.IsActive
                ? ForgeOfMagic.Network.NetworkGameManager.OpponentDisplayName
                : ForgeOfMagic.Core.Loc.T(snap.Opponent.Hero?.name);

            // Rakip animasyonu oynayacaksa (ya da kuyrukta animasyon varsa) player hero HP'sini
            // anında uygulama — animasyon PlayerHealthBeforeOpponentTurn'den başlatıp sürükler.
            // Böylece "önce stat sonra animasyon" yerine doğru sıra korunur.
            bool willHaveOppAnim = snap.OpponentEvents != null && snap.OpponentEvents.Count > 0
                                   && ((_prevTurn >= 0 && snap.Turn > _prevTurn) || snap.IsOpponentAction);
            bool animBusy        = _animQueue.Count > 0 || _animProcessor != null || _attackAnimating;
            bool deferPlayerHp   = willHaveOppAnim || animBusy;

            if (!deferPlayerHp)
                playerHeroView?.Refresh(snap.Player.Hero, snap.Player.Health, snap.Player.Armor, playerName);

            // Rakip hero HP tek-sahipliği. İki değişim kaynağı var, her biri KENDİ aksiyonunun animasyonuna ait:
            //   (a) OYUNCU rakibe saldırır (oyuncunun turu)  → hasar; Refresh anında uygular (saldırı badge'iyle senkron).
            //   (b) RAKİP kendini iyileştirir (rakibin turu)  → heal; sahibi rakibin animasyonu → Refresh UYGULAMAZ,
            //       yoksa heal tur başında zıplardı. Heal animasyon bloğu (hero-power/warcry) doğru anda yükseltir.
            // Böylece "önce hamle → badge → stat" korunur; ne hasar kaçar (regresyon yok) ne heal zıplar.
            // Rakip KENDİ aksiyonunu oynuyor (willHaveOppAnim/isOppAct) VEYA rakip-turu animasyon KUYRUĞU hâlâ işleniyor
            // (_animQueue/_animProcessor). Kuyruk şart: heal, turdan SONRAKİ player snapshot'ında hâlâ kuyrukta olabilir →
            // o snapshot HP'yi erken uygulamasın. Senin saldırın (_attackAnimating) HARİÇ → rakip hasarı anında görünür.
            bool oppQueueBusy = _animQueue.Count > 0 || _animProcessor != null;
            // _pendingSpellAnimation: OYUNCU büyüsü animasyonu (CastPlayerSpell) çalışıyor → opponent hero HP'yi BURADA
            // uygulama; badge SONRASI CastPlayerSpell sahiplenir (player hero gibi). Yoksa hasar/AoE büyüsü (ör. Goblin
            // Ambush: all_enemies_and_hero) rakip hero'ya vurunca HP ana Refresh'e kalıp stale/base'de ("12'ye zıplama")
            // sonraki snapshot'a kadar takılıyordu — board'lar reapply ediliyordu ama rakip hero edilmiyordu (asimetri).
            // _attackAnimating: OYUNCU saldırısı sürüyor → opponent hero HP/armor'ı BURADA uygulama. Saldırı coroutine'i
            // taze atkSnap ile tek-sahip olarak günceller (badge→stat). Yoksa saldırı sırasında ana Refresh araya girip
            // stale/base armor render edip flicker yapıyordu (ör. lethal vuruşta armor bir an 3'e dönüp 0'a iniyordu).
            bool deferOppHp = willHaveOppAnim || snap.IsOpponentAction || oppQueueBusy || _pendingSpellAnimation || _attackAnimating;
            if (!deferOppHp)
                opponentHeroView?.Refresh(snap.Opponent.Hero, snap.Opponent.Health, snap.Opponent.Armor, opponentName);

            if (snap.IsMulliganPhase)
            {
                _wasInMulligan = true;
                ShowMulliganPanel(snap);
                return;
            }

            HideMulliganPanel();

            // Hero power setup — her refresh'te çağrılır; null hero_power için method içi guard var
            playerHeroView?.SetupHeroPower(snap.Player.Hero?.hero_power, interactable: false);
            opponentHeroView?.SetupHeroPower(snap.Opponent.Hero?.hero_power, interactable: false);

            if (playerDeckCountText)   playerDeckCountText.text   = snap.Player.DeckCount.ToString();
            if (opponentDeckCountText) opponentDeckCountText.text = snap.Opponent.DeckCount.ToString();

            // CPU'da server rakip-timer'ı yollamaz → yerel sayaç; PvP'de server süresini yollar.
            bool cpuOpponent = !ForgeOfMagic.Network.NetworkGameManager.IsActive
                               || ForgeOfMagic.Network.NetworkGameManager.IsCpuOpponent;
            bool isPlayerTurn = snap.Status == "active" && snap.Active == "player";
            SetTurnLocked(!isPlayerTurn);
            if (!isPlayerTurn)
            {
                endTurnButton.SetInteractable(false);
                turnTimer?.NotifyTurnEnded();  // benim turum timeout ile bittiyse gong; rakip göstergesi açıksa dokunmaz
                // Rakip turunda saat görünür kalsın. CPU → yerel sayaçla iner; PvP → ilk server mesajına
                // kadar donuk, sonra gerçek süreyle iner. Benim turum başlayınca StartTimer temizler.
                if (snap.Status == "active") turnTimer?.ShowOpponentTurnClock(cpuOpponent);
            }
            else if (!cpuOpponent && _timerStartedForTurn != snap.Turn)
            {
                // PvP, benim turum başladı ama tur-başı (kart dağıtma) animasyonları oynuyor; StartTimer
                // "ready"de henüz çalışmadı. Sayaç GİZLENMESİN — ibreyi dolu konumda dondur (görünür kalsın),
                // rakip turundan gelen ibre böylece durur. StartTimer gerçek gerisayımı devralır → timer hiç
                // kaybolmaz. StartTimer çalıştıktan (_timerStartedForTurn==snap.Turn) sonra DOKUNMA. CPU'da bu
                // dalı atla (Active=player replay quirk → yerel sayaç kendi akışında kalsın).
                turnTimer?.ShowMyTurnPending();
            }

            int  playerHandCount   = snap.Player.Hand?.Count ?? 0;
            int  opponentHandCount = snap.Opponent.HandCount;
            // Player: el doluyken (10 kart) çekilen kart yanar — deste azalır ama el büyümez;
            // o yüzden TUR-BAŞI çekmede el gerçekten büyüdüyse oynar (yanma güvenliği).
            // ANCAK MID-TURN (büyü/effect ile çekme, ör. "Lay on Hands": heal + draw): büyü elden çıkar
            // (-1) + kart çekilir (+1) = el NET-SIFIR → playerHandGrew=false olur ama kart ele GİRDİ
            // (oynanan kart slot açtı). Mid-turn'de deste azalmasını sinyal al → çekme animasyonu oynasın.
            bool playerHandGrew    = _prevPlayerHandCount   >= 0 && playerHandCount   > _prevPlayerHandCount;
            bool isNewTurnDraw     = (_prevTurn >= 0 && snap.Turn > _prevTurn) || snap.IsOpponentAction;
            bool playerCardDrawn   = _prevPlayerDeckCount   > 0 && snap.Player.DeckCount   < _prevPlayerDeckCount
                                     && (playerHandGrew || !isNewTurnDraw);
            // Opponent (CPU): tur birleşik snapshot'ta gelir — CPU önce ÇEKER (+1) sonra OYNAR (-1).
            // El artışına bakmak yanlıştı: çekilen==oynanan olunca (1 çek, 1 oyna) net el değişimi 0,
            // opponentHandGrew=false → çekme animasyonu atlanıyordu. O yüzden deste azalmasına bakarız.
            // ANCAK: el DOLU (max 10) iken tur-başı çekilen kart YANAR (ele girmez) → animasyon
            // oynamamalı. Çekme tur-başında, OYNAMALARDAN ÖNCE olur → o anki el = bir önceki
            // snapshot'taki el (_prevOpponentHandCount). 10 ise yandı, <10 ise ele girdi.
            // (Çek+oyna net-sıfır durumunda _prevOpponentHandCount <10'dur → orijinal CPU fix'i çalışır.)
            const int MaxHand = 10;
            bool opponentCardDrawn = _prevOpponentDeckCount > 0 && snap.Opponent.DeckCount < _prevOpponentDeckCount
                                     && _prevOpponentHandCount >= 0 && _prevOpponentHandCount < MaxHand;
            // snap.Turn değişmişse veya PVP'de rakip aksiyonu varsa animasyon oynat
            bool isNewTurn         = (_prevTurn >= 0 && snap.Turn > _prevTurn) || snap.IsOpponentAction;
            int  prevBoardCount    = _prevOpponentBoardCount >= 0 ? _prevOpponentBoardCount : 0;
            // Çekilen kart sayısı = desteden eksilen kadar (deck pile'dan uçacak kart sayısı).
            // El artışını kullanmak yanlış olurdu: "2 kart çek" büyüsü oynanınca büyü elden çıkar
            // (-1) + 2 çekilir (+2) = net +1 → 1 sayılır, 2. kart animasyonsuz kalırdı. Deste -2
            // olduğu için deste farkı doğru şekilde 2 verir. (_prevPlayerDeckCount henüz güncellenmedi.)
            int  drawCount         = playerCardDrawn ? Mathf.Max(1, _prevPlayerDeckCount - snap.Player.DeckCount) : 1;

            _prevPlayerDeckCount    = snap.Player.DeckCount;
            _prevOpponentDeckCount  = snap.Opponent.DeckCount;
            _prevPlayerHandCount    = playerHandCount;
            _prevOpponentHandCount  = opponentHandCount;
            _prevOpponentBoardCount = snap.Opponent.Board.Count;
            _prevTurn               = snap.Turn;

            bool canAnimatePlayer = playerCardDrawn && playerDeckPileRect != null && PlayerCardBack() != null && handLayout != null;

            // Sadece yeni tur snapshot'larında OpponentEvents'i işle
            var minionEvents = (isNewTurn && snap.OpponentEvents != null)
                ? snap.OpponentEvents.FindAll(e => e.EventType == "minion")
                : new List<OpponentEvent>();
            var spellEvents = (isNewTurn && snap.OpponentEvents != null)
                ? snap.OpponentEvents.FindAll(e => e.EventType == "spell")
                : new List<OpponentEvent>();
            var attackEvents = (isNewTurn && snap.OpponentEvents != null)
                ? snap.OpponentEvents.FindAll(e => e.EventType == "attack")
                : new List<OpponentEvent>();
            var heroPowerEvents = (isNewTurn && snap.OpponentEvents != null)
                ? snap.OpponentEvents.FindAll(e => e.EventType == "hero_power")
                : new List<OpponentEvent>();
            // Opponent sacrifice: kart el'den düzgün uçup solur (ışınlanma yok) + ses — PlayOpponentTurnAnimations içinde.
            // (Player'ın KENDİ feda'sı buraya düşmez — kendi snapshot'ında OpponentEvents rakibin event'idir; kendi sesini buton çalar.)
            var sacrificeEvents = (isNewTurn && snap.OpponentEvents != null)
                ? snap.OpponentEvents.FindAll(e => e.EventType == "sacrifice")
                : new List<OpponentEvent>();
            bool hasOpponentTurnAnim = isNewTurn && (opponentCardDrawn || minionEvents.Count > 0 || spellEvents.Count > 0 || attackEvents.Count > 0 || heroPowerEvents.Count > 0 || sacrificeEvents.Count > 0);

            // FORCE-END MID-ATTACK FIX: Oyuncu saldırı animasyonu KUYRUK DIŞI (596 StartCoroutine) çalışıyor. Son-saniye
            // saldırıda server turu force-end edip rakip turunu (PER-ACTION çoklu game_state) gönderince, bunlar hâlâ süren
            // saldırıyla EŞ ZAMANLI işlenip yarış/duplike yaratır. Çözüm: saldırı sürerken rakip-turu step'lerini VE onlardan
            // sonraki her snapshot'ı (handoff dahil — yoksa _pendingBoardRefreshSnap'i ezip board'u final'e zıplatırdı) SIRAYLA
            // ertele; saldırı bitiş bloğunda (_pendingBoardRefreshSnap = saldırı-sonucu SONRASI) aynı sırada replay edilir.
            // Sıra: saldırı-sonucu → rakip step1 → step2 → … → handoff. _attackAnimating bitince replay bu gate'e düşmez.
            if (_attackAnimating && (hasOpponentTurnAnim || _pendingOpponentTurnSnaps.Count > 0))
            {
                _pendingOpponentTurnSnaps.Add(snap);
                return;
            }

            // AUTO-END-TURN FIX: Tur oyuncudan devredildiyse seçili el kartının SEÇİM STATE'ini temizle. Manuel end-turn
            // EndTurn()'de ClearSelection yapar; ama SÜRE dolunca (auto-end) network/CPU'da client EndTurn ÇAĞIRMAZ
            // (server authoritative) → kart görsel deselect olur ama _selectedHandIndex kalırdı → CanSacrificeSelected
            // true → sacrifice butonu gizlenmezdi (özellikle CPU'da snapshot Active=player geldiği için). PvP (!isPlayerTurn)
            // + CPU/opponent-anim ikisini de kapsa. HasHandSelection guard → gereksiz event yok.
            if ((!isPlayerTurn || hasOpponentTurnAnim) && GameManager.Instance != null && GameManager.Instance.HasHandSelection())
                GameManager.Instance.ClearHandSelection();

            // Player'ın turu bittiyse (rakip/CPU turu replay'i başlıyor) sayacı ANINDA durdur ve
            // end-turn düğmesini pasifleştir ("Opponent's Turn"). Timeout ile tur geçince manuel
            // tıklama olmadığından düğme açık kalıyordu; CPU oyununda snapshot Active=player geldiği
            // için !isPlayerTurn bloğu da çalışmıyor. Yeni tur başında EnableEndTurnButton geri açar.
            // Sadece tur geçişinde çalışır (hasOpponentTurnAnim), her Refresh'te değil → güvenli.
            if (hasOpponentTurnAnim)
            {
                turnTimer?.NotifyTurnEnded();                // timeout ile bittiyse gong çal
                turnTimer?.ShowOpponentTurnClock(cpuOpponent); // CPU replay'i boyunca saat görünür + yerel sayaçla iner (StartTimer temizler)
                endTurnButton.SetInteractable(false);
            }

            bool playingMinionAnim = _pendingPlayAnimation;
            _pendingPlayAnimation  = false;
            bool playingSacrificeAnim = _pendingSacrificeAnimation;
            _pendingSacrificeAnimation = false;
            bool playingHeroPowerAnim = _pendingHeroPowerAnim;
            _pendingHeroPowerAnim     = false;
            // Player büyü cast'i: board refresh'i CastPlayerSpell'e ertele (badge → SONRA stat). Opponent tarafı
            // zaten opponentAnimBusy ile erteleniyor; player board (buff hedefi) burada kilitlenmezse erken silinirdi.
            bool playingSpellAnim  = _pendingSpellAnimation;
            _pendingSpellAnimation = false;
            if (playingSpellAnim) _spellResultSnap = snap;   // büyünün KENDİ sonucu → CastPlayerSpell bunu render eder
            // Oyuncu hamlesi (kart/spell/sac/hero-power) → auto-end-turn arm koşulu
            if (playingMinionAnim || playingSpellAnim || playingSacrificeAnim || playingHeroPowerAnim) _movedThisTurn = true;

            // Turn-handoff (oyuncu tur-başı: active=player, opponent event yok) ama anim kuyruğu DOLU
            // (CPU step'leri / önceki opponent aksiyonları hâlâ oynuyor) → çekme + board refresh + kilit-açma +
            // MANA güncellemesini kuyruğun SONUNA ertele. CPU senkron burst + PvP'de rakibin hızlı oynayıp tur
            // bitirmesi aynı durum → GENEL doğruluk düzeltmesi (CPU/PvP dallanması DEĞİL). Aksi halde tur-başı
            // CPU animasyonlarıyla çakışıp board'u erken bozar / mana CPU step'lerin eski değeriyle ezilir.
            // TEK-SAHİPLİK: opponent-action snapshot'ları (CPU step) ve onları izleyen turn-handoff YALNIZ animasyon
            // kuyruğuna aittir. animQueueBusy (kuyrukta CPU step animasyonları var) → handoff'u kuyruğun SONUNA ertele
            // (PlayerTurnStartDeferred). _attackAnimating'i BLOKLAYICI olarak kullanma: oyuncunun paralel saldırı
            // animasyonu sürse bile, kuyruktaki CPU animasyonları bitmeden tur-başı işlenMEZ. (Eskiden !_attackAnimating
            // handoff'u _pendingBoardRefreshSnap'e yönlendirip, saldırı bitince HARD refresh ile minyonu ışınlıyordu.)
            bool animQueueBusy  = _animQueue.Count > 0 || _animProcessor != null;
            bool deferTurnStart = isPlayerTurn && isNewTurn && !hasOpponentTurnAnim
                                  && !playingMinionAnim && !playingHeroPowerAnim
                                  && animQueueBusy;
            // Handoff yukarıda SetTurnLocked(false) ile tur-kilidini erken açtı; ama CPU step'leri hâlâ
            // kuyrukta oynuyor → _animLocked'da boşluk olursa (mesajlar yayılı gelirse) oyuncu input açılır
            // (kart glow'u + tıklanabilir). Deferred boyunca tur-kilidini GERİ KİLİTLE; PlayerTurnStartDeferred
            // sonunda açılır. Böylece kilit _animLocked boşluğundan bağımsız sağlam kalır.
            if (deferTurnStart) SetTurnLocked(true);

            // Mana: player sırası, opponent animasyonu yok VE deferral yoksa hemen güncelle.
            // opponent animasyonu varsa PlayOpponentTurnAnimations sonunda; deferral varsa PlayerTurnStartDeferred'da.
            if (isPlayerTurn && !hasOpponentTurnAnim && !deferTurnStart)
                manaDisplay?.Refresh(snap.Player.Mana, snap.Player.MaxMana);

            // Opponent animasyonları varsa player draw'u onların sonuna bırak
            bool playerDrewAfterOpponent = canAnimatePlayer && hasOpponentTurnAnim;

            // Oyuncu warcry-hasar minyonu (ör. Alchemist) oynadı → opponent board'u ana Refresh'te REFRESH ETME
            // (ölü hedef silinip damage badge'i göstermeden kaybolurdu — shadow minyonda fark edildi). Hedef
            // canlı kalsın; PlayMinionCardAnimation badge gösterip SONRA ölüm/HP animasyonu yapar (anim-önce-stat).
            bool playerWarcryDamage = playingMinionAnim && snap.WarcryDamage != null && snap.WarcryDamage.Count > 0;

            // ── Player side ───────────────────────────────
            if (playingMinionAnim)
            {
                // RefreshHand yok — animasyon el kartlarını kaydırır, sonunda refresh yapar
                StartCoroutine(PlayMinionCardAnimation(snap, _pendingPlayStartWorld, _pendingPlayHandIndex));
            }
            else if (playingSacrificeAnim)
            {
                // Feda kartı yerinde fade + kalan el kaydırılır (RefreshHand animasyon sonunda) → teleport yok
                StartCoroutine(PlaySacrificeCardAnimation(snap, _pendingSacrificeHandIndex));
            }
            else if (deferTurnStart)
            {
                // El/çekme/board kuyruğun sonundaki PlayerTurnStartDeferred coroutine'inde işlenir.
            }
            else if (canAnimatePlayer && !hasOpponentTurnAnim)
                // KİLİTLİ kuyrukta çek → çekme animasyonu (ör. Inferno hero power self_damage_draw) sürerken End Turn KAPALI.
                // Eskiden StartCoroutine ile kilitsiz oynuyordu → skill sonrası hemen End Turn'e basınca draw sürerken
                // gönderilip animasyon bug'larına yol açıyordu (inferno _pendingHeroPowerAnim set etmediği için kuyruğa da
                // girmiyordu). EnqueueAnim → DrainAnimQueue çekme boyunca SetAnimLocked(true) tutar → CanEndTurnNow false.
                EnqueueAnim(DrawCardAnimation(snap, drawCount));
            else if (playerDrewAfterOpponent)
                RefreshHandExcludingLast(snap, drawCount);                   // yeni kartı gizle, animasyon ekleyecek
            else
                RefreshHand(snap);

            // TEK-SAHİPLİK: opponent-action snapshot'ları (hasOpponentTurnAnim) board'u KUYRUK üzerinden günceller
            // (PlayOpponentTurnAnimations). Bu yol (immediate/pending player refresh) onlara DOKUNMAZ — yoksa
            // _pendingBoardRefreshSnap saldırı-sonu HARD refresh ile CPU minyonunu kuyruktan ÖNCE ışınlardı.
            if (!playingMinionAnim && !playingHeroPowerAnim && !deferTurnStart && !hasOpponentTurnAnim && !playingSpellAnim)
            {
                if (_attackAnimating)
                    _pendingBoardRefreshSnap = snap; // animasyon bitince refresh edilecek
                else
                {
                    RefreshPlayerBoard(snap);
                    if (isNewTurn) StartCoroutine(ShowRegenBadges(snap));
                }
                // hasOpponentTurnAnim: PlayOpponentTurnAnimations sonunda çağırır
                // böylece opponent saldırısından önce minyon ekrandan kaybolmaz
                // playingHeroPowerAnim: board refresh'i deferred coroutine yapar (badge→stat)
            }

            // ── Opponent side (kuyruklu) ──────────────────
            bool opponentAnimBusy = _animQueue.Count > 0 || _animProcessor != null;

            if (playingHeroPowerAnim)
                EnqueueAnim(PlayPlayerHeroPowerAnim(snap));   // badge → stat/ölüm; board refresh coroutine içinde
            else if (deferTurnStart)
                EnqueueAnim(PlayerTurnStartDeferred(snap, canAnimatePlayer ? drawCount : 0));   // tur-başını kuyruğun sonuna ertele
            else if (hasOpponentTurnAnim)
                EnqueueAnim(PlayOpponentTurnAnimations(snap, prevBoardCount, opponentCardDrawn, minionEvents, spellEvents, attackEvents, heroPowerEvents, sacrificeEvents, playerDrewAfterOpponent ? drawCount : 0));
            else if (!opponentAnimBusy)
            {
                RefreshOpponentHand(snap);
                if (_attackAnimating)
                    _pendingBoardRefreshSnap = snap; // player saldırısı bitmeden destroy etme
                else if (!playerWarcryDamage)
                    RefreshOpponentBoard(snap);      // warcry-damage: PlayMinionCardAnimation badge→ölüm sonrası refresh eder
            }

            RefreshBattleLog(snap);

            // Glow'u sadece animasyon yoksa hemen güncelle.
            // Animasyon varsa ilgili coroutine bitince çağırır (DrawCardAnimation, DrainAnimQueue, PlayMinionCardAnimation).
            bool willAnimate = playingMinionAnim || canAnimatePlayer || hasOpponentTurnAnim || playingHeroPowerAnim || deferTurnStart;
            if (!willAnimate)
            {
                if (isPlayerTurn) EnableEndTurnButton();
                UpdateGlows();
                // Game over panelini SADECE animasyon kuyruğu boşsa hemen tetikle.
                // Kuyruk doluysa (CPU step animasyonları sürüyorsa) DrainAnimQueue sonunda çağırır.
                bool queueIdle = _animQueue.Count == 0 && _animProcessor == null && !_attackAnimating;
                if (snap.Status == "finished" && queueIdle) PlayGameOverSound();
            }
        }

        // ── Animation Queue ───────────────────────────────

        void EnqueueAnim(IEnumerator routine)
        {
            _animQueue.Enqueue(routine);
            if (_animProcessor == null)
                _animProcessor = StartCoroutine(DrainAnimQueue());
        }

        IEnumerator DrainAnimQueue()
        {
            SetAnimLocked(true);
            while (_animQueue.Count > 0)
            {
                var next = _animQueue.Dequeue();
#if UNITY_EDITOR
                _runningAnimName = next.GetType().Name;   // <MetodAdı>d__NN → hangi kuyruk animasyonu (stuck tespiti)
#endif
                yield return StartCoroutine(next);
#if UNITY_EDITOR
                _runningAnimName = "-";
#endif
                if (_animQueue.Count > 0)
                    yield return new WaitForSeconds(1f);
            }
            _animProcessor = null;
            SetAnimLocked(false);
            PlayGameOverSound();
            if (GameManager.Instance?.CurrentSnapshot?.Active == "player")
                EnableEndTurnButton();
            UpdateGlows();
        }

        // Oyuncu tur-başı (handoff) — anim kuyruğunun SONUNDA çalışır (CPU/opponent step'leri bittikten sonra).
        // Board'ları final state'e oturtur, regen badge'lerini gösterir, çekme animasyonunu oynatır, kilidi açar.
        // PvP'de de rakip hızlı oynayıp tur bitirdiğinde aynı yol kullanılır (dallanma yok).
        IEnumerator PlayerTurnStartDeferred(GameSnapshot snap, int drawCount)
        {
            manaDisplay?.Refresh(snap.Player.Mana, snap.Player.MaxMana);   // yeni tur manası

            // Board'ları tur-başı state'ine oturt: oyuncu minyonları artık saldırabilir (hasAttacked=false) →
            // sleeping animasyonu biter, yeşil saber açılır (Setup hasAttacked'a bakar). HARD refresh gerekli;
            // son CPU adımının warcry stat badge'i o adım İÇİNDE tamamlandığı için (yukarıda BadgeAnimDuration
            // beklenir) burada KESİLMEZ. Regen aşağıda in-place yansıtılır (refresh SONRASI → bozulmaz).
            RefreshOpponentBoard(snap);
            RefreshPlayerBoard(snap);

            if (snap.RegenHeals != null && snap.RegenHeals.Count > 0)
            {
                foreach (Transform child in playerBoardZone)   // pre-regen değerine çek
                {
                    var mv = child.GetComponent<MinionView>();
                    if (mv == null) continue;
                    if (snap.RegenHeals.TryGetValue(mv.MinionId, out int healed))
                    {
                        var m = snap.Player.Board.Find(b => b.InstanceId == mv.MinionId);
                        if (m != null) mv.UpdateHealth(m.Health - healed);
                    }
                }
                yield return StartCoroutine(ShowRegenBadges(snap));   // +heal badge
                foreach (Transform child in playerBoardZone)          // post-regen değere güncelle
                {
                    var mv = child.GetComponent<MinionView>();
                    if (mv == null) continue;
                    if (snap.RegenHeals.ContainsKey(mv.MinionId))
                    {
                        var m = snap.Player.Board.Find(b => b.InstanceId == mv.MinionId);
                        if (m != null) mv.UpdateHealth(m.Health);
                    }
                }
                yield return new WaitForSeconds(0.5f);
            }

            if (drawCount > 0)
                yield return StartCoroutine(DrawCardAnimation(snap, drawCount));   // çekme + el + buton + glow
            else
            {
                RefreshHand(snap);
                if (snap.Status == "active" && snap.Active == "player") EnableEndTurnButton();
                UpdateGlows();
            }
            SetTurnLocked(false);   // deferred'da geri kilitlenen tur-kilidini aç → oyuncu turu başladı
            // Anim-lock kapanışı DrainAnimQueue sonunda (SetAnimLocked(false) + UpdateGlows).
        }

        // ── Spell Cast Animation ─────────────────────────

        // Player büyü oynatma: elden hedef noktasına kart uçuşu → fade out → buyu uygula → badge → bekle
        IEnumerator CastPlayerSpell(CardData card, Vector3 targetWorld, string targetMinionId = null)
        {
            SetMutCtx($"CastPlayerSpell:{card?.name}");
            var gm = GameManager.Instance;
            if (gm == null) yield break;

            int     handIndex  = gm.GetSelectedHandIndexValue();
            Vector3 startWorld = CardView.GetCurrentSelectedWorldCenter();
            var     canvas     = GetComponentInParent<Canvas>();

            // Oynanan kartı elden gizle, kalanları kaydırmaya hazırla
            var remainingHand = new List<RectTransform>();
            var handOldPos    = new List<Vector2>();
            if (playerHandZone != null)
            {
                for (int i = 0; i < playerHandZone.childCount; i++)
                {
                    var child = playerHandZone.GetChild(i) as RectTransform;
                    if (child == null) continue;
                    var cv = child.GetComponent<CardView>();
                    if (cv != null && cv.HandIndex == handIndex)
                    {
                        child.gameObject.SetActive(false);
                        continue;
                    }
                    remainingHand.Add(child);
                    handOldPos.Add(child.anchoredPosition);
                }
                remainingHand.Sort((a, b) => a.anchoredPosition.x.CompareTo(b.anchoredPosition.x));
                handOldPos = remainingHand.ConvertAll(r => r.anchoredPosition);
            }
            Vector2[] handTargets = remainingHand.Count > 0 && handLayout != null
                ? handLayout.CalculatePositions(remainingHand.Count)
                : new Vector2[0];

            // Uçan kart: cardPrefab ile tam kart görünümü (minyon animasyonuyla aynı)
            var flyGO   = canvas != null ? Instantiate(cardPrefab, canvas.transform) : null;
            if (flyGO == null) { gm.PlaySelectedCard(); yield break; }

            PlayCardPlaceSound(card, focus: flyGO.transform as RectTransform);   // mythic power-up glow uçan kartı takip etsin
            flyGO.transform.SetAsLastSibling();
            var flyView = flyGO.GetComponent<CardView>();
            if (flyView != null)
            {
                flyView.Setup(card, -1);
                flyView.StopAllCoroutines();
                flyView.cardButton?.onClick.RemoveAllListeners();
            }
            var flyRT = flyGO.GetComponent<RectTransform>();
            float flyBase = handLayout != null ? handLayout.CardScaleFor(flyRT) : 1f;   // sizeDelta'ya dokunma → native kalsın
            flyRT.pivot      = new Vector2(0.5f, 0.5f);
            flyRT.localScale = new Vector3(1.8f * flyBase, 1.8f * flyBase, 1f);
            flyGO.transform.position = startWorld;

            // Kontrol noktası: minyon animasyonuyla birebir aynı formül
            Vector3 controlPoint = (startWorld + targetWorld) / 2f + Vector3.up * 10f;

            float moveDuration = 0.5f;
            float elapsed      = 0f;
            while (elapsed < moveDuration)
            {
                elapsed += Time.deltaTime;
                float t    = Mathf.Clamp01(elapsed / moveDuration);
                float ease = 1f - Mathf.Pow(1f - t, 3f); // ease out cubic

                float u = ease;
                flyGO.transform.position = (1 - u) * (1 - u) * startWorld
                                         + 2 * (1 - u) * u * controlPoint
                                         + u * u * targetWorld;
                float sp = Mathf.Lerp(1.8f, 1f, ease) * flyBase;
                flyRT.localScale = new Vector3(sp, sp, 1f);

                // El kartlarını kaydır
                for (int i = 0; i < remainingHand.Count && i < handTargets.Length; i++)
                    if (remainingHand[i] != null)
                        remainingHand[i].anchoredPosition = Vector2.LerpUnclamped(handOldPos[i], handTargets[i], ease);

                yield return null;
            }
            flyGO.transform.position = targetWorld;
            PlaySpellSound(card);

            // Büyüyü uygula (Refresh → hand yeniden kurulur). Ana Refresh handler'ı bu snapshot'ta player
            // board'u HARD refresh ETMESİN diye flag'i set et — badge'ler aşağıda gösterilip SONRA board bu
            // coroutine tarafından yenilenir (2064+). Aksi halde RefreshPlayerBoard buff badge'lerini erken siler.
            _pendingSpellAnimation = true;
            if (targetMinionId != null)
                gm.PlaySelectedCardWithTarget(targetMinionId);
            else
                gm.PlaySelectedCard();

            // Fade out
            float fadeDur = 0.25f;
            elapsed = 0f;
            while (elapsed < fadeDur)
            {
                elapsed += Time.deltaTime;
                SetChildrenAlpha(flyGO, Mathf.Lerp(1f, 0f, elapsed / fadeDur));
                yield return null;
            }
            Destroy(flyGO);

            // Badge'ler
            yield return StartCoroutine(ShowSpellBadges(card, playerIsCasting: true, targetMinionId: targetMinionId));

            // Board'u yenile: ölen minyonları kaldır, stat değişikliklerini göster.
            // KRİTİK: büyü animasyonu sürerken oyuncu turu bitip OPPONENT-TUR snapshot'ı gelmiş
            // olabilir (IsOpponentAction). O snapshot'ın opponent minyonları HENÜZ ANİMASYONU
            // OYNANMAMIŞTIR — PlayOpponentTurnAnimations kuyrukta. Burada RefreshOpponentBoard'la
            // onları erken koyarsak, animasyon tekrar koyar → DUPLİKE minyon / bozuk state olur
            // (audit trail ile doğrulandı). O durumda board'a HİÇ dokunma; sahibi opponent-tur
            // animasyonudur. Büyünün kendi sonucu zaten kendi snapshot'ının Refresh'inde işlendi.
            // Global CurrentSnapshot yerine büyünün YAKALANMIŞ sonucunu kullan (varsa) → CPU-turn snapshot'ı ezse bile
            // büyünün board sonucu (ölümler/stat) doğru render edilir. Yoksa (yakalanamadıysa) eskisi gibi global'e düş.
            var spellSnap = _spellResultSnap ?? GameManager.Instance?.CurrentSnapshot;
            _spellResultSnap = null;   // tüket
            if (spellSnap != null && !spellSnap.IsOpponentAction)
            {
                // Dirge hasar badge'leri — büyü bir dirge'li minyon öldürdüyse dirge diğer minyonlara hasar verdi.
                // Hedefler hâlâ sahada (slide ÖNCESİ) → badge göster, SONRA ölüm/refresh. (Kural: hasar badge'siz verilmez.)
                if (spellSnap.DirgeEvents?.Count > 0 || spellSnap.DirgeStatChanges?.Count > 0 || spellSnap.DirgeHeals?.Count > 0)
                {
                    ShowDirgeBadges(spellSnap);
                    yield return new WaitForSeconds(0.85f);
                }
                // Spell ölümleri ANİMASYONLU (ışınlanma değil): badge → ölü minyonlar yavaşça küçülüp kaybolur +
                // survivor'lar kayar (her iki board paralel), SONRA full refresh. Player AoE rakip minyonları öldürür.
                var slideP = StartCoroutine(SlideBoardToNewPositions(playerBoardZone,   playerBoardLayout,   spellSnap.Player.Board));
                var slideO = StartCoroutine(SlideBoardToNewPositions(opponentBoardZone, opponentBoardLayout, spellSnap.Opponent.Board));
                yield return slideP;
                yield return slideO;
                RefreshPlayerBoard(spellSnap);
                RefreshOpponentBoard(spellSnap);
                // Player hero HP'si ana Refresh'te ertelenmişti (animBusy=spell coroutine çalışıyor),
                // bu yüzden self-heal/self-damage badge gösterilse de HP güncellenmiyordu (end-turn'e
                // kadar 21'de kalıp sonra 25'e zıplıyordu). Badge'den sonra burada uyguluyoruz.
                // PVP'de isim username kalsın diye doğru ismi geçiriyoruz (overrideName=null hero adını yazardı).
                string pName = ForgeOfMagic.Network.NetworkGameManager.IsActive
                    ? (!string.IsNullOrEmpty(ForgeOfMagic.Network.NetworkGameManager.PlayerDisplayName)
                        ? ForgeOfMagic.Network.NetworkGameManager.PlayerDisplayName
                        : (ForgeOfMagic.Core.PlayerSession.Instance?.Username ?? spellSnap.Player.Hero?.name))
                    : ForgeOfMagic.Core.Loc.T(TutorialPlayerNameOr(spellSnap.Player.Hero?.name));
                playerHeroView?.Refresh(spellSnap.Player.Hero, spellSnap.Player.Health, spellSnap.Player.Armor, pName);
                // Rakip hero HP — player hero ile SİMETRİK: hasar/AoE büyüsü rakip hero'ya vurduysa (ör. Goblin Ambush:
                // all_enemies_and_hero) badge SONRASI burada uygula. Ana Refresh'te deferOppHp (+_pendingSpellAnimation)
                // ile ertelendi; burada sahiplenmezsek HP stale/base'de ("12'ye zıplama") sonraki snapshot'a kadar takılır.
                // overrideName YOK → rakip ismi korunur (Refresh sadece overrideName!=null iken ismi değiştirir).
                opponentHeroView?.Refresh(spellSnap.Opponent.Hero, spellSnap.Opponent.Health, spellSnap.Opponent.Armor);
            }

            yield return new WaitForSeconds(0.5f);
        }

        // Verilen spell kartına göre ilgili badge'leri göster
        IEnumerator ShowSpellBadges(CardData card, bool playerIsCasting, string targetMinionId = null)
        {
            bool any = false;
            foreach (var ab in card.special_abilities)
            {
                int val = ab.value > 0 ? ab.value : 1;
                switch (ab.type)
                {
                    case "damage":
                        any = true;
                        var dmgVfx = SpellVfxFor(card.id);
                        if (ab.target == "enemy_hero" || ab.target == "all_enemies_and_hero")
                        {
                            var heroView = playerIsCasting ? opponentHeroView : playerHeroView;
                            heroView?.ShowDamage(val);
                            heroView?.FlashGlow(SaberPreset.SpellDamage);
                            SpawnVfx(dmgVfx.prefab, heroView?.VfxAnchor, dmgVfx.duration);
                        }
                        if (ab.target == "all_enemies" || ab.target == "all_enemies_and_hero")
                        {
                            var zone = playerIsCasting ? opponentBoardZone : playerBoardZone;
                            foreach (Transform child in zone)
                            {
                                var mv = child.GetComponent<MinionView>();
                                mv?.ShowDamage(val);
                                mv?.FlashGlow(SaberPreset.SpellDamage);
                                SpawnVfx(dmgVfx.prefab, mv?.VfxAnchor, dmgVfx.duration);
                            }
                        }
                        break;

                    case "heal":
                        any = true;
                        var healVfx = SpellVfxFor(card.id);
                        if (ab.target == "hero")
                        {
                            var heroView = playerIsCasting ? playerHeroView : opponentHeroView;
                            heroView?.ShowHeal(val);
                            heroView?.FlashGlow(SaberPreset.SpellRegen);
                            SpawnVfx(healVfx.prefab, heroView?.VfxAnchor, healVfx.duration);
                        }
                        if (ab.target == "all_friendly")
                        {
                            var zone = playerIsCasting ? playerBoardZone : opponentBoardZone;
                            foreach (Transform child in zone)
                            {
                                var mv = child.GetComponent<MinionView>();
                                mv?.ShowHeal(val);
                                mv?.FlashGlow(SaberPreset.SpellRegen);
                                SpawnVfx(healVfx.prefab, mv?.VfxAnchor, healVfx.duration);
                            }
                        }
                        break;

                    case "buff":
                    case "buff_attack":
                        any = true;
                        {
                            var buffVfx = SpellVfxFor(card.id);
                            var zone = playerIsCasting ? playerBoardZone : opponentBoardZone;
                            foreach (Transform child in zone)
                            {
                                var mv = child.GetComponent<MinionView>();
                                mv?.ShowStatChange(val);
                                mv?.FlashGlow(SaberPreset.SpellBuff);
                                SpawnVfx(buffVfx.prefab, mv?.VfxAnchor, buffVfx.duration);
                            }
                        }
                        break;

                    case "debuff_attack":
                        any = true;
                        var debuffVfx = SpellVfxFor(card.id);
                        if (ab.target == "enemy_minion" && targetMinionId != null)
                        {
                            var zone = playerIsCasting ? opponentBoardZone : playerBoardZone;
                            foreach (Transform child in zone)
                            {
                                var mv = child.GetComponent<MinionView>();
                                if (mv?.MinionId == targetMinionId)
                                {
                                    mv.ShowStatChange(-val);
                                    mv.FlashGlow(SaberPreset.SpellDebuff);
                                    SpawnVfx(debuffVfx.prefab, mv.VfxAnchor, debuffVfx.duration);
                                    break;
                                }
                            }
                        }
                        else if (ab.target == "all_enemies")
                        {
                            var zone = playerIsCasting ? opponentBoardZone : playerBoardZone;
                            foreach (Transform child in zone)
                            {
                                var mv = child.GetComponent<MinionView>();
                                mv?.ShowStatChange(-val);
                                mv?.FlashGlow(SaberPreset.SpellDebuff);
                                SpawnVfx(debuffVfx.prefab, mv?.VfxAnchor, debuffVfx.duration);
                            }
                        }
                        break;

                    case "draw":
                        any = true;
                        // Sadece başka effect yoksa (pure draw spell) hero'yu flash et
                        bool hasDraw = card.special_abilities.Count == 1;
                        if (hasDraw)
                        {
                            var casterHero = playerIsCasting ? playerHeroView : opponentHeroView;
                            casterHero?.FlashGlow(SaberPreset.SpellBuff);
                        }
                        break;
                }
            }
            if (any) yield return new WaitForSeconds(BadgeAnimDuration);
            else yield return null;
        }

        // Hedef UI RectTransform'unun (hero portresi / minion art) GERÇEK konumunda VFX prefab'ı spawn et (tahmin yok).
        // ParticleSystem pattern'i MarketRewardView/LeaguePromotionView ile aynı: Play → süre sonra Destroy.
        // İleride spell-type→prefab lookup table bu helper'ı farklı prefab'larla çağıracak.
        void SpawnVfx(GameObject prefab, RectTransform anchor, float overrideDuration = -1f)
        {
            if (prefab == null || vfxOverlay == null || anchor == null) return;
            var go = Instantiate(prefab, vfxOverlay);
            ConfigureVfxTransform(go, anchor);

            float life = 0f;
            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>())
            {
                var m = ps.main;
                float delay = m.startDelay.mode == ParticleSystemCurveMode.Constant ? m.startDelay.constant : m.startDelay.constantMax;
                // delay + bir tur (duration) + particle ömrü → looping'de bir tur sonra, non-looping'de tam bitince yok olur.
                life = Mathf.Max(life, delay + m.duration + MaxOf(m.startLifetime));
                ps.Play();
            }
            // overrideDuration > 0 → elle girilen süre: son 0.5sn fade-out + yok et. Aksi halde otomatik hesap + 5sn test tavanı.
            if (overrideDuration > 0f)
                StartCoroutine(FadeAndDestroy(go, overrideDuration, 0.5f));
            else
                Destroy(go, Mathf.Min(life > 0f ? life : 5f, 5f));
        }

        // VFX GameObject'ini anchor'ın GERÇEK konumuna yerleştir + ölçek/mesh-derinlik/scalingMode'u kur. Play ETMEZ, yok ETMEZ.
        // SpawnVfx (one-shot) ve SpawnPersistentAura (kalıcı aura) ORTAK kullanır → ölçek otoritesi tek yerde, tüm VFX tutarlı.
        void ConfigureVfxTransform(GameObject go, RectTransform anchor)
        {
            go.transform.position = anchor.position;
            // Overlay bir Screen Space - Camera Canvas child'ı → lossyScale'i çok küçük; ters-ölçekleyip child particle
            // offset'lerinin EZİLMESİNİ önlüyoruz. AMA sadece `1/lossyScale` world-scale'i SABİT 1 yapar → particle
            // ortografik kameraya sabitlenir (ekran-boyu ∝ ekranH). Board/minyonlar ise CanvasScaler (Scale With Screen
            // Size/Expand) ile ölçeklenir (∝ scaleFactor). İkisi sadece geniş-rejimde örtüşür; geniş↔dar aspect arası
            // kayar (tablette VFX büyük, telefonda görece küçük). DÜZELTME: world-scale'i minyonlarla AYNI otoriteye bağla
            // → uiScale = scaleFactor·refHeight/ekranH. Ref çözünürlükte (1920×1080) uiScale=1 → mevcut görünüm korunur;
            // her aspect'te VFX/minyon oranı sabit kalır. Tüm VFX tek `ConfigureVfxTransform`'dan geçtiği için tutarlı.
            // FX'i UNIT (minyon) ile AYNI ölçek-otoritesine bağla. Unit localScale=1'dir; CanvasScaler onu sf ile ölçekler.
            // FX'in parent'ı (overlay) de aynı canvas child'ı → sf'i ZATEN uyguluyor (unit gibi). Bu yüzden FX'in kendi
            // scale'ine sf KOYMAYIZ (koysak sf² olur). FX'in dünya-ölçeğini unit'in dünya-ölçeğiyle (overlay.lossyScale)
            // ORANTILI tutarız → unit sf/çözünürlük/aspect ile nasıl ölçekleniyorsa FX de aynen, oran her ekranda sabit.
            // taban = refH/(2·orthoSize) = ref-çözünürlükte 1/overlayLossy (prefab'ın world birimini canvas'a çeviren sabit).
            var scaler    = vfxOverlay.GetComponentInParent<CanvasScaler>();
            float refH    = scaler != null ? scaler.referenceResolution.y : 1080f;
            float orthoSz = Camera.main != null ? Camera.main.orthographicSize : 15.176f;
            var pls = vfxOverlay.lossyScale;
            float uiScale = refH / (2f * orthoSz) * vfxSizeScale * pls.x;   // = taban · knob · overlayLossy (unit'le orantılı)
            go.transform.localScale = new Vector3(
                pls.x != 0f ? uiScale / pls.x : uiScale,
                pls.y != 0f ? uiScale / pls.y : uiScale,
                pls.z != 0f ? uiScale / pls.z : uiScale);
            // Mesh (SkinnedMesh/MeshRenderer) içeren efektlerde 3B mesh derinliği, canvas kameraya 1 birim ötede
            // olduğundan kamera-arkasına taşıp kesiliyor. Efekti hero'nun EKRAN konumunda ama kameradan daha uzağa koy
            // (mesh kamera-önünde kalır) + mesh renderer'ları particle sorting'ine çek ki UI üstünde görünsünler.
            bool hasMesh = false;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                if (!(r is ParticleSystemRenderer)) { hasMesh = true; break; }
            if (hasMesh)
            {
                var cam = Camera.main;
                if (cam != null)
                {
                    Vector3 sp = cam.WorldToScreenPoint(anchor.position);
                    go.transform.position = cam.ScreenToWorldPoint(new Vector3(sp.x, sp.y, meshVfxCameraDepth));
                }
                var psr = go.GetComponentInChildren<ParticleSystemRenderer>();
                int refLayer = psr != null ? psr.sortingLayerID : 0;
                int refOrder = psr != null ? Mathf.Max(psr.sortingOrder, 1) : 1;
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    if (r is ParticleSystemRenderer) continue;
                    r.sortingLayerID = refLayer;
                    r.sortingOrder   = Mathf.Max(r.sortingOrder, refOrder);
                }
            }
            // Paket prefab'ları Scaling Mode = Local ile geliyor → particle SADECE kendi transform'unu ölçekler,
            // parent (root counter-scale + overlay) YOK SAYILIR → ölçeğimiz hiç uygulanmaz, particle dünya-biriminde
            // sabit kalır (∝ekranH, aspect'e göre kayar). Hierarchy'ye çevir → tüm transform zincirini (uiScale) uygular.
            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>())
            {
                var m = ps.main;
                m.scalingMode = ParticleSystemScalingMode.Hierarchy;
            }
        }

        // Manuel süreli efektin SON `fade` saniyesinde particle'ları yumuşakça söndür (emission durdur + alive particle
        // alpha → 0), sonra yok et. GetParticles/SetParticles vertex color'ı kullanır → shader'dan bağımsız çalışır.
        System.Collections.IEnumerator FadeAndDestroy(GameObject go, float duration, float fade)
        {
            fade = Mathf.Min(fade, duration);
            if (duration > fade) yield return new WaitForSeconds(duration - fade);
            var systems = go != null ? go.GetComponentsInChildren<ParticleSystem>() : null;
            if (systems != null)
                foreach (var ps in systems)
                    ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);   // yeni particle üretme, mevcutları söndür
            ParticleSystem.Particle[] buf = null;
            float t = 0f;
            while (go != null && t < fade)
            {
                float k = Mathf.Clamp01(Time.deltaTime / Mathf.Max(0.0001f, fade - t));   // bu frame'de düşülecek alpha oranı
                foreach (var ps in systems)
                {
                    if (ps == null) continue;
                    int max = Mathf.Max(1, ps.main.maxParticles);
                    if (buf == null || buf.Length < max) buf = new ParticleSystem.Particle[max];
                    int n = ps.GetParticles(buf);
                    for (int i = 0; i < n; i++)
                    {
                        var c = buf[i].startColor;
                        c.a = (byte)(c.a * (1f - k));
                        buf[i].startColor = c;
                    }
                    ps.SetParticles(buf, n);
                }
                t += Time.deltaTime;
                yield return null;
            }
            if (go != null) Destroy(go);
        }

        // MinMaxCurve'ün TÜM modlarında güvenli maksimum değer. startLifetime curve/random-curve modundayken
        // constantMax=0 dönüp efekti erken kesiyordu; bu onu düzeltir.
        static float MaxOf(ParticleSystem.MinMaxCurve c)
        {
            switch (c.mode)
            {
                case ParticleSystemCurveMode.Constant:     return c.constant;
                case ParticleSystemCurveMode.TwoConstants: return c.constantMax;
                default:                                    return c.curveMultiplier;   // curve modları: çarpan ≈ tepe ömür
            }
        }

        // Minyon sahaya indiğinde altında particle FX oynat — mythic/legendary → summonVfxEpic, kalan → summonVfxNormal.
        // SpawnVfx'i reuse eder; "altında" görünmesi prefab'ın Order in Layer'ıyla (unit altı katman) ayarlanır.
        void PlaySummonVfx(GameObject minionGo)
        {
            var mv = minionGo != null ? minionGo.GetComponent<MinionView>() : null;
            if (mv == null) return;
            bool epic = mv.RarityStr == "mythic" || mv.RarityStr == "legendary";
            SpawnVfx(epic ? summonVfxEpic : summonVfxNormal, mv.VfxAnchor);
        }

        // ── Kalıcı rarity aura'ları ────────────────────────────────────────────────
        // Legendary/mythic minyonun ALTINDA sürekli oynayan aura. Board her aksiyonda hard-refresh'te (RefreshXBoard)
        // yıkılıp yeniden kurulduğu için aura'yı minyon GO'suna child YAPAMAYIZ (her refresh'te yok olup titrer).
        // Çözüm: aura overlay'de yaşar, minyonun InstanceId'sine göre anahtarlanır, refresh'ler arası KORUNUR; her
        // reconcile'da o anki MinionView anchor'ına yeniden yönlendirilir, minyon board'dan ayrılınca söner.
        readonly Dictionary<string, GameObject> _auras   = new();
        readonly HashSet<string>                _auraSeen = new();
        readonly List<string>                   _auraGone = new();

        GameObject AuraPrefabFor(string rarity) =>
            rarity == "mythic"     ? mythicAuraVfx :
            rarity == "legendary"  ? legendaryAuraVfx : null;

        // Board (re)kurulduktan sonra çağrılır (RefreshPlayerBoard/RefreshOpponentBoard sonu). İki board'ı tarar:
        // yeni legendary/mythic'e aura yaratır, mevcut aura'yı yeni GO anchor'ına yönlendirir, ayrılmış minyonunkini söndürür.
        void ReconcileAuras()
        {
            if (legendaryAuraVfx == null && mythicAuraVfx == null) return;   // özellik bağlı değil → no-op
            _auraSeen.Clear();
            ScanZoneForAuras(playerBoardZone);
            ScanZoneForAuras(opponentBoardZone);

            _auraGone.Clear();
            foreach (var kv in _auras)
                if (!_auraSeen.Contains(kv.Key)) _auraGone.Add(kv.Key);
            foreach (var id in _auraGone) DespawnAura(id);
        }

        void ScanZoneForAuras(Transform zone)
        {
            if (zone == null) return;
            foreach (Transform child in zone)
            {
                var mv = child.GetComponent<MinionView>();
                if (mv == null || mv.IsOpponentShadow) continue;   // kapalı (face-down) minyon → rarity gizli, aura yok
                var prefab = AuraPrefabFor(mv.RarityStr);
                if (prefab == null) continue;                      // common/rare/epic → aura yok
                var id = mv.MinionId;
                if (string.IsNullOrEmpty(id)) continue;

                _auraSeen.Add(id);
                if (_auras.TryGetValue(id, out var existing) && existing != null)
                    existing.GetComponent<VfxAuraFollow>()?.Retarget(mv.VfxAnchor);   // yeni GO'ya yönlendir (titreme yok)
                else
                {
                    var aura = SpawnPersistentAura(prefab, mv.VfxAnchor, auraStartDelay);
                    if (aura != null) _auras[id] = aura;            // ilk belirme → summon VFX'i bitsin diye gecikmeli
                }
            }
        }

        GameObject SpawnPersistentAura(GameObject prefab, RectTransform anchor, float startDelay)
        {
            if (prefab == null || vfxOverlay == null || anchor == null) return null;
            var go = Instantiate(prefab, vfxOverlay);
            ConfigureVfxTransform(go, anchor);
            // Aura minyonun ARKASINDA kalsın → particle renderer'larını negatif order'a çek (prefab'ın order'ı ne olursa olsun).
            foreach (var psr in go.GetComponentsInChildren<ParticleSystemRenderer>(true))
                psr.sortingOrder = auraSortingOrder;
            go.AddComponent<VfxAuraFollow>().Init(anchor, startDelay);   // anchor'ı takip et + startDelay sonra emisyona başla
            return go;
        }

        void DespawnAura(string id)
        {
            if (!_auras.TryGetValue(id, out var go)) return;
            _auras.Remove(id);
            if (go != null) Destroy(go);   // minyon ayrılır ayrılmaz anında yok et (fade yok)
        }

        // Hasar büyüsü kart-id'sine karşılık gelen efekt prefab'ı (spellVfxTable). Tabloda yoksa null → efekt oynamaz.
        SpellVfxEntry SpellVfxFor(string cardId)
        {
            if (spellVfxTable != null && !string.IsNullOrEmpty(cardId))
                foreach (var e in spellVfxTable)
                    if (e.cardId == cardId) return e;
            return default;   // prefab null → SpawnVfx no-op
        }

        // Karta özel ses (spellVfxTable.clip). Boşsa null → PlaySpellSound varsayılan spell damage sesini çalar.
        AudioClip SpellClipFor(string cardId)
        {
            if (spellVfxTable == null || string.IsNullOrEmpty(cardId)) return null;
            foreach (var e in spellVfxTable)
                if (e.cardId == cardId) return e.clip;
            return null;
        }

        // ── Play Minion Card Animation ────────────────────

        // Player kendi sacrifice'ı: feda edilen kartı YERİNDE (seçili konum/ölçek) fade-out + kalan el kartlarını yeni
        // yerlerine KAYDIR (kart oynama animasyonundaki gibi — teleport yok). Sonunda RefreshHand. Ses buton'da çalındı.
        IEnumerator PlaySacrificeCardAnimation(GameSnapshot snap, int sacrificedHandIndex)
        {
            SetAnimLocked(true);

            // El: feda edilen kart GO'sunu bul (gizleme — yerinde fade), kalanları topla + eski pozisyon
            GameObject sacGO = null;
            var remainingHand = new List<RectTransform>();
            if (playerHandZone != null)
            {
                for (int i = 0; i < playerHandZone.childCount; i++)
                {
                    var child = playerHandZone.GetChild(i) as RectTransform;
                    if (child == null) continue;
                    var cv = child.GetComponent<CardView>();
                    if (cv != null && cv.HandIndex == sacrificedHandIndex) { sacGO = child.gameObject; continue; }
                    remainingHand.Add(child);
                }
            }
            remainingHand.Sort((a, b) => a.anchoredPosition.x.CompareTo(b.anchoredPosition.x));
            var handOldPos = remainingHand.ConvertAll(r => r.anchoredPosition);
            Vector2[] handTargets = remainingHand.Count > 0 && handLayout != null
                ? handLayout.CalculatePositions(remainingHand.Count)
                : new Vector2[0];

            float sacDur = 0.4f, sacElapsed = 0f;
            while (sacElapsed < sacDur)
            {
                sacElapsed += Time.deltaTime;
                float t    = Mathf.Clamp01(sacElapsed / sacDur);
                float ease = 1f - Mathf.Pow(1f - t, 3f);
                if (sacGO != null) SetChildrenAlpha(sacGO, 1f - t);   // feda kartı yerinde (2.4x seçili konumda) fade
                for (int i = 0; i < remainingHand.Count && i < handTargets.Length; i++)
                {
                    if (remainingHand[i] == null) continue;
                    remainingHand[i].anchoredPosition = Vector2.LerpUnclamped(handOldPos[i], handTargets[i], ease);
                }
                yield return null;
            }

            if (sacGO != null) sacGO.SetActive(false);
            RefreshHand(snap);
            SetAnimLocked(false);
            UpdateGlows();   // feda sonrası mana arttı → yeni oynanabilir kartların playable saber'ını tazele (input açıldıktan SONRA)
        }

        IEnumerator PlayMinionCardAnimation(GameSnapshot snap, Vector3 startWorld, int playedHandIndex = -1)
        {
            SetAnimLocked(true);
            int n = snap.Player.Board.Count;
            if (n == 0 || playerBoardLayout == null) { RefreshHand(snap); RefreshPlayerBoard(snap); SetAnimLocked(false); yield break; }

            // Warcry stat badge: oynanan minyon warcry ise, etkilenecek minyonların ÖNCEKİ stat'larını
            // yakala (her iki board — friendly buff veya enemy debuff). Opponent board bu noktadan sonra
            // (Refresh içinde) güncellenir; player board aşağıda RefreshPlayerBoard ile.
            bool playedWarcry  = snap.Player.Board[n - 1].Card?.HasAbility("warcry") == true;
            var  warcryBefore  = playedWarcry ? CaptureBoardStats(player: true, opponent: true) : null;

            var canvas  = GetComponentInParent<Canvas>();
            var boardRT = (RectTransform)playerBoardZone;

            // ── El kartları: oynanan kartı gizle, kalanları kaydır ──
            // Sibling index yerine HandIndex ile bul — seçilen kart SetAsLastSibling
            // yapıldığından sibling index == hand index garantisi yoktur.
            var remainingHand  = new List<RectTransform>();
            var handOldPos     = new List<Vector2>();
            for (int i = 0; i < playerHandZone.childCount; i++)
            {
                var child = playerHandZone.GetChild(i) as RectTransform;
                if (child == null) continue;
                var cv = child.GetComponent<CardView>();
                if (cv != null && cv.HandIndex == playedHandIndex)
                {
                    child.gameObject.SetActive(false); // flyGO yerine geçer
                    continue;
                }
                remainingHand.Add(child);
                handOldPos.Add(child.anchoredPosition);
            }
            // X'e göre sırala (layout ile aynı mantık)
            remainingHand.Sort((a, b) => a.anchoredPosition.x.CompareTo(b.anchoredPosition.x));
            // Sıralama sonrası oldPos'u yeniden al
            handOldPos = remainingHand.ConvertAll(r => r.anchoredPosition);
            Vector2[] handTargets = remainingHand.Count > 0
                ? handLayout.CalculatePositions(remainingHand.Count)
                : new Vector2[0];

            // ── Board minyonları: topla, kaydır ──────────────────
            var existingMinions = new List<RectTransform>();
            foreach (RectTransform child in playerBoardZone)
                existingMinions.Add(child);
            existingMinions.Sort((a, b) => a.anchoredPosition.x.CompareTo(b.anchoredPosition.x));

            var oldPositions = new Vector2[existingMinions.Count];
            for (int i = 0; i < existingMinions.Count; i++)
                oldPositions[i] = existingMinions[i].anchoredPosition;

            Vector2[] boardPositions = playerBoardLayout.CalculatePositions(n);
            Vector2   targetLocal    = boardPositions[n - 1];
            float     descriptionAreaOffset = 50f;
            Vector3   endWorld       = boardRT.TransformPoint(new Vector3(targetLocal.x, targetLocal.y - descriptionAreaOffset, 0f));

            // Flying card: canvas'a bağlı, kart görünümünde
            var flyGO   = Instantiate(cardPrefab, canvas.transform);
            flyGO.transform.SetAsLastSibling();
            PlayCardPlaceSound(snap.Player.Board.Count > 0 ? snap.Player.Board[snap.Player.Board.Count - 1]?.Card : null,
                               focus: flyGO.transform as RectTransform);   // glow uçan kartı takip etsin
            var flyView = flyGO.GetComponent<CardView>();
            if (flyView != null)
            {
                flyView.Setup(snap.Player.Board[n - 1].Card, -1);
                flyView.StopAllCoroutines();
                flyView.cardButton?.onClick.RemoveAllListeners();
            }
            var flyRT      = flyGO.GetComponent<RectTransform>();
            float flyBase  = handLayout.CardScaleFor(flyRT);   // sizeDelta'ya dokunma → native kalsın
            flyRT.pivot     = new Vector2(0.5f, 0.5f);
            flyRT.localScale = new Vector3(1.8f * flyBase, 1.8f * flyBase, 1f);
            flyGO.transform.position = startWorld;

            // targetScale = board footprint / kartın NATIVE genişliği → uçan kart board minyon boyutuna oturur.
            float targetScale = playerBoardLayout.cardWidth / handLayout.cardWidth * flyBase;
            Vector3 controlPoint = (startWorld + endWorld) / 2f + Vector3.up * 10f;

            float moveDuration = 0.5f;
            float elapsed      = 0f;
            while (elapsed < moveDuration)
            {
                elapsed += Time.deltaTime;
                float t    = Mathf.Clamp01(elapsed / moveDuration);
                float ease = 1f - Mathf.Pow(1f - t, 3f);

                float u = ease;
                Vector3 pos = (1 - u) * (1 - u) * startWorld
                            + 2 * (1 - u) * u * controlPoint
                            + u * u * endWorld;
                flyGO.transform.position = pos;

                float s = Mathf.Lerp(1.8f * flyBase, targetScale, ease);
                flyRT.localScale = new Vector3(s, s, 1f);

                // Board minyonlarını kaydır
                for (int i = 0; i < existingMinions.Count && i < boardPositions.Length; i++)
                {
                    if (existingMinions[i] == null) continue;
                    existingMinions[i].anchoredPosition = Vector2.LerpUnclamped(oldPositions[i], boardPositions[i], ease);
                }

                // El kartlarını kaydır
                for (int i = 0; i < remainingHand.Count && i < handTargets.Length; i++)
                {
                    if (remainingHand[i] == null) continue;
                    remainingHand[i].anchoredPosition = Vector2.LerpUnclamped(handOldPos[i], handTargets[i], ease);
                }

                yield return null;
            }

            // El ve board'u yenile — crossfade sırasında shadow açılmasın
            RefreshHand(snap);
            RefreshPlayerBoard(snap, enableShadows: false);

            // Deferred destroy nedeniyle childCount eski GO'ları da içerir.
            // Yeni minyon GO'sunu MinionId ile bul (son child güvenilir değil).
            string newMinionId = snap.Player.Board[n - 1].InstanceId;
            GameObject newMinionGO = null;
            foreach (Transform child in playerBoardZone)
            {
                if (!child.gameObject.activeSelf) continue;
                var mv = child.GetComponent<MinionView>();
                if (mv?.MinionId == newMinionId) { newMinionGO = child.gameObject; break; }
            }
            if (newMinionGO != null) { SetChildrenAlpha(newMinionGO, 0f); PlaySummonVfx(newMinionGO); }   // iniş anında (crossfade başı)

            // Karta özel ses (ör. Royal Lion kükreme) crossfade ile BAŞLAR — minyon belirmeye
            // başladığı an. Toplam gecikme 0.5s (yalnız uçuş); crossfade'in bitmesini beklemez.
            CardData boardCard = snap.Player.Board.Count > 0 ? snap.Player.Board[snap.Player.Board.Count - 1]?.Card : null;
            PlayCardSpecificSound(boardCard);

            // Crossfade: flying card out, minyon in
            float fadeDuration = 0.25f;
            elapsed = 0f;
            while (elapsed < fadeDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / fadeDuration);
                SetChildrenAlpha(flyGO,      1f - t);
                if (newMinionGO != null) SetChildrenAlpha(newMinionGO, t);
                yield return null;
            }

            Destroy(flyGO);
            if (newMinionGO != null) SetChildrenAlpha(newMinionGO, 1f);

            if (boardCard?.HasAbility("warcry") == true && audioSource != null && warcryClip != null)
                audioSource.PlayOneShot(warcryClip);

            // Warcry buff/debuff badge'leri — her iki board artık final (opponent Refresh'te, player 2045'te).
            if (playedWarcry && warcryBefore != null)
            {
                ShowWarcryStatBadges(playerBoardZone,   warcryBefore);
                ShowWarcryStatBadges(opponentBoardZone, warcryBefore);
            }
            // Warcry hasar badge'leri — oyuncu oynuyor → caster'ın rakibi = OPPONENT hero/minyon.
            if (snap.WarcryDamage != null && snap.WarcryDamage.Count > 0)
            {
                // Opponent board ana Refresh'te ERTELENDİ (playerWarcryDamage) → hedef minyon HÂLÂ canlı,
                // shadow olsa bile. Önce badge, SONRA ölüm/HP (anim-önce-stat). Hero hedefi de kapsanır.
                ShowWarcryDamageBadges(snap.WarcryDamage, opponentHeroView);
                yield return new WaitForSeconds(0.5f);
                // Warcry bir dirge'li minyon öldürdüyse dirge diğer minyonlara hasar verdi → badge göster.
                if (snap.DirgeEvents?.Count > 0 || snap.DirgeStatChanges?.Count > 0 || snap.DirgeHeals?.Count > 0) { ShowDirgeBadges(snap); yield return new WaitForSeconds(0.85f); ApplyDirgeHeroHp(snap); }
                yield return StartCoroutine(SlideBoardToNewPositions(opponentBoardZone, opponentBoardLayout, snap.Opponent.Board));
                RefreshOpponentBoardStatsOnly(snap);   // hayatta kalan hedefin HP'si (recreate yok)
            }

            // Heal warcry (ör. Elf Druid: buff_health + dost hero) — oyuncu KENDİ hero'sunu iyileştirdi.
            // Yeşil saber + heal badge (heal_hero hero power'ı gibi). Pre-heal'e çek → badge → post-heal (badge önce, stat sonra).
            var pHealAb = boardCard?.special_abilities?.Find(a => a.type == "warcry" && a.target == "hero");
            if (pHealAb != null && playerHeroView != null)
            {
                int hv = pHealAb.value > 0 ? pHealAb.value : 1;
                playerHeroView.Refresh(snap.Player.Hero, snap.Player.Health - hv, snap.Player.Armor);
                playerHeroView.FlashGlow(SaberPreset.SpellRegen);
                playerHeroView.ShowHeal(hv);
                yield return new WaitForSeconds(0.5f);
                playerHeroView.Refresh(snap.Player.Hero, snap.Player.Health, snap.Player.Armor);
            }

            EnablePlayerBoardShadows();
            SetAnimLocked(false);
            UpdateGlows();
            // Oyuncu minyon oynayarak kazandıysa (ör. Battlemage warcry'si rakip hero'yu öldürdü) victory paneli
            // tetiklenmeli. Bu coroutine EnqueueAnim DEĞİL (StartCoroutine) → DrainAnimQueue'nun game-over kontrolü
            // çalışmaz; burada açıkça çağır. (Defeat = opponent yolu PlayOpponentTurnAnimations'ta zaten kontrol eder.)
            if (snap.Status == "finished") PlayGameOverSound();
        }

        // ── Play Opponent Turn Animations ─────────────────────
        // draw → 1s → play1 → 1s → play2 … (hepsi sırayla, tek coroutine)

        IEnumerator PlayOpponentTurnAnimations(GameSnapshot snap, int prevBoardCount,
                                               bool didDraw, List<OpponentEvent> minionEvents,
                                               List<OpponentEvent> spellEvents,
                                               List<OpponentEvent> attackEvents,
                                               List<OpponentEvent> heroPowerEvents,
                                               List<OpponentEvent> sacrificeEvents,
                                               int playerDrawCount = 0)
        {
            SetMutCtx($"PlayOppAnim:RUN turn={snap.Turn} minionEv={minionEvents.Count} atkEv={attackEvents.Count}");
            var canvas        = GetComponentInParent<Canvas>();
            var boardRT       = (RectTransform)opponentBoardZone;
            var hl            = opponentHandLayout != null ? opponentHandLayout : handLayout;
            // Saldırı fazı başlamadan önceki board — ölmüş saldırganlar bu listede var
            var preAttackBoard = (snap.OpponentBoardBeforeAttacks != null && snap.OpponentBoardBeforeAttacks.Count > 0)
                ? snap.OpponentBoardBeforeAttacks
                : snap.Opponent.Board;

            AnimDiag($"ENTRY turn={snap.Turn} prevBoardCnt={prevBoardCount} minionEv={minionEvents.Count} atkEv={attackEvents.Count} " +
                     $"preAtkOppCnt={(snap.OpponentBoardBeforeAttacks?.Count ?? -1)} finalOppCnt={snap.Opponent.Board.Count} " +
                     $"animQ={_animQueue.Count} attackAnim={_attackAnimating} pendingRefresh={(_pendingBoardRefreshSnap != null)} " +
                     $"atkIds=[{string.Join(",", attackEvents.ConvertAll(e => e.AttackerInstanceId))}]");

            // Opponent saldırıları varsa hero HP'yi BU snapshot'taki İLK hero-saldırısının ÖNCESİ değerine çek —
            // her impact'te artımlı iner. İlk yield öncesi çalışır (görsel flash yok).
            // NOT: eskiden tur-başı PlayerHealthBeforeOpponentTurn'e çekiyordu. PvP'de her saldırı AYRI snapshot
            // olduğu için 2.+ saldırıda tur-başı değeri BAYAT kalıp HP'yi yukarı zıplatıyordu (ör. 16→20→11).
            // Doğru taban = ilk hero-saldırısının sonrası HP + saldıranın hasarı; tur-başı ile clamp'lı (armor overshoot'a karşı).
            // CPU turunda tüm saldırılar tek snapshot'ta → ilk saldırının PlayerHealthAfter+hasar zaten tur-başı = doğru.
            if (attackEvents.Count > 0 && playerHeroView != null)
            {
                var firstHeroAtk = attackEvents.Find(e => e.TargetId == "hero");
                if (firstHeroAtk != null)
                {
                    var atkData = preAttackBoard.Find(m => m.InstanceId == firstHeroAtk.AttackerInstanceId);
                    int dmg = atkData?.Attack ?? 0;
                    int baseline = Mathf.Min(firstHeroAtk.PlayerHealthAfter + dmg, snap.PlayerHealthBeforeOpponentTurn);
                    // Armor baseline'ı da per-attack olmalı. Health gibi: PvP'de her saldırı AYRI snapshot →
                    // tur-başı armor (PlayerArmorBeforeOpponentTurn) 2.+ saldırıda BAYAT kalıp armor'ı yukarı
                    // zıplatıyordu (5→2→5→0 flicker). Bu saldırının soğurduğu armor = hasar − giden health;
                    // saldırı-öncesi armor = PlayerArmorAfter + soğurulan (tur-başı ile [0..] clamp'li).
                    int healthLost    = Mathf.Max(0, baseline - firstHeroAtk.PlayerHealthAfter);
                    int armorBaseline = Mathf.Clamp(firstHeroAtk.PlayerArmorAfter + (dmg - healthLost), 0, snap.PlayerArmorBeforeOpponentTurn);
                    playerHeroView.Refresh(snap.Player.Hero, baseline, armorBaseline);
                }
            }

            // ── 0. Opponent regen: badge → health güncelle → bekle ──
            if (snap.OpponentRegenHeals != null && snap.OpponentRegenHeals.Count > 0)
            {
                // Opponent board şu an önceki turn'ün health değerlerini gösteriyor (pre-regen) — doğru
                yield return StartCoroutine(ShowOpponentRegenBadges(snap));
                // Badge bitti → post-regen health'e güncelle
                foreach (Transform child in opponentBoardZone)
                {
                    var mv = child.GetComponent<MinionView>();
                    if (mv == null) continue;
                    if (snap.OpponentRegenHeals.ContainsKey(mv.MinionId))
                    {
                        var m = snap.Opponent.Board.Find(b => b.InstanceId == mv.MinionId);
                        if (m != null) mv.UpdateHealth(m.Health);
                    }
                }
                yield return new WaitForSeconds(0.5f);
            }

            // ── 1. Kart çekme animasyonu ──────────────────
            var oppBack = OpponentCardBack();
            if (didDraw && opponentDeckPileRect != null && oppBack != null)
            {
                // Draw öncesi görsel el sayısını yakala
                int visualHandBefore = opponentHandZone != null ? opponentHandZone.childCount : 0;

                yield return StartCoroutine(DrawOpponentCardAnimation(snap, refreshHand: false));

                // Flying card destroy edildi — kalıcı olarak +1 kartı göster (ara durum)
                RefreshOpponentHandForCount(visualHandBefore + 1);

                if (minionEvents.Count > 0)
                    yield return new WaitForSeconds(1f);
            }

            // ── 1.5 Opponent sacrifice: elden bir kartı OLDUĞU YERDE fade out + kalan el DÜZGÜN reflow (ışınlanma yok). ──
            // Ayrı uçan-kopya YOK → gerçek el kartı yerinde solur (pivot/pozisyon kayması olmaz, "yukarı uçma" gitti).
            if (sacrificeEvents.Count > 0 && opponentHandZone != null)
            {
                for (int s = 0; s < sacrificeEvents.Count; s++)
                {
                    PlaySacrificeSound();

                    // Elden orta kartı seç (GİZLEME — yerinde fade edilecek)
                    GameObject sacGO = null;
                    var sacActive = new List<Transform>();
                    for (int j = 0; j < opponentHandZone.childCount; j++)
                    {
                        var c = opponentHandZone.GetChild(j);
                        if (c.gameObject.activeSelf) sacActive.Add(c);
                    }
                    if (sacActive.Count > 0) sacGO = sacActive[sacActive.Count / 2].gameObject;

                    // Kalan el (feda kartı hariç) + eski/yeni pozisyon (düzgün reflow — minion-oynama deseni)
                    var sacRemaining = new List<RectTransform>();
                    for (int j = 0; j < opponentHandZone.childCount; j++)
                    {
                        var child = opponentHandZone.GetChild(j) as RectTransform;
                        if (child == null || !child.gameObject.activeSelf) continue;
                        if (sacGO != null && child.gameObject == sacGO) continue;   // feda kartı reflow'a girmez
                        sacRemaining.Add(child);
                    }
                    sacRemaining.Sort((a, b) => a.anchoredPosition.x.CompareTo(b.anchoredPosition.x));
                    var sacOldPos  = sacRemaining.ConvertAll(r => r.anchoredPosition);
                    var sacTargets = sacRemaining.Count > 0 ? CalculateOpponentHandPositions(sacRemaining.Count) : new Vector2[0];

                    float sacDur = 0.4f, sacElapsed = 0f;
                    while (sacElapsed < sacDur)
                    {
                        sacElapsed += Time.deltaTime;
                        float t    = Mathf.Clamp01(sacElapsed / sacDur);
                        float ease = 1f - Mathf.Pow(1f - t, 3f);
                        if (sacGO != null) SetChildrenAlpha(sacGO, 1f - t);   // feda kartı YERİNDE fade (hiç hareket yok)
                        for (int j = 0; j < sacRemaining.Count && j < sacTargets.Length; j++)
                        {
                            if (sacRemaining[j] == null) continue;
                            sacRemaining[j].anchoredPosition = Vector2.LerpUnclamped(sacOldPos[j], sacTargets[j], ease);
                        }
                        yield return null;
                    }
                    if (sacGO != null) sacGO.SetActive(false);
                    RefreshOpponentHand(snap);   // final el sayısına düzgün kur (fade edilen kartı temizler)
                    yield return new WaitForSeconds(0.15f);
                }
            }

            // ── 2. Minyon oynama animasyonları ────────────
            if (minionEvents.Count > 0 && opponentBoardLayout != null)
            {
                // Animasyon boyunca takip ettiğimiz board parçaları (orijinal + placeholder'lar)
                var boardPieces = new List<RectTransform>();
                foreach (RectTransform child in opponentBoardZone)
                    boardPieces.Add(child);
                boardPieces.Sort((a, b) => a.anchoredPosition.x.CompareTo(b.anchoredPosition.x));


                for (int i = 0; i < minionEvents.Count; i++)
                {
                    yield return StartCoroutine(CpuThinkDelay());
                    bool isLast         = i == minionEvents.Count - 1;
                    bool isDirectSummon = minionEvents[i].IsDirectSummon;
                    int  newCount       = prevBoardCount + i + 1;
                    int  minionBoardIdx = prevBoardCount + i;

                    // Hedef pozisyon (her iki path için ortak)
                    Vector2[] positions   = opponentBoardLayout.CalculatePositions(newCount);
                    Vector2   targetLocal = positions[newCount - 1];
                    Vector3   endWorld    = boardRT.TransformPoint(new Vector3(targetLocal.x, targetLocal.y - 50f, 0f));

                    // Mevcut parçaların eski pozisyonları
                    var oldPos = new Vector2[boardPieces.Count];
                    for (int j = 0; j < boardPieces.Count; j++)
                        oldPos[j] = boardPieces[j] != null ? boardPieces[j].anchoredPosition : Vector2.zero;

                    // MinionCard event'te varsa direkt kullan, yoksa board'dan ara
                    var mCard = minionEvents[i].MinionCard
                             ?? (minionBoardIdx < snap.Opponent.Board.Count ? snap.Opponent.Board[minionBoardIdx]?.Card : null);

                    // Her iki path da bu değişkenleri kullanır (hand-fly path'te doldurulur)
                    GameObject hiddenCard = null;
                    GameObject flyGO      = null;

                    if (!isDirectSummon)
                    {
                        // ── Hand-fly path: elden kart seç ve board'a uçur ──────
                        Vector3 startWorld;
                        var oppHandRemaining = new List<RectTransform>();
                        var oppHandOldPos    = new List<Vector2>();

                        if (opponentHandZone != null)
                        {
                            var activeCards = new List<Transform>();
                            for (int j = 0; j < opponentHandZone.childCount; j++)
                            {
                                var c = opponentHandZone.GetChild(j);
                                if (c.gameObject.activeSelf) activeCards.Add(c);
                            }
                            if (activeCards.Count > 0)
                            {
                                var handCard = activeCards[activeCards.Count / 2];
                                startWorld   = handCard.position;
                                handCard.gameObject.SetActive(false);
                                hiddenCard   = handCard.gameObject;
                            }
                            else
                                startWorld = ((RectTransform)opponentHandZone).position;

                            for (int j = 0; j < opponentHandZone.childCount; j++)
                            {
                                var child = opponentHandZone.GetChild(j) as RectTransform;
                                if (child == null || !child.gameObject.activeSelf) continue;
                                oppHandRemaining.Add(child);
                            }
                            oppHandRemaining.Sort((a, b) => a.anchoredPosition.x.CompareTo(b.anchoredPosition.x));
                            oppHandOldPos = oppHandRemaining.ConvertAll(r => r.anchoredPosition);
                        }
                        else
                            startWorld = boardRT.position + Vector3.up * 300f;

                        Vector2[] oppHandTargets = oppHandRemaining.Count > 0
                            ? CalculateOpponentHandPositions(oppHandRemaining.Count)
                            : new Vector2[0];

                        PlayCardPlaceSound(mCard, shake: false);
                        if (mCard?.HasAbility("shadow") != true) PlayCardSpecificSound(mCard);

                        flyGO = new GameObject("OppFlyCard");
                        // RectMask2D'li Board'a (opponentFlyRoot) → board çizgisinde kesilir, ölçek/yol korunur.
                        flyGO.transform.SetParent(opponentFlyRoot != null ? (Transform)opponentFlyRoot : canvas.transform, false);
                        flyGO.transform.SetAsLastSibling();
                        var flyImg    = flyGO.AddComponent<Image>();
                        flyImg.sprite = oppBack;
                        var flyRT     = flyGO.GetComponent<RectTransform>();
                        flyRT.sizeDelta  = new Vector2(hl.cardWidth, hl.cardHeight);
                        flyRT.pivot      = new Vector2(0.5f, 0.5f);
                        flyRT.localScale = Vector3.one;
                        flyGO.transform.position = startWorld;

                        float   targetScale = opponentBoardLayout.cardWidth / hl.cardWidth;
                        Vector3 ctrl        = (startWorld + endWorld) / 2f + Vector3.down * 30f;
                        float   moveDur     = 0.5f;
                        float   elapsed     = 0f;

                        while (elapsed < moveDur)
                        {
                            elapsed += Time.deltaTime;
                            float t    = Mathf.Clamp01(elapsed / moveDur);
                            float ease = 1f - Mathf.Pow(1f - t, 3f);
                            float u    = ease;

                            flyGO.transform.position = (1 - u) * (1 - u) * startWorld
                                                     + 2 * (1 - u) * u * ctrl
                                                     + u * u * endWorld;
                            flyRT.localScale = new Vector3(Mathf.Lerp(1f, targetScale, ease), Mathf.Lerp(1f, targetScale, ease), 1f);

                            for (int j = 0; j < boardPieces.Count && j < positions.Length; j++)
                            {
                                if (boardPieces[j] == null) continue;
                                boardPieces[j].anchoredPosition = Vector2.LerpUnclamped(oldPos[j], positions[j], ease);
                            }
                            for (int j = 0; j < oppHandRemaining.Count && j < oppHandTargets.Length; j++)
                            {
                                if (oppHandRemaining[j] == null) continue;
                                oppHandRemaining[j].anchoredPosition = Vector2.LerpUnclamped(oppHandOldPos[j], oppHandTargets[j], ease);
                            }
                            yield return null;
                        }
                    }
                    else
                    {
                        // ── Direct-summon path: board piece'leri kaydır, kart elden gelmiyor ──
                        // Hero power glow + sound önce oynar, sonra minyon sahaya çıkar
                        if (heroPowerEvents.Count > 0)
                        {
                            opponentHeroView?.FlashGlow(SaberPreset.SpellBuff, 0.6f);
                            PlayHeroPowerSound(snap.Opponent.Hero?.hero_power);
                            yield return new WaitForSeconds(0.5f);
                        }

                        PlayCardPlaceSound(mCard, shake: false);
                        if (mCard?.HasAbility("shadow") != true) PlayCardSpecificSound(mCard);

                        float slideDur = 0.25f;
                        float elapsed  = 0f;
                        while (elapsed < slideDur)
                        {
                            elapsed += Time.deltaTime;
                            float ease = 1f - Mathf.Pow(1f - Mathf.Clamp01(elapsed / slideDur), 3f);
                            for (int j = 0; j < boardPieces.Count && j < positions.Length; j++)
                            {
                                if (boardPieces[j] == null) continue;
                                boardPieces[j].anchoredPosition = Vector2.LerpUnclamped(oldPos[j], positions[j], ease);
                            }
                            yield return null;
                        }
                    }

                    // Epic minyon sahaya indi → ekranı salla (CPU/PVP rakip oynaması için).
                    // Event rarity'sini kullan: shadow minyonda mCard null gelir ama rarity gönderilir.
                    ShakeIfEpicRarity(minionEvents[i].Rarity ?? mCard?.rarity);

                    // Warcry sesi — HER warcry minyon için (sadece son değil). Eskiden sadece isLast bloğunda
                    // çalıyordu → CPU birden fazla minyon oynayınca sadece sonuncusu ses alıyordu (Goblin King bug).
                    if (mCard?.HasAbility("warcry") == true && audioSource != null && warcryClip != null)
                        audioSource.PlayOneShot(warcryClip);

                    // ── MinionView spawn + crossfade (her iki path için ortak) ──
                    if (isLast)
                    {
                        GameObject newMinionGO = null;

                        if (attackEvents.Count > 0 && minionBoardIdx < preAttackBoard.Count && minionPrefab != null)
                        {
                            AnimDiag($"MinionPlay IF-branch create id={preAttackBoard[minionBoardIdx].InstanceId} (idx={minionBoardIdx} prevBoardCnt={prevBoardCount} preAtkCnt={preAttackBoard.Count})");
                            newMinionGO = Instantiate(minionPrefab, opponentBoardZone);
                            var landedView = newMinionGO.GetComponent<MinionView>();
                            landedView?.Setup(preAttackBoard[minionBoardIdx], isOpponent: true);
                            var landedRT2 = newMinionGO.GetComponent<RectTransform>();
                            landedRT2.sizeDelta        = new Vector2(opponentBoardLayout.cardWidth, opponentBoardLayout.cardHeight);
                            landedRT2.anchoredPosition = targetLocal;
                            SetChildrenAlpha(newMinionGO, 0f);
                        }
                        else
                        {
                            AnimDiag($"MinionPlay ELSE-branch (RefreshOpponentBoard → final board'a kurar!) minBoardIdx={minionBoardIdx} preAtkCnt={preAttackBoard.Count} atkEv={attackEvents.Count} prefabNull={(minionPrefab == null)}");
                            RefreshOpponentBoard(snap);
                            RefreshOpponentHand(snap);
                            // Summon edilen minyon FINAL board'da (snap.Opponent.Board) — RefreshOpponentBoard onu kurar.
                            // preAttackBoard (OpponentBoardBeforeAttacks) aynı turda saldırı varsa yeni summon'u İÇERMEZ → idx taşar.
                            var finalBoard = snap.Opponent.Board;
                            string lastId = minionBoardIdx < finalBoard.Count ? finalBoard[minionBoardIdx].InstanceId : null;
                            foreach (Transform ch in opponentBoardZone)
                            {
                                if (!ch.gameObject.activeSelf) continue;
                                var mv = ch.GetComponent<MinionView>();
                                if (mv?.MinionId == lastId) { newMinionGO = ch.gameObject; break; }
                            }
                            if (newMinionGO != null)
                            {
                                var nv = newMinionGO.GetComponent<MinionView>();
                                if (nv?.minionFrameShadow != null) nv.minionFrameShadow.SetActive(false);
                                SetChildrenAlpha(newMinionGO, 0f);
                            }
                        }
                        if (newMinionGO != null) PlaySummonVfx(newMinionGO);   // iniş anında (crossfade başı)

                        float fadeDur2 = 0.25f;
                        float elapsed2 = 0f;
                        while (elapsed2 < fadeDur2)
                        {
                            elapsed2 += Time.deltaTime;
                            float t = Mathf.Clamp01(elapsed2 / fadeDur2);
                            if (flyGO != null) SetChildrenAlpha(flyGO, 1f - t);
                            if (newMinionGO != null) SetChildrenAlpha(newMinionGO, t);
                            yield return null;
                        }

                        if (flyGO != null) Destroy(flyGO);
                        if (hiddenCard != null) { Destroy(hiddenCard); hiddenCard = null; }
                        if (newMinionGO != null)
                        {
                            SetChildrenAlpha(newMinionGO, 1f);
                            var nv = newMinionGO.GetComponent<MinionView>();
                            if (nv?.minionFrameShadow != null) nv.minionFrameShadow.SetActive(true);
                        }
                    }
                    else
                    {
                        // Ara minyon: gerçek MinionView spawn et + crossfade, sonra bekle
                        GameObject    landedGO = null;
                        RectTransform landedRT = null;

                        if (minionBoardIdx >= preAttackBoard.Count)
                            Debug.LogError($"[OppMinionPlay] Board index out of range! minionBoardIdx={minionBoardIdx} preAttackBoard.Count={preAttackBoard.Count}");
                        if (minionBoardIdx < preAttackBoard.Count && minionPrefab != null)
                        {
                            landedGO = Instantiate(minionPrefab, opponentBoardZone);
                            var landedView = landedGO.GetComponent<MinionView>();
                            landedView?.Setup(preAttackBoard[minionBoardIdx], isOpponent: true);
                            landedRT = landedGO.GetComponent<RectTransform>();
                            landedRT.sizeDelta        = new Vector2(opponentBoardLayout.cardWidth, opponentBoardLayout.cardHeight);
                            landedRT.anchoredPosition = targetLocal;
                            SetChildrenAlpha(landedGO, 0f);
                            boardPieces.Add(landedRT);
                        }
                        else
                        {
                            var ph = new GameObject("OppBoardPH");
                            ph.transform.SetParent(opponentBoardZone, false);
                            landedRT = ph.AddComponent<RectTransform>();
                            landedRT.sizeDelta        = new Vector2(opponentBoardLayout.cardWidth, opponentBoardLayout.cardHeight);
                            landedRT.anchoredPosition = targetLocal;
                            boardPieces.Add(landedRT);
                        }
                        if (landedGO != null) PlaySummonVfx(landedGO);   // iniş anında (crossfade başı)

                        float fadeDur2 = 0.25f;
                        float elapsed2 = 0f;
                        while (elapsed2 < fadeDur2)
                        {
                            elapsed2 += Time.deltaTime;
                            float t = Mathf.Clamp01(elapsed2 / fadeDur2);
                            if (flyGO != null) SetChildrenAlpha(flyGO, 1f - t);
                            if (landedGO != null) SetChildrenAlpha(landedGO, t);
                            yield return null;
                        }
                        if (flyGO != null) Destroy(flyGO);
                        if (hiddenCard != null) { Destroy(hiddenCard); hiddenCard = null; }
                        if (landedGO != null)
                        {
                            SetChildrenAlpha(landedGO, 1f);
                            var lv = landedGO.GetComponent<MinionView>();
                            if (lv?.minionFrameShadow != null) lv.minionFrameShadow.SetActive(true);
                            // (warcry sesi artık döngü içinde her minyon için çalıyor — buradan kaldırıldı)
                        }

                        yield return new WaitForSeconds(0.5f);
                    }
                }

                // Warcry vb. ile oynanan minyonların buff'ladığı DİĞER minyonların stat'ları
                // minyon yere indikten HEMEN sonra yansısın. Saldırı varken (isLast IF-branch)
                // minyon-play sonrası hiç stat refresh yoktu → buff end-turn'e / saldırıya kadar
                // bekliyordu. OpponentBoardBeforeAttacks buff'ı içerir (server warcry sonrası,
                // saldırılardan önce yakalar) → saldırı animasyonlarından önceki doğru stat.
                RefreshOpponentBoardStatsOnly(snap);
                // Warcry badge'leri: SADECE bu minyon event'lerinin kendi statChanges'ından (server'dan gelir).
                // Snapshot diff DEĞİL → aynı turdaki büyü/saldırı ile karışmaz; her hamle kendi badge'ini gösterir.
                ShowWarcryBadgesFromEvents(minionEvents);
                // Rakip warcry'si PLAYER hero'ya hasar verdiyse (enemy_hero — ör. Crossbow Marksman / Battlemage): badge
                // ShowWarcryBadgesFromEvents'te gösterildi → HP stat'ını da uygula (anim-önce-stat). Bu blok player hero
                // HP'yi hiç güncellemiyordu, snapshot deferPlayerHp ile geldiği için hasar ancak sıra player'a geçince
                // (sonraki snapshot) görünüyordu. Değer server'dan (snap.Player.Health/Armor, armor-split dahil) — client'ta
                // hesaplanmaz. Guard: SADECE saldırı/büyü/hero-power yoksa → PvP'de warcry ayrı snapshot (hep doğru);
                // CPU combined'da o bloklar player HP'yi kendi baseline'ıyla sürer, çift-uygulama/erken-düşme olmasın.
                bool oppWarcryHitPlayerHero = minionEvents.Exists(e =>
                    e?.WarcryDamage?.Exists(d => d != null && d.TargetId == "enemy_hero" && d.Damage > 0) ?? false);
                if (oppWarcryHitPlayerHero && attackEvents.Count == 0 && spellEvents.Count == 0
                    && heroPowerEvents.Count == 0 && playerHeroView != null)
                {
                    yield return new WaitForSeconds(0.5f);
                    playerHeroView.Refresh(snap.Player.Hero, snap.Player.Health, snap.Player.Armor);
                }
                // Heal warcry (ör. Elf Druid: buff_health + dost hero) — rakip KENDİ hero'sunu iyileştirdi.
                // heal_hero hero power'ı gibi: pre-heal'e çek → yeşil saber + heal badge → post-heal.
                var oHealEv = minionEvents.Find(e => e?.MinionCard?.special_abilities?.Find(a => a.type == "warcry" && a.target == "hero") != null);
                if (oHealEv != null && opponentHeroView != null)
                {
                    var oAb = oHealEv.MinionCard.special_abilities.Find(a => a.type == "warcry" && a.target == "hero");
                    int ohv = oAb.value > 0 ? oAb.value : 1;
                    opponentHeroView.Refresh(snap.Opponent.Hero, snap.Opponent.Health - ohv, snap.Opponent.Armor);
                    opponentHeroView.FlashGlow(SaberPreset.SpellRegen);
                    opponentHeroView.ShowHeal(ohv);
                    yield return new WaitForSeconds(0.5f);
                    opponentHeroView.Refresh(snap.Opponent.Hero, snap.Opponent.Health, snap.Opponent.Armor);
                }
                // Warcry bir dirge'li minyon öldürdüyse dirge diğer minyonlara hasar verdi → badge göster.
                if (snap.DirgeEvents?.Count > 0 || snap.DirgeStatChanges?.Count > 0 || snap.DirgeHeals?.Count > 0) { ShowDirgeBadges(snap); yield return new WaitForSeconds(0.85f); }
                // Warcry stat badge'i (BadgeAnimDuration) bu ADIM içinde tamamlansın → adım ortada bitip
                // sonraki refresh'te (turn-handoff PlayerTurnStartDeferred / sonraki step) KESİLMESİN.
                if (minionEvents.Exists(e => (e.WarcryStatChanges?.Count ?? 0) > 0))
                    yield return new WaitForSeconds(BadgeAnimDuration);
            }
            else
            {
                // Minyon yok — el güncelle; saldırı varsa board'u ertelenmiş olarak bırak (MinionView'lar zaten yerinde)
                // Spell event varsa el sayısını spell animasyonu güncelleyecek — şimdi refresh etme (ışınlanma olur)
                if (spellEvents.Count == 0)
                    RefreshOpponentHand(snap);
                // Spell VEYA hero power varsa board'u BURADA refresh etme → animasyondan ÖNCE stat'lar
                // değişirdi (per-action CPU spell: "önce stat arttı"; hero power buff: stat zıplar, badge
                // görünmez). İlgili bölüm (aşağıda) animasyon/badge SONRASI refresh eder.
                if (attackEvents.Count == 0 && spellEvents.Count == 0 && heroPowerEvents.Count == 0)
                    RefreshOpponentBoard(snap);
            }

            // ── 2b. Opponent spell animasyonları ─────────
            if (spellEvents.Count > 0)
            {
                // Spell öncesi hero HP baseline'ı EKRANDAKİ değerde bırakılır (reset YOK). Eskiden tur-başı
                // PlayerHealthBeforeOpponentTurn'e çekiyordu; PvP'de saldırı AYRI snapshot olduğu için (ör. saldırı 19→16,
                // SONRA ayrı spell snapshot'ı) tur-başı değeri BAYAT kalıp HP'yi 16→19 zıplatıyordu — attack bloğundaki
                // (satır ~3224) per-action bug'ın spell karşılığı. deferPlayerHp zaten pre-spell değeri ekranda tutar; aşağıda
                // 3730 post-spell'i uygular. CPU combined'da 3224 attack-baseline zaten tur-başını set etmişti → etkisiz.

                foreach (var ev in spellEvents)
                {
                    if (ev.SpellCard == null) { yield return null; continue; }
                    yield return StartCoroutine(CpuThinkDelay());

                    Vector3 spellStartWorld = opponentHandZone != null
                        ? ((RectTransform)opponentHandZone).position
                        : Vector3.zero;
                    PlaySpellSound(ev.SpellCard);
                    ShakeIfEpic(ev.SpellCard);
                    yield return StartCoroutine(PlaySpellCardAnimation(snap, spellStartWorld, spellCard: ev.SpellCard));

                    // Badge'ler: opponent caster
                    yield return StartCoroutine(ShowSpellBadges(ev.SpellCard, playerIsCasting: false, targetMinionId: ev.SpellTargetId));

                    // Rakip büyüsü KENDİ hero HP'sini değiştirmiş olabilir (heal büyüsü, ör. Recover: hero'ya +N can).
                    // deferOppHp ana Refresh'ten aldı → sahibi BU animasyon: badge SONRASI HP'yi uygula (badge→stat).
                    // Hasar/buff büyüsünde rakip hero HP'si değişmez → aynı değeri set eder, zararsız.
                    opponentHeroView?.Refresh(snap.Opponent.Hero, snap.Opponent.Health, snap.Opponent.Armor);

                    // Dirge hasar badge'leri — büyü bir dirge'li minyon öldürdüyse dirge diğer minyonlara hasar verdi.
                    // Hedefler hâlâ sahada (slide ÖNCESİ) → badge göster, SONRA ölüm/refresh. (Kural: hasar badge'siz verilmez.)
                    if (snap.DirgeEvents?.Count > 0 || snap.DirgeStatChanges?.Count > 0 || snap.DirgeHeals?.Count > 0)
                    {
                        ShowDirgeBadges(snap);
                        yield return new WaitForSeconds(0.85f);
                    }

                    // Board'u yenile: attack event varsa minyon nesnelerine dokunma (saldırı animasyonu için zone'da kalmalı)
                    // Sadece stat göstergelerini güncelle — buff/debuff spell sonrası ATK/HP görünsün
                    if (attackEvents.Count == 0)
                    {
                        // Spell ölümleri ANİMASYONLU olmalı (ışınlanma değil): badge gösterildi → ölü minyonlar
                        // yavaşça küçülüp kaybolur + survivor'lar kayar (her iki board paralel), SONRA full refresh.
                        var slideP = StartCoroutine(SlideBoardToNewPositions(playerBoardZone,   playerBoardLayout,   snap.Player.Board));
                        var slideO = StartCoroutine(SlideBoardToNewPositions(opponentBoardZone, opponentBoardLayout, snap.Opponent.Board));
                        yield return slideP;
                        yield return slideO;
                        RefreshPlayerBoard(snap);
                        RefreshOpponentBoard(snap);
                    }
                    else
                    {
                        RefreshOpponentBoardStatsOnly(snap);
                        RefreshPlayerBoardStatsOnly(snap);
                        if (snap.AegisAbsorbedIds?.Count > 0 && audioSource != null && aegisAbsorbClip != null)
                            audioSource.PlayOneShot(aegisAbsorbClip);
                    }

                    // Draw animasyonları: spell "draw" ability içeriyorsa her kart için ayrı anim
                    if (ev.SpellCard.special_abilities != null)
                    {
                        int totalDraw = 0;
                        foreach (var ab in ev.SpellCard.special_abilities)
                            if (ab.type == "draw") totalDraw += ab.value;

                        for (int d = 0; d < totalDraw; d++)
                        {
                            // Animasyon öncesi aktif kart sayısını yakala (turn-start draw ile aynı pattern)
                            int activeBefore = 0;
                            foreach (Transform ch in opponentHandZone)
                                if (ch.gameObject.activeSelf) activeBefore++;

                            yield return StartCoroutine(DrawOpponentCardAnimation(snap, refreshHand: false));

                            // Flying back destroy edildi — zone'a placeholder ekle, sonraki animasyon doğru konuma gitsin
                            RefreshOpponentHandForCount(activeBefore + 1);

                            if (d < totalDraw - 1) yield return new WaitForSeconds(0.3f);
                        }

                        if (totalDraw > 0)
                            RefreshOpponentHand(snap);
                    }

                    yield return new WaitForSeconds(0.5f);
                }

                // Spell'ler bitti → opponent elini senkronize et (draw yoksa da sayım doğru olsun)
                RefreshOpponentHand(snap);

                // Tüm spell'ler bitti → hero HP'yi post-spell değerine güncelle
                // (attack eventi varsa saldırı impact'leri üzerine yazar)
                playerHeroView?.Refresh(snap.Player.Hero, snap.PlayerHealthAfterSpells, snap.PlayerArmorAfterSpells);
            }

            // ── 2c. Opponent hero power ───────────────────
            if (heroPowerEvents.Count > 0)
            {
                bool hpIsSummon = snap.Opponent.Hero?.hero_power?.type == "summon";
                foreach (var ev in heroPowerEvents)
                {
                    // Summon tipi hero power: glow + sound zaten direct-summon animasyonunda çalındı
                    if (hpIsSummon) continue;

                    yield return StartCoroutine(CpuThinkDelay());

                    // Hero power butonunu kısa flash ile göster
                    opponentHeroView?.FlashGlow(SaberPreset.SpellBuff, 0.6f);
                    PlayHeroPowerSound(snap.Opponent.Hero?.hero_power);

                    string hpType = snap.Opponent.Hero?.hero_power?.type;
                    int    hpVal  = snap.Opponent.Hero?.hero_power?.value ?? 0;

                    // Heal tipi: rakip KENDİ hero'sunu iyileştirdi → yeşil saber/tint + heal badge (heal büyüleri gibi).
                    // Ana Refresh HP'yi post-heal yaptı; pre-heal'e çek → badge → post-heal (badge önce, sonra stat).
                    if (hpType == "heal_hero")
                    {
                        opponentHeroView?.Refresh(snap.Opponent.Hero, snap.Opponent.Health - hpVal, snap.Opponent.Armor);
                        opponentHeroView?.FlashGlow(SaberPreset.SpellRegen);
                        opponentHeroView?.ShowHeal(hpVal);
                        SpawnVfx(heroPowerHealVfx, opponentHeroView?.VfxAnchor);
                        yield return new WaitForSeconds(0.5f);
                        opponentHeroView?.Refresh(snap.Opponent.Hero, snap.Opponent.Health, snap.Opponent.Armor);
                    }
                    // Armor tipi (ör. Human hero power): rakip KENDİ hero'suna +N armor. Glow yukarıda (SpellBuff) gösterildi;
                    // armor STAT'ı deferred main Refresh'e kalıp player turnunda geç yansıyordu → glow SONRASI uygula (anim→stat).
                    else if (hpType == "armor")
                    {
                        SpawnVfx(heroPowerArmorVfx, opponentHeroView?.VfxAnchor);
                        yield return new WaitForSeconds(0.5f);
                        opponentHeroView?.Refresh(snap.Opponent.Hero, snap.Opponent.Health, snap.Opponent.Armor);
                    }
                    // Self-damage tipi (Inferno self_damage_draw): rakip KENDİ hero'suna N hasar (+ kart çeker). Damage badge
                    // KENDİ hero'sunda + kırmızı glow; HP deferred main Refresh'e kalıp player turnunda geç yansıyordu → badge SONRASI uygula.
                    else if (hpType == "self_damage_draw")
                    {
                        opponentHeroView?.ShowDamage(hpVal);
                        opponentHeroView?.FlashGlow(SaberPreset.SpellDamage);
                        yield return new WaitForSeconds(0.5f);
                        opponentHeroView?.Refresh(snap.Opponent.Hero, snap.Opponent.Health, snap.Opponent.Armor);
                    }
                    // Damage tipi: player minyonu/hero'ya badge (refresh ÖNCESİ — hedef PLAYER board, erken
                    // RefreshOpponentBoard'dan etkilenmez; ShowDamage sonra RefreshPlayerBoard ile HP düşer).
                    else if (hpType != "buff_attack_random" && hpType != "buff_attack_all" && !string.IsNullOrEmpty(ev.TargetId))
                    {
                        if (ev.TargetId == "hero")
                        {
                            playerHeroView?.ShowDamage(hpVal);
                            playerHeroView?.FlashGlow(SaberPreset.SpellDamage);   // kırmızı hasar flash'ı (player path ile aynı)
                            SpawnVfx(heroPowerDamageVfx, playerHeroView?.VfxAnchor);
                            playerHeroView?.Refresh(snap.Player.Hero, ev.PlayerHealthAfter, ev.PlayerArmorAfter);
                        }
                        else
                        {
                            foreach (Transform child in playerBoardZone)
                            {
                                var mv = child.GetComponent<MinionView>();
                                if (mv != null && mv.MinionId == ev.TargetId)
                                {
                                    // Badge + flash GUARD DIŞINDA → hedef ölse de gösterilir (2 hasar minyonu öldürünce
                                    // m null oluyordu → badge hiç çıkmazdı). Hayatta kalırsa HP güncelle; ölürse RefreshPlayerBoard siler.
                                    mv.ShowDamage(hpVal);
                                    mv.FlashGlow(SaberPreset.SpellDamage);
                                    SpawnVfx(heroPowerDamageVfx, mv.VfxAnchor);
                                    var m = snap.Player.Board.Find(b => b.InstanceId == ev.TargetId);
                                    if (m != null) mv.UpdateHealth(m.Health);
                                    break;
                                }
                            }
                        }
                        yield return new WaitForSeconds(BadgeAnimDuration);   // KRİTİK: badge/flash görünsün → RefreshPlayerBoard onu SİLMEDEN önce bekle (spell path'te ShowSpellBadges içinde var, hero power'da eksikti)
                    }

                    // Dirge hasar badge'leri — hero power dirge'li minyon öldürdüyse dirge diğer minyonlara hasar verdi.
                    // Hedefler hâlâ sahada (refresh ÖNCESİ) → badge göster. (Kural: hasar badge'siz verilmez.)
                    if (snap.DirgeEvents?.Count > 0 || snap.DirgeStatChanges?.Count > 0 || snap.DirgeHeals?.Count > 0)
                    {
                        ShowDirgeBadges(snap);
                        yield return new WaitForSeconds(0.85f);
                    }

                    if (attackEvents.Count == 0)
                    {
                        RefreshPlayerBoard(snap);
                        RefreshOpponentBoard(snap);
                    }
                    else
                    {
                        RefreshPlayerBoardStatsOnly(snap);
                        RefreshOpponentBoardStatsOnly(snap);
                    }

                    // Buff badge: refresh SONRASI (badge yeni MinionView'a biner → HARD refresh silmez). Stat
                    // zaten refresh ile +N oldu; badge onun üstüne cyan +N gösterir (warcry buff badge mantığı).
                    if (hpType == "buff_attack_all")
                    {
                        foreach (Transform child in opponentBoardZone)
                        {
                            var mv = child.GetComponent<MinionView>();
                            if (mv != null) { mv.ShowStatChange(hpVal); mv.FlashGlow(SaberPreset.SpellBuff); }
                        }
                    }
                    else if (hpType == "buff_attack_random" && !string.IsNullOrEmpty(ev.TargetId))
                    {
                        var mv = FindMinionViewInZone(opponentBoardZone, ev.TargetId);
                        if (mv != null) { mv.ShowStatChange(hpVal); mv.FlashGlow(SaberPreset.SpellBuff); }
                    }

                    yield return new WaitForSeconds(0.5f);
                }
            }

            // ── 3. Opponent saldırı animasyonları ─────────
            if (attackEvents.Count > 0)
            {
                SetMutCtx("PlayOppAnim:ATTACK-LOOP");
                AnimDiag("AFTER-MINIONPLAY before-attack-loop");

                float oppPullDist = opponentBoardLayout != null ? opponentBoardLayout.cardHeight : 256f;

                // Diagnostic: opponentBoardZone'daki tüm MinionView'ları logla
                for (int i = 0; i < attackEvents.Count; i++)
                {
                    AnimDiag($"AttackLoop i={i} atkId={attackEvents[i].AttackerInstanceId} tgtId={attackEvents[i].TargetId} (CpuThinkDelay öncesi)");
                    yield return StartCoroutine(CpuThinkDelay());
                    AnimDiag($"AttackLoop i={i} (CpuThinkDelay sonrası, arama öncesi)");
                    // Saldıran minyonu InstanceId ile bul; ölmüşse skip
                    RectTransform attackerRT = null;
                    foreach (Transform child in opponentBoardZone)
                    {
                        var mv = child.GetComponent<MinionView>();
                        if (mv != null && mv.MinionId == attackEvents[i].AttackerInstanceId)
                        {
                            attackerRT = child as RectTransform;
                            break;
                        }
                    }
                    if (attackerRT == null)
                    {
                        AnimDiag($"ATTACKER-NOTFOUND i={i} searchId={attackEvents[i].AttackerInstanceId} inPreAtk={preAttackBoard.Exists(m => m.InstanceId == attackEvents[i].AttackerInstanceId)}");
                        Debug.LogWarning($"[OppAttack] Attacker not found on board, skipping. AttackerInstanceId={attackEvents[i].AttackerInstanceId} (probably died in combat)");
                        continue;
                    }

                    // Hedefi TargetId'den bul — "hero" veya player minyonu
                    Vector3 attackTarget = Vector3.zero;
                    int     playerMinionCounterAtk = 0;
                    bool    targetFound  = false;
                    if (attackEvents[i].TargetId == "hero")
                    {
                        if (playerHeroView != null)
                        {
                            var heroRT = playerHeroView.GetComponent<RectTransform>();
                            attackTarget = heroRT.TransformPoint(new Vector3(heroRT.rect.center.x, heroRT.rect.yMax, 0));
                            targetFound  = true;
                        }
                        else Debug.LogError("[OppAttack] TargetId=hero but playerHeroView is null!");
                    }
                    else
                    {
                        foreach (Transform child in playerBoardZone)
                        {
                            var mv = child.GetComponent<MinionView>();
                            if (mv != null && mv.MinionId == attackEvents[i].TargetId)
                            {
                                var tRT = child as RectTransform;
                                attackTarget           = tRT.TransformPoint(new Vector3(tRT.rect.center.x, tRT.rect.yMax, 0));
                                playerMinionCounterAtk = mv.Attack;
                                targetFound            = true;
                                break;
                            }
                        }
                        if (!targetFound)
                        {
                            AnimDiag($"TARGET-NOTFOUND i={i} searchId={attackEvents[i].TargetId} inPlayerPreAtk={(snap.PlayerBoardBeforeAttacks?.Exists(m => m.InstanceId == attackEvents[i].TargetId) ?? false)}");
                            Debug.LogWarning($"[OppAttack] Target minion not found on player board. TargetId={attackEvents[i].TargetId} (probably died before this animation ran)");
                            continue;
                        }
                    }

                    // Saldıran opponent minyonu animasyon boyunca on-top
                    bool             oppAddedCanvas = false;
                    Canvas           oppCanvas    = attackerRT.gameObject.GetComponent<Canvas>();
                    GraphicRaycaster oppRaycaster = attackerRT.gameObject.GetComponent<GraphicRaycaster>();
                    if (oppCanvas == null)
                    {
                        oppCanvas      = attackerRT.gameObject.AddComponent<Canvas>();
                        oppRaycaster   = attackerRT.gameObject.AddComponent<GraphicRaycaster>();
                        oppAddedCanvas = true;
                    }
                    oppCanvas.overrideSorting = true;
                    oppCanvas.sortingOrder    = 200;

                    // Saldıranın attack değerini al
                    var attackerData  = preAttackBoard.Find(m => m.InstanceId == attackEvents[i].AttackerInstanceId);
                    int oppAtkDamage  = attackerData?.Attack ?? 0;
                    var attackerMV    = attackerRT.GetComponent<MinionView>();

                    // Shadow minyonu saldırmadan önce kendini açar — ölse bile reveal görünür.
                    // ÖNEMLİ: canlı view durumunu (IsOpponentShadow) kullan, attackerData.Shadow'u DEĞİL.
                    // attackerData preAttackBoard'dan gelir ve frenzy minyonun 2. saldırısında hâlâ
                    // shadow=true'dur → Reveal() tekrar çağrılıp canı spawn-HP'ye (örn. 6) resetliyordu
                    // (lifesteal sonrası 8 iken 6'ya düşüp sonra 10'a çıkıyordu). Reveal() _minion.Shadow'u
                    // false yaptığı için IsOpponentShadow ilk saldırıdan sonra false olur → blok bir kez çalışır.
                    if (attackerMV != null && attackerMV.IsOpponentShadow)
                    {
                        // Reveal shows spawn-time HP (via _shadowSpawnHealth in MinionView)
                        attackerMV?.Reveal();
                        yield return new WaitForSeconds(0.3f);

                        // If the shadow took hidden damage while concealed, animate it now.
                        // liveHP is from the final snapshot (post-attack), so subtract counter-damage
                        // from THIS attack to isolate only damage taken while concealed.
                        int spawnHP = attackerMV?.ShadowSpawnHealth ?? -1;
                        var liveData = snap.Opponent.Board?.Find(m => m.InstanceId == attackEvents[i].AttackerInstanceId);
                        int liveHP   = liveData?.Health ?? spawnHP;
                        int hiddenDamage = spawnHP - liveHP - playerMinionCounterAtk;
                        if (spawnHP > 0 && hiddenDamage > 0)
                        {
                            attackerMV?.ShowDamage(hiddenDamage);
                            yield return new WaitForSeconds(0.5f);
                            attackerMV?.UpdateHealth(liveHP + playerMinionCounterAtk);
                            yield return new WaitForSeconds(0.2f);
                        }
                        else
                        {
                            yield return new WaitForSeconds(0.2f);
                        }
                    }

                    // Impact anında HP'yi güncelle + badge'leri göster
                    bool atkAegis = attackEvents[i].AttackAegisAbsorbedIds?.Count > 0;
                    System.Action onImpact = null;
                    if (attackEvents[i].TargetId == "hero" && playerHeroView != null)
                    {
                        int healthAfter = attackEvents[i].PlayerHealthAfter;
                        int armorAfter  = attackEvents[i].PlayerArmorAfter;
                        var hero        = snap.Player.Hero;
                        bool capturedAegis = atkAegis;
                        var capturedAttackerMVH = attackerMV;
                        int capturedLifestealH  = attackEvents[i].LifestealHeal;
                        int capturedAttackerHPH = attackEvents[i].AttackerHealthAfter;
                        onImpact = () =>
                        {
                            playerHeroView.Refresh(hero, healthAfter, armorAfter);
                            playerHeroView.ShowDamage(oppAtkDamage);
                            // Lifesteal heal badge — rakip saldıran minyon hero'ya vurup kendini iyileştirdi
                            if (capturedLifestealH > 0 && capturedAttackerMVH?.healBadge != null)
                            {
                                capturedAttackerMVH.healBadge.gameObject.SetActive(true);
                                capturedAttackerMVH.healBadge.StopAllCoroutines();
                                StartCoroutine(capturedAttackerMVH.healBadge.ShowHeal(capturedLifestealH));
                                capturedAttackerMVH.UpdateHealth(capturedAttackerHPH);  // heal sonrası HP
                            }
                            if (audioSource != null)
                            {
                                var c = (capturedAegis && aegisAbsorbClip != null) ? aegisAbsorbClip : minionHitClip;
                                if (c != null) audioSource.PlayOneShot(c);
                            }
                        };
                    }
                    else if (attackEvents[i].TargetId != "hero")
                    {
                        string targetMinionId      = attackEvents[i].TargetId;
                        int    targetHealthAfter   = attackEvents[i].TargetHealthAfter;
                        int    attackerHealthAfter = attackEvents[i].AttackerHealthAfter;
                        int    capturedCounter     = playerMinionCounterAtk;
                        var    capturedAttackerMV  = attackerMV;
                        bool   capturedAegis3      = atkAegis;
                        var    capturedAegisIds    = attackEvents[i].AttackAegisAbsorbedIds;
                        int    capturedLifesteal   = attackEvents[i].LifestealHeal;
                        onImpact = () =>
                        {
                            foreach (Transform child in playerBoardZone)
                            {
                                var mv = child.GetComponent<MinionView>();
                                if (mv != null && mv.MinionId == targetMinionId)
                                {
                                    mv.UpdateHealth(targetHealthAfter);
                                    mv.ShowDamage(oppAtkDamage);
                                    break;
                                }
                            }
                            // Aegis kırılan minyonun ikonunu temizle (target veya attacker olabilir)
                            if (capturedAegis3)
                            {
                                var aegisIds = capturedAegisIds;
                                foreach (Transform z in new[] { playerBoardZone, opponentBoardZone })
                                    foreach (Transform child in z)
                                    {
                                        var mv = child.GetComponent<MinionView>();
                                        if (mv != null && aegisIds.Contains(mv.MinionId))
                                            mv.ClearAegisVisual();
                                    }
                            }
                            // Saldıran da hasar alır — badge + stat güncelle (frenzy için her saldırıda gerekli)
                            if (capturedCounter > 0)
                            {
                                capturedAttackerMV?.ShowDamage(capturedCounter);
                                capturedAttackerMV?.UpdateHealth(attackerHealthAfter);
                            }
                            // Lifesteal heal badge — rakip saldıran minyon kendini iyileştirdi (event-bazlı, race'siz)
                            if (capturedLifesteal > 0 && capturedAttackerMV?.healBadge != null)
                            {
                                capturedAttackerMV.healBadge.gameObject.SetActive(true);
                                capturedAttackerMV.healBadge.StopAllCoroutines();
                                StartCoroutine(capturedAttackerMV.healBadge.ShowHeal(capturedLifesteal));
                                capturedAttackerMV.UpdateHealth(attackerHealthAfter);  // counter yoksa da HP güncelle
                            }
                            if (audioSource != null)
                            {
                                var c2 = (capturedAegis3 && aegisAbsorbClip != null) ? aegisAbsorbClip : minionHitClip;
                                if (c2 != null) audioSource.PlayOneShot(c2);
                            }
                        };
                    }
                    else
                    {
                        bool capturedAegis2       = atkAegis;
                        var  capturedAttackerMV2  = attackerMV;
                        int  capturedAttackerHP2  = attackEvents[i].AttackerHealthAfter;
                        int  capturedLifesteal2   = attackEvents[i].LifestealHeal;
                        onImpact = () =>
                        {
                            playerHeroView?.ShowDamage(oppAtkDamage);
                            capturedAttackerMV2?.UpdateHealth(capturedAttackerHP2);
                            // Lifesteal heal badge — rakip saldıran minyon kendini iyileştirdi (event-bazlı)
                            if (capturedLifesteal2 > 0 && capturedAttackerMV2?.healBadge != null)
                            {
                                capturedAttackerMV2.healBadge.gameObject.SetActive(true);
                                capturedAttackerMV2.healBadge.StopAllCoroutines();
                                StartCoroutine(capturedAttackerMV2.healBadge.ShowHeal(capturedLifesteal2));
                            }
                            if (audioSource != null)
                            {
                                var c = (capturedAegis2 && aegisAbsorbClip != null) ? aegisAbsorbClip : minionHitClip;
                                if (c != null) audioSource.PlayOneShot(c);
                            }
                        };
                    }
                    if (audioSource != null && minionAttackClip != null)
                        audioSource.PlayOneShot(minionAttackClip);
                    // Lifesteal varsa: player ile aynı — saldıran, heal badge süresince hedefte beklesin,
                    // badge kaybolduktan sonra yerine dönsün (CPU'da badge dönüş sırasında çıkıyordu).
                    float oppHold = attackEvents[i].LifestealHeal > 0 ? BadgeAnimDuration + 0.15f : 0f;
                    yield return StartCoroutine(PlayAttackMovement(attackerRT, attackTarget, oppPullDist, scaleDown: false, onImpact, oppHold));

                    if (oppAddedCanvas)
                    {
                        // Raycaster önce destroy edilmeli — Canvas'a depend ediyor
                        if (oppRaycaster != null) Destroy(oppRaycaster);
                        if (oppCanvas    != null) Destroy(oppCanvas);
                    }
                    else if (oppCanvas != null)
                    {
                        oppCanvas.overrideSorting = false;
                    }

                    // ── Per-attack Phase A: bu saldırıdan doğrudan ölen minyonlar
                    var atkCombatDeadOpp    = attackEvents[i].AttackCombatDeadOpponentIds ?? new List<string>();
                    var atkCombatDeadPlayer = attackEvents[i].AttackCombatDeadPlayerIds   ?? new List<string>();
                    bool anyAtkCombatDead   = false;
                    foreach (Transform child in opponentBoardZone)
                    {
                        var mv = child.GetComponent<MinionView>();
                        if (mv != null && atkCombatDeadOpp.Contains(mv.MinionId))
                        { StartCoroutine(ScaleDownAndDestroy(child.gameObject, 0.2f)); anyAtkCombatDead = true; }
                    }
                    foreach (Transform child in playerBoardZone)
                    {
                        var mv = child.GetComponent<MinionView>();
                        if (mv != null && atkCombatDeadPlayer.Contains(mv.MinionId))
                        { StartCoroutine(ScaleDownAndDestroy(child.gameObject, 0.2f)); anyAtkCombatDead = true; }
                    }
                    if (anyAtkCombatDead) yield return new WaitForSeconds(0.3f);

                    // ── Per-attack Phase B: bu saldırının dirge rozeti + dirge ölümleri
                    var atkDirgeEvents = attackEvents[i].AttackDirgeEvents;
                    // Dirge all_friendly buff badge'i — hasar dirge'i olmasa da (pure buff) göster
                    var atkDirgeStat = attackEvents[i].AttackDirgeStatChanges;
                    if (atkDirgeStat != null && atkDirgeStat.Count > 0)
                    {
                        ShowDirgeStatBadges(atkDirgeStat);
                        yield return new WaitForSeconds(0.85f);
                    }
                    if (atkDirgeEvents != null && atkDirgeEvents.Count > 0)
                    {
                        ShowDirgeBadges(atkDirgeEvents);
                        yield return new WaitForSeconds(0.85f);
                        // Badge animasyonu bitti — dirge HER İKİ hero'ya da çarpmış olabilir (combat'ta iki taraf da ölür):
                        // player hero (rakip dirge'li minyonu öldü → onun dirge'i bana) + opponent hero (benim dirge'li
                        // minyonum öldü → all_enemies dirge'i rakip hero'ya). İkisini de per-attack *HealthAfterDirge ile
                        // HEMEN yansıt (final snap DEĞİL → çoklu-saldırı/lifesteal turunda bu saldırının değeri). Eskiden
                        // sadece player hero vardı → kendi dirge'li minyonum (ör. Black Dragon) rakip saldırısında ölünce
                        // rakip hero'nun -N badge'i çıkıp HP'si sonraki tura (ben oynayana) kadar düşmüyordu.
                        bool dirgeHitPlayerHero = false, dirgeHitOpponentHero = false;
                        foreach (var de in atkDirgeEvents)
                        {
                            if (de.TargetId == "player_hero")   dirgeHitPlayerHero   = true;
                            if (de.TargetId == "opponent_hero") dirgeHitOpponentHero = true;
                        }
                        if (playerHeroView != null && dirgeHitPlayerHero)
                            playerHeroView.Refresh(snap.Player.Hero, attackEvents[i].PlayerHealthAfterDirge, attackEvents[i].PlayerArmorAfterDirge);
                        if (opponentHeroView != null && dirgeHitOpponentHero)
                            opponentHeroView.Refresh(snap.Opponent.Hero, attackEvents[i].OpponentHealthAfterDirge, attackEvents[i].OpponentArmorAfterDirge);
                        // Dirge'den ölen minyonları kaldır
                        var dirgDeadOpp    = attackEvents[i].AttackDirgeDeadOpponentIds ?? new List<string>();
                        var dirgDeadPlayer = attackEvents[i].AttackDirgeDeadPlayerIds   ?? new List<string>();
                        bool anyDirgeDead  = false;
                        foreach (Transform child in opponentBoardZone)
                        {
                            var mv = child.GetComponent<MinionView>();
                            if (mv != null && dirgDeadOpp.Contains(mv.MinionId))
                            { StartCoroutine(ScaleDownAndDestroy(child.gameObject, 0.2f)); anyDirgeDead = true; }
                        }
                        foreach (Transform child in playerBoardZone)
                        {
                            var mv = child.GetComponent<MinionView>();
                            if (mv != null && dirgDeadPlayer.Contains(mv.MinionId))
                            { StartCoroutine(ScaleDownAndDestroy(child.gameObject, 0.2f)); anyDirgeDead = true; }
                        }
                        if (anyDirgeDead) yield return new WaitForSeconds(0.3f);
                    }

                    // ── Per-attack dirge summons: dirge damage'den bağımsız, summon tipi dirge için ──
                    var atkDirgeSummons2 = attackEvents[i].AttackDirgeSummons;
                    if (atkDirgeSummons2 != null && atkDirgeSummons2.Count > 0)
                    {
                        foreach (var summon in atkDirgeSummons2)
                        {
                            // summon.Owner server'dan ham 'p1'/'p2' gelir → zone'u perspektif-doğru
                            // snapshot board üyeliğinden belirle (player.board = benim, opponent.board = rakip).
                            // Açıkça kendi board'umdaysa player zone; rakip board'da veya bilinmiyorsa rakip zone.
                            bool inOppBoard    = snap.Opponent?.Board != null && snap.Opponent.Board.Exists(m => m.InstanceId == summon.InstanceId);
                            bool inPlayerBoard = snap.Player?.Board   != null && snap.Player.Board.Exists(m => m.InstanceId == summon.InstanceId);
                            bool isOppSummon   = inOppBoard || !inPlayerBoard;
                            Transform            spawnZone   = isOppSummon ? opponentBoardZone : playerBoardZone;
                            HandLayoutController spawnLayout = isOppSummon ? opponentBoardLayout : playerBoardLayout;
                            if (minionPrefab == null || spawnZone == null || spawnLayout == null) continue;

                            // Reposition existing minions to make room
                            var existingRTs = new List<RectTransform>();
                            foreach (Transform ch in spawnZone)
                                existingRTs.Add(ch as RectTransform);
                            int newCount     = existingRTs.Count + 1;
                            Vector2[] newPos = spawnLayout.CalculatePositions(newCount);
                            for (int j = 0; j < existingRTs.Count; j++)
                                if (existingRTs[j] != null && j < newPos.Length)
                                    existingRTs[j].anchoredPosition = newPos[j];

                            // Spawn summoned minion
                            PlaySummonSound();
                            var summonGO = Instantiate(minionPrefab, spawnZone);
                            var summonMV = summonGO.GetComponent<MinionView>();
                            summonMV?.Setup(summon, isOpponent: isOppSummon);
                            if (summonMV?.minionFrameShadow != null) summonMV.minionFrameShadow.SetActive(true);
                            var summonRT = summonGO.GetComponent<RectTransform>();
                            summonRT.sizeDelta        = new Vector2(spawnLayout.cardWidth, spawnLayout.cardHeight);
                            summonRT.anchoredPosition = newPos[newCount - 1];
                            PlaySummonVfx(summonGO);

                            yield return StartCoroutine(ScaleInBounce(summonRT, 0.5f));
                        }
                    }

                    // Saldırılar arasında en az 0.5s bekle
                    yield return new WaitForSeconds(0.5f);
                }
            }

            // ── Attack-tetiklemeli dirge HEAL (owner ekranı) ──
            // Per-attack yolu (AttackDirgeEvents) yalnız dirge DAMAGE taşır; heal'ler (hero VEYA minyon) top-level
            // snap.DirgeHeals'te. Minion-section'daki ShowDirgeBadges(snap) saf-attack'ta (minionEvents boş) çalışmaz →
            // owner'ın dirge heal'i (ör. Archangel all_friendly_heal → dost minyonlar, ya da Forest Wisp → kendi hero'su)
            // hiç görünmezdi. Burada render et: badge+ses+glow ShowDirgeHeals'te; HP'yi badge SONRASI uygula (anim-önce-stat)
            // — hero HP burada, minyon HP aşağıdaki board Refresh'te (4421). Bu blok saldırı döngüsü BİTTİKTEN sonra →
            // snap.*.Health final (iki hero da güvenli). Guard: SADECE saf-attack → yukarıdaki ShowDirgeBadges(snap)
            // branch'leri çalışmadı → çift-render yok. PvP'de aksiyonlar ayrı snapshot → zaten ayrık.
            if (attackEvents.Count > 0 && minionEvents.Count == 0 && spellEvents.Count == 0 && heroPowerEvents.Count == 0
                && snap.DirgeHeals != null && snap.DirgeHeals.Count > 0)
            {
                ShowDirgeHeals(snap.DirgeHeals);
                yield return new WaitForSeconds(0.85f);
                if (snap.DirgeHeals.Exists(h => h.TargetId == "player_hero"))
                    playerHeroView?.Refresh(snap.Player.Hero, snap.Player.Health, snap.Player.Armor);
                if (snap.DirgeHeals.Exists(h => h.TargetId == "opponent_hero"))
                    opponentHeroView?.Refresh(snap.Opponent.Hero, snap.Opponent.Health, snap.Opponent.Armor);
            }

            // ── 4+5. Board'ları güncelle (tüm ölümler per-attack zaten işlendi) ─
            {
                if (attackEvents.Count > 0) RefreshOpponentHand(snap);

                // Hayatta kalanları yeni pozisyonlarına kaydır
                var slideOpp    = StartCoroutine(SlideBoardToNewPositions(opponentBoardZone, opponentBoardLayout, snap.Opponent.Board));
                var slidePlayer = StartCoroutine(SlideBoardToNewPositions(playerBoardZone,   playerBoardLayout,   snap.Player.Board));
                yield return slideOpp;
                yield return slidePlayer;
                RefreshOpponentBoard(snap);
                RefreshPlayerBoard(snap);
            }

            // Oyun bittiyse kart çekme ve turn geçişini atla
            if (snap.Status == "finished")
            {
                PlayGameOverSound();
                yield break;
            }

            // ── 6. Sıra player'a geçti: mana ve kart çekme ──
            manaDisplay?.Refresh(snap.Player.Mana, snap.Player.MaxMana);

            // Player regen: önce health'i pre-regen'e çek → badge animasyonu → post-regen'e güncelle → bekle
            if (snap.RegenHeals != null && snap.RegenHeals.Count > 0)
            {
                // Health counter'ları pre-regen değerine çek
                foreach (Transform child in playerBoardZone)
                {
                    var mv = child.GetComponent<MinionView>();
                    if (mv == null) continue;
                    if (snap.RegenHeals.TryGetValue(mv.MinionId, out int healed))
                    {
                        var m = snap.Player.Board.Find(b => b.InstanceId == mv.MinionId);
                        if (m != null) mv.UpdateHealth(m.Health - healed);
                    }
                }
                // Badge animasyonu
                yield return StartCoroutine(ShowRegenBadges(snap));
                // Animasyon bitti → doğru değere güncelle
                foreach (Transform child in playerBoardZone)
                {
                    var mv = child.GetComponent<MinionView>();
                    if (mv == null) continue;
                    if (snap.RegenHeals.ContainsKey(mv.MinionId))
                    {
                        var m = snap.Player.Board.Find(b => b.InstanceId == mv.MinionId);
                        if (m != null) mv.UpdateHealth(m.Health);
                    }
                }
                yield return new WaitForSeconds(0.5f);
            }

            if (playerDrawCount > 0 && playerDeckPileRect != null && PlayerCardBack() != null && handLayout != null)
            {
                yield return new WaitForSeconds(1f);
                yield return StartCoroutine(DrawCardAnimation(snap, playerDrawCount));
            }
        }

        static void SetChildrenAlpha(GameObject go, float alpha)
        {
            if (go == null) return;
            var cg = go.GetComponent<CanvasGroup>();
            if (cg == null) cg = go.AddComponent<CanvasGroup>();
            cg.alpha = alpha;
        }

        // ── Draw Card Animation ───────────────────────────

        public void SetFullScreenDim(float a)
        {
            if (fullScreenDimOverlay == null) return;
            if (a > 0f) fullScreenDimOverlay.gameObject.SetActive(true);
            var c = fullScreenDimOverlay.color;
            fullScreenDimOverlay.color = new Color(c.r, c.g, c.b, a);
            if (a <= 0f) fullScreenDimOverlay.gameObject.SetActive(false);
        }

        IEnumerator DrawCardAnimation(GameSnapshot snap, int drawCount = 1)
        {
            int totalFinal   = snap.Player.Hand.Count;
            int initialCount = totalFinal - drawCount;

            var handRT = (RectTransform)playerHandZone;
            var canvas = GetComponentInParent<Canvas>();

            for (int drawIndex = 0; drawIndex < drawCount; drawIndex++)
            {
                if (audioSource != null && cardDrawClip != null)
                    audioSource.PlayOneShot(cardDrawClip);

                int cardIndex    = initialCount + drawIndex;
                int newHandCount = initialCount + drawIndex + 1;

                // Mevcut el kartları — Phase 3'te kaydırılacak (only active; hidden spell cards excluded)
                var existingCards = new List<RectTransform>();
                foreach (RectTransform child in playerHandZone)
                    if (child.gameObject.activeSelf)
                        existingCards.Add(child);
                existingCards.Sort((a, b) => a.anchoredPosition.x.CompareTo(b.anchoredPosition.x));
                var oldPositions = new Vector2[existingCards.Count];
                for (int i = 0; i < existingCards.Count; i++)
                    oldPositions[i] = existingCards[i].anchoredPosition;

                Vector2[] targets = handLayout.CalculatePositions(newHandCount);

                yield return null; // layout settle

                // Pozisyonlar
                Vector3 startWorld  = playerDeckPileRect.position;
                var     canvasRT    = canvas.GetComponent<RectTransform>();
                Vector3 centerWorld = canvasRT.TransformPoint(canvasRT.rect.center);
                Vector3 endWorld    = handRT.TransformPoint(new Vector3(
                    targets[newHandCount - 1].x,
                    targets[newHandCount - 1].y + handLayout.cardHeight / 2f,
                    0f));

                float handW     = handLayout.cardWidth;
                float handH     = handLayout.cardHeight;
                float peakScale = 1.8f;

                Rect  deckRect   = playerDeckPileRect.rect;
                float initScaleX = deckRect.width  / handW;
                float initScaleY = deckRect.height / handH;

                // ── Arka yüz GO ──────────────────────────────
                var backGO  = new GameObject("CardBack_Fly");
                backGO.transform.SetParent(canvas.transform, false);
                backGO.transform.SetAsLastSibling();
                var backImg    = backGO.AddComponent<Image>();
                backImg.sprite = PlayerCardBack();
                var backRT     = backGO.GetComponent<RectTransform>();
                backRT.sizeDelta  = new Vector2(handW, handH);
                backRT.pivot      = new Vector2(0.5f, 0.5f);
                backRT.localScale = new Vector3(initScaleX, initScaleY, 1f);
                backGO.transform.position = startWorld;

                // ── Ön yüz GO (canvas'a bağlı, gizli) ───────
                var frontGO   = Instantiate(cardPrefab, canvas.transform);
                frontGO.transform.SetAsLastSibling();
                var frontView = frontGO.GetComponent<CardView>();
                if (frontView != null)
                {
                    frontView.Setup(snap.Player.Hand[cardIndex], cardIndex);
                    frontView.StopAllCoroutines();
                    frontView.cardButton?.onClick.RemoveAllListeners();
                }
                var frontRT       = frontGO.GetComponent<RectTransform>();
                float flyBase     = handLayout.CardScaleFor(frontRT);   // sizeDelta'ya dokunma → native kalsın (arka yüz düz sprite, dokunma)
                frontRT.pivot     = new Vector2(0.5f, 0.5f);
                frontRT.localScale = new Vector3(0f, initScaleY * flyBase, 1f);
                frontGO.transform.position = startWorld;

                // ── Phase 1: Desteden → Merkeze (scale up + flip) ──
                float p1Duration   = 0.5f;
                float flipDelay    = p1Duration * 0.5f;
                float flipDuration = 0.25f;
                float elapsed      = 0f;
                bool  flipped      = false;

                while (elapsed < p1Duration + flipDuration * 0.5f)
                {
                    elapsed += Time.deltaTime;

                    float moveT    = Mathf.Clamp01(elapsed / p1Duration);
                    float moveEase = 1f - Mathf.Pow(1f - moveT, 3f);

                    Vector3 pos    = Vector3.LerpUnclamped(startWorld, centerWorld, moveEase);
                    float   scaleY = Mathf.Lerp(initScaleY, peakScale, moveEase);
                    float   scaleX = Mathf.Lerp(initScaleX, peakScale, moveEase);

                    // Dim fade in
                    SetFullScreenDim(Mathf.Lerp(0f, 0.35f, moveEase));

                    float flipElapsed = elapsed - flipDelay;
                    if (flipElapsed > 0f)
                    {
                        float ft = Mathf.Clamp01(flipElapsed / flipDuration);
                        if (ft < 0.5f)
                        {
                            if (backGO != null)
                            {
                                backGO.transform.position = pos;
                                backRT.localScale = new Vector3(Mathf.Lerp(scaleX, 0f, ft * 2f), scaleY, 1f);
                            }
                        }
                        else
                        {
                            if (!flipped)
                            {
                                if (backGO != null) { Destroy(backGO); backGO = null; }
                                flipped = true;
                            }
                            frontGO.transform.position = pos;
                            frontRT.localScale = new Vector3(Mathf.Lerp(0f, peakScale, (ft - 0.5f) * 2f) * flyBase, scaleY * flyBase, 1f);
                        }
                    }
                    else
                    {
                        if (backGO != null)
                        {
                            backGO.transform.position = pos;
                            backRT.localScale = new Vector3(scaleX, scaleY, 1f);
                        }
                    }

                    yield return null;
                }

                if (backGO != null) { Destroy(backGO); backGO = null; }
                frontGO.transform.position = centerWorld;
                frontRT.localScale = new Vector3(peakScale * flyBase, peakScale * flyBase, 1f);
                SetFullScreenDim(0.35f);

                // ── Phase 2: Merkezde bekle ───────────────────
                yield return new WaitForSeconds(0.8f);

                // ── Phase 3: Merkezden → Eline (scale down + dim out + kartları kaydır) ──
                float p3Duration = 0.45f;
                elapsed = 0f;

                while (elapsed < p3Duration)
                {
                    elapsed += Time.deltaTime;
                    float t    = Mathf.Clamp01(elapsed / p3Duration);
                    float ease = 1f - Mathf.Pow(1f - t, 3f);

                    frontGO.transform.position = Vector3.LerpUnclamped(centerWorld, endWorld, ease);
                    float s = Mathf.Lerp(peakScale, 1f, ease) * flyBase;
                    frontRT.localScale = new Vector3(s, s, 1f);

                    // Dim fade out
                    SetFullScreenDim(Mathf.Lerp(0.35f, 0f, ease));

                    // Mevcut kartları kaydır
                    for (int i = 0; i < existingCards.Count; i++)
                    {
                        if (existingCards[i] == null) continue;
                        existingCards[i].anchoredPosition = Vector2.LerpUnclamped(oldPositions[i], targets[i], ease);
                    }

                    yield return null;
                }

                SetFullScreenDim(0f);
                Destroy(frontGO);
                RefreshHandForCount(snap, newHandCount);

                // Ardışık çekimler arasında kısa bekleme
                if (drawIndex < drawCount - 1)
                    yield return new WaitForSeconds(0.4f);
            }

            PlayGameOverSound();
            EnableEndTurnButton();
            UpdateGlows();
        }

        // ── Hand ─────────────────────────────────────────

        void RefreshHand(GameSnapshot snap)
        {
            ClearChildren(playerHandZone);
            var cardObjects = new List<GameObject>();

            for (int i = 0; i < snap.Player.Hand.Count; i++)
            {
                int capturedIndex = i;
                var cardGO        = Instantiate(cardPrefab, playerHandZone);
                var cardView      = cardGO.GetComponent<CardView>();
                cardView?.Setup(snap.Player.Hand[i], capturedIndex);
                if (cardView != null && cardView.minionFrameShadow != null)
                    cardView.minionFrameShadow.SetActive(true);
                cardObjects.Add(cardGO);
            }

            handLayout?.ArrangeCards(cardObjects);
        }

        // İlk count kartı gösterir — çok kartlı draw animasyonlarında ara adım olarak kullanılır
        void RefreshHandForCount(GameSnapshot snap, int count)
        {
            ClearChildren(playerHandZone);
            var cardObjects = new List<GameObject>();
            int n = Mathf.Min(count, snap.Player.Hand.Count);
            for (int i = 0; i < n; i++)
            {
                var cardGO   = Instantiate(cardPrefab, playerHandZone);
                var cardView = cardGO.GetComponent<CardView>();
                cardView?.Setup(snap.Player.Hand[i], i);
                if (cardView != null && cardView.minionFrameShadow != null)
                    cardView.minionFrameShadow.SetActive(true);
                cardObjects.Add(cardGO);
            }
            handLayout?.ArrangeCards(cardObjects);
        }

        void RefreshHandExcludingLast(GameSnapshot snap, int excludeCount = 1)
        {
            ClearChildren(playerHandZone);
            var cardObjects = new List<GameObject>();
            int count = Mathf.Max(0, snap.Player.Hand.Count - excludeCount);

            for (int i = 0; i < count; i++)
            {
                var cardGO   = Instantiate(cardPrefab, playerHandZone);
                var cardView = cardGO.GetComponent<CardView>();
                cardView?.Setup(snap.Player.Hand[i], i);
                if (cardView != null && cardView.minionFrameShadow != null)
                    cardView.minionFrameShadow.SetActive(true);
                cardObjects.Add(cardGO);
            }

            handLayout?.ArrangeCards(cardObjects);
        }

        // ── Draw Opponent Card Animation ──────────────────

        Vector2[] CalculateOpponentHandPositions(int n)
        {
            var   hl        = opponentHandLayout != null ? opponentHandLayout : handLayout;
            float cardW     = hl.cardWidth;
            float cardH     = hl.cardHeight;
            var   zoneRT    = opponentHandZone as RectTransform;
            float zoneWidth = zoneRT != null ? zoneRT.rect.width : 1200f;

            float totalWithNormal = cardW + (n - 1) * (cardW + hl.normalSpacing);
            float spacing = totalWithNormal <= zoneWidth
                ? hl.normalSpacing
                : (zoneWidth - cardW) / Mathf.Max(n - 1, 1) - cardW;

            float totalWidth = cardW + (n - 1) * (cardW + spacing);
            float startX     = -totalWidth / 2f + cardW / 2f;

            var positions = new Vector2[n];
            for (int i = 0; i < n; i++)
                positions[i] = new Vector2(startX + i * (cardW + spacing), cardH * 0.6f);
            return positions;
        }

        IEnumerator DrawOpponentCardAnimation(GameSnapshot snap, bool refreshHand = true)
        {
            int n = snap.Opponent.HandCount;
            if (n <= 0) { RefreshOpponentHand(snap); yield break; }

            if (audioSource != null && cardDrawClip != null)
                audioSource.PlayOneShot(cardDrawClip);

            var oppHandRT = (RectTransform)opponentHandZone;
            var hl        = opponentHandLayout != null ? opponentHandLayout : handLayout;
            var canvas    = GetComponentInParent<Canvas>();

            // 1. Mevcut kartları yield'dan ÖNCE topla (only active; hidden spell cards excluded)
            var existingCards = new List<RectTransform>();
            foreach (RectTransform child in opponentHandZone)
                if (child.gameObject.activeSelf)
                    existingCards.Add(child);
            existingCards.Sort((a, b) => a.anchoredPosition.x.CompareTo(b.anchoredPosition.x));

            var oldPositions = new Vector2[existingCards.Count];
            for (int i = 0; i < existingCards.Count; i++)
                oldPositions[i] = existingCards[i].anchoredPosition;

            int animN = existingCards.Count + 1;
            Vector2[] targets = CalculateOpponentHandPositions(animN);

            yield return null; // layout settle

            Vector3 startWorld = opponentDeckPileRect.position;
            // pivot (0.5,1) → kart merkezi = anchoredPosition.y - cardHeight*0.5
            Vector3 endWorld = oppHandRT.TransformPoint(new Vector3(
                targets[animN - 1].x,
                targets[animN - 1].y - hl.cardHeight * 0.5f,
                0f));

            // Uçan kart-back — RectMask2D'li Board'a (opponentFlyRoot) parent'la ki board üst çizgisinde
            // kesilsin. Board Canvas'ın doğrudan çocuğu + scale 1 olduğu için ölçek/yol AYNEN korunur.
            var backGO  = new GameObject("OppCardBack_Fly");
            backGO.transform.SetParent(opponentFlyRoot != null ? (Transform)opponentFlyRoot : canvas.transform, false);
            backGO.transform.SetAsLastSibling();
            var backImg    = backGO.AddComponent<Image>();
            backImg.sprite = OpponentCardBack();
            var backRT     = backGO.GetComponent<RectTransform>();
            backRT.sizeDelta  = new Vector2(hl.cardWidth, hl.cardHeight);
            backRT.pivot      = new Vector2(0.5f, 0.5f);

            Rect deckRect    = opponentDeckPileRect.rect;
            float initScaleX = deckRect.width  / hl.cardWidth;
            float initScaleY = deckRect.height / hl.cardHeight;
            backRT.localScale         = new Vector3(initScaleX, initScaleY, 1f);
            backGO.transform.position = startWorld;

            float moveDuration  = 0.5f;
            float totalDuration = moveDuration;
            float elapsed       = 0f;

            while (elapsed < totalDuration)
            {
                elapsed += Time.deltaTime;
                float moveT    = Mathf.Clamp01(elapsed / moveDuration);
                float moveEase = 1f - Mathf.Pow(1f - moveT, 3f);

                for (int i = 0; i < existingCards.Count && i < targets.Length; i++)
                {
                    if (!existingCards[i]) continue;
                    existingCards[i].anchoredPosition = Vector2.LerpUnclamped(oldPositions[i], targets[i], moveEase);
                }

                if (backGO != null)
                    backGO.transform.position = Vector3.LerpUnclamped(startWorld, endWorld, moveEase);

                float scaleX = Mathf.Lerp(initScaleX, 1f, moveEase);
                float scaleY = Mathf.Lerp(initScaleY, 1f, moveEase);
                if (backGO != null)
                    backRT.localScale = new Vector3(scaleX, scaleY, 1f);

                yield return null;
            }

            if (backGO != null) Destroy(backGO);
            if (refreshHand) RefreshOpponentHand(snap);
        }

        IEnumerator PlaySpellCardAnimation(GameSnapshot snap, Vector3 startWorld, int playedHandIndex = -1, CardData spellCard = null)
        {
            SetAnimLocked(true);

            var canvas = GetComponentInParent<Canvas>();
            if (canvas == null) { SetAnimLocked(false); yield break; }

            // ── Opponent el kartları: oynanan kartı gizle, kalanları kaydır ──
            var remainingHand = new List<RectTransform>();
            var handOldPos    = new List<Vector2>();
            var hl2           = opponentHandLayout != null ? opponentHandLayout : handLayout;
            int removedOne    = 0;
            foreach (RectTransform child in opponentHandZone)
            {
                if (removedOne == 0)          // ilk kartı oynanan kart say, gizle
                {
                    child.gameObject.SetActive(false);
                    removedOne++;
                    continue;
                }
                remainingHand.Add(child);
                handOldPos.Add(child.anchoredPosition);
            }
            remainingHand.Sort((a, b) => a.anchoredPosition.x.CompareTo(b.anchoredPosition.x));
            handOldPos    = remainingHand.ConvertAll(r => r.anchoredPosition);
            int remainN   = remainingHand.Count;
            Vector2[] handTargets = remainN > 0
                ? CalculateOpponentHandPositions(remainN)
                : new Vector2[0];

            // ── Hedef: spell'in etkisine göre belirle ──
            // enemy_hero / all_enemies / all_enemies_and_hero → player tarafı
            // draw / heal / buff / all_friendly → opponent hero (kendiniz etkileniyor)
            bool targetsEnemy = spellCard != null && spellCard.special_abilities != null &&
                                spellCard.special_abilities.Exists(a =>
                                    a.target == "enemy_hero" ||
                                    a.target == "all_enemies" ||
                                    a.target == "all_enemies_and_hero" ||
                                    a.target == "enemy_minion");
            Vector3 endWorld;
            if (targetsEnemy)
                endWorld = playerHeroView != null
                    ? playerHeroView.transform.position
                    : (playerBoardZone != null ? ((RectTransform)playerBoardZone).position : Vector3.zero);
            else
                endWorld = opponentHeroView != null
                    ? opponentHeroView.transform.position
                    : (opponentBoardZone != null ? ((RectTransform)opponentBoardZone).position : Vector3.zero);

            // ── Flying card ──
            var flyGO   = Instantiate(cardPrefab, canvas.transform);
            flyGO.transform.SetAsLastSibling();
            var flyView = flyGO.GetComponent<CardView>();
            if (flyView != null && spellCard != null)
            {
                flyView.Setup(spellCard, -1);
                flyView.StopAllCoroutines();
                flyView.cardButton?.onClick.RemoveAllListeners();
            }
            var flyRT  = flyGO.GetComponent<RectTransform>();
            float flyBase = hl2 != null ? hl2.CardScaleFor(flyRT) : 1f;   // sizeDelta'ya dokunma → native kalsın
            flyRT.pivot      = new Vector2(0.5f, 0.5f);
            flyRT.localScale = new Vector3(1.8f * flyBase, 1.8f * flyBase, 1f);
            flyGO.transform.position = startWorld;

            Vector3 controlPoint = (startWorld + endWorld) / 2f + Vector3.up * 10f;

            float moveDuration = 0.5f;
            float elapsed      = 0f;
            while (elapsed < moveDuration)
            {
                elapsed += Time.deltaTime;
                float t    = Mathf.Clamp01(elapsed / moveDuration);
                float ease = 1f - Mathf.Pow(1f - t, 3f);

                float u = ease;
                flyGO.transform.position = (1 - u) * (1 - u) * startWorld
                                         + 2 * (1 - u) * u * controlPoint
                                         + u * u * endWorld;
                float s = Mathf.Lerp(1.8f, 1f, ease) * flyBase;
                flyRT.localScale = new Vector3(s, s, 1f);

                // Opponent el kartlarını kaydır
                for (int i = 0; i < remainingHand.Count && i < handTargets.Length; i++)
                {
                    if (remainingHand[i] == null) continue;
                    remainingHand[i].anchoredPosition = Vector2.LerpUnclamped(handOldPos[i], handTargets[i], ease);
                }

                yield return null;
            }

            // Fade out
            float fadeDuration = 0.25f;
            elapsed = 0f;
            while (elapsed < fadeDuration)
            {
                elapsed += Time.deltaTime;
                SetChildrenAlpha(flyGO, Mathf.Lerp(1f, 0f, elapsed / fadeDuration));
                yield return null;
            }

            Destroy(flyGO);
            SetAnimLocked(false);
        }

        // ── Opponent Hand ─────────────────────────────────

        void RefreshOpponentHand(GameSnapshot snap) =>
            RefreshOpponentHandForCount(snap.Opponent.HandCount);

        void RefreshOpponentHandForCount(int n)
        {
            if (opponentHandZone == null) return;
            ClearChildren(opponentHandZone);
            if (n <= 0) return;

            var   hl     = opponentHandLayout != null ? opponentHandLayout : handLayout;
            float cardW  = hl.cardWidth;
            float cardH  = hl.cardHeight;
            var   zoneRT = opponentHandZone as RectTransform;
            float zoneWidth = zoneRT != null ? zoneRT.rect.width : 1200f;

            float totalWithNormal = cardW + (n - 1) * (cardW + hl.normalSpacing);
            float spacing = totalWithNormal <= zoneWidth
                ? hl.normalSpacing
                : (zoneWidth - cardW) / Mathf.Max(n - 1, 1) - cardW;

            float totalWidth = cardW + (n - 1) * (cardW + spacing);
            float startX     = -totalWidth / 2f + cardW / 2f;

            for (int i = 0; i < n; i++)
            {
                var go  = new GameObject($"OppCard_{i}");
                go.transform.SetParent(opponentHandZone, false);

                var img    = go.AddComponent<Image>();
                img.sprite = OpponentCardBack();

                var shadow = go.AddComponent<UnityEngine.UI.Shadow>();
                shadow.effectColor    = new Color(0f, 0f, 0f, 0.5f);
                shadow.effectDistance = new Vector2(10f, -10f);

                var rt = go.GetComponent<RectTransform>();
                rt.sizeDelta        = new Vector2(cardW, cardH);
                rt.pivot            = new Vector2(0.5f, 1f);
                rt.anchoredPosition = new Vector2(startX + i * (cardW + spacing), cardH * 0.6f);

                // Z-order soldan sağa artan — player hand'iyle AYNI (player ArrangeCards: SetSiblingIndex(i)).
                // Eskiden (n-1-i) idi (sol üstte/ters) → rakip elinde z-order player'dan farklıydı.
                go.transform.SetSiblingIndex(i);
            }
        }

        // ── Boards ───────────────────────────────────────

        void RefreshPlayerBoard(GameSnapshot snap, bool enableShadows = true)
        {
            AnimDiag($"RefreshPlayerBoard (HARD: tüm PLR çocukları silinir) target=[{Ids(snap.Player.Board)}]");
            ClearChildren(playerBoardZone);
            var gos = new List<GameObject>();
            foreach (var minion in snap.Player.Board)
            {
                var go   = Instantiate(minionPrefab, playerBoardZone);
                var view = go.GetComponent<MinionView>();
                view?.Setup(minion, isOpponent: false);
                if (enableShadows && view != null && view.minionFrameShadow != null)
                    view.minionFrameShadow.SetActive(true);
                gos.Add(go);
            }
            playerBoardLayout?.ArrangeCards(gos);
            ReconcileAuras();
        }

        // Badge animasyon süresi: scaleUp(0.07) + settle(0.04) + wait(1.2) + scaleDown(0.07) = 1.38s
        const float BadgeAnimDuration = 1.38f;

        IEnumerator ShowRegenBadges(GameSnapshot snap)
        {
            if (snap?.RegenHeals == null || snap.RegenHeals.Count == 0) yield break;
            yield return null;
            foreach (Transform child in playerBoardZone)
            {
                var view = child.GetComponent<MinionView>();
                if (view == null) continue;
                if (snap.RegenHeals.TryGetValue(view.MinionId, out int healAmount))
                    view.ShowHeal(healAmount);
            }
            yield return new WaitForSeconds(BadgeAnimDuration);
        }

        IEnumerator ShowOpponentRegenBadges(GameSnapshot snap)
        {
            if (snap?.OpponentRegenHeals == null || snap.OpponentRegenHeals.Count == 0) yield break;
            yield return null;
            foreach (Transform child in opponentBoardZone)
            {
                var view = child.GetComponent<MinionView>();
                if (view == null) continue;
                if (snap.OpponentRegenHeals.TryGetValue(view.MinionId, out int healAmount))
                    view.ShowHeal(healAmount);
            }
            yield return new WaitForSeconds(BadgeAnimDuration);
        }

        void EnablePlayerBoardShadows()
        {
            foreach (Transform child in playerBoardZone)
            {
                var view = child.GetComponent<MinionView>();
                if (view != null && view.minionFrameShadow != null)
                    view.minionFrameShadow.SetActive(true);
            }
        }

        void RefreshOpponentBoard(GameSnapshot snap)
        {
            AnimDiag($"RefreshOpponentBoard (HARD: shadow dışı OPP çocukları silinir) target=[{Ids(snap.Opponent.Board)}]");
            // Shadow prefabs that are still alive in the new board are preserved — destroying
            // them would reset _shadowSpawnHealth and cause reveal to show post-damage HP.
            var keepShadow = new Dictionary<string, (GameObject go, MinionView mv)>();
            foreach (Transform ch in opponentBoardZone)
            {
                var mv = ch.GetComponent<MinionView>();
                if (mv != null && mv.IsOpponentShadow && snap.Opponent.Board != null
                    && snap.Opponent.Board.Exists(m => m.InstanceId == mv.MinionId))
                    keepShadow[mv.MinionId] = (ch.gameObject, mv);
            }

            // Destroy all non-preserved children
            for (int i = opponentBoardZone.childCount - 1; i >= 0; i--)
            {
                var ch = opponentBoardZone.GetChild(i);
                var mv = ch.GetComponent<MinionView>();
                if (mv == null || !keepShadow.ContainsKey(mv.MinionId ?? ""))
                {
                    AnimDiag($"  RefreshOpponentBoard DESTROY id={mv?.MinionId ?? "noMV"} (keepShadow={(mv != null && keepShadow.ContainsKey(mv.MinionId ?? ""))})");
                    ch.SetParent(null);   // hemen ayır (ClearChildren gibi) → reconcile/iteratörler yok-edilecek child'ı görmesin
                    Destroy(ch.gameObject);
                }
            }

            var gos = new List<GameObject>();
            foreach (var minion in snap.Opponent.Board)
            {
                if (keepShadow.TryGetValue(minion.InstanceId, out var kept))
                {
                    // Preserve the shadow prefab so _shadowSpawnHealth is retained for reveal
                    kept.mv.UpdateStats(minion);
                    gos.Add(kept.go);
                }
                else
                {
                    var go   = Instantiate(minionPrefab, opponentBoardZone);
                    var view = go.GetComponent<MinionView>();
                    view?.Setup(minion, isOpponent: true);
                    if (view != null && view.minionFrameShadow != null)
                        view.minionFrameShadow.SetActive(true);
                    gos.Add(go);
                }
            }
            opponentBoardLayout?.ArrangeCards(gos);
            ReconcileAuras();
        }

        // Mevcut MinionView'ları silmeden sadece stat göstergelerini günceller.
        // Spell buff/debuff sonrası kullanılır — attack animasyonu için minyon nesneleri zone'da kalmalı.
        // OpponentBoardBeforeAttacks kullanılır: spell'ler uygulanmış, saldırılar henüz olmamış durumu.
        // Bu sayede saldırıda ölen minyonların buff'ları da görünür (snap.Opponent.Board'da ölü minyon yoktur).
        void RefreshOpponentBoardStatsOnly(GameSnapshot snap)
        {
            AnimDiag($"RefreshOpponentBoardStatsOnly (silmez, sadece stat) preAtk=[{Ids(snap.OpponentBoardBeforeAttacks)}]");
            // KRİTİK: kart-oynama snapshot'ında server OpponentBoardBeforeAttacks'i BOŞ liste yapar (saldırı yok).
            // Boş liste null DEĞİL → '?? snap.Opponent.Board' TETİKLENMEZ ve hiçbir minyon güncellenmezdi.
            // Sonuç: warcry hasarı (ör. Salamander → random enemy minion) badge gösterip HP'yi yansıtmıyordu
            // (stat ancak sonraki tur full refresh'te düşüyordu). Boşsa canlı board'a düş — o zaten hasarı içerir.
            var preAttack = (snap.OpponentBoardBeforeAttacks != null && snap.OpponentBoardBeforeAttacks.Count > 0)
                ? snap.OpponentBoardBeforeAttacks : snap.Opponent.Board;
            foreach (Transform child in opponentBoardZone)
            {
                var mv = child.GetComponent<MinionView>();
                if (mv == null) continue;
                var updated = preAttack.Find(m => m.InstanceId == mv.MinionId);
                if (updated != null) mv.UpdateStats(updated);
            }
        }

        // Spell sonrası player board günceller:
        // - PlayerBoardBeforeAttacks kullanılır: spell hasarı yansımış, saldırılar henüz olmamış.
        // - Sağ kalan minyonlar: stats güncellenir (health düşmüş görünür).
        // - Spell'de ölen minyonlar (preAttack'te yok): death animasyonu başlatılır.
        void RefreshPlayerBoardStatsOnly(GameSnapshot snap)
        {
            AnimDiag($"RefreshPlayerBoardStatsOnly (preAtk'te olmayanı SİLER) preAtk=[{Ids(snap.PlayerBoardBeforeAttacks)}]");
            var preAttack = snap.PlayerBoardBeforeAttacks ?? snap.Player.Board;
            foreach (Transform child in playerBoardZone)
            {
                var mv = child.GetComponent<MinionView>();
                if (mv == null) continue;
                var updated = preAttack.Find(m => m.InstanceId == mv.MinionId);
                if (updated != null)
                    mv.UpdateStats(updated);
                else
                {
                    // Spell'den öldü — henüz saldırı animasyonu başlamadı, şimdi kaldır
                    AnimDiag($"  RefreshPlayerBoardStatsOnly REMOVE id={mv.MinionId ?? "nullId"} (preAtk'te yok)");
                    StartCoroutine(ScaleDownAndDestroy(child.gameObject, 0.2f));
                }
            }
        }

        // ── Warcry Stat Badges ───────────────────────────
        // Warcry minyon oynanınca etkilenen minyonların stat değişimini (buff +, debuff -) büyülerdeki
        // gibi badge ile gösterir. Hangi minyonun etkilendiğini snapshot stat diff'iyle bulur
        // (random_friendly / random_enemy dahil) — pozisyon tahmini yok, gerçek ATK/HP farkı.
        Dictionary<string, Vector2Int> CaptureBoardStats(bool player, bool opponent)
        {
            var d = new Dictionary<string, Vector2Int>();
            if (player)   CaptureZoneStats(playerBoardZone,   d);
            if (opponent) CaptureZoneStats(opponentBoardZone, d);
            return d;
        }

        void CaptureZoneStats(Transform zone, Dictionary<string, Vector2Int> d)
        {
            if (zone == null) return;
            foreach (Transform child in zone)
            {
                if (!child.gameObject.activeSelf) continue;
                var m = child.GetComponent<MinionView>()?.GetMinion();
                if (m != null && !string.IsNullOrEmpty(m.InstanceId))
                    d[m.InstanceId] = new Vector2Int(m.Attack, m.Health);
            }
        }

        // Rakip (CPU veya PvP — fark yok) warcry minyon event'lerinin badge'i: SADECE event'in kendi
        // warcryStatChanges'ından (server'dan). Snapshot diff DEĞİL → aynı turdaki büyü/saldırı/dirge ile
        // KARIŞMAZ. Her warcry hamlesi kendi badge'ini gösterir, her büyü kendi badge'ini (spell branch).
        void ShowWarcryBadgesFromEvents(List<OpponentEvent> minionEvents)
        {
            if (minionEvents == null) return;
            foreach (var ev in minionEvents)
            {
                if (ev == null) continue;
                // Stat değişimleri (buff/debuff attack)
                if (ev.WarcryStatChanges != null)
                {
                    foreach (var sc in ev.WarcryStatChanges)
                    {
                        if (sc == null || string.IsNullOrEmpty(sc.InstanceId) || sc.AttackDelta == 0) continue;
                        // Rakip board (dostane buff): stat RefreshOpponentBoardStatsOnly ile zaten güncellendi → sadece badge.
                        var mv = FindMinionViewInZone(opponentBoardZone, sc.InstanceId);
                        if (mv == null)
                        {
                            // Player board (rakip debuff, PvP): minyon-dalında refresh edilmez → attack'i delta ile güncelle.
                            mv = FindMinionViewInZone(playerBoardZone, sc.InstanceId);
                            var m = mv?.GetMinion();
                            if (mv != null && m != null) mv.UpdateAttackOnly(m.Attack + sc.AttackDelta);
                        }
                        if (mv == null) continue;
                        mv.ShowStatChange(sc.AttackDelta);
                        mv.FlashGlow(sc.AttackDelta > 0 ? SaberPreset.SpellBuff : SaberPreset.SpellDebuff);
                    }
                }
                // Warcry hasarı (debuff_health) — rakip oynuyor → caster'ın rakibi = PLAYER hero.
                ShowWarcryDamageBadges(ev.WarcryDamage, playerHeroView);
            }
        }

        // Warcry hasar badge'leri — spell ShowDamage'ı gibi. enemyHeroView = caster'ın rakibi
        // (oyuncu oynarsa opponentHeroView, rakip oynarsa playerHeroView). 'enemy_hero' bağlama göre çözülür.
        void ShowWarcryDamageBadges(List<WarcryDamage> dmg, HeroView enemyHeroView)
        {
            if (dmg == null) return;
            foreach (var d in dmg)
            {
                if (d == null || d.Damage <= 0) continue;
                if (d.TargetId == "enemy_hero")
                {
                    enemyHeroView?.ShowDamage(d.Damage);
                    enemyHeroView?.FlashGlow(SaberPreset.SpellDamage);
                }
                else
                {
                    var mv = FindMinionViewInZone(opponentBoardZone, d.TargetId) ?? FindMinionViewInZone(playerBoardZone, d.TargetId);
                    if (mv != null) { mv.ShowDamage(d.Damage); mv.FlashGlow(SaberPreset.SpellDamage); }
                }
            }
        }

        MinionView FindMinionViewInZone(Transform zone, string instanceId)
        {
            if (zone == null) return null;
            foreach (Transform child in zone)
            {
                if (!child.gameObject.activeSelf) continue;
                var mv = child.GetComponent<MinionView>();
                if (mv != null && mv.MinionId == instanceId) return mv;
            }
            return null;
        }

        // before: değişimden ÖNCE yakalanan stat'lar. Refresh sonrası çağrılır; farkı olan minyona badge.
        void ShowWarcryStatBadges(Transform zone, Dictionary<string, Vector2Int> before)
        {
            if (zone == null || before == null) return;
            foreach (Transform child in zone)
            {
                if (!child.gameObject.activeSelf) continue;
                var mv = child.GetComponent<MinionView>();
                var m  = mv?.GetMinion();
                if (m == null || string.IsNullOrEmpty(m.InstanceId)) continue;
                if (!before.TryGetValue(m.InstanceId, out var old)) continue;   // yeni minyon → atla
                // SADECE attack farkı: warcry buff (+atk/+hp) / debuff (-atk) attack'i değiştirir; HP-only
                // değişimler (damage/heal/dirge — warcry değil) badge'lenmesin (onların kendi badge'i var).
                int delta = m.Attack - old.x;
                if (delta == 0) continue;
                mv.ShowStatChange(delta);
                mv.FlashGlow(delta > 0 ? SaberPreset.SpellBuff : SaberPreset.SpellDebuff);
            }
        }

        // ── Dirge Badges ─────────────────────────────────

        void ShowDirgeBadges(GameSnapshot snap)
        {
            ShowDirgeBadges(snap.DirgeEvents);
            ShowDirgeStatBadges(snap.DirgeStatChanges);
            ShowDirgeHeals(snap.DirgeHeals);
        }

        // Dirge bir hero'ya HASAR (DirgeEvents) veya HEAL (DirgeHeals — ör. Forest Wisp) verdiyse, badge gösterildikten
        // SONRA o hero'nun HP'sini snapshot değerine uygular (anim→stat kuralı). ShowDirgeBadges yalnız badge gösterir;
        // HP'yi call-site uygular → bu helper o uygulamanın TEK sahibi. Eskiden her oyuncu-aksiyonu yolu bunu ayrı/eksik
        // yapıyordu: saldırı/büyü yolları uyguluyordu ama hero-power + minyon-warcry yolları player hero'yu KAÇIRIYORDU
        // (dirge -N badge çıkıp HP düşmüyordu — ör. hero power'la öldürülen Black Dragon'un all_enemies dirge'i).
        // Oyuncu aksiyonu = atomik snapshot → snap.*.Health finaldir, erken-zıplama yok. Değişmeyen hero'ya Refresh no-op.
        void ApplyDirgeHeroHp(GameSnapshot snap)
        {
            bool hitPlayer   = (snap.DirgeEvents?.Exists(de => de.TargetId == "player_hero")   ?? false)
                            || (snap.DirgeHeals?.Exists(de => de.TargetId == "player_hero")    ?? false);
            bool hitOpponent = (snap.DirgeEvents?.Exists(de => de.TargetId == "opponent_hero") ?? false)
                            || (snap.DirgeHeals?.Exists(de => de.TargetId == "opponent_hero")  ?? false);
            if (playerHeroView   != null && hitPlayer)   playerHeroView.Refresh(snap.Player.Hero, snap.Player.Health, snap.Player.Armor);
            if (opponentHeroView != null && hitOpponent) opponentHeroView.Refresh(snap.Opponent.Hero, snap.Opponent.Health, snap.Opponent.Armor);
        }

        // Dirge heal badge: hero'ya (ör. Forest Wisp "Restore 3 health to your hero") VEYA minyonlara (ör. Archangel
        // dirge all_friendly_heal "Restore N health to all friendly units" → targetId = instanceId). Damage alanı heal
        // miktarını taşır (server dirgeHeals). Bu SADECE badge; HP'yi board/hero Refresh'i badge SONRASI uygular.
        void ShowDirgeHeals(List<DirgeEvent> heals)
        {
            if (heals == null || heals.Count == 0) return;
            bool any = false;
            foreach (var h in heals)
            {
                if (h.TargetId == "player_hero" || h.TargetId == "opponent_hero")
                {
                    HeroView hero = h.TargetId == "player_hero" ? playerHeroView : opponentHeroView;
                    if (hero == null) continue;
                    hero.ShowHeal(h.Damage);
                    hero.FlashGlow(SaberPreset.SpellRegen);   // yeşil heal glow (diğer heal'lerle tutarlı)
                    any = true;
                }
                else   // minyon heal'i: targetId = instanceId → iki board'da da ara (dirge damage badge'iyle aynı tarama)
                {
                    foreach (Transform child in playerBoardZone)
                    {
                        var mv = child.GetComponent<MinionView>();
                        if (mv != null && mv.MinionId == h.TargetId) { mv.ShowHeal(h.Damage); mv.FlashGlow(SaberPreset.SpellRegen); any = true; break; }
                    }
                    foreach (Transform child in opponentBoardZone)
                    {
                        var mv = child.GetComponent<MinionView>();
                        if (mv != null && mv.MinionId == h.TargetId) { mv.ShowHeal(h.Damage); mv.FlashGlow(SaberPreset.SpellRegen); any = true; break; }
                    }
                }
            }
            if (any && audioSource != null && spellHealClip != null) audioSource.PlayOneShot(spellHealClip);   // tek sefer (çoklu minyon heal'inde ses spam'i yok)
        }

        // Dirge all_friendly buff → etkilenen dost minyonlara "+N" atak badge'i (warcry buff badge'iyle aynı makine: ShowStatChange).
        void ShowDirgeStatBadges(List<WarcryStatChange> changes)
        {
            if (changes == null || changes.Count == 0) return;
            foreach (var ch in changes)
            {
                bool found = false;
                foreach (Transform child in playerBoardZone)
                {
                    var mv = child.GetComponent<MinionView>();
                    if (mv != null && mv.MinionId == ch.InstanceId) { mv.ShowStatChange(ch.AttackDelta); found = true; break; }
                }
                if (!found)
                foreach (Transform child in opponentBoardZone)
                {
                    var mv = child.GetComponent<MinionView>();
                    if (mv != null && mv.MinionId == ch.InstanceId) { mv.ShowStatChange(ch.AttackDelta); break; }
                }
            }
        }

        void ShowDirgeBadges(List<DirgeEvent> dirgeEvents)
        {
            if (dirgeEvents == null || dirgeEvents.Count == 0) return;
            if (audioSource != null && dirgeClip != null)
                audioSource.PlayOneShot(dirgeClip);
            foreach (var de in dirgeEvents)
            {
                if (de.TargetId == "player_hero")
                {
                    playerHeroView?.ShowDamage(de.Damage);
                }
                else if (de.TargetId == "opponent_hero")
                {
                    opponentHeroView?.ShowDamage(de.Damage);
                }
                else
                {
                    foreach (Transform child in playerBoardZone)
                    {
                        var mv = child.GetComponent<MinionView>();
                        if (mv != null && mv.MinionId == de.TargetId) { mv.ShowDamage(de.Damage); break; }
                    }
                    foreach (Transform child in opponentBoardZone)
                    {
                        var mv = child.GetComponent<MinionView>();
                        if (mv != null && mv.MinionId == de.TargetId) { mv.ShowDamage(de.Damage); break; }
                    }
                }
            }
        }

        // ── Battle Log ───────────────────────────────────

        void RefreshBattleLog(GameSnapshot snap)
        {
            if (battleLogText == null || snap.Log == null) return;
            battleLogText.text = string.Join("\n", snap.Log);
        }

        // ── Util ─────────────────────────────────────────

        static void ClearChildren(Transform parent)
        {
            if (parent == null) return;
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                var child = parent.GetChild(i);
                child.SetParent(null);   // detach immediately so iterators don't see it
                Destroy(child.gameObject);
            }
        }
    }
}

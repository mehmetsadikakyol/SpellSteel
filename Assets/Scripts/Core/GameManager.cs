using System;
using System.Collections.Generic;
using UnityEngine;
using ForgeOfMagic.Cards;
using ForgeOfMagic.Network;

namespace ForgeOfMagic.Core
{
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        static void Log(string msg) => Debug.Log(msg);

        // ── Events (UI'lar bunlara subscribe olur) ───────
        public event Action<GameSnapshot> OnSnapshotChanged;
        public event Action               OnSelectionChanged;
        public event Action               OnNotEnoughMana;   // Play denendi ama mana yetmedi → UI "not enough mana" hero sesi çalar
        public event Action<string>       OnError;

        // ── State ────────────────────────────────────────
        public GameSnapshot CurrentSnapshot { get; private set; }

        // Network modda: player bir aksiyon (attack/play/sacrifice/hero-power/end-turn) GÖNDERDİ ama server snapshot'ı
        // henüz GELMEDİ. Bu "gönderim-penceresi"nde başka aksiyon/End Turn tetiklenirse animasyon/board reconcile ile
        // yarışır (bug). Publish (herhangi bir snapshot) temizler. IsInputLocked bunu içerir → tüm aksiyonlar bu sürede kilitli.
        // Set edilince zaman damgası tutulur → server sessizce reddedip snapshot göndermezse ClearStaleActionInFlight temizler (deadlock önleme).
        bool  _actionInFlight;
        float _actionInFlightSince;
        public bool PlayerActionInFlight
        {
            get => _actionInFlight;
            private set { _actionInFlight = value; if (value) _actionInFlightSince = Time.unscaledTime; }
        }

        // Güvenlik: aksiyon gönderildi ama zaman aşımı içinde snapshot gelmediyse (server sessiz-red/paket kaybı) flag'i temizle → input takılmasın.
        public void ClearStaleActionInFlight(float timeoutSec = 5f)
        {
            if (_actionInFlight && Time.unscaledTime - _actionInFlightSince > timeoutSec)
                _actionInFlight = false;
        }

        GameEngine _engine;
        int        _heroPowerUsedTurn   = -1;     // network modda hero power'ın kullanıldığı tur (glow için)
        string     _selectedHandIndex   = null;   // seçili el kartı indexi (string çünkü nullable int yok)
        string     _selectedMinionId    = null;   // seçili board minionu

        // ── Pending selection (BattleMenu'dan gelir) ─────
        public static string PendingRace   = null;
        public static string PendingHeroId = null;
        public static bool   TutorialMode  = false;   // TUTORIAL: GameScene tutorial modunda açıldı (Director StartLocalTutorialGame'i çağırır)
        // TUTORIAL rehberli-adım kısıtı: Director adım başında set eder (ApplyStepRestriction), bitince temizler. Sadece TutorialMode'da uygulanır.
        public static string TutorialLockCardId     = null;   // null/boş → kısıt yok; set ise YALNIZ bu id'li el kartı seçilebilir
        public static bool   TutorialAllowPlay       = true;  // seçili kart battlefield'e oynanabilir mi
        public static bool   TutorialAllowSacrifice  = true;  // seçili kart feda edilebilir mi
        public static bool   TutorialAllowHeroPower   = true; // hero power kullanılabilir mi (yalnız UseHeroPower adımında açık; yoksa mana harcanıp akış bozulur)
        public static string TutorialPlayerName       = null; // tutorial'da oyuncu hero'sunun EKRANDA görünecek adı (scenario'dan, ör. "Commander"); null → hero data adı
        public static bool   TutorialAllowEndTurn     = true; // tur bitirilebilir mi (yalnız EndTurn adımında açık; yoksa yanlış turda bitirilip akış bozulur)
        public static bool   TutorialAllowAttack      = true; // saldırı yapılabilir mi (yalnız AttackAny adımında açık; yoksa minion atağı erken harcanıp sonraki attack adımı stuck olur)

        // ── Config ───────────────────────────────────────
        [Header("Starting Config — Player (Editor fallback)")]
        public string startingRace   = "human";
        public string startingHeroId = "hero_human_001";

        [Header("Starting Config — Opponent (Test)")]
        public string opponentRace   = "undead";
        public string opponentHeroId = "hero_undead_001";

        [Header("AI Difficulty")]
        [Range(0, 100)]
        public int difficulty = 100;
        [Range(0, 200)]
        public int maxNoise   = 30;

        // ── Lifecycle ────────────────────────────────────

        void Awake()
        {
            if (Instance != null) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
        }

        void Start()
        {
            // Network modunda server snapshot bekle, local engine başlatma
            if (ForgeOfMagic.Network.NetworkGameManager.IsActive) return;
            if (TutorialMode) return;   // TUTORIAL: TutorialDirector sabit-deste/pasif-rakip oyunu başlatır — normal local oyun başlatma
            LoadAndStartGame();
        }

        // ── Game Init ────────────────────────────────────

        public void LoadAndStartGame()
        {
            var api = ApiClient.Instance;
            if (api == null) { Debug.LogError("ApiClient not found in scene!"); return; }

            // BattleMenu'dan seçim geldiyse onu kullan, yoksa Inspector fallback
            var race   = !string.IsNullOrEmpty(PendingRace)   ? PendingRace   : startingRace;
            var heroId = !string.IsNullOrEmpty(PendingHeroId) ? PendingHeroId : startingHeroId;
            PendingRace   = null;
            PendingHeroId = null;

            List<CardData> loadedCards    = null;
            List<CardData> loadedOppCards = null;
            List<CardData> allCards       = null;
            HeroData       loadedHero     = null;
            HeroData       loadedOppHero  = null;
            int            pending        = 5;

            void TryStart() { if (--pending == 0) StartGame(loadedCards, loadedOppCards, allCards, loadedHero, loadedOppHero); }

            api.GetCards(race, cards => { loadedCards = cards;    TryStart(); },
                err => { Debug.LogError($"[GameManager] Deck load failed: {err}"); OnError?.Invoke($"Cards load failed: {err}"); TryStart(); });

            api.GetCards(opponentRace, cards => { loadedOppCards = cards; TryStart(); },
                err => { Debug.LogWarning($"[GameManager] Opponent deck load failed: {err}"); TryStart(); });

            api.GetCards(null, cards => { allCards = cards; TryStart(); },
                err => { Debug.LogWarning($"[GameManager] AllCards load failed (using deck as fallback): {err}"); allCards = loadedCards; TryStart(); });

            api.GetHero(heroId, hero => { loadedHero = hero;    TryStart(); },
                err => { Debug.LogError($"[GameManager] Hero load failed: {err}"); OnError?.Invoke($"Hero load failed: {err}"); TryStart(); });

            api.GetHero(opponentHeroId, hero => { loadedOppHero = hero; TryStart(); },
                err => { Debug.LogWarning($"[GameManager] Opponent hero load failed: {err}"); TryStart(); });
        }

        void StartGame(List<CardData> deck, List<CardData> oppDeck, List<CardData> allCards, HeroData hero, HeroData oppHero)
        {
            if (deck == null || deck.Count == 0)
            {
                Debug.LogError("[GameManager] StartGame aborted — deck is null or empty. Check server and Unity Console for ApiClient errors.");
                OnError?.Invoke("Failed to load card deck from server.");
                return;
            }
            if (hero == null)
            {
                Debug.LogError("[GameManager] StartGame aborted — hero is null. Check server connection.");
                OnError?.Invoke("Failed to load hero from server.");
                return;
            }
            var finalOppDeck = (oppDeck != null && oppDeck.Count > 0) ? oppDeck : deck;
            var finalOppHero = oppHero ?? hero;
            _engine = new GameEngine(deck, hero, opponentHero: finalOppHero, allCards: allCards, opponentDeck: finalOppDeck, difficulty: difficulty, maxNoise: maxNoise);
            ClearSelection();

            // Oyun başlamadan önce tüm kart resimlerini preload et
            var imageLoader = ForgeOfMagic.Network.ImageLoader.Instance;
            if (imageLoader != null)
            {
                var urls = new HashSet<string>();
                if (hero?.image_url != null) urls.Add(hero.image_url);
                var sourceList = allCards ?? deck;
                foreach (var c in sourceList)
                    if (c?.image_url != null) urls.Add(DeviceProfile.CardArtUrl(c.image_url, c.thumb_image_url));
                imageLoader.Preload(urls);
            }

            Publish(_engine.Snapshot());
            Log("Game started!");
        }

        // ── Tutorial (client-only, local engine) ──────────
        // TUTORIAL: sabit deste/hero ile DETERMİNİSTİK + PASİF-RAKİP yerel oyun başlat (server yok). onReady → Director devralır.
        public void StartLocalTutorialGame(string playerHeroId, string[] playerDeckIds, string oppHeroId, string[] oppDeckIds, Action onReady = null)
        {
            var api = ApiClient.Instance;
            if (api == null) { Debug.LogError("[Tutorial] ApiClient not found"); return; }
            List<CardData> allCards = null; HeroData pHero = null, oHero = null; int pending = 3;
            void Try() { if (--pending == 0) BuildTutorialGame(playerDeckIds, oppDeckIds, allCards, pHero, oHero, onReady); }
            api.GetCards(null, c => { allCards = c; Try(); }, e => { Debug.LogError($"[Tutorial] cards load failed: {e}"); Try(); });
            api.GetHero(playerHeroId, h => { pHero = h; Try(); }, e => { Debug.LogError($"[Tutorial] player hero failed: {e}"); Try(); });
            api.GetHero(oppHeroId,    h => { oHero = h; Try(); }, e => { Debug.LogWarning($"[Tutorial] opponent hero failed: {e}"); Try(); });
        }

        void BuildTutorialGame(string[] playerDeckIds, string[] oppDeckIds, List<CardData> allCards, HeroData pHero, HeroData oHero, Action onReady)
        {
            if (allCards == null || allCards.Count == 0 || pHero == null) { OnError?.Invoke("Tutorial load failed (cards/hero)"); return; }
            var byId = new Dictionary<string, CardData>();
            foreach (var c in allCards) if (c != null && !byId.ContainsKey(c.id)) byId[c.id] = c;

            List<CardData> BuildDeck(string[] ids)
            {
                var d = new List<CardData>();
                if (ids != null)
                    foreach (var id in ids)
                        if (byId.TryGetValue(id, out var c)) d.Add(c.Clone());
                // 30'a tamamla — verilen id'leri döngüsel tekrarla (deterministik; fatigue olmasın)
                int k = 0;
                while (d.Count < 30 && ids != null && ids.Length > 0 && k <= 200)
                {
                    if (byId.TryGetValue(ids[k % ids.Length], out var c)) d.Add(c.Clone());
                    k++;
                }
                return d;
            }

            var playerDeck = BuildDeck(playerDeckIds);
            var oppDeck    = BuildDeck(oppDeckIds);
            if (playerDeck.Count == 0) { OnError?.Invoke("Tutorial: player deck empty (check card ids)"); return; }

            _engine = new GameEngine(playerDeck, pHero, opponentHero: oHero, allCards: allCards, opponentDeck: oppDeck, deterministic: true);
            _engine.SuppressOpponentAI = true;
            ClearSelection();
            _engine.Mulligan(new List<int>());   // mulligan'ı kapat (tutorial'da mulligan yok)

            // Kartlar/portreler GÖRÜNMEDEN önce tutorial'da kullanılan görselleri cache'e al; BİTİNCE board'u yayınla + onReady
            // (loading screen o ana kadar örter → pop-in olmaz). allCards'ı DEĞİL yalnız oynanan desteyi preload et → hızlı.
            void Ready() { Publish(_engine.Snapshot()); onReady?.Invoke(); }
            var imageLoader = ForgeOfMagic.Network.ImageLoader.Instance;
            if (imageLoader != null)
            {
                var urls = new HashSet<string>();
                if (pHero?.image_url != null) urls.Add(pHero.image_url);
                if (oHero?.image_url != null) urls.Add(oHero.image_url);
                foreach (var c in playerDeck) if (c?.image_url != null) urls.Add(c.image_url);
                foreach (var c in oppDeck)    if (c?.image_url != null) urls.Add(c.image_url);
                imageLoader.Preload(urls, onAllDone: Ready);
            }
            else Ready();
        }

        // ── Player Actions ───────────────────────────────

        public void SelectHandCard(int index)
        {
            if (ForgeOfMagic.Network.NetworkGameManager.IsActive)
            {
                // Network modunda engine yok — snapshot üzerinden kontrol et
                var snap = CurrentSnapshot;
                if (snap?.Active != "player") return;
                if (index < 0 || index >= snap.Player?.Hand?.Count) return;
                // Mana VE board-dolu kontrolü ARTIK seçimde değil — kart HER ZAMAN seçilebilir (donmuş hissi olmasın);
                // oynanınca (board'a konulunca) mana yetmezse "Not enough mana", board doluysa "Board is full" sesi + reddedilir.
                _selectedHandIndex = index.ToString();
                _selectedMinionId  = null;
                OnSelectionChanged?.Invoke();
                return;
            }
            if (_engine == null) return;
            if (TutorialMode && !string.IsNullOrEmpty(TutorialLockCardId))
            {
                // Rehberli adım: yalnız kilitli kart seçilebilir (oynanamaz olsa bile sacrifice için seçilebilsin; aksiyon downstream doğrulanır).
                var hand = CurrentSnapshot?.Player?.Hand;
                if (hand == null || index < 0 || index >= hand.Count || hand[index].id != TutorialLockCardId) return;
            }
            else if (!_engine.CanPlayCard(index)) return;
            _selectedHandIndex = index.ToString();
            _selectedMinionId  = null;
            OnSelectionChanged?.Invoke();
        }

        public void SelectBoardMinion(string instanceId)
        {
            if (TutorialMode && !TutorialAllowAttack) return;   // tutorial: saldırı adımı değil → minion SEÇİLEMEZ (buggy "saldır ama hasar yok" olmasın)
            if (ForgeOfMagic.Network.NetworkGameManager.IsActive)
            {
                if (_selectedHandIndex != null && GetSelectedHandCard()?.CardType == Cards.CardType.Spell) return;
                if (_selectedMinionId == instanceId) { ClearSelection(); return; }
                var snap = CurrentSnapshot;
                if (snap?.Active != "player") return;
                var m = snap.Player?.Board?.Find(x => x.InstanceId == instanceId);
                if (m != null && !m.HasAttacked && !m.IsFrozen && m.Attack > 0)
                {
                    _selectedMinionId = instanceId; _selectedHandIndex = null; OnSelectionChanged?.Invoke();
                }
                else { ClearSelection(); }
                return;
            }

            if (_engine == null) return;
            if (_selectedHandIndex != null && GetSelectedHandCard()?.CardType == Cards.CardType.Spell) return;
            if (_selectedMinionId == instanceId) { ClearSelection(); return; }
            if (_engine.CanAttack(instanceId))
            { _selectedMinionId = instanceId; _selectedHandIndex = null; OnSelectionChanged?.Invoke(); }
            else { ClearSelection(); }
        }

        // Seçili kartın manası yetiyor mu (network snapshot). UI, deselect'ten ÖNCE bunu kontrol eder.
        public bool CanAffordSelected()
        {
            var snap = CurrentSnapshot;
            var card = GetSelectedHandCard();
            if (snap?.Player == null || card == null) return false;
            return snap.Player.Mana >= card.mana_cost;
        }

        public void PlaySelectedCard()
        {
            if (_selectedHandIndex == null) return;
            if (TutorialMode && !TutorialAllowPlay) return;   // rehberli adım oynamaya izin vermiyor (ör. sacrifice adımı)
            if (ForgeOfMagic.Network.NetworkGameManager.IsActive)
            {
                if (!CanAffordSelected()) { OnNotEnoughMana?.Invoke(); return; }   // mana yetmez → ses, oynama, kart SEÇİLİ kalır
                ForgeOfMagic.Network.NetworkGameManager.Instance.SendPlayCard(int.Parse(_selectedHandIndex)); PlayerActionInFlight = true; ClearSelection(); return;
            }
            var snap = _engine.PlayCard(int.Parse(_selectedHandIndex));
            ClearSelection(); Publish(snap);
        }

        public void PlaySelectedCardWithTarget(string targetId)
        {
            if (_selectedHandIndex == null) return;
            if (TutorialMode && !TutorialAllowPlay) return;   // rehberli adım oynamaya izin vermiyor
            if (ForgeOfMagic.Network.NetworkGameManager.IsActive)
            {
                if (!CanAffordSelected()) { OnNotEnoughMana?.Invoke(); return; }   // mana yetmez → ses, oynama, kart SEÇİLİ kalır
                ForgeOfMagic.Network.NetworkGameManager.Instance.SendPlayCard(int.Parse(_selectedHandIndex), targetId); PlayerActionInFlight = true; ClearSelection(); return;
            }
            var snap = _engine.PlayCard(int.Parse(_selectedHandIndex), targetId);
            ClearSelection(); Publish(snap);
        }

        // ── Sacrifice ─────────────────────────────────────
        // Seçili el kartı feda edilebilir mi: benim turum + bu tur HENÜZ FEDA EDİLMEDİ (tur başına 1) + kart sac>0.
        // Play/attack/hero-power sacrifice'ı ETKİLEMEZ — oyuncu ister önce ister sonra feda eder. SacrificeButtonView gösterir/gizler.
        // Network (PvP+CPU) ve LOCAL (tutorial, _engine) iki modda da çalışır — snapshot tabanlı (HasSacrificedThisTurn + card.sacrifice).
        public bool CanSacrificeSelected()
        {
            if (_selectedHandIndex == null) return false;
            var snap = CurrentSnapshot;
            if (snap?.Active != "player" || snap.Player == null) return false;
            if (snap.Player.HasSacrificedThisTurn) return false;   // tur başına 1: bu tur zaten feda edildiyse yok (play/attack etkilemez)
            var card = GetSelectedHandCard();
            return card != null && card.sacrifice > 0;        // 0 = feda edilemez
        }

        // Seçili kartın feda edince kazandıracağı mana (buton "Sacrifice +N" etiketi için). 0 = geçersiz.
        public int SelectedSacrificeGain()
            => CanSacrificeSelected() ? (GetSelectedHandCard()?.sacrifice ?? 0) : 0;

        public void SacrificeSelectedCard()
        {
            if (!CanSacrificeSelected()) return;
            if (TutorialMode && !TutorialAllowSacrifice) return;   // rehberli adım feda etmeye izin vermiyor (ör. play adımı)
            int idx = int.Parse(_selectedHandIndex);
            if (ForgeOfMagic.Network.NetworkGameManager.IsActive)
            {
                ForgeOfMagic.Network.NetworkGameManager.Instance.SendSacrificeCard(idx);
                PlayerActionInFlight = true;
                ClearSelection();
                return;
            }
            var snap = _engine.SacrificeCard(idx);
            ClearSelection(); Publish(snap);
        }

        public void AttackTarget(string targetId)
        {
            if (_selectedMinionId == null) { Debug.LogError($"[GameManager] AttackTarget called with no selected minion!"); return; }
            if (ForgeOfMagic.Network.NetworkGameManager.IsActive)
            { ForgeOfMagic.Network.NetworkGameManager.Instance.SendAttack(_selectedMinionId, targetId); PlayerActionInFlight = true; ClearSelection(); return; }
            string attackerId = _selectedMinionId;
            var attackerBefore = CurrentSnapshot?.Player?.Board?.Find(m => m.InstanceId == attackerId);
            int attacksBeforeThisTurn = attackerBefore?.AttacksThisTurn ?? 0;
            var snap = _engine.AttackTarget(attackerId, targetId);
            var attackerInSnap = snap.Player.Board.Find(m => m.InstanceId == attackerId);
            if (attackerInSnap != null && attackerInSnap.AttacksThisTurn == attacksBeforeThisTurn)
                Debug.LogWarning($"[GameManager] AttackTarget rejected. attacker={attackerId} target={targetId}");
            ClearSelection(); Publish(snap);
        }

        public bool CanUseHeroPower()
        {
            if (TutorialMode && !TutorialAllowHeroPower) return false;   // tutorial: hero power kilitli (yanlışlıkla mana harcanıp akış bozulmasın)
            if (ForgeOfMagic.Network.NetworkGameManager.IsActive)
            {
                var snap = CurrentSnapshot;
                if (snap?.Active != "player") return false;
                // Network modda hero power tur başına bir kez — server used-state'i snapshot'ta
                // gelmediği için bu turda kullanıldıysa client kendi takibiyle engeller (glow söner).
                if (_heroPowerUsedTurn == snap.Turn) return false;
                var hp = snap.Player?.Hero?.hero_power;
                return hp != null && snap.Player.Mana >= hp.mana_cost;
            }
            return _engine != null && _engine.CanUseHeroPower();
        }

        public void UseHeroPower(string targetId = null)
        {
            if (ForgeOfMagic.Network.NetworkGameManager.IsActive)
            {
                _heroPowerUsedTurn = CurrentSnapshot?.Turn ?? -1;  // bu tur kullanıldı (glow söner)
                ForgeOfMagic.Network.NetworkGameManager.Instance.SendHeroPower(targetId);
                PlayerActionInFlight = true;
                ClearSelection(); return;
            }
            if (_engine == null) return;
            var snap = _engine.UseHeroPower(targetId);
            ClearSelection(); Publish(snap);
        }

        public void EndTurn()
        {
            if (TutorialMode && !TutorialAllowEndTurn) return;   // tutorial: bu adımda tur bitirilemez (yalnız EndTurn adımında açık)
            if (ForgeOfMagic.Network.NetworkGameManager.IsActive)
            { ClearSelection(); ForgeOfMagic.Network.NetworkGameManager.Instance.SendEndTurn(); PlayerActionInFlight = true; return; }
            if (_engine == null) return;
            ClearSelection();
            var snap = _engine.EndTurn();
            Log($"[EndTurn] PlayerHP={snap.Player.Health}(+{snap.Player.Armor}armor) OppHP={snap.Opponent.Health}");
            Publish(snap);
        }

        public void SubmitMulligan(List<int> indices)
        {
            if (ForgeOfMagic.Network.NetworkGameManager.IsActive)
            { ForgeOfMagic.Network.NetworkGameManager.Instance.SendMulligan(indices); return; }
            if (_engine == null) return;
            Publish(_engine.Mulligan(indices));
        }

        public void RestartGame() => LoadAndStartGame();

        // ── Queries ──────────────────────────────────────

        public int  GetSelectedHandIndexValue()       => _selectedHandIndex != null ? int.Parse(_selectedHandIndex) : -1;
        public bool IsHandCardSelected(int index)   => _selectedHandIndex == index.ToString();
        public bool IsMinionSelected(string id)     => _selectedMinionId == id;
        public bool HasHandSelection()              => _selectedHandIndex != null;
        public bool HasMinionSelection()            => _selectedMinionId != null;

        public void ClearHandSelection()
        {
            _selectedHandIndex = null;
            OnSelectionChanged?.Invoke();
        }

        public CardData GetSelectedHandCard()
        {
            if (_selectedHandIndex == null || CurrentSnapshot?.Player?.Hand == null) return null;
            int idx = int.Parse(_selectedHandIndex);
            return idx < CurrentSnapshot.Player.Hand.Count ? CurrentSnapshot.Player.Hand[idx] : null;
        }

        public List<string> GetValidAttackTargetIds()
        {
            if (_selectedMinionId == null || CurrentSnapshot == null) return new List<string>();

            // Guard minyonlar varsa sadece onlar hedef alınabilir (shadow olanlar hariç)
            var guardMinions = CurrentSnapshot.Opponent.Board.FindAll(m => m.Taunt && !m.Shadow);
            if (guardMinions.Count > 0)
                return guardMinions.ConvertAll(m => m.InstanceId);

            var ids = new List<string>();
            foreach (var m in CurrentSnapshot.Opponent.Board)
                if (!m.Shadow) ids.Add(m.InstanceId);  // shadow minyonlar hedef alınamaz
            ids.Add("hero");
            return ids;
        }

        // ── Helpers ──────────────────────────────────────

        // Ana menüye dönerken çağrılır — önceki maçın state'i tamamen sıfırlanır
        // (aksi halde yeni GameScene açılınca eski snapshot render edilip animasyonlar tekrar oynar)
        public void ResetState()
        {
            _engine            = null;
            CurrentSnapshot    = null;
            _heroPowerUsedTurn = -1;
            _selectedHandIndex = null;
            _selectedMinionId  = null;
            PendingRace        = null;
            PendingHeroId      = null;
        }

        public void ClearSelection()
        {
            _selectedHandIndex = null;
            _selectedMinionId  = null;
            OnSelectionChanged?.Invoke();
        }

        void Publish(GameSnapshot snap)
        {
            PlayerActionInFlight = false;   // server yanıtı geldi → gönderim-penceresi kapandı (animasyon-kilidi ayrı korur)
            CurrentSnapshot = snap;
            OnSnapshotChanged?.Invoke(snap);
        }

        // Network modunda server'dan gelen snapshot'ı doğrudan yayınla
        public void PublishNetwork(GameSnapshot snap) => Publish(snap);
    }
}

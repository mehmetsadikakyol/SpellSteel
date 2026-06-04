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
        public event Action<string>       OnError;

        // ── State ────────────────────────────────────────
        public GameSnapshot CurrentSnapshot { get; private set; }

        GameEngine _engine;
        string     _selectedHandIndex   = null;   // seçili el kartı indexi (string çünkü nullable int yok)
        string     _selectedMinionId    = null;   // seçili board minionu

        // ── Pending selection (BattleMenu'dan gelir) ─────
        public static string PendingRace   = null;
        public static string PendingHeroId = null;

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
                    if (c?.image_url != null) urls.Add(c.image_url);
                imageLoader.Preload(urls);
            }

            Publish(_engine.Snapshot());
            Log("Game started!");
        }

        // ── Player Actions ───────────────────────────────

        public void SelectHandCard(int index)
        {
            if (_engine == null || !_engine.CanPlayCard(index)) return;
            _selectedHandIndex = index.ToString();
            _selectedMinionId  = null;
            OnSelectionChanged?.Invoke();
        }

        public void SelectBoardMinion(string instanceId)
        {
            if (_engine == null) return;

            // Elde spell seçiliyse minyon seçimine izin verme
            if (_selectedHandIndex != null && GetSelectedHandCard()?.CardType == Cards.CardType.Spell) return;

            if (_selectedMinionId == instanceId)
            {
                ClearSelection(); return;
            }

            if (_engine.CanAttack(instanceId))
            {
                _selectedMinionId  = instanceId;
                _selectedHandIndex = null;
                OnSelectionChanged?.Invoke();
            }
            else
            {
                ClearSelection();
            }
        }

        public void PlaySelectedCard()
        {
            if (_selectedHandIndex == null) return;
            if (ForgeOfMagic.Network.NetworkGameManager.IsActive)
            { ForgeOfMagic.Network.NetworkGameManager.Instance.SendPlayCard(int.Parse(_selectedHandIndex)); ClearSelection(); return; }
            var snap = _engine.PlayCard(int.Parse(_selectedHandIndex));
            ClearSelection(); Publish(snap);
        }

        public void PlaySelectedCardWithTarget(string targetId)
        {
            if (_selectedHandIndex == null) return;
            if (ForgeOfMagic.Network.NetworkGameManager.IsActive)
            { ForgeOfMagic.Network.NetworkGameManager.Instance.SendPlayCard(int.Parse(_selectedHandIndex), targetId); ClearSelection(); return; }
            var snap = _engine.PlayCard(int.Parse(_selectedHandIndex), targetId);
            ClearSelection(); Publish(snap);
        }

        public void AttackTarget(string targetId)
        {
            if (_selectedMinionId == null) { Debug.LogError($"[GameManager] AttackTarget called with no selected minion!"); return; }
            if (ForgeOfMagic.Network.NetworkGameManager.IsActive)
            { ForgeOfMagic.Network.NetworkGameManager.Instance.SendAttack(_selectedMinionId, targetId); ClearSelection(); return; }
            string attackerId = _selectedMinionId;
            var attackerBefore = CurrentSnapshot?.Player?.Board?.Find(m => m.InstanceId == attackerId);
            int attacksBeforeThisTurn = attackerBefore?.AttacksThisTurn ?? 0;
            var snap = _engine.AttackTarget(attackerId, targetId);
            var attackerInSnap = snap.Player.Board.Find(m => m.InstanceId == attackerId);
            if (attackerInSnap != null && attackerInSnap.AttacksThisTurn == attacksBeforeThisTurn)
                Debug.LogWarning($"[GameManager] AttackTarget rejected. attacker={attackerId} target={targetId}");
            ClearSelection(); Publish(snap);
        }

        public bool CanUseHeroPower() => _engine != null && _engine.CanUseHeroPower();

        public void UseHeroPower(string targetId = null)
        {
            if (ForgeOfMagic.Network.NetworkGameManager.IsActive)
            { ForgeOfMagic.Network.NetworkGameManager.Instance.SendHeroPower(targetId); ClearSelection(); return; }
            if (_engine == null) return;
            var snap = _engine.UseHeroPower(targetId);
            ClearSelection(); Publish(snap);
        }

        public void EndTurn()
        {
            if (ForgeOfMagic.Network.NetworkGameManager.IsActive)
            { ClearSelection(); ForgeOfMagic.Network.NetworkGameManager.Instance.SendEndTurn(); return; }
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

        void ClearSelection()
        {
            _selectedHandIndex = null;
            _selectedMinionId  = null;
            OnSelectionChanged?.Invoke();
        }

        void Publish(GameSnapshot snap)
        {
            CurrentSnapshot = snap;
            OnSnapshotChanged?.Invoke(snap);
        }

        // Network modunda server'dan gelen snapshot'ı doğrudan yayınla
        public void PublishNetwork(GameSnapshot snap) => Publish(snap);
    }
}

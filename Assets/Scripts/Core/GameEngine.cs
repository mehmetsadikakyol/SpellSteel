using System;
using System.Collections.Generic;
using System.Linq;
using ForgeOfMagic.Cards;
using UnityEngine;

namespace ForgeOfMagic.Core
{
    public class GameEngine
    {
        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        static void Log(string msg) => Debug.Log(msg);
        // ── Internal state ───────────────────────────────

        class InternalPlayer
        {
            public HeroData          Hero     { get; set; }
            public int               Health   { get; set; } = 30;
            public int               Armor    { get; set; } = 0;
            public int               Mana     { get; set; } = 0;
            public int               MaxMana  { get; set; } = 0;
            public List<CardData>    Hand     { get; set; } = new();
            public List<BoardMinion> Board    { get; set; } = new();
            public Queue<CardData>   Deck     { get; set; } = new();
            public int               Fatigue  { get; set; } = 0;
            public bool              HasSacrificedThisTurn { get; set; } = false;   // tur başına 1 sacrifice
        }

        readonly InternalPlayer     _player   = new();
        readonly InternalPlayer     _opponent = new();
        string                      _active   = "player";
        int                         _turn     = 1;
        string                      _status   = "active";
        string                      _winner   = null;
        readonly List<string>       _log      = new();
        readonly List<OpponentEvent> _opponentEvents = new();
        readonly List<BoardMinion>   _opponentBoardBeforeAttacks = new();
        readonly List<BoardMinion>   _playerBoardBeforeAttacks   = new();
        readonly List<DirgeEvent>    _dirgeEvents              = new();
        readonly List<BoardMinion>   _dirgeSummons             = new();
        readonly List<string>        _aegisAbsorbedIds         = new();
        int                          _attackerLifestealHeal     = 0;
        readonly Dictionary<string, int> _regenHeals           = new();
        readonly Dictionary<string, int> _opponentRegenHeals   = new();
        readonly List<string>        _combatDeadPlayerIds      = new();
        readonly List<string>        _combatDeadOpponentIds    = new();
        int                          _playerHealthBeforeOppTurn  = 30;
        int                          _playerArmorBeforeOppTurn   = 0;
        int                          _playerHealthAfterSpells    = 30;
        int                          _playerArmorAfterSpells     = 0;
        Dictionary<string, CardData> _cardRegistry             = new();
        bool                         _heroPowerUsedThisTurn         = false;
        bool                         _opponentHeroPowerUsedThisTurn = false;
        bool                         _isMulliganPhase               = true;
        public bool                  SuppressOpponentAI             = false;   // TUTORIAL: rakip turu pasif (AI çalışmaz) — sadece client-only tutorial için

        static readonly System.Random _rng = new();

        // ── Constructor ──────────────────────────────────

        float _noiseFactor = 0f; // 0=no noise (difficulty=100), 1=max noise (difficulty=0)
        int   _noiseMax    = 30;

        public GameEngine(List<CardData> playerDeck, HeroData playerHero, HeroData opponentHero = null, List<CardData> allCards = null, List<CardData> opponentDeck = null, int difficulty = 100, int maxNoise = 30, bool deterministic = false)
        {
            _noiseFactor = 1f - Math.Clamp(difficulty, 0, 100) / 100f;
            _noiseMax    = Math.Max(0, maxNoise);
            var oppDeckSource = (opponentDeck != null && opponentDeck.Count > 0) ? opponentDeck : playerDeck;

            // Card registry: summon gibi efektler için ID'den kart araması
            var sourceList = allCards ?? playerDeck;
            foreach (var c in sourceList)
                _cardRegistry[c.id] = c;

            // Her kart için bağımsız clone — player/opponent birbirini etkilemesin
            var playerCopies   = playerDeck.ConvertAll(c => c.Clone());
            var opponentCopies = oppDeckSource.ConvertAll(c => c.Clone());

            // Base değerlerini klonlar üzerinde kilitle
            foreach (var c in playerCopies)   c.LockBaseValues();
            foreach (var c in opponentCopies) c.LockBaseValues();

            // Player deck — toplam 30 kart (el + kapalı deste)
            const int DeckSize = 30;
            var deck = deterministic ? playerCopies : Shuffle(playerCopies);   // TUTORIAL deterministik: sıra korunur → ilk kartlar = sabit açılış eli
            foreach (var c in deck.Take(DeckSize)) _player.Deck.Enqueue(c);
            _player.Hero    = playerHero;
            _player.Health  = playerHero.health > 0 ? playerHero.health : 30;
            _player.Armor   = playerHero.armor;
            _player.Mana    = 1;
            _player.MaxMana = 1;
            _playerHealthBeforeOppTurn = _player.Health;
            _playerArmorBeforeOppTurn  = _player.Armor;
            _playerHealthAfterSpells   = _player.Health;
            _playerArmorAfterSpells    = _player.Armor;

            // Opponent deck — toplam 30 kart
            var oppDeck = deterministic ? opponentCopies : Shuffle(opponentCopies);
            foreach (var c in oppDeck.Take(DeckSize)) _opponent.Deck.Enqueue(c);
            _opponent.Hero   = opponentHero ?? new HeroData { id = "cpu", name = "CPU Mage", title = "Arcane Intelligence" };
            _opponent.Health = _opponent.Hero.health > 0 ? _opponent.Hero.health : 30;
            _opponent.Armor  = _opponent.Hero.armor;

            // Opening hands
            for (int i = 0; i < 3; i++) DrawCard(_player);
            for (int i = 0; i < 4; i++) DrawCard(_opponent);

            // CPU mulligan: replace cards with mana_cost > 4 with random deck cards (deterministik tutorial'da ATLA — rng yok)
            if (!deterministic)
            {
                var oppDeckList = new List<CardData>(_opponent.Deck);
                _opponent.Deck.Clear();
                var availPos = Enumerable.Range(0, oppDeckList.Count).ToList();
                for (int i = 0; i < _opponent.Hand.Count; i++)
                {
                    if (_opponent.Hand[i].mana_cost > 4 && availPos.Count > 0)
                    {
                        int pick = _rng.Next(availPos.Count);
                        int pos  = availPos[pick];
                        availPos.RemoveAt(pick);
                        var tmp            = _opponent.Hand[i];
                        _opponent.Hand[i]  = oppDeckList[pos];
                        oppDeckList[pos]   = tmp;
                    }
                }
                foreach (var c in oppDeckList) _opponent.Deck.Enqueue(c);
            }

            string playerHandDesc = string.Join(", ", _player.Hand.Select(c => $"{c.name}(mana={c.mana_cost} atk={c.attack} hp={c.health})"));
            Log($"[GameStart] PLAYER starting hand ({_player.Hand.Count} cards): {playerHandDesc}");
            Log($"[GameStart] OPPONENT starting hand: {_opponent.Hand.Count} cards (hidden)");

            _log.Add("Game started! Draw your cards and begin.");
        }

        // ── Public API ───────────────────────────────────

        public GameSnapshot Snapshot() => new()
        {
            IsMulliganPhase = _isMulliganPhase,
            Player = new PlayerSnapshot
            {
                Hero      = _player.Hero,
                Health    = _player.Health,
                Armor     = _player.Armor,
                Mana      = _player.Mana,
                MaxMana   = _player.MaxMana,
                Hand      = new List<CardData>(_player.Hand),
                Board     = _player.Board.ConvertAll(m => m.Clone()),
                DeckCount = _player.Deck.Count,
                Fatigue   = _player.Fatigue,
                HasSacrificedThisTurn = _player.HasSacrificedThisTurn,
            },
            Opponent = new OpponentSnapshot
            {
                Hero      = _opponent.Hero,
                Health    = _opponent.Health,
                Armor     = _opponent.Armor,
                Board     = _opponent.Board.ConvertAll(m => m.Clone()),
                DeckCount = _opponent.Deck.Count,
                HandCount = _opponent.Hand.Count,
            },
            Active         = _active,
            Turn           = _turn,
            Status         = _status,
            Winner         = _winner,
            Log            = _log.TakeLast(12).ToList(),
            OpponentEvents                    = new List<OpponentEvent>(_opponentEvents),
            OpponentBoardBeforeAttacks        = new List<BoardMinion>(_opponentBoardBeforeAttacks),
            PlayerBoardBeforeAttacks          = new List<BoardMinion>(_playerBoardBeforeAttacks),
            PlayerHealthBeforeOpponentTurn    = _playerHealthBeforeOppTurn,
            PlayerArmorBeforeOpponentTurn     = _playerArmorBeforeOppTurn,
            PlayerHealthAfterSpells           = _playerHealthAfterSpells,
            PlayerArmorAfterSpells            = _playerArmorAfterSpells,
            DirgeEvents                       = new List<DirgeEvent>(_dirgeEvents),
            DirgeSummons                      = new List<BoardMinion>(_dirgeSummons),
            AegisAbsorbedIds                  = new List<string>(_aegisAbsorbedIds),
            CombatDeadPlayerIds               = new List<string>(_combatDeadPlayerIds),
            CombatDeadOpponentIds             = new List<string>(_combatDeadOpponentIds),
            AttackerLifestealHeal             = _attackerLifestealHeal,
            RegenHeals                        = new Dictionary<string, int>(_regenHeals),
            OpponentRegenHeals                = new Dictionary<string, int>(_opponentRegenHeals),
        };

        // Player seçtiği el kartlarını desteden rastgele kartlarla değiştirir; mulligan aşamasını kapatır.
        public GameSnapshot Mulligan(List<int> handIndicesToReplace)
        {
            if (!_isMulliganPhase) return Snapshot();
            _isMulliganPhase = false;

            if (handIndicesToReplace != null && handIndicesToReplace.Count > 0 && _player.Deck.Count > 0)
            {
                var deckList  = new List<CardData>(_player.Deck);
                _player.Deck.Clear();
                var availPos  = Enumerable.Range(0, deckList.Count).ToList();

                foreach (int handIdx in handIndicesToReplace.Where(i => i >= 0 && i < _player.Hand.Count).Distinct())
                {
                    if (availPos.Count == 0) break;
                    int pick         = _rng.Next(availPos.Count);
                    int pos          = availPos[pick];
                    availPos.RemoveAt(pick);
                    var tmp          = _player.Hand[handIdx];
                    _player.Hand[handIdx] = deckList[pos];
                    deckList[pos]    = tmp;
                }

                foreach (var c in deckList) _player.Deck.Enqueue(c);
            }

            Log($"[Mulligan] Player replaced {handIndicesToReplace?.Count ?? 0} card(s). New hand: {string.Join(", ", _player.Hand.Select(c => c.name))}");
            return Snapshot();
        }

        public bool CanUseHeroPower()
        {
            if (_status != "active" || _active != "player") return false;
            if (_heroPowerUsedThisTurn) return false;
            var hp = _player.Hero?.hero_power;
            if (hp == null) return false;
            return _player.Mana >= hp.mana_cost;
        }

        public GameSnapshot UseHeroPower(string targetId = null)
        {
            if (!CanUseHeroPower()) return Snapshot();

            _dirgeEvents.Clear();
            _combatDeadPlayerIds.Clear();
            _combatDeadOpponentIds.Clear();
            _dirgeSummons.Clear();

            var hp = _player.Hero.hero_power;
            _player.Mana -= hp.mana_cost;
            _heroPowerUsedThisTurn = true;

            Log($"[HeroPower] {hp.name} (type={hp.type} value={hp.value} target={targetId})");

            switch (hp.type)
            {
                case "armor":
                    _player.Armor += hp.value;
                    _log.Add($"{hp.name}: Gained {hp.value} Armor.");
                    break;

                case "summon":
                    if (!string.IsNullOrEmpty(hp.summon_card_id)
                        && _cardRegistry.TryGetValue(hp.summon_card_id, out var summonCard)
                        && _player.Board.Count < 7)
                    {
                        var minion = new BoardMinion(summonCard.Clone(), "player");
                        if (summonCard.HasAbility("rush")) { minion.AttacksThisTurn = 0; minion.HasAttacked = false; }
                        _player.Board.Add(minion);
                        _log.Add($"{hp.name}: Summoned {summonCard.name}.");
                        Log($"[HeroPower] summoned {summonCard.name} id={minion.InstanceId}");
                    }
                    break;

                case "damage":
                    if (targetId == "hero")
                    {
                        DealDamageToHero(_opponent, hp.value);
                        _log.Add($"{hp.name}: Dealt {hp.value} damage to the enemy hero.");
                    }
                    else if (!string.IsNullOrEmpty(targetId))
                    {
                        var target = _opponent.Board.Find(m => m.InstanceId == targetId);
                        if (target != null)
                        {
                            DealDamageToMinion(target, hp.value);
                            _log.Add($"{hp.name}: Dealt {hp.value} damage to {target.Card.name}.");
                            var dead = _opponent.Board.FindAll(m => m.Health <= 0);
                            foreach (var m in dead) _combatDeadOpponentIds.Add(m.InstanceId);
                            TriggerDirges(dead, _player);
                            LogAndRemoveDead(_opponent.Board, "OPPONENT");
                            LogAndRemoveDead(_player.Board,   "PLAYER");
                        }
                    }
                    break;

                case "buff_attack_all":
                    foreach (var m in _player.Board) m.Attack += hp.value;
                    _log.Add($"{hp.name}: All friendly minions gained +{hp.value} Attack.");
                    break;

                case "heal_hero":
                    int before = _player.Health;
                    _player.Health = Math.Min(_player.Health + hp.value, _player.Hero.health);
                    _log.Add($"{hp.name}: Restored {_player.Health - before} Health.");
                    break;

                case "self_damage_draw":
                    DealDamageToHero(_player, hp.value);
                    DrawCard(_player);
                    _log.Add($"{hp.name}: Took {hp.value} damage and drew a card.");
                    break;
            }

            CheckWin();
            return Snapshot();
        }

        public bool CanPlayCard(int index)
        {
            if (_status != "active" || _active != "player") return false;
            if (index < 0 || index >= _player.Hand.Count)   return false;
            var card = _player.Hand[index];
            if (_player.Mana < card.mana_cost)               return false;
            if (card.CardType == CardType.Minion && _player.Board.Count >= 7) return false;
            return true;
        }

        public GameSnapshot PlayCard(int index, string targetId = null)
        {
            if (!CanPlayCard(index)) return Snapshot();

            var card = _player.Hand[index];
            _player.Hand.RemoveAt(index);
            _player.Mana -= card.mana_cost;

            if (card.CardType == CardType.Minion)
            {
                var minion = new BoardMinion(card, "player");
                if (card.HasAbility("rush")) { minion.AttacksThisTurn = 0; minion.HasAttacked = false; }
                _player.Board.Add(minion);
                string abilities = card.special_abilities.Count > 0 ? " [" + string.Join(",", card.special_abilities.Select(a => a.type)) + "]" : "";
                Log($"[PlayCard] PLAYER minion: {card.name} (mana={card.mana_cost} atk={card.attack} hp={card.health}){abilities} id={minion.InstanceId}");
                Log($"[Board+] PLAYER minion ADDED: {card.name} id={minion.InstanceId} | PlayerBoard=[{string.Join(", ", _player.Board.Select(m => m.Card.name + "(" + m.InstanceId + ")"))}]");
                _log.Add($"You played {card.name}.");
                ApplyBattlecry(card, minion.InstanceId);
            }
            else if (card.CardType == CardType.Spell)
            {
                string abilityDesc = string.Join(", ", card.special_abilities.Select(a => $"{a.type}({a.target},{a.value})"));
                Log($"[PlayerCard] SPELL {card.name} mana={card.mana_cost} abilities=[{abilityDesc}] targetId={targetId}");
                _log.Add($"You cast {card.name}.");
                ApplySpell(card, _player, targetId);
            }

            CheckWin();
            return Snapshot();
        }

        // ── Sacrifice (server game-engine.ts ile birebir mantık) ──────────
        // Kartı mana için feda et. TUR BAŞINA EN FAZLA 1. Play/attack/hero-power BLOKLAMAZ (sıra serbest).
        // mana OVERLOAD: gain mana'yı 10'un üstüne çıkarabilir; sonraki tur başı maxMana'ya resetlenir (EndTurn).
        // SacValue = card.sacrifice (server resolve etti: minyon 1/2/3, spell 0). Client formülü TEKRAR hesaplamaz (drift yok).
        public bool CanSacrificeCard(int index)
        {
            if (_status != "active" || _isMulliganPhase || _active != "player") return false;
            if (_player.HasSacrificedThisTurn) return false;
            if (index < 0 || index >= _player.Hand.Count) return false;
            return SacValueOf(_player.Hand[index]) > 0;
        }

        public GameSnapshot SacrificeCard(int index)
        {
            if (!CanSacrificeCard(index)) return Snapshot();
            _player.HasSacrificedThisTurn = true;
            var card = _player.Hand[index];
            _player.Hand.RemoveAt(index);
            int gain = SacValueOf(card);
            _player.Mana += gain;   // OVERLOAD (10'u aşabilir)
            Log($"[Sacrifice] PLAYER sacrificed {card.name} for +{gain} mana → Mana={_player.Mana}");
            _log.Add($"You sacrificed {card.name} for +{gain} mana.");
            return Snapshot();
        }

        static int SacValueOf(CardData c) => c?.sacrifice ?? 0;   // 0 = feda edilemez (spell'ler 0)

        public bool CanAttack(string instanceId)
        {
            if (_status != "active" || _active != "player") return false;
            var m = _player.Board.Find(x => x.InstanceId == instanceId);
            return m != null && m.AttacksThisTurn < m.MaxAttacks && !m.IsFrozen && m.Attack > 0;
        }

        public GameSnapshot AttackTarget(string attackerInstanceId, string targetId)
        {
            _dirgeEvents.Clear();
            _combatDeadPlayerIds.Clear();
            _combatDeadOpponentIds.Clear();
            _dirgeSummons.Clear();
            _aegisAbsorbedIds.Clear();
            _attackerLifestealHeal = 0;
            if (!CanAttack(attackerInstanceId)) return Snapshot();

            var attacker       = _player.Board.Find(m => m.InstanceId == attackerInstanceId);
            bool opponentGuard = _opponent.Board.Any(m => m.Taunt);

            if (targetId == "hero" && opponentGuard)
            {
                _log.Add("You must attack a Guard minion first!");
                return Snapshot();
            }

            // Attacking reveals the attacker from shadow
            attacker.Shadow = false;
            attacker.AttacksThisTurn++;
            attacker.HasAttacked = attacker.AttacksThisTurn >= attacker.MaxAttacks;

            if (targetId == "hero")
            {
                int effectiveDmg = Math.Min(attacker.Attack, _opponent.Health + _opponent.Armor);
                Log($"[PlayerAttack] {attacker.Card.name} (ATK={attacker.Attack} HP={attacker.Health}) → OppHero (HP={_opponent.Health}+{_opponent.Armor}armor)");
                DealDamageToHero(_opponent, attacker.Attack);
                ApplyLifesteal(attacker, _player, effectiveDmg);
                Log($"[PlayerAttack] after → attacker HP={attacker.Health} | OppHero HP={_opponent.Health}+{_opponent.Armor}armor");
                _log.Add($"{attacker.Card.name} attacked the enemy hero for {attacker.Attack}.");
            }
            else
            {
                var target = _opponent.Board.Find(m => m.InstanceId == targetId);
                if (target == null) return Snapshot();

                if (target.Shadow)
                {
                    _log.Add($"{target.Card.name} is hidden in shadow!");
                    return Snapshot();
                }

                if (!target.Taunt && opponentGuard)
                {
                    _log.Add("You must attack a Guard minion first!");
                    return Snapshot();
                }

                int effectiveDmg = Math.Min(attacker.Attack, target.Health);
                Log($"[PlayerAttack] {attacker.Card.name} (ATK={attacker.Attack} HP={attacker.Health}) → {target.Card.name} (ATK={target.Attack} HP={target.Health})");
                DealDamageToMinion(target,   attacker.Attack);
                DealDamageToMinion(attacker, target.Attack);
                ApplyLifesteal(attacker, _player, effectiveDmg);
                Log($"[PlayerAttack] after → attacker HP={attacker.Health} | target HP={target.Health}");
                _log.Add($"{attacker.Card.name} fought {target.Card.name}.");

                var deadOpponent = _opponent.Board.FindAll(m => m.Health <= 0);
                var deadPlayer   = _player.Board.FindAll(m => m.Health <= 0);
                // Capture combat dead BEFORE dirge triggers
                foreach (var m in deadOpponent) _combatDeadOpponentIds.Add(m.InstanceId);
                foreach (var m in deadPlayer)   _combatDeadPlayerIds.Add(m.InstanceId);
                TriggerDirges(deadOpponent, _player);
                TriggerDirges(deadPlayer,   _opponent);
                LogAndRemoveDead(_opponent.Board, "OPPONENT");
                LogAndRemoveDead(_player.Board,   "PLAYER");
                // Second pass — dirge may have killed more
                LogAndRemoveDead(_opponent.Board, "OPPONENT");
                LogAndRemoveDead(_player.Board,   "PLAYER");
            }

            CheckWin();
            return Snapshot();
        }

        public GameSnapshot EndTurn()
        {
            if (_status != "active" || _active != "player") return Snapshot();

            _log.Add("You ended your turn.");
            _active = "opponent";
            if (SuppressOpponentAI)
            {
                // TUTORIAL pasif rakip: AI çalışmaz, rakip hiçbir şey yapmaz. Sadece animasyon/event state'ini temizle
                // ve player tur-başı HP anchor'larını yakala (snapshot temiz gelsin, bayat opponent event sızmasın).
                _opponentEvents.Clear(); _dirgeEvents.Clear(); _dirgeSummons.Clear();
                _aegisAbsorbedIds.Clear(); _combatDeadPlayerIds.Clear(); _combatDeadOpponentIds.Clear();
                _playerHealthBeforeOppTurn = _player.Health;
                _playerArmorBeforeOppTurn  = _player.Armor;
            }
            else PlayOpponentTurn();

            _active = "player";
            _turn++;
            _heroPowerUsedThisTurn = false;
            _player.HasSacrificedThisTurn = false;   // tur başına 1 sacrifice sıfırla (mana overload da burada maxMana'ya resetlenir)
            _player.MaxMana = Math.Min(_player.MaxMana + 1, 10);
            _player.Mana    = _player.MaxMana;

            foreach (var m in _player.Board) { m.HasAttacked = false; m.IsFrozen = false; m.AttacksThisTurn = 0; }

            // Player regen turn player'a geçince, kart çekiminden önce tetiklenir
            _regenHeals.Clear();
            TriggerRegen(_player);
            DrawCard(_player);
            _log.Add($"Turn {_turn} — Mana: {_player.Mana}/{_player.MaxMana}");
            return Snapshot();
        }

        // ── CPU AI ───────────────────────────────────────

        void PlayOpponentTurn()
        {
            if (_status != "active") return;
            _opponentEvents.Clear();
            _dirgeEvents.Clear();
            _dirgeSummons.Clear();
            _aegisAbsorbedIds.Clear();
            _combatDeadPlayerIds.Clear();
            _combatDeadOpponentIds.Clear();
            // Player'ın tur başındaki HP'sini kaydet — animasyon başlangıcında gösterilecek
            _playerHealthBeforeOppTurn = _player.Health;
            _playerArmorBeforeOppTurn  = _player.Armor;

            _opponent.MaxMana = Math.Min(_opponent.MaxMana + 1, 10);
            _opponent.Mana    = _opponent.MaxMana;
            _opponentHeroPowerUsedThisTurn = false;
            foreach (var m in _opponent.Board) { m.HasAttacked = false; m.IsFrozen = false; m.AttacksThisTurn = 0; }

            _opponentRegenHeals.Clear();
            TriggerRegen(_opponent);
            DrawCard(_opponent);

            // Play affordable cards + hero power — maximize mana usage via subset search
            bool anyPlayed = true;
            while (anyPlayed && _status == "active")
            {
                anyPlayed = false;

                var playable = _opponent.Hand
                    .Select((c, i) => (c, i))
                    .Where(x => x.c.mana_cost <= _opponent.Mana && x.c.CardType != CardType.Weapon
                                && SpellHasValidTarget(x.c, strict: true))
                    .ToList();

                var oppHp    = _opponent.Hero?.hero_power;
                bool hpAvail = oppHp != null && !_opponentHeroPowerUsedThisTurn
                               && _opponent.Mana >= oppHp.mana_cost
                               && OpponentHeroPowerEfficient(oppHp);

                if (playable.Count == 0 && !hpAvail) break;

                // Subset search: kart bitleri + hero power biti (en sona)
                int nCards   = Math.Min(playable.Count, 14);
                int nOptions = nCards + (hpAvail ? 1 : 0);
                int hpBit    = nCards;

                int bestSpend = 0, bestMask = 0;
                for (int mask = 1; mask < (1 << nOptions); mask++)
                {
                    int spend = 0;
                    for (int b = 0; b < nCards; b++)
                        if ((mask >> b & 1) != 0) spend += playable[b].c.mana_cost;
                    if (hpAvail && (mask >> hpBit & 1) != 0) spend += oppHp.mana_cost;
                    if (spend <= _opponent.Mana && spend > bestSpend) { bestSpend = spend; bestMask = mask; }
                }

                if (bestMask == 0) break;

                // Seçilen kartları + hero power'ı en pahalıdan başlayarak oyna
                var toPlay = new List<(CardData card, bool isHeroPower)>();
                for (int b = 0; b < nCards; b++)
                    if ((bestMask >> b & 1) != 0) toPlay.Add((playable[b].c, false));
                if (hpAvail && (bestMask >> hpBit & 1) != 0)
                    toPlay.Add((null, true));

                toPlay.Sort((a, b) => {
                    int ma = a.isHeroPower ? oppHp.mana_cost : a.card.mana_cost;
                    int mb = b.isHeroPower ? oppHp.mana_cost : b.card.mana_cost;
                    return mb.CompareTo(ma);
                });

                foreach (var (card, isHeroPower) in toPlay)
                {
                    if (_status != "active") break;
                    if (isHeroPower)
                    {
                        if (!_opponentHeroPowerUsedThisTurn && _opponent.Mana >= oppHp.mana_cost)
                        { UseHeroPowerOpponent(); anyPlayed = true; }
                    }
                    else
                    {
                        if (card.mana_cost > _opponent.Mana) continue;
                        if (!SpellHasValidTarget(card, strict: true)) continue;
                        int idx = _opponent.Hand.IndexOf(card);
                        if (idx >= 0) { PlayOpponentCard(idx); anyPlayed = true; }
                    }
                }
            }

            if (_status != "active") return;

            // Spell fazı bitti — attack fazı başlamadan hemen önceki player HP'yi kaydet
            _playerHealthAfterSpells = _player.Health;
            _playerArmorAfterSpells  = _player.Armor;

            // Saldırı fazı başlamadan önceki board'ları kaydet (spell hasar sonrası health + ölüm animasyonu için)
            _opponentBoardBeforeAttacks.Clear();
            _opponentBoardBeforeAttacks.AddRange(_opponent.Board.ConvertAll(m => m.Clone()));
            _playerBoardBeforeAttacks.Clear();
            _playerBoardBeforeAttacks.AddRange(_player.Board.ConvertAll(m => m.Clone()));

            // Attack with all eligible minions — frenzy minions may attack twice
            Log($"[OppTurn] Attack phase start. Board: [{string.Join(", ", _opponent.Board.Select(m => m.Card.name + "(" + m.InstanceId + ")"))}]");
            bool anyAttackedThisPass;
            do
            {
                anyAttackedThisPass = false;
                var eligible = _opponent.Board
                    .FindAll(m => m.AttacksThisTurn < m.MaxAttacks && !m.IsFrozen && m.Attack > 0)
                    .OrderBy(m => m.Attack)
                    .ToList();

                // Compute combinatorial attack plan for this pass — try both orderings, pick best
                var simPlayerBoard = _player.Board
                    .FindAll(m => !m.Shadow && m.Health > 0)
                    .ConvertAll(m => SimMinion.FromBoard(m));
                var heroSim = new SimMinion
                {
                    InstanceId = "hero",
                    Attack     = 0,
                    Health     = _player.Health + _player.Armor,
                };
                var planAssignment = new string[eligible.Count];
                if (eligible.Count > 0)
                {
                    // Low→high order (current eligible order)
                    var planLow  = new string[eligible.Count];
                    int scoreLow = BuildAttackPlan(eligible, 0, simPlayerBoard, heroSim, planLow);

                    // High→low order
                    var eligibleHigh = eligible.OrderByDescending(m => m.Attack).ToList();
                    var planHigh     = new string[eligible.Count];
                    int scoreHigh    = BuildAttackPlan(eligibleHigh, 0, simPlayerBoard, heroSim, planHigh);

                    // Pick best; if high wins, reorder eligible to match
                    if (scoreHigh > scoreLow)
                    {
                        eligible = eligibleHigh;
                        Array.Copy(planHigh, planAssignment, planAssignment.Length);
                    }
                    else
                    {
                        Array.Copy(planLow, planAssignment, planAssignment.Length);
                    }
                }

                foreach (var minion in eligible)
                {
                if (!_opponent.Board.Contains(minion)) { Log($"[OppTurn] SKIP {minion.Card.name}({minion.InstanceId}) — already dead (not on board)"); continue; }
                if (minion.AttacksThisTurn >= minion.MaxAttacks || minion.IsFrozen || minion.Attack <= 0) continue;
                anyAttackedThisPass = true;

                // Attacking removes shadow from attacker
                minion.Shadow = false;

                // Target selection: guard forces targeting; otherwise combinatorial plan, else hero
                var guardTargets = _player.Board.Where(m => m.Taunt && !m.Shadow && m.Health > 0).ToList();
                var allMinions   = guardTargets.Count > 0
                    ? guardTargets
                    : _player.Board.Where(m => !m.Shadow && m.Health > 0).ToList();

                // Lethal: guard yoksa ve hala saldırabilecek minyonların toplam atağı heroyu öldürüyorsa face'e git
                bool lethalAvailable = guardTargets.Count == 0 &&
                    _opponent.Board.Where(m => !m.IsFrozen && m.Attack > 0 && m.AttacksThisTurn < m.MaxAttacks)
                                   .Sum(m => m.Attack) >= _player.Health + _player.Armor;

                BoardMinion bestTarget = null;
                if (!lethalAvailable)
                {
                    // Use precomputed plan; fall back to greedy if plan target no longer on board
                    int    attackerIdx = eligible.IndexOf(minion);
                    string plannedId   = (attackerIdx >= 0 && attackerIdx < planAssignment.Length)
                        ? planAssignment[attackerIdx] : null;

                    if (plannedId != null && plannedId != "hero")
                        bestTarget = allMinions.Find(m => m.InstanceId == plannedId);

                    // Fallback: planned minion target no longer on board, OR guards exist and plan said face
                    bool planSaysFace = plannedId == "hero";
                    if (bestTarget == null && allMinions.Count > 0 && !(planSaysFace && guardTargets.Count == 0))
                    {
                        int bestScore = int.MinValue;
                        foreach (var candidate in allMinions)
                        {
                            int s = MinionAttackScore(minion, candidate);
                            if (s > bestScore) { bestScore = s; bestTarget = candidate; }
                        }
                    }
                }

                string targetId;
                int    targetHealthAfter = 0;
                List<string>     perAttackCombatDeadPlayer   = null;
                List<string>     perAttackCombatDeadOpponent = null;
                List<DirgeEvent> perAttackDirgeEvents        = null;
                List<string>     perAttackDirgeDeadPlayer    = null;
                List<string>     perAttackDirgeDeadOpponent  = null;
                List<BoardMinion> perAttackDirgeSummons      = null;
                List<string>     perAttackAegisAbsorbed      = null;
                int              perAttackPlayerHealthAfterDirge = 0;
                int              perAttackPlayerArmorAfterDirge  = 0;
                int              perAttackOpponentHealthAfterDirge = 0;
                int              perAttackOpponentArmorAfterDirge  = 0;
                _aegisAbsorbedIds.Clear();
                if (bestTarget != null)
                {
                    targetId = bestTarget.InstanceId;
                    Log($"[OppTurn] {minion.Card.name}({minion.InstanceId}) ATK={minion.Attack} HP={minion.Health} → MINION {bestTarget.Card.name}({bestTarget.InstanceId}) ATK={bestTarget.Attack} HP={bestTarget.Health}");
                    int effectiveDmg = Math.Min(minion.Attack, bestTarget.Health);
                    DealDamageToMinion(bestTarget, minion.Attack);
                    DealDamageToMinion(minion,     bestTarget.Attack);
                    ApplyLifesteal(minion, _opponent, effectiveDmg);
                    targetHealthAfter = bestTarget.Health;
                    Log($"[OppTurn]   after dmg → attacker HP={minion.Health}  target HP={bestTarget.Health}");
                    _log.Add($"{minion.Card.name} attacked your {bestTarget.Card.name}.");
                    var deadPlayer   = _player.Board.FindAll(m => m.Health <= 0);
                    var deadOpponent = _opponent.Board.FindAll(m => m.Health <= 0);
                    // Per-attack combat dead (for individual death animation)
                    var atkCombatDeadPlayer   = deadPlayer.ConvertAll(m => m.InstanceId);
                    var atkCombatDeadOpponent = deadOpponent.ConvertAll(m => m.InstanceId);
                    // Accumulate combat dead BEFORE dirge triggers (deduplicate across multiple attacks)
                    foreach (var m in deadPlayer)   if (!_combatDeadPlayerIds.Contains(m.InstanceId))   _combatDeadPlayerIds.Add(m.InstanceId);
                    foreach (var m in deadOpponent) if (!_combatDeadOpponentIds.Contains(m.InstanceId)) _combatDeadOpponentIds.Add(m.InstanceId);
                    int dirgeCountBefore  = _dirgeEvents.Count;
                    int summonCountBefore = _dirgeSummons.Count;
                    TriggerDirges(deadPlayer,   _opponent);
                    TriggerDirges(deadOpponent, _player);
                    var atkDirgeEvents  = _dirgeEvents.GetRange(dirgeCountBefore,  _dirgeEvents.Count  - dirgeCountBefore);
                    var atkDirgeSummons = _dirgeSummons.GetRange(summonCountBefore, _dirgeSummons.Count - summonCountBefore);
                    // Player HP/Armor after dirge — captured immediately so badge animation can apply it
                    int playerHealthAfterDirge = _player.Health;
                    int playerArmorAfterDirge  = _player.Armor;
                    // Opponent (CPU) hero HP/Armor after dirge — my own dirge minion dying to this attack hits opp hero
                    int opponentHealthAfterDirge = _opponent.Health;
                    int opponentArmorAfterDirge  = _opponent.Armor;
                    // Per-attack dirge dead: dead after dirge minus those already dead from combat
                    var atkDirgeDeadPlayer   = _player.Board.FindAll(m => m.Health <= 0 && !atkCombatDeadPlayer.Contains(m.InstanceId)).ConvertAll(m => m.InstanceId);
                    var atkDirgeDeadOpponent = _opponent.Board.FindAll(m => m.Health <= 0 && !atkCombatDeadOpponent.Contains(m.InstanceId)).ConvertAll(m => m.InstanceId);
                    LogAndRemoveDead(_player.Board,   "PLAYER");
                    LogAndRemoveDead(_opponent.Board, "OPPONENT");
                    LogAndRemoveDead(_player.Board,   "PLAYER");
                    LogAndRemoveDead(_opponent.Board, "OPPONENT");
                    perAttackCombatDeadPlayer         = atkCombatDeadPlayer;
                    perAttackCombatDeadOpponent       = atkCombatDeadOpponent;
                    perAttackDirgeEvents              = atkDirgeEvents.Count > 0 ? atkDirgeEvents : null;
                    perAttackDirgeDeadPlayer          = atkDirgeDeadPlayer.Count > 0 ? atkDirgeDeadPlayer : null;
                    perAttackDirgeDeadOpponent        = atkDirgeDeadOpponent.Count > 0 ? atkDirgeDeadOpponent : null;
                    perAttackDirgeSummons             = atkDirgeSummons.Count > 0 ? atkDirgeSummons : null;
                    perAttackAegisAbsorbed            = _aegisAbsorbedIds.Count > 0 ? new List<string>(_aegisAbsorbedIds) : null;
                    perAttackPlayerHealthAfterDirge   = playerHealthAfterDirge;
                    perAttackPlayerArmorAfterDirge    = playerArmorAfterDirge;
                    perAttackOpponentHealthAfterDirge = opponentHealthAfterDirge;
                    perAttackOpponentArmorAfterDirge  = opponentArmorAfterDirge;
                }
                else
                {
                    targetId = "hero";
                    Log($"[OppTurn] {minion.Card.name}({minion.InstanceId}) ATK={minion.Attack} → HERO (no minion targets)");
                    int effectiveDmg = Math.Min(minion.Attack, _player.Health + _player.Armor);
                    DealDamageToHero(_player, minion.Attack);
                    ApplyLifesteal(minion, _opponent, effectiveDmg);
                    _log.Add($"{minion.Card.name} attacked your hero for {minion.Attack}.");
                }

                _opponentEvents.Add(new OpponentEvent
                {
                    EventType                   = "attack",
                    Name                        = minion.Card.name,
                    ImageUrl                    = minion.Card.image_url,
                    AttackerInstanceId          = minion.InstanceId,
                    TargetId                    = targetId,
                    PlayerHealthAfter           = targetId == "hero" ? _player.Health : 0,
                    PlayerArmorAfter            = targetId == "hero" ? _player.Armor  : 0,
                    TargetHealthAfter           = targetHealthAfter,
                    AttackerHealthAfter         = minion.Health,
                    AttackCombatDeadPlayerIds   = perAttackCombatDeadPlayer,
                    AttackCombatDeadOpponentIds = perAttackCombatDeadOpponent,
                    AttackDirgeEvents           = perAttackDirgeEvents,
                    AttackDirgeDeadPlayerIds    = perAttackDirgeDeadPlayer,
                    AttackDirgeDeadOpponentIds  = perAttackDirgeDeadOpponent,
                    AttackDirgeSummons          = perAttackDirgeSummons,
                    AttackAegisAbsorbedIds      = perAttackAegisAbsorbed,
                    PlayerHealthAfterDirge      = perAttackPlayerHealthAfterDirge,
                    PlayerArmorAfterDirge       = perAttackPlayerArmorAfterDirge,
                    OpponentHealthAfterDirge    = perAttackOpponentHealthAfterDirge,
                    OpponentArmorAfterDirge     = perAttackOpponentArmorAfterDirge,
                });
                Log($"[OppTurn] Event recorded: {minion.Card.name}({minion.InstanceId}) → {targetId} | OpponentBoard after=[{string.Join(", ", _opponent.Board.Select(m => m.Card.name + "(" + m.InstanceId + ")"))}]");

                minion.AttacksThisTurn++;
                minion.HasAttacked = minion.AttacksThisTurn >= minion.MaxAttacks;
                CheckWin();
                if (_status != "active") return;
                } // foreach minion
            } while (anyAttackedThisPass && _status == "active");
        }

        void PlayOpponentCard(int index)
        {
            var card = _opponent.Hand[index];
            _opponent.Hand.RemoveAt(index);
            _opponent.Mana -= card.mana_cost;

            if (card.CardType == CardType.Minion && _opponent.Board.Count < 7)
            {
                var minion = new BoardMinion(card, "opponent");
                if (card.HasAbility("rush")) { minion.AttacksThisTurn = 0; minion.HasAttacked = false; }
                _opponent.Board.Add(minion);
                string oppAbilities = card.special_abilities.Count > 0 ? " [" + string.Join(",", card.special_abilities.Select(a => a.type)) + "]" : "";
                Log($"[PlayCard] OPPONENT minion: {card.name} (mana={card.mana_cost} atk={card.attack} hp={card.health}){oppAbilities} id={minion.InstanceId}");
                Log($"[Board+] OPPONENT minion ADDED: {card.name} id={minion.InstanceId} | OppBoard=[{string.Join(", ", _opponent.Board.Select(m => m.Card.name + "(" + m.InstanceId + ")"))}]");
                bool isShadow = minion.Shadow;
                _log.Add(isShadow
                    ? "Opponent summoned a minion in the shadows."
                    : $"Opponent played {card.name}.");
                _opponentEvents.Add(new OpponentEvent
                {
                    EventType = "minion",
                    // Shadow minyonun adını ve görselini gizle — player bilmemeli
                    Name      = isShadow ? "???" : card.name,
                    ImageUrl  = isShadow ? null  : card.image_url,
                });
                ApplyBattlecryOpponent(card, minion.InstanceId);
            }
            else if (card.CardType == CardType.Spell)
            {
                // For targeted debuff spells pick a random player minion as target
                string spellTargetId = null;
                if (card.special_abilities.Exists(a => a.type == "debuff_attack" && a.target == "enemy_minion"))
                {
                    var targets = _player.Board.FindAll(m => m.Health > 0);
                    if (targets.Count > 0)
                        spellTargetId = targets[_rng.Next(targets.Count)].InstanceId;
                }
                string abilityDesc = string.Join(", ", card.special_abilities.Select(a => $"{a.type}({a.target},{a.value})"));
                Log($"[OppCard] SPELL {card.name} mana={card.mana_cost} abilities=[{abilityDesc}] spellTargetId={spellTargetId} | PlayerHP={_player.Health}(+{_player.Armor}) OppHP={_opponent.Health} BEFORE");
                _log.Add($"Opponent cast {card.name}.");
                _opponentEvents.Add(new OpponentEvent
                {
                    EventType    = "spell",
                    Name         = card.name,
                    ImageUrl     = card.image_url,
                    SpellCard    = card,
                    SpellTargetId = spellTargetId,
                });
                ApplySpell(card, _opponent, spellTargetId);
                Log($"[OppCard] SPELL {card.name} DONE | PlayerHP={_player.Health}(+{_player.Armor}) OppHP={_opponent.Health} AFTER");
            }

            CheckWin();
        }

        // ── Helpers ──────────────────────────────────────

        // Büyü kartının oynandığında etki edeceği en az bir hedefi var mı?
        // Minyon olmayan büyüleri (hero damage, draw vb.) her zaman geçerli sayar.
        bool SpellHasValidTarget(CardData card, bool strict = true)
        {
            if (card.CardType != CardType.Spell) return true;

            foreach (var ab in card.special_abilities)
            {
                switch (ab.target)
                {
                    case "all_friendly":
                    case "friendly_minion":
                        if (_opponent.Board.Count == 0) return false;
                        break;
                    case "all_enemies":
                    case "enemy_minion":
                        if (_player.Board.Count == 0) return false;
                        break;
                }

                // Heal verimliliği: %75'inden az fayda sağlıyorsa oynama
                if (strict && (ab.type == "heal" || ab.type == "restore_health") && ab.target == "hero")
                {
                    int maxHp   = _opponent.Hero?.health > 0 ? _opponent.Hero.health : 30;
                    int missing = maxHp - _opponent.Health;
                    int healAmt = ab.value > 0 ? ab.value : 1;
                    if (missing < healAmt * 0.75f) return false;
                }

                // Mass heal verimliliği: tüm minyonlara heal — toplam potansiyelin %75'i sağlanamıyorsa oynama
                if (strict && (ab.type == "heal" || ab.type == "restore_health") && ab.target == "all_friendly"
                    && _opponent.Board.Count > 0)
                {
                    int healAmt   = ab.value > 0 ? ab.value : 1;
                    int maxTotal  = healAmt * _opponent.Board.Count;
                    int actualTotal = _opponent.Board.Sum(m => Math.Min(healAmt, m.Card.base_health - m.Health));
                    if (actualTotal < maxTotal * 0.75f) return false;
                }
            }
            return true;
        }

        // Hero power'ın bu tur kullanılmaya değer olup olmadığını kontrol et
        bool OpponentHeroPowerEfficient(HeroPower hp)
        {
            if (hp.type == "heal_hero")
            {
                int maxHp   = _opponent.Hero?.health > 0 ? _opponent.Hero.health : 30;
                int missing = maxHp - _opponent.Health;
                return missing >= hp.value * 0.75f;
            }
            if (hp.type == "damage")
                return _player.Board.Count > 0 || _player.Health > 0; // her zaman hedef var
            return true;
        }

        void UseHeroPowerOpponent()
        {
            var hp = _opponent.Hero?.hero_power;
            if (hp == null || _opponentHeroPowerUsedThisTurn || _opponent.Mana < hp.mana_cost) return;

            _opponent.Mana -= hp.mana_cost;
            _opponentHeroPowerUsedThisTurn = true;
            Log($"[OppHeroPower] {hp.name} type={hp.type} value={hp.value}");

            switch (hp.type)
            {
                case "armor":
                    _opponent.Armor += hp.value;
                    _log.Add($"Opponent used {hp.name}: Gained {hp.value} Armor.");
                    _opponentEvents.Add(new OpponentEvent { EventType = "hero_power", Name = hp.name });
                    break;

                case "summon":
                    if (!string.IsNullOrEmpty(hp.summon_card_id)
                        && _cardRegistry.TryGetValue(hp.summon_card_id, out var summonCard)
                        && _opponent.Board.Count < 7)
                    {
                        var minion = new BoardMinion(summonCard.Clone(), "opponent");
                        if (summonCard.HasAbility("rush")) { minion.AttacksThisTurn = 0; minion.HasAttacked = false; }
                        _opponent.Board.Add(minion);
                        _log.Add($"Opponent used {hp.name}: Summoned {summonCard.name}.");
                        _opponentEvents.Add(new OpponentEvent { EventType = "hero_power", Name = hp.name });
                        _opponentEvents.Add(new OpponentEvent { EventType = "minion", Name = summonCard.name, ImageUrl = summonCard.image_url, IsDirectSummon = true });
                        Log($"[OppHeroPower] summoned {summonCard.name} id={minion.InstanceId}");
                    }
                    break;

                case "damage":
                {
                    // En tehlikeli player minyonuna (en yüksek ATK) ya da hero'ya vur
                    var targets = _player.Board.FindAll(m => m.Health > 0 && !m.Shadow);
                    string targetId;
                    if (targets.Count > 0)
                    {
                        var t = targets.OrderByDescending(m => m.Attack).First();
                        DealDamageToMinion(t, hp.value);
                        _log.Add($"Opponent used {hp.name}: Dealt {hp.value} damage to {t.Card.name}.");
                        var dead = _player.Board.FindAll(m => m.Health <= 0);
                        foreach (var m in dead) if (!_combatDeadPlayerIds.Contains(m.InstanceId)) _combatDeadPlayerIds.Add(m.InstanceId);
                        TriggerDirges(dead, _opponent);
                        LogAndRemoveDead(_player.Board,   "PLAYER");
                        LogAndRemoveDead(_opponent.Board, "OPPONENT");
                        targetId = t.InstanceId;
                    }
                    else
                    {
                        DealDamageToHero(_player, hp.value);
                        _log.Add($"Opponent used {hp.name}: Dealt {hp.value} damage to your hero.");
                        targetId = "hero";
                    }
                    _opponentEvents.Add(new OpponentEvent
                    {
                        EventType        = "hero_power",
                        Name             = hp.name,
                        TargetId         = targetId,
                        PlayerHealthAfter = targetId == "hero" ? _player.Health : 0,
                        PlayerArmorAfter  = targetId == "hero" ? _player.Armor  : 0,
                    });
                    CheckWin();
                    break;
                }

                case "buff_attack_all":
                    foreach (var m in _opponent.Board) m.Attack += hp.value;
                    _log.Add($"Opponent used {hp.name}: All minions gained +{hp.value} Attack.");
                    _opponentEvents.Add(new OpponentEvent { EventType = "hero_power", Name = hp.name });
                    break;

                case "heal_hero":
                {
                    int maxHp = _opponent.Hero.health > 0 ? _opponent.Hero.health : 30;
                    _opponent.Health = Math.Min(maxHp, _opponent.Health + hp.value);
                    _log.Add($"Opponent used {hp.name}: Restored {hp.value} HP.");
                    _opponentEvents.Add(new OpponentEvent { EventType = "hero_power", Name = hp.name });
                    break;
                }

                case "self_damage_draw":
                    DealDamageToHero(_opponent, hp.value);
                    DrawCard(_opponent);
                    _log.Add($"Opponent used {hp.name}: Took {hp.value} damage and drew a card.");
                    _opponentEvents.Add(new OpponentEvent { EventType = "hero_power", Name = hp.name });
                    CheckWin();
                    break;
            }
        }

        void DrawCard(InternalPlayer p)
        {
            if (p.Deck.Count == 0)
            {
                p.Fatigue++;
                DealDamageToHero(p, p.Fatigue);
                string who = p == _player ? "You" : "Opponent";
                _log.Add($"Fatigue! {who} took {p.Fatigue} damage.");
                CheckWin();
                return;
            }
            var card = p.Deck.Dequeue();
            if (p.Hand.Count < 10)
            {
                p.Hand.Add(card);
                if (p == _player)
                    Log($"[Draw] PLAYER drew: {card.name} (mana={card.mana_cost} atk={card.attack} hp={card.health}) | hand={p.Hand.Count} deck={p.Deck.Count}");
                else
                    Log($"[Draw] OPPONENT drew a card | hand={p.Hand.Count} deck={p.Deck.Count}");
            }
            else
                _log.Add($"Hand full — {card.name} burned.");
        }

        void ApplyBattlecry(CardData card, string sourceId)
        {
            var bc = card.special_abilities.Find(a => a.type == "warcry");
            if (bc == null) return;

            var others = _player.Board.Where(m => m.InstanceId != sourceId).ToList();
            int val    = bc.value > 0 ? bc.value : 1;

            if (bc.target == "random_friendly")
            {
                if (others.Count > 0)
                {
                    var t = others[_rng.Next(others.Count)];
                    t.Attack += val; t.Health += val;
                    Log($"[Warcry] {card.name}: random target {t.Card.name} +{val}/+{val}");
                    _log.Add($"Warcry: {t.Card.name} gained +{val}/+{val}.");
                }
                else
                    Log($"[Warcry] {card.name}: random_friendly — no valid targets (board empty)");
            }
            else if (bc.target == "all_friendly")
            {
                Log($"[Warcry] {card.name}: all friendly +{val}/+{val} ({others.Count} targets)");
                foreach (var m in others) { m.Attack += val; m.Health += val; }
                _log.Add($"Warcry: All friendly minions gained +{val}/+{val}.");
            }
            else if (bc.target == "all_friendly_global")
            {
                Log($"[Warcry] {card.name}: all friendly (board+hand) +{val}/+{val}");
                foreach (var m in others) { m.Attack += val; m.Health += val; }
                var buffed = new HashSet<CardData>();
                foreach (var c in _player.Hand)
                {
                    if (c.CardType == CardType.Minion && buffed.Add(c))
                        { c.attack += val; c.health += val; }
                }
                _log.Add($"Warcry: All friendly minions gained +{val}/+{val}.");
            }
            else
            {
                Log($"[Warcry] {card.name}: UNHANDLED target={bc.target} value={val}");
            }
        }

        void ApplyBattlecryOpponent(CardData card, string sourceId)
        {
            var bc = card.special_abilities.Find(a => a.type == "warcry");
            if (bc == null) return;

            var others = _opponent.Board.Where(m => m.InstanceId != sourceId).ToList();
            int val    = bc.value > 0 ? bc.value : 1;

            if (bc.target == "random_friendly")
            {
                if (others.Count > 0)
                {
                    var t = others[_rng.Next(others.Count)];
                    t.Attack += val; t.Health += val;
                    Log($"[Warcry] OPPONENT {card.name}: random target {t.Card.name} +{val}/+{val}");
                    _log.Add($"Opponent warcry: {t.Card.name} gained +{val}/+{val}.");
                }
                else
                    Log($"[Warcry] OPPONENT {card.name}: random_friendly — no valid targets (board empty)");
            }
            else if (bc.target == "all_friendly")
            {
                Log($"[Warcry] OPPONENT {card.name}: all friendly +{val}/+{val} ({others.Count} targets)");
                foreach (var m in others) { m.Attack += val; m.Health += val; }
                _log.Add($"Opponent warcry: All friendly minions gained +{val}/+{val}.");
            }
            else if (bc.target == "all_friendly_global")
            {
                Log($"[Warcry] OPPONENT {card.name}: all friendly (board+hand) +{val}/+{val}");
                foreach (var m in others) { m.Attack += val; m.Health += val; }
                var buffed = new HashSet<CardData>();
                foreach (var c in _opponent.Hand)
                {
                    if (c.CardType == CardType.Minion && buffed.Add(c))
                        { c.attack += val; c.health += val; }
                }
                _log.Add($"Opponent warcry: All friendly minions gained +{val}/+{val}.");
            }
            else
            {
                Log($"[Warcry] OPPONENT {card.name}: UNHANDLED target={bc.target} value={val}");
            }
        }

        void ApplySpell(CardData card, InternalPlayer caster, string targetId = null)
        {
            var enemy        = caster == _player ? _opponent : _player;
            string enemyTag  = caster == _player ? "OPPONENT" : "PLAYER";
            string casterTag = caster == _player ? "PLAYER"   : "OPPONENT";
            bool needsWinCheck = false;

            Log($"[Spell] {card.name} cast by {casterTag} | PlayerHP={_player.Health}(+{_player.Armor}) OppHP={_opponent.Health}");

            foreach (var ab in card.special_abilities)
            {
                int val = ab.value > 0 ? ab.value : 1;
                switch (ab.type)
                {
                    case "damage":
                        if (ab.target == "enemy_hero")
                        {
                            Log($"[Spell] {card.name}: {val} dmg → {enemyTag} hero");
                            DealDamageToHero(enemy, val);
                            _log.Add($"{card.name}: Dealt {val} damage to the enemy hero.");
                            needsWinCheck = true;
                        }
                        else if (ab.target == "all_enemies")
                        {
                            Log($"[Spell] {card.name}: {val} dmg → all {enemyTag} minions [{string.Join(", ", enemy.Board.Select(m => m.Card.name + "(" + m.Health + "HP)"))}]");
                            foreach (var m in enemy.Board.ToList()) DealDamageToMinion(m, val);
                            var dead = enemy.Board.FindAll(m => m.Health <= 0).ConvertAll(m => m.InstanceId);
                            (caster == _player ? _combatDeadOpponentIds : _combatDeadPlayerIds)
                                .AddRange(dead.Where(id => !(caster == _player ? _combatDeadOpponentIds : _combatDeadPlayerIds).Contains(id)));
                            LogAndRemoveDead(enemy.Board, enemyTag);
                            _log.Add($"{card.name}: Dealt {val} damage to all enemy minions.");
                            needsWinCheck = true;
                        }
                        else if (ab.target == "all_enemies_and_hero")
                        {
                            Log($"[Spell] {card.name}: {val} dmg → all {enemyTag} minions+hero | minions=[{string.Join(", ", enemy.Board.Select(m => m.Card.name + "(" + m.Health + "HP)"))}]");
                            foreach (var m in enemy.Board.ToList()) DealDamageToMinion(m, val);
                            DealDamageToHero(enemy, val);
                            var dead = enemy.Board.FindAll(m => m.Health <= 0).ConvertAll(m => m.InstanceId);
                            (caster == _player ? _combatDeadOpponentIds : _combatDeadPlayerIds)
                                .AddRange(dead.Where(id => !(caster == _player ? _combatDeadOpponentIds : _combatDeadPlayerIds).Contains(id)));
                            LogAndRemoveDead(enemy.Board, enemyTag);
                            _log.Add($"{card.name}: Dealt {val} damage to all enemies.");
                            needsWinCheck = true;
                        }
                        break;

                    case "heal":
                        if (ab.target == "hero")
                        {
                            Log($"[Spell] {card.name}: heal {val} → {casterTag} hero");
                            HealHero(caster, val);
                            _log.Add($"{card.name}: Restored {val} HP to hero.");
                        }
                        else if (ab.target == "all_friendly")
                        {
                            Log($"[Spell] {card.name}: heal {val} → all {casterTag} minions");
                            foreach (var m in caster.Board)
                            {
                                int cap    = m.Card.base_health;
                                int actual = Math.Min(val, cap - m.Health);
                                if (actual > 0) HealMinion(m, actual);
                            }
                            _log.Add($"{card.name}: Restored {val} HP to all friendly minions.");
                        }
                        break;

                    case "buff":
                        Log($"[Spell] {card.name}: +{val}/+{val} buff → all {casterTag} minions");
                        foreach (var m in caster.Board) { m.Attack += val; m.Health += val; }
                        _log.Add($"{card.name}: All friendly minions gained +{val}/+{val}.");
                        break;

                    case "buff_attack":
                        Log($"[Spell] {card.name}: +{val} attack buff → all {casterTag} minions");
                        foreach (var m in caster.Board) m.Attack += val;
                        _log.Add($"{card.name}: All friendly minions gained +{val} Attack.");
                        break;

                    case "debuff_attack":
                        if (ab.target == "enemy_minion")
                        {
                            var t = targetId != null ? enemy.Board.Find(m => m.InstanceId == targetId) : null;
                            if (t != null)
                            {
                                t.Attack = Math.Max(0, t.Attack - val);
                                Log($"[Spell] {card.name}: -{val} ATK debuff → {enemyTag} {t.Card.name}({t.InstanceId}) ATK now={t.Attack}");
                                _log.Add($"{card.name}: Gave {t.Card.name} -{val} Attack.");
                            }
                            else
                                Log($"[Spell] {card.name}: debuff_attack enemy_minion — no valid target (targetId={targetId})");
                        }
                        else if (ab.target == "all_enemies")
                        {
                            Log($"[Spell] {card.name}: -{val} ATK debuff → all {enemyTag} minions [{string.Join(", ", enemy.Board.Select(m => m.Card.name + "(" + m.Attack + "ATK)"))}]");
                            foreach (var m in enemy.Board) m.Attack = Math.Max(0, m.Attack - val);
                            _log.Add($"{card.name}: Gave all enemy minions -{val} Attack.");
                        }
                        break;

                    case "draw":
                        Log($"[Spell] {card.name}: draw {val} card(s) for {casterTag}");
                        for (int i = 0; i < val; i++) DrawCard(caster);
                        _log.Add($"{card.name}: Drew {val} card(s).");
                        break;

                    default:
                        Log($"[Spell] {card.name}: UNHANDLED ability type={ab.type} target={ab.target} value={ab.value}");
                        break;
                }
            }

            if (needsWinCheck) CheckWin();
        }

        void DealDamageToMinion(BoardMinion m, int dmg)
        {
            if (dmg <= 0) return;
            if (m.DivineShield) { m.DivineShield = false; _aegisAbsorbedIds.Add(m.InstanceId); _log.Add($"{m.Card.name}'s Aegis absorbed the hit."); return; }
            m.Health -= dmg;
        }

        void DealDamageToHero(InternalPlayer p, int dmg)
        {
            if (dmg <= 0) return;
            string who = p == _player ? "PLAYER" : "OPPONENT";
            int hpBefore    = p.Health;
            int armorBefore = p.Armor;
            if (p.Armor > 0)
            {
                int abs = Math.Min(p.Armor, dmg);
                p.Armor -= abs;
                dmg     -= abs;
            }
            p.Health -= dmg;
            string armorStr = armorBefore > 0 ? armorBefore + "armor+" : "";
            Log($"[HeroDmg] {who} hero: {armorStr}{hpBefore}HP -{dmg}(raw) → {p.Health}HP(+{p.Armor}armor)");
        }

        // ── Heal helpers ─────────────────────────────────

        void HealHero(InternalPlayer p, int amount)
        {
            if (amount <= 0) return;
            string who = p == _player ? "PLAYER" : "OPPONENT";
            int before  = p.Health;
            int maxHP   = p.Hero?.health > 0 ? p.Hero.health : 30;
            p.Health = Math.Min(maxHP, p.Health + amount);
            Log($"[HeroHeal] {who} hero: {before}HP +{amount} → {p.Health}HP (max={maxHP})");
        }

        void HealMinion(BoardMinion m, int amount)
        {
            if (amount <= 0) return;
            m.Health += amount;
        }

        // Lifesteal: saldıran minyon, verdiği hasarın ~1/3'ünü (veya sabit miktarı) kendine iyileştirir.
        // Cap yok — base health'in üstüne çıkabilir. (Canlı oyun server-authoritative; bu yalnız offline parite.)
        void ApplyLifesteal(BoardMinion attacker, InternalPlayer owner, int damageDealt)
        {
            var ab = attacker.Card.special_abilities?.Find(a => a.type == "lifesteal");
            if (ab == null) return;
            // value > 0 → sabit miktar, value == 0 → hasarın ~1/3'ü (eski: 1/2)
            int heal = ab.value > 0 ? ab.value : damageDealt / 3;
            HealMinion(attacker, heal);  // kendi canını doldur, cap yok
            if (owner == _player) _attackerLifestealHeal += heal;
            _log.Add($"Lifesteal: {attacker.Card.name} restored {heal} HP to itself.");
        }

        // Regen: tur başında tetiklenir, p'ye ait tüm regen minyonlarını işler.
        // Regen base health cap'ini geçemez.
        void TriggerRegen(InternalPlayer p)
        {
            var heals = (p == _player) ? _regenHeals : _opponentRegenHeals;
            foreach (var minion in p.Board.ToList())
            {
                var ab = minion.Card.special_abilities.Find(a => a.type == "regen");
                if (ab == null) continue;
                int val = ab.value > 0 ? ab.value : 1;
                switch (ab.target)
                {
                    case "self":
                    {
                        int cap    = minion.Card.base_health;
                        int actual = Math.Min(val, cap - minion.Health);
                        if (actual > 0) { HealMinion(minion, actual); heals[minion.InstanceId] = actual; }
                        if (actual > 0) _log.Add($"Regen: {minion.Card.name} restored {actual} HP to itself.");
                        break;
                    }
                    case "random_friendly":
                    {
                        var wounded = p.Board.FindAll(m => m.Health < m.Card.base_health);
                        if (wounded.Count > 0)
                        {
                            var t      = wounded[_rng.Next(wounded.Count)];
                            int cap    = t.Card.base_health;
                            int actual = Math.Min(val, cap - t.Health);
                            if (actual > 0) { HealMinion(t, actual); heals[t.InstanceId] = actual; }
                            if (actual > 0) _log.Add($"Regen: {minion.Card.name} restored {actual} HP to {t.Card.name}.");
                        }
                        break;
                    }
                    case "all_friendly":
                        foreach (var m in p.Board)
                        {
                            int cap    = m.Card.base_health;
                            int actual = Math.Min(val, cap - m.Health);
                            if (actual > 0)
                            {
                                HealMinion(m, actual);
                                heals[m.InstanceId] = (heals.ContainsKey(m.InstanceId) ? heals[m.InstanceId] : 0) + actual;
                            }
                        }
                        _log.Add($"Regen: {minion.Card.name} restored HP to all friendly minions.");
                        break;
                    case "hero":
                        HealHero(p, val);
                        _log.Add($"Regen: {minion.Card.name} restored {val} HP to your hero.");
                        break;
                }
            }
        }

        void CheckWin()
        {
            if (_opponent.Health <= 0 && _status == "active")
            {
                _status = "finished"; _winner = "player";
                _log.Add("Victory! You defeated the opponent!");
            }
            if (_player.Health <= 0 && _status == "active")
            {
                _status = "finished"; _winner = "opponent";
                _log.Add("Defeat! The opponent outlasted you...");
            }
        }

        // Saldırı efektifliği puanı: yüksek puan = daha iyi hedef
        // + hedef minyonun saldırı gücü (tehlikeli minyonu öldürmek değerli)
        // - abs(hedef can - saldırı) (tam öldürme tercih edilir)
        // + hedef ölüyorsa → hedef saldırısı kadar bonus
        // + saldırgan yaşıyorsa → saldırgan canı kadar bonus
        // + saldırganın toplam hasarı
        static int MinionAttackScore(BoardMinion attacker, BoardMinion target)
        {
            bool hasAegis      = target.DivineShield;
            int  effectiveHp   = hasAegis ? 0 : target.Health;
            bool targetDies    = !hasAegis && target.Health <= attacker.Attack;
            bool attackerLives = attacker.Health > target.Attack;

            int score = hasAegis ? 0 : target.Attack;
            score -= Math.Abs(effectiveHp - attacker.Attack);
            if (targetDies)                   score += target.Attack;
            if (targetDies && target.Frenzy)  score += target.Attack;
            if (targetDies && target.Card.HasAbility("lifesteal")) score += target.Attack / 2;
            if (attackerLives)                score += attacker.Health;
            return score;
        }

        // ── Combinatorial attack planning ────────────────────────────────────────

        struct SimMinion
        {
            public string InstanceId;
            public int    Attack;
            public int    Health;
            public bool   DivineShield;
            public bool   Frenzy;
            public bool   Lifesteal;
            public bool   Taunt;
            public bool   Shadow;

            public static SimMinion FromBoard(BoardMinion m) => new SimMinion
            {
                InstanceId   = m.InstanceId,
                Attack       = m.Attack,
                Health       = m.Health,
                DivineShield = m.DivineShield,
                Frenzy       = m.Frenzy,
                Lifesteal    = m.Card.HasAbility("lifesteal"),
                Taunt        = m.Taunt,
                Shadow       = m.Shadow,
            };
        }

        static int SimScore(BoardMinion attacker, SimMinion target)
        {
            if (target.InstanceId == "hero")
            {
                int score = attacker.Attack;
                if (target.Health <= attacker.Attack) score += 20;
                return score;
            }
            bool hasAegis    = target.DivineShield;
            int  effectiveHp = hasAegis ? 0 : target.Health;
            bool targetDies  = !hasAegis && target.Health <= attacker.Attack;
            bool attackerLives = attacker.Health > target.Attack;
            int s = hasAegis ? 0 : Math.Min(attacker.Attack, target.Health) * 2;
            s -= Math.Abs(effectiveHp - attacker.Attack);
            if (targetDies)                    s += target.Attack;
            if (targetDies && target.Frenzy)   s += target.Attack;
            if (targetDies && target.Lifesteal) s += target.Attack / 2;
            if (attackerLives)                 s += attacker.Health;
            return s;
        }

        // Simulate one hit: pops aegis or removes dead minion. Hero is never removed.
        static List<SimMinion> SimHit(List<SimMinion> board, int attackerAtk, SimMinion target)
        {
            if (target.InstanceId == "hero") return board;
            int idx = board.FindIndex(m => m.InstanceId == target.InstanceId);
            if (idx < 0) return board;
            var m    = board[idx];
            var next = new List<SimMinion>(board);
            if (m.DivineShield)
            {
                next[idx] = new SimMinion
                {
                    InstanceId = m.InstanceId, Attack = m.Attack, Health = m.Health,
                    DivineShield = false, Frenzy = m.Frenzy, Lifesteal = m.Lifesteal,
                    Taunt = m.Taunt, Shadow = m.Shadow,
                };
            }
            else if (m.Health <= attackerAtk)
            {
                next.RemoveAt(idx);
            }
            return next;
        }

        // Fills assignment[idx..] with best target IDs; returns best total score.
        int BuildAttackPlan(
            List<BoardMinion> attackers, int idx,
            List<SimMinion> simBoard, SimMinion heroSim,
            string[] assignment)
        {
            if (idx == attackers.Count) return 0;

            var  attacker = attackers[idx];
            var  guards   = simBoard.FindAll(m => m.Taunt && !m.Shadow);
            bool noGuards = guards.Count == 0;

            var candidates = new List<SimMinion>();
            if (!noGuards)
                candidates.AddRange(guards);
            else
            {
                candidates.AddRange(simBoard.FindAll(m => !m.Shadow));
                candidates.Add(heroSim);
            }

            if (candidates.Count == 0)
            {
                assignment[idx] = "hero";
                return BuildAttackPlan(attackers, idx + 1, simBoard, heroSim, assignment);
            }

            int    bestScore    = int.MinValue;
            string bestTargetId = "hero";
            var    bestSubPlan  = new string[assignment.Length];

            bool hasFrenzySecond = attacker.Frenzy && attacker.AttacksThisTurn == 0;

            foreach (var target in candidates)
            {
                var nextBoard  = SimHit(simBoard, attacker.Attack, target);
                var subPlan    = new string[assignment.Length];
                int childScore = BuildAttackPlan(attackers, idx + 1, nextBoard, heroSim, subPlan);
                int attackScore = SimScore(attacker, target);

                if (hasFrenzySecond)
                {
                    int counterDamage   = target.InstanceId == "hero" ? 0 : target.Attack;
                    bool attackerSurvives = attacker.Health > counterDamage;
                    if (attackerSurvives)
                    {
                        var guards2 = nextBoard.FindAll(m => m.Taunt && !m.Shadow);
                        var cands2  = guards2.Count > 0
                            ? guards2
                            : new List<SimMinion>(nextBoard.FindAll(m => !m.Shadow));
                        cands2.Add(heroSim);
                        int best2 = int.MinValue;
                        foreach (var t2 in cands2)
                        {
                            int s2 = SimScore(attacker, t2);
                            if (s2 > best2) best2 = s2;
                        }
                        if (best2 > int.MinValue) attackScore += best2;
                    }
                }

                int noise = _noiseMax > 0 && _noiseFactor > 0f
                    ? (int)((_rng.Next(0, _noiseMax * 2 + 1) - _noiseMax) * _noiseFactor)
                    : 0;
                int total = attackScore + noise + childScore;
                if (total > bestScore)
                {
                    bestScore    = total;
                    bestTargetId = target.InstanceId;
                    Array.Copy(subPlan, bestSubPlan, assignment.Length);
                }
            }

            assignment[idx] = bestTargetId;
            for (int i = idx + 1; i < assignment.Length; i++)
                assignment[i] = bestSubPlan[i];

            return bestScore;
        }

        void TriggerDirges(List<BoardMinion> dead, InternalPlayer enemy)
        {
            string enemySide    = enemy == _player ? "player" : "opponent";
            string heroId       = enemySide + "_hero";
            var    friendly     = enemy == _player ? _opponent : _player;
            string friendlySide = enemy == _player ? "opponent" : "player";

            foreach (var dying in dead)
            {
                var dirge = dying.Card.special_abilities.Find(a => a.type == "dirge");
                if (dirge == null) continue;

                int val = dirge.value > 0 ? dirge.value : 1;
                switch (dirge.target)
                {
                    case "summon":
                    {
                        if (!string.IsNullOrEmpty(dirge.summon_id) &&
                            _cardRegistry.TryGetValue(dirge.summon_id, out var tokenCard) &&
                            friendly.Board.Count < 7)
                        {
                            var token = new BoardMinion(tokenCard, friendlySide);
                            token.AttacksThisTurn = 0;
                            token.HasAttacked     = false;
                            friendly.Board.Add(token);
                            _dirgeSummons.Add(token.Clone());
                            Log($"[Dirge] {dying.Card.name} ({friendlySide}): summon → {tokenCard.name} id={token.InstanceId} for {friendlySide}");
                            _log.Add($"Dirge: {dying.Card.name} summoned {tokenCard.name}.");
                        }
                        break;
                    }
                    case "random_enemy":
                    {
                        var alive = enemy.Board.FindAll(m => m.Health > 0);
                        if (alive.Count > 0)
                        {
                            var t = alive[_rng.Next(alive.Count)];
                            int hpBefore = t.Health;
                            DealDamageToMinion(t, val);
                            Log($"[Dirge] {dying.Card.name} ({friendlySide}): random_enemy → {t.Card.name} -{val} ({hpBefore}→{t.Health}HP)");
                            _dirgeEvents.Add(new DirgeEvent { TargetId = t.InstanceId, TargetSide = enemySide, Damage = val });
                            _log.Add($"Dirge: {dying.Card.name} dealt {val} damage to {t.Card.name}.");
                        }
                        else
                        {
                            DealDamageToHero(enemy, val);
                            Log($"[Dirge] {dying.Card.name} ({friendlySide}): random_enemy → {enemySide} hero -{val}");
                            _dirgeEvents.Add(new DirgeEvent { TargetId = heroId, TargetSide = enemySide, Damage = val });
                            _log.Add($"Dirge: {dying.Card.name} dealt {val} damage to the enemy hero.");
                        }
                        break;
                    }
                    case "enemy_hero":
                        DealDamageToHero(enemy, val);
                        Log($"[Dirge] {dying.Card.name} ({friendlySide}): enemy_hero → {enemySide} hero -{val}");
                        _dirgeEvents.Add(new DirgeEvent { TargetId = heroId, TargetSide = enemySide, Damage = val });
                        _log.Add($"Dirge: {dying.Card.name} dealt {val} damage to the enemy hero.");
                        break;
                    case "all_enemies":
                        Log($"[Dirge] {dying.Card.name} ({friendlySide}): all_enemies -{val} → [{string.Join(", ", enemy.Board.FindAll(m => m.Health > 0).Select(m => m.Card.name + "(" + m.Health + "HP)"))}] + {enemySide} hero");
                        foreach (var m in enemy.Board.FindAll(m => m.Health > 0))
                        {
                            DealDamageToMinion(m, val);
                            _dirgeEvents.Add(new DirgeEvent { TargetId = m.InstanceId, TargetSide = enemySide, Damage = val });
                        }
                        DealDamageToHero(enemy, val);
                        _dirgeEvents.Add(new DirgeEvent { TargetId = heroId, TargetSide = enemySide, Damage = val });
                        _log.Add($"Dirge: {dying.Card.name} dealt {val} damage to all enemies.");
                        break;
                    case "all_friendly":
                    {
                        // Dost tüm (yaşayan) minyonlara +val atak. Ölen minyonlar (dying dahil) Health<=0 → hariç.
                        var boost = friendly.Board.FindAll(m => m.Health > 0);
                        foreach (var m in boost) m.Attack += val;
                        Log($"[Dirge] {dying.Card.name} ({friendlySide}): all_friendly +{val} ATK → [{string.Join(", ", boost.Select(m => m.Card.name))}]");
                        _log.Add($"Dirge: {dying.Card.name} gave all friendly units +{val} Attack.");
                        break;
                    }
                    case "all_friendly_heal":
                    {
                        // Dost tüm (yaşayan) minyonları base_health'e kadar iyileştir (server ile aynı; yerel motor state mirror'ı).
                        // Heal badge'i yerel motorda yok (all_friendly'nin attack badge'i de yok) — tutorial heal-dirge kartı kullanmıyor.
                        var healed = friendly.Board.FindAll(m => m.Health > 0);
                        foreach (var m in healed) { int actual = Math.Min(val, m.Card.base_health - m.Health); if (actual > 0) HealMinion(m, actual); }
                        Log($"[Dirge] {dying.Card.name} ({friendlySide}): all_friendly_heal +{val} HP → [{string.Join(", ", healed.Select(m => m.Card.name))}]");
                        _log.Add($"Dirge: {dying.Card.name} restored {val} health to all friendly units.");
                        break;
                    }
                }
            }
        }

        void LogAndRemoveDead(List<BoardMinion> board, string side)
        {
            var dead = board.Where(m => m.Health <= 0).ToList();
            foreach (var m in dead)
                Log($"[Board-] {side} minion DIED: {m.Card.name} id={m.InstanceId} HP={m.Health}");
            board.RemoveAll(m => m.Health <= 0);
            Log($"[Board ] {side} board after cleanup: [{string.Join(", ", board.Select(m => m.Card.name + "(" + m.InstanceId + ")"))}]");
        }

        static List<T> Shuffle<T>(List<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = _rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
            return list;
        }
    }
}

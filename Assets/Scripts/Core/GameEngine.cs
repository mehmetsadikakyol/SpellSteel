using System;
using System.Collections.Generic;
using System.Linq;
using ForgeOfMagic.Cards;
using UnityEngine;

namespace ForgeOfMagic.Core
{
    public class GameEngine
    {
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
        int                          _playerHealthBeforeOppTurn = 30;
        int                          _playerArmorBeforeOppTurn  = 0;

        static readonly System.Random _rng = new();

        // ── Constructor ──────────────────────────────────

        public GameEngine(List<CardData> playerDeck, HeroData playerHero, HeroData opponentHero = null)
        {
            // Player deck: 2 copies shuffled
            var deck = Shuffle(playerDeck.Concat(playerDeck).ToList());
            foreach (var c in deck) _player.Deck.Enqueue(c);
            _player.Hero    = playerHero;
            _player.Health  = playerHero.health > 0 ? playerHero.health : 30;
            _player.Armor   = playerHero.armor;
            _player.Mana    = 1;
            _player.MaxMana = 1;

            // Opponent deck: same pool shuffled
            var oppDeck = Shuffle(playerDeck.Concat(playerDeck).ToList());
            foreach (var c in oppDeck) _opponent.Deck.Enqueue(c);
            _opponent.Hero = opponentHero ?? new HeroData
            {
                id    = "cpu",
                name  = "CPU Mage",
                title = "Arcane Intelligence",
            };

            // Opening hands
            for (int i = 0; i < 3; i++) DrawCard(_player);
            for (int i = 0; i < 4; i++) DrawCard(_opponent);

            _log.Add("Game started! Draw your cards and begin.");
        }

        // ── Public API ───────────────────────────────────

        public GameSnapshot Snapshot() => new()
        {
            Player = new PlayerSnapshot
            {
                Hero      = _player.Hero,
                Health    = _player.Health,
                Armor     = _player.Armor,
                Mana      = _player.Mana,
                MaxMana   = _player.MaxMana,
                Hand      = new List<CardData>(_player.Hand),
                Board     = new List<BoardMinion>(_player.Board),
                DeckCount = _player.Deck.Count,
                Fatigue   = _player.Fatigue,
            },
            Opponent = new OpponentSnapshot
            {
                Hero      = _opponent.Hero,
                Health    = _opponent.Health,
                Armor     = _opponent.Armor,
                Board     = new List<BoardMinion>(_opponent.Board),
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
            PlayerHealthBeforeOpponentTurn    = _playerHealthBeforeOppTurn,
            PlayerArmorBeforeOpponentTurn     = _playerArmorBeforeOppTurn,
        };

        public bool CanPlayCard(int index)
        {
            if (_status != "active" || _active != "player") return false;
            if (index < 0 || index >= _player.Hand.Count)   return false;
            var card = _player.Hand[index];
            if (_player.Mana < card.mana_cost)               return false;
            if (card.CardType == CardType.Minion && _player.Board.Count >= 7) return false;
            return true;
        }

        public GameSnapshot PlayCard(int index)
        {
            if (!CanPlayCard(index)) return Snapshot();

            var card = _player.Hand[index];
            _player.Hand.RemoveAt(index);
            _player.Mana -= card.mana_cost;

            if (card.CardType == CardType.Minion)
            {
                var minion = new BoardMinion(card, "player");
                if (card.HasAbility("charge")) minion.HasAttacked = false;
                _player.Board.Add(minion);
                Debug.Log($"[Board+] PLAYER minion ADDED: {card.name} id={minion.InstanceId} | PlayerBoard=[{string.Join(", ", _player.Board.Select(m => m.Card.name + "(" + m.InstanceId + ")"))}]");
                _log.Add($"You played {card.name}.");
                ApplyBattlecry(card, minion.InstanceId);
            }
            else if (card.CardType == CardType.Spell)
            {
                _log.Add($"You cast {card.name}.");
                ApplySpell(card, _player);
            }

            CheckWin();
            return Snapshot();
        }

        public bool CanAttack(string instanceId)
        {
            if (_status != "active" || _active != "player") return false;
            var m = _player.Board.Find(x => x.InstanceId == instanceId);
            return m != null && !m.HasAttacked && !m.IsFrozen && m.Attack > 0;
        }

        public GameSnapshot AttackTarget(string attackerInstanceId, string targetId)
        {
            if (!CanAttack(attackerInstanceId)) return Snapshot();

            var attacker        = _player.Board.Find(m => m.InstanceId == attackerInstanceId);
            bool opponentTaunt  = _opponent.Board.Any(m => m.Taunt);

            if (targetId == "hero" && opponentTaunt)
            {
                _log.Add("You must attack a Taunt minion first!");
                return Snapshot();
            }

            attacker.HasAttacked = true;

            if (targetId == "hero")
            {
                DealDamageToHero(_opponent, attacker.Attack);
                _log.Add($"{attacker.Card.name} attacked the enemy hero for {attacker.Attack}.");
            }
            else
            {
                var target = _opponent.Board.Find(m => m.InstanceId == targetId);
                if (target == null) return Snapshot();

                if (!target.Taunt && opponentTaunt)
                {
                    _log.Add("You must attack a Taunt minion first!");
                    return Snapshot();
                }

                DealDamageToMinion(target,   attacker.Attack);
                DealDamageToMinion(attacker, target.Attack);
                _log.Add($"{attacker.Card.name} fought {target.Card.name}.");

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
            PlayOpponentTurn();

            _active = "player";
            _turn++;
            _player.MaxMana = Math.Min(_player.MaxMana + 1, 10);
            _player.Mana    = _player.MaxMana;

            foreach (var m in _player.Board) { m.HasAttacked = false; m.IsFrozen = false; }

            DrawCard(_player);
            _log.Add($"Turn {_turn} — Mana: {_player.Mana}/{_player.MaxMana}");
            return Snapshot();
        }

        // ── CPU AI ───────────────────────────────────────

        void PlayOpponentTurn()
        {
            if (_status != "active") return;
            _opponentEvents.Clear();
            // Player'ın tur başındaki HP'sini kaydet — animasyon başlangıcında gösterilecek
            _playerHealthBeforeOppTurn = _player.Health;
            _playerArmorBeforeOppTurn  = _player.Armor;

            _opponent.MaxMana = Math.Min(_opponent.MaxMana + 1, 10);
            _opponent.Mana    = _opponent.MaxMana;
            foreach (var m in _opponent.Board) { m.HasAttacked = false; m.IsFrozen = false; }

            DrawCard(_opponent);

            // Play affordable cards — greedy (most expensive first)
            bool changed = true;
            while (changed && _status == "active")
            {
                changed = false;
                var affordable = _opponent.Hand
                    .Select((c, i) => (c, i))
                    .Where(x => x.c.mana_cost <= _opponent.Mana && x.c.CardType != CardType.Weapon)
                    .OrderByDescending(x => x.c.mana_cost)
                    .ToList();

                if (affordable.Count > 0)
                {
                    PlayOpponentCard(affordable[0].i);
                    changed = true;
                }
            }

            if (_status != "active") return;

            // Saldırı fazı başlamadan önceki board'u kaydet (ölmüş saldırganlar animasyonda gerekli)
            _opponentBoardBeforeAttacks.Clear();
            _opponentBoardBeforeAttacks.AddRange(_opponent.Board.ConvertAll(m => m.Clone()));

            // Attack with all eligible minions
            var attackers = new List<BoardMinion>(_opponent.Board);
            Debug.Log($"[OppTurn] Attack phase start. Attackers snapshot: [{string.Join(", ", attackers.Select(m => m.Card.name + "(" + m.InstanceId + ")"))}]");
            foreach (var minion in attackers)
            {
                if (!_opponent.Board.Contains(minion)) { Debug.Log($"[OppTurn] SKIP {minion.Card.name}({minion.InstanceId}) — already dead (not on board)"); continue; }
                if (minion.HasAttacked || minion.IsFrozen || minion.Attack <= 0) continue;

                var tauntTargets = _player.Board.Where(m => m.Taunt).ToList();
                string targetId;
                int    targetHealthAfter = 0;
                if (tauntTargets.Count > 0)
                {
                    var target = tauntTargets[_rng.Next(tauntTargets.Count)];
                    targetId = target.InstanceId;
                    Debug.Log($"[OppTurn] {minion.Card.name}({minion.InstanceId}) ATK={minion.Attack} HP={minion.Health} → TAUNT {target.Card.name}({target.InstanceId}) ATK={target.Attack} HP={target.Health}");
                    DealDamageToMinion(target,  minion.Attack);
                    DealDamageToMinion(minion,  target.Attack);
                    targetHealthAfter = target.Health; // hasar uygulandı, RemoveAll öncesi kaydet
                    Debug.Log($"[OppTurn]   after dmg → attacker HP={minion.Health}  target HP={target.Health}");
                    _log.Add($"{minion.Card.name} attacked your {target.Card.name}.");
                    LogAndRemoveDead(_player.Board,   "PLAYER");
                    LogAndRemoveDead(_opponent.Board, "OPPONENT");
                }
                else
                {
                    targetId = "hero";
                    Debug.Log($"[OppTurn] {minion.Card.name}({minion.InstanceId}) ATK={minion.Attack} → HERO");
                    DealDamageToHero(_player, minion.Attack);
                    _log.Add($"{minion.Card.name} attacked your hero for {minion.Attack}.");
                }

                _opponentEvents.Add(new OpponentEvent
                {
                    EventType          = "attack",
                    Name               = minion.Card.name,
                    ImageUrl           = minion.Card.image_url,
                    AttackerInstanceId = minion.InstanceId,
                    TargetId           = targetId,
                    PlayerHealthAfter  = targetId == "hero" ? _player.Health : 0,
                    PlayerArmorAfter   = targetId == "hero" ? _player.Armor  : 0,
                    TargetHealthAfter  = targetHealthAfter,
                });
                Debug.Log($"[OppTurn] Event recorded: {minion.Card.name}({minion.InstanceId}) → {targetId} | OpponentBoard after=[{string.Join(", ", _opponent.Board.Select(m => m.Card.name + "(" + m.InstanceId + ")"))}]");

                minion.HasAttacked = true;
                CheckWin();
                if (_status != "active") return;
            }
        }

        void PlayOpponentCard(int index)
        {
            var card = _opponent.Hand[index];
            _opponent.Hand.RemoveAt(index);
            _opponent.Mana -= card.mana_cost;

            if (card.CardType == CardType.Minion && _opponent.Board.Count < 7)
            {
                var minion = new BoardMinion(card, "opponent");
                if (card.HasAbility("charge")) minion.HasAttacked = false;
                _opponent.Board.Add(minion);
                Debug.Log($"[Board+] OPPONENT minion ADDED: {card.name} id={minion.InstanceId} | OppBoard=[{string.Join(", ", _opponent.Board.Select(m => m.Card.name + "(" + m.InstanceId + ")"))}]");
                _log.Add($"Opponent played {card.name}.");
                _opponentEvents.Add(new OpponentEvent
                {
                    EventType = "minion",
                    Name      = card.name,
                    ImageUrl  = card.image_url,
                });
            }
            else if (card.CardType == CardType.Spell)
            {
                _log.Add($"Opponent cast {card.name}.");
                _opponentEvents.Add(new OpponentEvent
                {
                    EventType = "spell",
                    Name      = card.name,
                    ImageUrl  = card.image_url,
                });
                var ab = card.special_abilities.FirstOrDefault();
                if (ab != null && ab.value > 0 && ab.target?.Contains("hero") == true)
                {
                    DealDamageToHero(_player, ab.value);
                    _log.Add($"You took {ab.value} damage from {card.name}.");
                }
            }

            CheckWin();
        }

        // ── Helpers ──────────────────────────────────────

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
                p.Hand.Add(card);
            else
                _log.Add($"Hand full — {card.name} burned.");
        }

        void ApplyBattlecry(CardData card, string sourceId)
        {
            var bc = card.special_abilities.Find(a => a.type == "battlecry");
            if (bc == null) return;

            var others = _player.Board.Where(m => m.InstanceId != sourceId).ToList();
            int val    = bc.value > 0 ? bc.value : 1;

            if (bc.target == "random_friendly" && others.Count > 0)
            {
                var t = others[_rng.Next(others.Count)];
                t.Attack += val; t.Health += val;
                _log.Add($"Battlecry: {t.Card.name} gained +{val}/+{val}.");
            }
            else if (bc.target == "all_friendly" && others.Count > 0)
            {
                foreach (var m in others) { m.Attack += val; m.Health += val; }
                _log.Add($"Battlecry: All friendly minions gained +{val}/+{val}.");
            }
        }

        void ApplySpell(CardData card, InternalPlayer caster)
        {
            var ab = card.special_abilities.FirstOrDefault();
            if (ab == null || ab.value <= 0) return;

            if (ab.target?.Contains("hero") == true)
            {
                int missing = 30 - caster.Health;
                int actual  = Math.Min(ab.value, missing);
                caster.Health += actual;
                if (actual > 0) _log.Add($"Restored {actual} HP to your hero.");
            }
        }

        void DealDamageToMinion(BoardMinion m, int dmg)
        {
            if (dmg <= 0) return;
            if (m.DivineShield) { m.DivineShield = false; _log.Add($"{m.Card.name}'s Divine Shield absorbed the hit."); return; }
            m.Health -= dmg;
        }

        void DealDamageToHero(InternalPlayer p, int dmg)
        {
            if (dmg <= 0) return;
            if (p.Armor > 0)
            {
                int abs = Math.Min(p.Armor, dmg);
                p.Armor -= abs;
                dmg     -= abs;
            }
            p.Health -= dmg;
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

        void LogAndRemoveDead(List<BoardMinion> board, string side)
        {
            var dead = board.Where(m => m.Health <= 0).ToList();
            foreach (var m in dead)
                Debug.Log($"[Board-] {side} minion DIED: {m.Card.name} id={m.InstanceId} HP={m.Health}");
            board.RemoveAll(m => m.Health <= 0);
            Debug.Log($"[Board ] {side} board after cleanup: [{string.Join(", ", board.Select(m => m.Card.name + "(" + m.InstanceId + ")"))}]");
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

using System;
using ForgeOfMagic.Cards;

namespace ForgeOfMagic.Core
{
    [Serializable]
    public class BoardMinion
    {
        public string   InstanceId      { get; private set; }
        public CardData Card            { get; }
        public int      Health          { get; set; }
        public int      Attack          { get; set; }
        public bool     HasAttacked     { get; set; }
        public bool     DivineShield    { get; set; }
        public bool     IsFrozen        { get; set; }
        public bool     Taunt           { get; set; }
        public bool     Shadow          { get; set; }
        public bool     Frenzy          { get; set; }
        public int      AttacksThisTurn { get; set; }
        public string   Owner           { get; }   // "player" | "opponent"

        public int MaxAttacks => Frenzy ? 2 : 1;

        public BoardMinion(CardData card, string owner)
        {
            InstanceId      = Guid.NewGuid().ToString("N")[..8];
            Card            = card;
            Owner           = owner;
            Health          = card.health;
            Attack          = card.attack;
            DivineShield    = card.HasAbility("aegis");
            IsFrozen        = false;
            Taunt           = card.HasAbility("guard");
            Shadow          = card.HasAbility("shadow");
            Frenzy          = card.HasAbility("frenzy");
            // Summoning sickness — rush overrides below
            AttacksThisTurn = MaxAttacks;
            HasAttacked     = true;
        }

        // Network snapshot için — server'dan gelen instanceId ile oluşturulur
        public BoardMinion(CardData card, string owner, string instanceId) : this(card, owner)
        {
            if (!string.IsNullOrEmpty(instanceId)) InstanceId = instanceId;
        }

        // Saldırı öncesi snapshot için — aynı InstanceId, tüm stat'lar kopyalanır
        BoardMinion(BoardMinion src)
        {
            InstanceId      = src.InstanceId;
            Card            = src.Card;
            Owner           = src.Owner;
            Health          = src.Health;
            Attack          = src.Attack;
            HasAttacked     = src.HasAttacked;
            DivineShield    = src.DivineShield;
            IsFrozen        = src.IsFrozen;
            Taunt           = src.Taunt;
            Shadow          = src.Shadow;
            Frenzy          = src.Frenzy;
            AttacksThisTurn = src.AttacksThisTurn;
        }

        public BoardMinion Clone() => new BoardMinion(this);
    }
}

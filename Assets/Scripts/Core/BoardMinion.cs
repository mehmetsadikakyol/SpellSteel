using System;
using ForgeOfMagic.Cards;

namespace ForgeOfMagic.Core
{
    [Serializable]
    public class BoardMinion
    {
        public string   InstanceId   { get; }
        public CardData Card         { get; }
        public int      Health       { get; set; }
        public int      Attack       { get; set; }
        public bool     HasAttacked  { get; set; }
        public bool     DivineShield { get; set; }
        public bool     IsFrozen     { get; set; }
        public bool     Taunt        { get; set; }
        public string   Owner        { get; }   // "player" | "opponent"

        public BoardMinion(CardData card, string owner)
        {
            InstanceId   = Guid.NewGuid().ToString("N")[..8];
            Card         = card;
            Owner        = owner;
            Health       = card.health;
            Attack       = card.attack;
            HasAttacked  = true;   // summoning sickness — charge overrides
            DivineShield = card.HasAbility("divine_shield");
            IsFrozen     = false;
            Taunt        = card.HasAbility("taunt");
        }

        // Saldırı öncesi snapshot için — aynı InstanceId, tüm stat'lar kopyalanır
        BoardMinion(BoardMinion src)
        {
            InstanceId   = src.InstanceId;
            Card         = src.Card;
            Owner        = src.Owner;
            Health       = src.Health;
            Attack       = src.Attack;
            HasAttacked  = src.HasAttacked;
            DivineShield = src.DivineShield;
            IsFrozen     = src.IsFrozen;
            Taunt        = src.Taunt;
        }

        public BoardMinion Clone() => new BoardMinion(this);
    }
}

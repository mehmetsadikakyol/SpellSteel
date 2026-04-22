using System;
using System.Collections.Generic;

namespace ForgeOfMagic.Cards
{
    public enum CardType { Minion, Spell, Weapon }
    public enum Rarity   { Common, Rare, Epic, Legendary, Mythic }

    [Serializable]
    public class Ability
    {
        public string type;
        public string effect;
        public int    value;
        public string target;
    }

    [Serializable]
    public class CardData
    {
        public string       id;
        public string       name;
        public string       description;
        public int          mana_cost;
        public string       card_type;      // "minion" | "spell" | "weapon"
        public int          attack;
        public int          health;
        public int          durability;
        public string       rarity;
        public string       race;
        public string       image_url;
        public List<Ability> special_abilities = new();

        // ── Base values (buff/nerf renk karşılaştırması için) ─
        // LockBaseValues() JSON yüklendikten hemen sonra çağrılır;
        // sonraki buff/nerf işlemleri attack/health'i değiştirir, base'ler sabit kalır.
        [NonSerialized] int _baseAttack = -1;
        [NonSerialized] int _baseHealth = -1;

        public void LockBaseValues()
        {
            if (_baseAttack < 0) { _baseAttack = attack; _baseHealth = health; }
        }

        public int base_mana_cost => mana_cost;
        public int base_attack    => _baseAttack >= 0 ? _baseAttack : attack;
        public int base_health    => _baseHealth >= 0 ? _baseHealth : health;

        // ── Helpers ──────────────────────────────────────
        public CardType CardType => card_type switch
        {
            "spell"  => CardType.Spell,
            "weapon" => CardType.Weapon,
            _        => CardType.Minion,
        };

        public Rarity Rarity => rarity switch
        {
            "rare"      => Rarity.Rare,
            "epic"      => Rarity.Epic,
            "legendary" => Rarity.Legendary,
            "mythic"    => Rarity.Mythic,
            _           => Rarity.Common,
        };

        public bool HasAbility(string abilityType)
        {
            foreach (var a in special_abilities)
                if (a.type == abilityType) return true;
            return false;
        }
    }

    // API'den gelen liste wrapper'ı (JsonUtility array desteği için)
    [Serializable]
    public class CardDataList
    {
        public List<CardData> cards;
    }
}

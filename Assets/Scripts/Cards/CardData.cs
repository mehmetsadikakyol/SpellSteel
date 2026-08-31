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
        public string summon_id;  // summon target'ında çağrılacak kartın ID'si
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
        public string       thumb_image_url;   // küçük görsel (node/liste gibi ufak yerlerde full yerine bunu yükle)
        public string       play_sound;
        public int          art_offset_x;   // board/minion art yatay crop offset (0=merkez, + sağa, - sola)
        public int          art_offset_y;   // board/minion art dikey crop offset (0=merkez, + yukarı, - aşağı)
        public int          sacrifice;      // tur başında mana için feda değeri (0-4). server resolve eder (0=feda edilemez)
        public List<Ability> special_abilities = new();

        // ── Base values (buff/nerf renk karşılaştırması için) ─
        // LockBaseValues() JSON yüklendikten hemen sonra çağrılır;
        // sonraki buff/nerf işlemleri attack/health'i değiştirir, base'ler sabit kalır.
        [NonSerialized] bool _baseLocked;
        [NonSerialized] int  _baseAttack;
        [NonSerialized] int  _baseHealth;

        public void LockBaseValues()
        {
            if (!_baseLocked) { _baseAttack = attack; _baseHealth = health; _baseLocked = true; }
        }

        public int base_mana_cost => mana_cost;
        public int base_attack    => _baseLocked ? _baseAttack : attack;
        public int base_health    => _baseLocked ? _baseHealth : health;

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

        // Spell targeting helpers — hedef bazlı
        public bool IsDamageSpell              => CardType == CardType.Spell && special_abilities.Exists(a => a.type == "damage");
        public bool RequiresEnemyMinionTarget  => CardType == CardType.Spell && special_abilities.Exists(a => a.type == "debuff_attack" && a.target == "enemy_minion");
        // Tüm düşman minyonlara AoE atak-debuff (ör. Cursed Flames: debuff_attack + all_enemies) — TEK hedef değil.
        public bool DebuffsAllEnemyMinions     => CardType == CardType.Spell && special_abilities.Exists(a => a.type == "debuff_attack" && a.target == "all_enemies");
        // Friendly = damage DEĞİL + tek-hedef-debuff DEĞİL + AoE-düşman-debuff DEĞİL (yoksa Cursed Flames yanlışlıkla friendly sayılırdı).
        public bool IsFriendlySpell            => CardType == CardType.Spell && !IsDamageSpell && !RequiresEnemyMinionTarget && !DebuffsAllEnemyMinions;
        // Büyü rakip heroya çarpıyor mu? (enemy_hero veya all_enemies_and_hero)
        public bool SpellHitsEnemyHero   => IsDamageSpell && special_abilities.Exists(a => a.type == "damage" && (a.target == "enemy_hero" || a.target == "all_enemies_and_hero"));
        // Büyü rakip minyonlara çarpıyor mu? (all_enemies veya all_enemies_and_hero)
        public bool SpellHitsEnemyMinions => IsDamageSpell && special_abilities.Exists(a => a.type == "damage" && (a.target == "all_enemies" || a.target == "all_enemies_and_hero"));
        // Tüm düşman minyonları hedef alan büyü (AoE hasar VEYA AoE atak-debuff) → herhangi bir düşman minyona tıklanarak cast, hepsi KIRMIZI glow.
        public bool TargetsAllEnemyMinions => SpellHitsEnemyMinions || DebuffsAllEnemyMinions;

        // Her deck kartı için bağımsız bir kopya — buff/nerf izolasyonu için
        public CardData Clone()
        {
            var c = new CardData
            {
                id         = id,
                name       = name,
                description = description,
                mana_cost  = mana_cost,
                card_type  = card_type,
                attack     = attack,
                health     = health,
                durability = durability,
                rarity     = rarity,
                race       = race,
                image_url  = image_url,
                play_sound = play_sound,
                art_offset_x = art_offset_x,
                art_offset_y = art_offset_y,
                sacrifice  = sacrifice,
                special_abilities = new List<Ability>(special_abilities),
            };
            return c;
        }
    }

    // API'den gelen liste wrapper'ı (JsonUtility array desteği için)
    [Serializable]
    public class CardDataList
    {
        public List<CardData> cards;
    }
}

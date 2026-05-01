using System;

namespace ForgeOfMagic.Cards
{
    [Serializable]
    public class HeroPower
    {
        public string name;
        public string description;
        public int    mana_cost;
        public string type;            // "armor" | "summon" | "damage" | "buff_attack_all" | "heal_hero" | "self_damage_draw"
        public int    value;           // etki miktarı
        public string target;          // "self" | "none" | "any" | "all_friendly"
        public string summon_card_id;  // type=="summon" için kart ID'si
    }

    [Serializable]
    public class HeroData
    {
        public string    id;
        public string    name;
        public string    title;
        public string    image_url;
        public int       health;
        public int       armor;
        public HeroPower hero_power;
    }
}

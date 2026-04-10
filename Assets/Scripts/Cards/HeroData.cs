using System;

namespace ForgeOfMagic.Cards
{
    [Serializable]
    public class HeroPower
    {
        public string name;
        public string description;
        public int    mana_cost;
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

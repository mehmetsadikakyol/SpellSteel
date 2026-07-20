using UnityEngine;

namespace ForgeOfMagic.Core
{
    // Hero portrelerinin LOCAL (bundle içi) sprite kütüphanesi — network yerine.
    // Menüde/loading'de/savaş ekranında her yerde kullanılır; loading network hero yüklemesini beklemez.
    //
    // KULLANIM (editör):
    //   1) Hero sprite'larını projeye ekle (Sprites klasörü) — import type "Sprite (2D and UI)".
    //   2) Assets/Resources/ altında sağ tık → Create → Spellsteel → Hero Sprite Library → adı "HeroSpriteLibrary".
    //   3) 6 ırk için (human/undead/tower/chaos/nature/inferno) race + portrait ata.
    //   Kod bunu Resources'tan otomatik yükler (Instance) — component'lere elle bağlamak GEREKMEZ.
    [CreateAssetMenu(fileName = "HeroSpriteLibrary", menuName = "Spellsteel/Hero Sprite Library")]
    public class HeroSpriteLibrary : ScriptableObject
    {
        [System.Serializable]
        public class Entry
        {
            public string    race;             // "human" | "undead" | "tower" | "chaos" | "nature" | "inferno"
            public Sprite    portrait;
            public AudioClip selectVoice;      // ırk seçilince (ör. human "For honor")
            public AudioClip deckFullVoice;      // "Deck is full" hatası
            public AudioClip cantAddMoreVoice;   // "You can't add more" (kopya limiti) hatası
            public AudioClip cantRemoveVoice;    // deste min (20) altına çıkarılmaya çalışılınca ("You can't remove more")
            public AudioClip notEnoughManaVoice; // savaşta yetersiz manayla kart oynanmaya çalışılınca ("Not enough mana")
            public AudioClip boardFullVoice;     // board dolu (7 minion) minion konulmaya çalışılınca ("Board is full")
        }

        public Entry[] heroes;

        static HeroSpriteLibrary _cached;
        static bool _tried;
        public static HeroSpriteLibrary Instance
        {
            get
            {
                if (_cached == null && !_tried)
                {
                    _tried  = true;
                    _cached = Resources.Load<HeroSpriteLibrary>("HeroSpriteLibrary");
                    if (_cached == null)
                        Debug.LogWarning("[HeroSpriteLibrary] Resources/HeroSpriteLibrary.asset bulunamadı — hero portreleri network'e düşer.");
                }
                return _cached;
            }
        }

        Entry EntryByRace(string race)
        {
            if (heroes == null || string.IsNullOrEmpty(race)) return null;
            foreach (var e in heroes)
                if (e != null && e.race == race) return e;
            return null;
        }

        public Sprite    ByRace(string race)                 => EntryByRace(race)?.portrait;
        public AudioClip SelectVoiceByRace(string race)      => EntryByRace(race)?.selectVoice;
        public AudioClip DeckFullVoiceByRace(string race)    => EntryByRace(race)?.deckFullVoice;
        public AudioClip CantAddMoreVoiceByRace(string race)   => EntryByRace(race)?.cantAddMoreVoice;
        public AudioClip CantRemoveVoiceByRace(string race)    => EntryByRace(race)?.cantRemoveVoice;
        public AudioClip NotEnoughManaVoiceByRace(string race) => EntryByRace(race)?.notEnoughManaVoice;
        public AudioClip BoardFullVoiceByRace(string race)     => EntryByRace(race)?.boardFullVoice;

        // Statik kısayollar — component'ler HeroSpriteLibrary.ForRace(...) / SelectVoiceForRace(...) çağırır.
        public static Sprite    ForRace(string race)                 => Instance != null ? Instance.ByRace(race)                 : null;
        public static AudioClip SelectVoiceForRace(string race)      => Instance != null ? Instance.SelectVoiceByRace(race)      : null;
        public static AudioClip DeckFullVoiceForRace(string race)    => Instance != null ? Instance.DeckFullVoiceByRace(race)    : null;
        public static AudioClip CantAddMoreVoiceForRace(string race)   => Instance != null ? Instance.CantAddMoreVoiceByRace(race)   : null;
        public static AudioClip CantRemoveVoiceForRace(string race)    => Instance != null ? Instance.CantRemoveVoiceByRace(race)    : null;
        public static AudioClip NotEnoughManaVoiceForRace(string race) => Instance != null ? Instance.NotEnoughManaVoiceByRace(race) : null;
        public static AudioClip BoardFullVoiceForRace(string race)     => Instance != null ? Instance.BoardFullVoiceByRace(race)     : null;

        // "hero_undead_001" → "undead" → ByRace. Hero id'sinden ırk çıkarır.
        public static Sprite ForHeroId(string heroId)
        {
            if (string.IsNullOrEmpty(heroId)) return null;
            var parts = heroId.Split('_');
            return parts.Length >= 2 ? ForRace(parts[1]) : null;
        }
    }
}

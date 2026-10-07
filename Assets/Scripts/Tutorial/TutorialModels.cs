using UnityEngine;

namespace ForgeOfMagic.Tutorial
{
    // Bir adım nasıl ilerler: oyuncu "Devam"a basar (Tap) ya da gerekli aksiyonu yapınca (Action) otomatik.
    public enum TutorialAdvance { Tap, Action }

    // "Action" adımında oyuncunun yapması gereken. Director tamamlanmayı snapshot'tan tespit eder (bkz TutorialDirector).
    public enum TutorialRequire
    {
        None,
        PlayAnyCard,    // elden herhangi bir kart oynandı
        PlayCardId,     // belirli kart id oynandı (requireCardId)
        SacrificeAny,   // bu tur bir kart feda edildi
        AttackAny,      // oyuncu bir saldırı yaptı (rakip toplam HP düştü)
        UseHeroPower,   // hero power kullanıldı (mana düştü, kart oynanmadı)
        EndTurn,        // tur ilerledi
    }

    [System.Serializable]
    public class TutorialStep
    {
        [TextArea(2, 4)] public string dialogue;         // İngilizce (in-product); sonra loc anahtarı olur
        public string    speaker;                         // boş → scenario.mentorName kullanılır (konuşmacı tek yerden yönetilir)
        public AudioClip voice;                          // opsiyonel seslendirme (boş bırakılabilir)

        public TutorialAdvance advance = TutorialAdvance.Tap;
        public TutorialRequire require = TutorialRequire.None;
        public string          requireCardId;           // require == PlayCardId için

        // Spotlight hedefi. Statik UI (mana barı / end-turn / hero portresi) için doğrudan RectTransform ata;
        // dinamik hedef (el kartı vb.) için highlightKey kullan — Director çözer (ör. "handCard:0", "endTurn").
        public RectTransform highlight;
        public string        highlightKey;

        // true: bu adımda maske kalkar (board tamamen serbest). Birden fazla elemana dokunmak gereken
        // adımlar için (ör. sacrifice: kartı seç → "Sacrifice +N" butonuna bas). require yine de tamamlanmayı yakalar.
        public bool freeInteraction;

        // Faz 2 senaryo notu: bu adım gösterilince rakip hangi scriptli hamleyi yapsın (serbest metin — şimdilik dokümantasyon).
        [TextArea(1, 2)] public string opponentScriptNote;
    }

    // Bir tutorial senaryosu = adımlar + deterministik kurulum (sabit desteler/hero'lar). Asset olarak yazılır.
    [CreateAssetMenu(fileName = "TutorialScenario", menuName = "Spellsteel/Tutorial Scenario")]
    public class TutorialScenario : ScriptableObject
    {
        [Header("Narrator")]
        public string mentorName = "Aelira";   // speaker'ı boş olan adımlarda gösterilen anlatıcı adı (Keeper of the Codex)

        [Header("Steps")]
        public TutorialStep[] steps;

        [Header("Deterministic setup (Faz 2 launch)")]
        public string   playerHeroId = "hero_human_001";
        public string[] playerDeckCardIds;    // sıralı; ilk ~3 başlangıç eli (deterministik, shuffle yok)
        public string   opponentHeroId = "hero_undead_001";
        public string[] opponentDeckCardIds;  // sıralı
    }
}

using UnityEngine;

namespace ForgeOfMagic.Tutorial
{
    // Bir tutorial senaryosu = adımlar + deterministik kurulum (sabit desteler/hero'lar). Asset olarak yazılır.
    // KENDİ DOSYASINDA (primary class) → MonoScript referansı stabil; asset m_Script'i {fileID:0}'a düşüp kırılmaz.
    [CreateAssetMenu(fileName = "TutorialScenario", menuName = "Spellsteel/Tutorial Scenario")]
    public class TutorialScenario : ScriptableObject
    {
        [Header("Narrator")]
        public string mentorName = "Aelira";   // speaker'ı boş olan adımlarda gösterilen anlatıcı adı (Keeper of the Codex)
        public string playerName = "Commander";   // oyuncu hero'sunun ekranda görünecek adı (hero data "War Commander" yerine)

        [Header("Steps")]
        public TutorialStep[] steps;

        [Header("Deterministic setup (Faz 2 launch)")]
        public string   playerHeroId = "hero_human_001";
        public string[] playerDeckCardIds;    // sıralı; ilk ~3 başlangıç eli (deterministik, shuffle yok)
        public string   opponentHeroId = "hero_undead_001";
        public string[] opponentDeckCardIds;  // sıralı
    }
}

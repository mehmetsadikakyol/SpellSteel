using System.Collections.Generic;
using ForgeOfMagic.Cards;

namespace ForgeOfMagic.Core
{
    public class PlayerSnapshot
    {
        public HeroData          Hero      { get; set; }
        public int               Health    { get; set; }
        public int               Armor     { get; set; }
        public int               Mana      { get; set; }
        public int               MaxMana   { get; set; }
        public List<CardData>    Hand      { get; set; }
        public List<BoardMinion> Board     { get; set; }
        public int               DeckCount { get; set; }
        public int               Fatigue   { get; set; }
        public bool              HasSacrificedThisTurn { get; set; }   // bu tur zaten feda edildi mi → tur başına 1 (play/attack etkilemez)
    }

    public class OpponentSnapshot
    {
        public HeroData          Hero      { get; set; }
        public int               Health    { get; set; }
        public int               Armor     { get; set; }
        public List<BoardMinion> Board     { get; set; }
        public int               DeckCount { get; set; }
        public int               HandCount { get; set; }
    }

    public class DirgeEvent
    {
        public string TargetId   { get; set; }  // "player_hero" | "opponent_hero" | minionInstanceId
        public string TargetSide { get; set; }  // "player" | "opponent"
        public int    Damage     { get; set; }
    }

    // Warcry'nin etkilediği bir minyonun attack delta'sı (buff +, debuff -). Minion event'ine bağlı;
    // badge'i SADECE bu hamleden türetiriz (snapshot diff değil) → büyü/saldırı ile karışmaz.
    public class WarcryStatChange
    {
        public string InstanceId  { get; set; }
        public int    AttackDelta { get; set; }
    }

    // Warcry'nin verdiği hasar (debuff_health). TargetId = minyon InstanceId veya 'enemy_hero'
    // (caster'a göre). Spell hasar badge'i (ShowDamage) gibi gösterilir.
    public class WarcryDamage
    {
        public string TargetId { get; set; }
        public int    Damage   { get; set; }
    }

    public class OpponentEvent
    {
        public string EventType          { get; set; }  // "minion" | "spell" | "attack"
        public string Name               { get; set; }
        public string ImageUrl           { get; set; }
        public bool   IsDirectSummon     { get; set; }  // true: hero power / battlecry summon (no hand animation)
        public string Rarity             { get; set; }  // shadow minyonda kart gizli olsa bile rarity (epik shake için)
        public CardData MinionCard       { get; set; }  // minion event'lerde: kart verisi (ses için)
        public List<WarcryStatChange> WarcryStatChanges { get; set; }  // minion event: warcry attack delta'ları
        public List<WarcryDamage>     WarcryDamage      { get; set; }  // minion event: warcry'nin verdiği hasar
        public CardData SpellCard        { get; set; }  // spell event'lerde: büyü kartının tüm verisi
        public string SpellTargetId      { get; set; }  // targeted spell event'lerde: hedef player minyon ID'si
        public string AttackerInstanceId { get; set; }  // attack event'lerinde saldıran minyonun ID'si
        public string TargetId           { get; set; }  // hedef: "hero" veya player minyon InstanceId'si
        // Hedef heroysa, bu saldırı sonrası player'ın HP/Armor değerleri (impact anında güncellenir)
        public int    PlayerHealthAfter  { get; set; }
        public int    PlayerArmorAfter   { get; set; }
        // Hedef player minyonuysa, bu saldırı sonrası minyonun HP'si
        public int    TargetHealthAfter  { get; set; }
        // Bu saldırı sonrası saldıran minyonun HP'si (counter-damage yansıtmak için)
        public int    AttackerHealthAfter { get; set; }
        // Bu saldırının lifesteal heal'i (rakip lifesteal animasyonu için, race'siz)
        public int    LifestealHeal       { get; set; }
        // Bu saldırıya ait ölüm ve dirge verileri (per-attack animasyon için)
        public List<string>    AttackCombatDeadPlayerIds   { get; set; }
        public List<string>    AttackCombatDeadOpponentIds { get; set; }
        public List<DirgeEvent> AttackDirgeEvents          { get; set; }
        public List<WarcryStatChange> AttackDirgeStatChanges { get; set; }  // dirge all_friendly buff → "+N" badge
        public List<string>    AttackDirgeDeadPlayerIds    { get; set; }
        public List<string>    AttackDirgeDeadOpponentIds  { get; set; }
        // Dirge tetiklendikten sonra player hero HP/Armor — badge animasyonu biter bitmez uygulanır
        public int             PlayerHealthAfterDirge      { get; set; }
        public int             PlayerArmorAfterDirge       { get; set; }
        // Dirge RAKİP hero'ya çarptıysa (kendi dirge'li minyonum bu saldırıda ölünce) — opponent hero HP/Armor post-dirge
        public int             OpponentHealthAfterDirge    { get; set; }
        public int             OpponentArmorAfterDirge     { get; set; }
        // Bu saldırının dirge'i sonucunda summon edilen minyonlar
        public List<BoardMinion> AttackDirgeSummons        { get; set; }
        public List<string>      AttackAegisAbsorbedIds    { get; set; }
    }

    public class GameSnapshot
    {
        public bool                 IsMulliganPhase            { get; set; }
        public bool                 IsOpponentAction           { get; set; }  // PVP: rakip aksiyonu, animasyonu hemen oynat
        public PlayerSnapshot       Player                     { get; set; }
        public OpponentSnapshot     Opponent                   { get; set; }
        public string               Active                     { get; set; }  // "player" | "opponent"
        public int                  Turn                       { get; set; }
        public string               Status                     { get; set; }  // "active" | "finished"
        public string               Winner                     { get; set; }  // "player" | "opponent" | null
        public List<string>         Log                        { get; set; }
        public List<OpponentEvent>  OpponentEvents             { get; set; }
        // Saldırı fazı başlamadan hemen önceki board'lar — spell hasarını ve ölümlerini animasyonda göstermek için
        public List<BoardMinion>    OpponentBoardBeforeAttacks { get; set; }
        public List<BoardMinion>    PlayerBoardBeforeAttacks   { get; set; }
        // Opponent tur başlamadan önceki player HP — animasyon boyunca başlangıç değeri olarak kullanılır
        public int                  PlayerHealthBeforeOpponentTurn { get; set; }
        public int                  PlayerArmorBeforeOpponentTurn  { get; set; }
        // Spell fazı bittikten sonra, attack fazı başlamadan önceki player HP
        public int                  PlayerHealthAfterSpells        { get; set; }
        public int                  PlayerArmorAfterSpells         { get; set; }
        public List<DirgeEvent>     DirgeEvents                    { get; set; }
        public List<WarcryStatChange> DirgeStatChanges             { get; set; }  // dirge all_friendly buff → "+N" badge
        public List<DirgeEvent>     DirgeHeals                     { get; set; }  // dirge target:hero heal → heal badge (Damage = heal miktarı)
        public List<BoardMinion>    DirgeSummons                   { get; set; }
        public List<string>         AegisAbsorbedIds               { get; set; }
        // Dirge tetiklenmeden önce doğrudan savaştan ölen minyonlar — animasyonu ikiye bölmek için
        public List<string>         CombatDeadPlayerIds            { get; set; }
        public List<string>         CombatDeadOpponentIds          { get; set; }
        // Saldıran player minyonunun lifesteal ile kazandığı can — heal badge animasyonu için
        public int                  AttackerLifestealHeal          { get; set; }
        // Tur başı regen ile iyileşen minyonlar: instanceId → healAmount
        public Dictionary<string, int> RegenHeals                 { get; set; }
        public Dictionary<string, int> OpponentRegenHeals         { get; set; }
        public List<WarcryDamage>      WarcryDamage               { get; set; }  // oyuncunun kendi warcry hasarı
    }
}

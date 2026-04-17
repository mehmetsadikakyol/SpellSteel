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

    public class OpponentEvent
    {
        public string EventType          { get; set; }  // "minion" | "spell" | "attack"
        public string Name               { get; set; }
        public string ImageUrl           { get; set; }
        public string AttackerInstanceId { get; set; }  // attack event'lerinde saldıran minyonun ID'si
        public string TargetId           { get; set; }  // hedef: "hero" veya player minyon InstanceId'si
        // Hedef heroysa, bu saldırı sonrası player'ın HP/Armor değerleri (impact anında güncellenir)
        public int    PlayerHealthAfter  { get; set; }
        public int    PlayerArmorAfter   { get; set; }
        // Hedef player minyonuysa, bu saldırı sonrası minyonun HP'si
        public int    TargetHealthAfter  { get; set; }
    }

    public class GameSnapshot
    {
        public PlayerSnapshot       Player                     { get; set; }
        public OpponentSnapshot     Opponent                   { get; set; }
        public string               Active                     { get; set; }  // "player" | "opponent"
        public int                  Turn                       { get; set; }
        public string               Status                     { get; set; }  // "active" | "finished"
        public string               Winner                     { get; set; }  // "player" | "opponent" | null
        public List<string>         Log                        { get; set; }
        public List<OpponentEvent>  OpponentEvents             { get; set; }
        // Saldırı fazı başlamadan hemen önceki opponent board — ölmüş saldırganları animasyonda göstermek için
        public List<BoardMinion>    OpponentBoardBeforeAttacks { get; set; }
        // Opponent tur başlamadan önceki player HP — animasyon boyunca başlangıç değeri olarak kullanılır
        public int                  PlayerHealthBeforeOpponentTurn { get; set; }
        public int                  PlayerArmorBeforeOpponentTurn  { get; set; }
    }
}

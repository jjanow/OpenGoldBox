using System.Buffers.Binary;
using System.Text;
using System.Text.RegularExpressions;
using GoldBox.Data.Cok;
using GoldBox.Data.Cotab;

namespace GoldBox.Data.Dqk;

/// <summary>
/// The Dark Queen of Krynn v1.1's messages by key (docs/re/dqk-program-tables.md section 5): the older games' keys where the
/// program has the same words, <c>Dqk</c> keys for its own. Each is found by the instruction in DQK.EXE that passes the
/// string; nothing of the text is here. A key left out keeps the Client's wording.
/// </summary>
public static partial class DqkTextCatalog
{
    /// <summary>Quest item names 0..29 (rules-1992.md); the rest are placeholders.</summary>
    public const string QuestItemKey = "Msg.DqkQuestItem";

    /// <summary>Spaces a key's text has around it in the older games, whose shell joins the parts itself.</summary>
    [Flags]
    public enum Pad { None = 0, Before = 1, After = 2 }

    /// <param name="Reader">File offset of the instruction: <c>mov ax,imm</c> (the string) or <c>push [slot]</c> (a far
    /// pointer to it).</param>
    /// <param name="Spaces">1 before, 2 after, 3 both.</param>
    /// <param name="Piece">Which part of a format string, counted between its <c>%s</c> or <c>%d</c>.</param>
    public readonly record struct Message(int Reader, int Spaces = 0, int Piece = 0);

    /// <summary>A table of far pointers read by <c>push [bx + table]</c>.</summary>
    public readonly record struct Names(string Key, int Reader, int First, int Count);

    /// <summary>The name tables, by the program's own codes. Classes are the sheet's names in DQK's order (1 knight, no
    /// druid; 7 to 16 monk and the multi-classes), coins 0 steel, 1 gems, 2 jewelry. Effect names go under Silver Blades'
    /// keys: the same ids, and the shell's Display list reads them.</summary>
    public static readonly IReadOnlyList<Names> Tables =
    [
        new("EffectLabel.Sotsb", 0x45D16, 1, 179), new(CotabTextCatalog.ClassKey, 0x5CD0A, 0, 17),
        new(CotabTextCatalog.RaceKey, 0x5CCD0, 0, 8), new(CotabTextCatalog.AlignmentKey, 0x5CC96, 0, 9),
        new(CotabTextCatalog.GenderKey, 0x5CC31, 0, 2), new(CotabTextCatalog.CoinKey, 0x5D186, 0, 3),
        new(CotabTextCatalog.StatusKey, 0x5CC09, 0, 9), new(CokTextCatalog.DeityKey, 0x5CD3E, 1, 7),
        new(CokTextCatalog.RobeKey, 0x5CDD2, 1, 3), new(QuestItemKey, 0x43D27, 0, 30),
    ];

    /// <summary>The word of the fight's debugging switch, key 0xD7 (<see cref="Core.Game.FightMenu.DqkGodsAllowed"/>).</summary>
    public const string AltXWordKey = "Fight.DqkAltXWord";

    public static readonly IReadOnlyDictionary<string, Message> Messages = new Dictionary<string, Message>
    {
        ["Fight.DqkAltXWord"] = new(0x37CA4), // copied to DS:AE28 at start-up
        ["CombatMsg.AbortSpell"] = new(0x57E93, 2), ["CombatMsg.AiMagicOff"] = new(0x23001),
        ["CombatMsg.AiMagicOn"] = new(0x22FEF), ["CombatMsg.AiMoveLeft"] = new(0x2350D, 2),
        ["CombatMsg.AlreadyTargeted"] = new(0x26EDC), ["CombatMsg.AlreadyUsing"] = new(0x5E7A5, 2),
        ["CombatMsg.AndIsDying"] = new(0x252A0), ["CombatMsg.AndMisses"] = new(0x251A8, 0, 1),
        ["CombatMsg.AttackAlly"] = new(0x27886, 2), ["CombatMsg.Attacks"] = new(0x25060),
        ["CombatMsg.Backstabs"] = new(0x25038), ["CombatMsg.BattleBegins"] = new(0x325EE),
        ["CombatMsg.BeginsCasting"] = new(0x273F9), ["CombatMsg.Blocked"] = new(0x238B7),
        ["CombatMsg.CampOnlySpell"] = new(0x2730A), ["CombatMsg.CannotHalve"] = new(0x5EB16),
        ["CombatMsg.Casts"] = new(0x5B861), ["CombatMsg.CastsASpell"] = new(0x59CA8), ["CombatMsg.CokExplodes"] = new(0x97E6),
        ["CombatMsg.CokKenderOnly"] = new(0x5E7EB), ["CombatMsg.CokWantsToKill"] = new(0x6D76, 2),
        ["CombatMsg.CokWrongOrder"] = new(0x5E7DD), ["CombatMsg.ContinueBattle"] = new(0x2347E),
        ["CombatMsg.CruelBlow"] = new(0x250E4), ["CombatMsg.Cursed"] = new(0x5E543), ["CombatMsg.DkkThiefLevel"] = new(0x5E7F9),
        ["CombatMsg.DoesNotWork"] = new(0x23081), ["CombatMsg.DqkCannotUseUnderwater"] = new(0x239D4),
        ["CombatMsg.DqkDepositDo"] = new(0x5FA5E, 2, 1), ["CombatMsg.DqkDepositHow"] = new(0x5FA5E, 2),
        ["CombatMsg.DqkDepositMany"] = new(0x5FA87, 2), ["CombatMsg.DqkNoEffectUnderwater"] = new(0x27349),
        ["CombatMsg.DqkVaultBundle"] = new(0x5E0E1), ["CombatMsg.DqkVaultFull"] = new(0x5E106),
        ["CombatMsg.DropIt"] = new(0x5E08B, 2), ["CombatMsg.EscapeBlocked"] = new(0x25C1D), ["CombatMsg.Flee"] = new(0x2380B),
        ["CombatMsg.FleesInPanic"] = new(0x2DF49), ["CombatMsg.ForcedToFlee"] = new(0x2EF5E),
        ["CombatMsg.FromAcid"] = new(0x9045, 0, 1), ["CombatMsg.FromBehind"] = new(0x250AF, 2),
        ["CombatMsg.FromCold"] = new(0x8FFF, 0, 1), ["CombatMsg.FromElectricity"] = new(0x9022, 0, 1),
        ["CombatMsg.FromFire"] = new(0x8FDB, 0, 1), ["CombatMsg.FromMagic"] = new(0x9074, 0, 1),
        ["CombatMsg.FullyHealed"] = new(0xB470), ["CombatMsg.GodsIntervene"] = new(0x28D74),
        ["CombatMsg.GoesDown"] = new(0x25279), ["CombatMsg.GoneForever"] = new(0x5E161), ["CombatMsg.GotAway"] = new(0x25C04),
        ["CombatMsg.Guarding"] = new(0x24852), ["CombatMsg.HandlerAges"] = new(0x4E59C),
        ["CombatMsg.HandlerBladesEnd"] = new(0x972E), ["CombatMsg.HandlerAcidDrains"] = new(0x9740), // 0x09507
        ["CombatMsg.HandlerAirClears"] = new(0x974E), ["CombatMsg.HandlerAvoids"] = new(0x4E642),
        ["CombatMsg.HandlerBreathes"] = new(0x50538), ["CombatMsg.HandlerCoughing"] = new(0x539D7),
        ["CombatMsg.HandlerGainsItem"] = new(0x4E3B7), ["CombatMsg.HandlerGazeReflected"] = new(0x4EAE3),
        ["CombatMsg.HandlerGazes"] = new(0x4EA3A), ["CombatMsg.HandlerLostImage"] = new(0x4E486),
        ["CombatMsg.HandlerParalyzed"] = new(0x573FA), ["CombatMsg.HandlerSilenced"] = new(0x55E1B),
        ["CombatMsg.HandlerStoned"] = new(0x29E85), ["CombatMsg.HandlerStronger"] = new(0x55A94),
        ["CombatMsg.HandlerWeakened"] = new(0x4E77D), ["CombatMsg.HandsFull"] = new(0x5E7CF),
        ["CombatMsg.HittingFor"] = new(0x25109, 2, 1), ["CombatMsg.HowMuch"] = new(0x49A72, 2),
        ["CombatMsg.IsBandaged"] = new(0x24988), ["CombatMsg.IsDestroyed"] = new(0x585ED), ["CombatMsg.IsKilled"] = new(0x82CD),
        ["CombatMsg.IsTurned"] = new(0x25FF1), ["CombatMsg.ItemLabel"] = new(0x5E32C),
        ["CombatMsg.ItemsDrop"] = new(0x48638, 1), ["CombatMsg.ItemsHeading"] = new(0x5DD46),
        ["CombatMsg.ItemsTitle"] = new(0x5DD18), ["CombatMsg.LostSpell"] = new(0x8161), ["CombatMsg.MagicOff"] = new(0x23001),
        ["CombatMsg.MagicOn"] = new(0x22FEF), ["CombatMsg.MoveLeft"] = new(0x2350D, 2),
        ["CombatMsg.MustBeReadied"] = new(0x5DE32), ["CombatMsg.MustBeUnreadied"] = new(0x5D965),
        ["CombatMsg.NotWithThatWeapon"] = new(0x23A02), ["CombatMsg.NothingHappens"] = new(0x5EDCB),
        ["CombatMsg.OfDamage"] = new(0x25174, 0, 1), ["CombatMsg.OkayToLose"] = new(0x5D9FB, 2),
        ["CombatMsg.PanelAc"] = new(0xA4C5), ["CombatMsg.PanelHelpless"] = new(0xA5AF),
        ["CombatMsg.PanelHitpoints"] = new(0xA489), ["CombatMsg.PartiallyHealed"] = new(0xB484),
        ["CombatMsg.Point"] = new(0x25130, 3, 1), ["CombatMsg.Points"] = new(0x25153, 3, 1),
        ["CombatMsg.PointsOfDamage"] = new(0x8F7B, 3), ["CombatMsg.Poisoned"] = new(0x829B),
        ["CombatMsg.ScribeWarning"] = new(0x5D9D6, 1), ["CombatMsg.SelectCoin"] = new(0x499D9, 2),
        ["CombatMsg.SlaysHelpless"] = new(0x2504C), ["CombatMsg.SotsbCannotTargetSelf"] = new(0x27200),
        ["CombatMsg.SotsbLeftInVault"] = new(0x5DF6F, 0, 1), ["CombatMsg.SotsbMoveDone"] = new(0x3B15C, 1),
        ["CombatMsg.SotsbScrollOops"] = new(0x5EF22), ["CombatMsg.SotsbViewCuresHealthy"] = new(0x5FFCD, 1, 1),
        ["CombatMsg.SotsbWillYouDeposit"] = new(0x5FA87, 2, 1), ["CombatMsg.SpeedExit"] = new(0x3B12A),
        ["CombatMsg.SpellAborted"] = new(0x5BB65), ["CombatMsg.SpellBlindnessCured"] = new(0x566CE),
        ["CombatMsg.SpellCurseLifted"] = new(0x56ACD), ["CombatMsg.SpellEffectRemoved"] = new(0x88E1),
        ["CombatMsg.SpellGoesDown"] = new(0x25279), ["CombatMsg.SpellIsKilled"] = new(0x82CD),
        ["CombatMsg.SpellItemUncursed"] = new(0x56B82), ["CombatMsg.SpellLabel"] = new(0x59CD2),
        ["CombatMsg.SpellLostSpell"] = new(0x8161), ["CombatMsg.SpellMagicDispelled"] = new(0x5584D),
        ["CombatMsg.SpellReduced"] = new(0x55B77), ["CombatMsg.StatusPoisonDeath"] = new(0x4E1EE),
        ["CombatMsg.StatusPoisonKilled"] = new(0x82CD), ["CombatMsg.Surrenders"] = new(0x2F056),
        ["CombatMsg.Sweeps"] = new(0x2A125), ["CombatMsg.Takes"] = new(0x8F84, 2), ["CombatMsg.TakesOnePoint"] = new(0x8F98, 2),
        ["CombatMsg.TeammateDying"] = new(0x23414), ["CombatMsg.TurnsUndead"] = new(0x25E84),
        ["CombatMsg.Unaffected"] = new(0x55925), ["CombatMsg.UsesAnItem"] = new(0x5EE14),
        ["CombatMsg.ViewCureAnyway"] = new(0x5FF2C, 2), ["CombatMsg.ViewCureWhom"] = new(0x5FEEA, 2),
        ["CombatMsg.ViewCured"] = new(0x4CA13, 1), ["CombatMsg.ViewDrop"] = new(0x48638, 2),
        ["CombatMsg.ViewExit"] = new(0x3B12A), ["CombatMsg.ViewHealUnaffected"] = new(0x55925, 1),
        ["CombatMsg.ViewHealWhom"] = new(0x5FDD1, 2), ["CombatMsg.ViewHealed"] = new(0x5FE5E, 1),
        ["CombatMsg.ViewItems"] = new(0x4AEB4, 2), ["CombatMsg.ViewNotDiseased"] = new(0x5FF16),
        ["CombatMsg.ViewSpells"] = new(0x5C440, 2), ["CombatMsg.WillYouDrop"] = new(0x5FACD, 2, 1),
        ["CombatMsg.WrongClass"] = new(0x5E74B), ["CombatMsg.YesNo"] = new(0xE5ED), ["CombatMsg.Your"] = new(0x5E174, 2),
        ["EffectMsg.Affected"] = new(0x5584D), ["EffectMsg.Asleep"] = new(0x55D89), ["EffectMsg.BestowCurse"] = new(0x56B9E),
        ["EffectMsg.Blind"] = new(0x566E7), ["EffectMsg.Blinking"] = new(0x56BBC), ["EffectMsg.Charmed"] = new(0x5593A),
        ["EffectMsg.CokAcid"] = new(0x50CCB), ["EffectMsg.CokAcidGone"] = new(0x9740),
        ["EffectMsg.CokBreathes"] = new(0x521C1, 2), ["EffectMsg.CokBreathesPoison"] = new(0x54728),
        ["EffectMsg.CokEnergyBolt"] = new(0x50616), ["EffectMsg.CokExplodes"] = new(0x51073),
        ["EffectMsg.CokGatesIn"] = new(0x59824), ["EffectMsg.CokGoesMad"] = new(0x5072A),
        ["EffectMsg.CokImmolates"] = new(0x50E38), ["EffectMsg.CokLosesWeapon"] = new(0x50878),
        ["EffectMsg.CokNewForm"] = new(0x50D0D), ["EffectMsg.CokStench"] = new(0x50231),
        ["EffectMsg.CokStunned"] = new(0x5123F), ["EffectMsg.CokTerrified"] = new(0x4F3D8),
        ["EffectMsg.CokWordCold"] = new(0x54B4A), ["EffectMsg.CokWordFire"] = new(0x54AD4),
        ["EffectMsg.CokZapped"] = new(0x4FA21), ["EffectMsg.ColdResistant"] = new(0x55889),
        ["EffectMsg.CotabAbortSpell"] = new(0x57E93, 2), ["EffectMsg.CotabAbortYesNo"] = new(0xE5ED),
        ["EffectMsg.CotabBerserk"] = new(0x53CA7), ["EffectMsg.CotabBreathes"] = new(0x50538),
        ["EffectMsg.CotabClumsy"] = new(0x57EFA), ["EffectMsg.CotabConfused"] = new(0x53C73),
        ["EffectMsg.CotabDeathRay"] = new(0x29EBF), ["EffectMsg.CotabDisintegrateRay"] = new(0x29DC7),
        ["EffectMsg.CotabDisintegrated"] = new(0x29E0C), ["EffectMsg.CotabDispelled"] = new(0x53A92),
        ["EffectMsg.CotabEngulfs"] = new(0x51808, 2), ["EffectMsg.CotabEnraged"] = new(0x53CEB),
        ["EffectMsg.CotabEntangled"] = new(0x57A15), ["EffectMsg.CotabFlameType"] = new(0x57DC0, 2),
        ["EffectMsg.CotabGazes"] = new(0x4EA3A), ["EffectMsg.CotabGoesBerzerk"] = new(0x53CA7),
        ["EffectMsg.CotabHighlighted"] = new(0x57A57), ["EffectMsg.CotabHotCold"] = new(0x57DB8),
        ["EffectMsg.CotabIsParalyzed"] = new(0x573FA), ["EffectMsg.CotabLostSpell"] = new(0x8161),
        ["EffectMsg.CotabParalyzed"] = new(0x573FA), ["EffectMsg.CotabRayKilled"] = new(0x82CD),
        ["EffectMsg.CotabRayStoned"] = new(0x4EBA4), ["EffectMsg.CotabReflects"] = new(0x4EAE3),
        ["EffectMsg.CotabResistsDispelEvil"] = new(0x53ADA), ["EffectMsg.CotabRunsAway"] = new(0x53C49),
        ["EffectMsg.CotabSnakes"] = new(0x537FA), ["EffectMsg.CotabStoneRay"] = new(0x29E40),
        ["EffectMsg.CotabStoned"] = new(0x29E85), ["EffectMsg.CotabSuffocates"] = new(0x518BD),
        ["EffectMsg.CotabTeleports"] = new(0x57C24), ["EffectMsg.CotabTerror"] = new(0x57CC5),
        ["EffectMsg.CotabUnaffected"] = new(0x55925), ["EffectMsg.CotabWoundsYou"] = new(0x29F39),
        ["EffectMsg.CotabZapped"] = new(0x4FA21), ["EffectMsg.Coughs"] = new(0x80D9), ["EffectMsg.Cursed"] = new(0x56B9E),
        ["EffectMsg.Diseased"] = new(0x51553), ["EffectMsg.DkkCoveredInFlame"] = new(0x58DB0),
        ["EffectMsg.DkkDances"] = new(0x58FF0), ["EffectMsg.DkkDispelled"] = new(0x53A92),
        ["EffectMsg.DkkDrainCollapses"] = new(0x4F90D), ["EffectMsg.DkkDrainDies"] = new(0x4F8E9),
        ["EffectMsg.DkkDrained"] = new(0x4F685), ["EffectMsg.DkkGazes"] = new(0x4EA3A), ["EffectMsg.DkkIs"] = new(0x4F039, 2),
        ["EffectMsg.DkkNowEighteen"] = new(0x57496), ["EffectMsg.DkkRegainsIntellect"] = new(0x56606),
        ["EffectMsg.DkkResistsDispel"] = new(0x53ADA), ["EffectMsg.DkkWordAcid"] = new(0x54B6C),
        ["EffectMsg.DkkWordDeath"] = new(0x54B8E), ["EffectMsg.DkkYounger"] = new(0x574AF),
        ["EffectMsg.DqkAnemone"] = new(0x52D2E), ["EffectMsg.DqkArmour"] = new(0x51D8E, 0, 1),
        ["EffectMsg.DqkBarrierGone"] = new(0x972E), ["EffectMsg.DqkBlindingRay"] = new(0x52C2D),
        ["EffectMsg.DqkConstricts"] = new(0x529D5, 2), ["EffectMsg.DqkDiseaseDies"] = new(0x51CAF),
        ["EffectMsg.DqkDissolves"] = new(0x51D8E, 2), ["EffectMsg.DqkDissolving"] = new(0x51D5D, 2),
        ["EffectMsg.DqkFearParalysed"] = new(0x515EF), ["EffectMsg.DqkGorgon"] = new(0x522B4),
        ["EffectMsg.DqkGreenFireBy"] = new(0x523BA), ["EffectMsg.DqkGreenFireIn"] = new(0x52796),
        ["EffectMsg.DqkGreenFireTurning"] = new(0x523EE), ["EffectMsg.DqkIsBlinded"] = new(0x590F1),
        ["EffectMsg.DqkKnives"] = new(0x8360), ["EffectMsg.DqkNotDiseased"] = new(0x56589),
        ["EffectMsg.DqkParalysis"] = new(0x54B28), ["EffectMsg.DqkRay"] = new(0x52565),
        ["EffectMsg.DqkResurrected"] = new(0x47064), ["EffectMsg.DqkRots"] = new(0x5164E),
        ["EffectMsg.DqkRotsAway"] = new(0x516BB), ["EffectMsg.DqkSpellFails"] = new(0x58987),
        ["EffectMsg.DqkSteam"] = new(0x5470D), ["EffectMsg.DqkUnpoisoned"] = new(0x575C1),
        ["EffectMsg.DqkVenom"] = new(0x528A8), ["EffectMsg.Duplicated"] = new(0x56046),
        ["EffectMsg.FireResistant"] = new(0x55DFD), ["EffectMsg.Friendly"] = new(0x55B8E), ["EffectMsg.Hasted"] = new(0x56E1B),
        ["EffectMsg.HealedBy62"] = new(0x46EAF), ["EffectMsg.Held"] = new(0x55DE9), ["EffectMsg.Invisible"] = new(0x55FDC),
        ["EffectMsg.InvisibleItem"] = new(0x55FDC), ["EffectMsg.Knock"] = new(0x55FFA), ["EffectMsg.Nausea"] = new(0x81A6),
        ["EffectMsg.Paralyzed"] = new(0x573FA), ["EffectMsg.PodGatesIn"] = new(0x59824),
        ["EffectMsg.PodNotAnswered"] = new(0x5988F), ["EffectMsg.Praying"] = new(0x56A78),
        ["EffectMsg.Protected"] = new(0x5586B), ["EffectMsg.Shielded"] = new(0x55C2B), ["EffectMsg.Silenced"] = new(0x55E1B),
        ["EffectMsg.SlowPoison"] = new(0x5584D), ["EffectMsg.Slowed"] = new(0x57F5A), ["EffectMsg.SnakeCharm"] = new(0x5593A),
        ["EffectMsg.SotsbAffected"] = new(0x502EE), ["EffectMsg.SotsbBreathes"] = new(0x521C1, 2),
        ["EffectMsg.SotsbCold"] = new(0x54B4A), ["EffectMsg.SotsbFire"] = new(0x54AD4),
        ["EffectMsg.SotsbGains"] = new(0x4FA80, 2), ["EffectMsg.SotsbHasBeenCursed"] = new(0x56B9E),
        ["EffectMsg.SotsbIs"] = new(0x4F039, 2), ["EffectMsg.SotsbItemUncursed"] = new(0x56B82),
        ["EffectMsg.SotsbKnockKnock"] = new(0x55FFA), ["EffectMsg.SotsbNoLongerBlind"] = new(0x565D8),
        ["EffectMsg.SotsbNoLongerStatue"] = new(0x589B6), ["EffectMsg.SotsbNow18"] = new(0x57496),
        ["EffectMsg.SotsbParalyzedByPoison"] = new(0x4DF05), ["EffectMsg.SotsbParalyzedWord"] = new(0x4DEDA),
        ["EffectMsg.SotsbReduced"] = new(0x55B77), ["EffectMsg.SotsbRegainsIntellect"] = new(0x56606),
        ["EffectMsg.SotsbSmashesFlat"] = new(0x5771B), ["EffectMsg.SotsbStaresBlankly"] = new(0x4EEF9),
        ["EffectMsg.SotsbTerrified"] = new(0x4F3D8), ["EffectMsg.SotsbTurnedToStone"] = new(0x4EBA4),
        ["EffectMsg.SotsbXpMember"] = new(0x42B1A, 2), ["EffectMsg.SotsbXpMemberEnd"] = new(0x42B1A, 1, 1),
        ["EffectMsg.SotsbXpParty"] = new(0x42A29), ["EffectMsg.SotsbYounger"] = new(0x574AF),
        ["EffectMsg.Speedy"] = new(0x572D1), ["EffectMsg.Weakened"] = new(0x4E77D), ["Hall.ALevel"] = new(0x3F9E8, 3),
        ["Hall.AndALevel"] = new(0x3FA33, 2), ["Hall.Congratulations"] = new(0x3FA79), ["Hall.NotConscious"] = new(0x3F52A),
        ["Hall.NotEnoughXp"] = new(0x3F902), ["Hall.QuitToDos"] = new(0x476EE, 2), ["Hall.WillBecome"] = new(0x3F967, 1),
        ["Hall.WishToTrain"] = new(0x3FA65, 2), ["Hall.WrongClass"] = new(0x3F8C9), ["Menu.LootTake"] = new(0x4B06A),
        ["Menu.Question"] = new(0x422C4), ["Menu.SellKeep"] = new(0x49F31), ["Menu.Shop"] = new(0x4C032),
        ["Msg.AcLabel"] = new(0xA4C5, 2), ["Msg.AlreadyKnow"] = new(0x4570E), ["Msg.AlreadyScribing"] = new(0x4579C),
        ["Msg.AppraisePrompt"] = new(0x49D17, 2), ["Msg.BidsFarewell"] = new(0x486B7, 0, 1),
        ["Msg.CannotMemorise"] = new(0x4549E), ["Msg.CannotScribe"] = new(0x45999), ["Msg.CastOnWhom"] = new(0x5B6AA),
        ["Msg.Casts"] = new(0x5B861), ["Msg.Cha"] = new(0x5D08E, 2), ["Msg.ChooseSpell"] = new(0x5A486, 2),
        ["Msg.ClaimTreasure"] = new(0x4B45C), ["Msg.ClericSpells"] = new(0x45134, 1), ["Msg.CokBonusSpells"] = new(0x45217),
        ["Msg.CokCannotBeRaised"] = new(0x4CBD6), ["Msg.CokSpecialSpells"] = new(0x4515F, 1), ["Msg.CombatOnly"] = new(0x5B7A7),
        ["Msg.CombatOnlyItem"] = new(0x5B809), ["Msg.Con"] = new(0x5D07A, 2), ["Msg.CondCast"] = new(0x44DCD),
        ["Msg.CondMemorise"] = new(0x44DE1), ["Msg.CondScribe"] = new(0x44DF5), ["Msg.CureAnyway"] = new(0x4C8DA, 2),
        ["Msg.DamageContinue"] = new(0xD409), ["Msg.DamageDies"] = new(0x4184B, 3), ["Msg.DamageHitContinue"] = new(0xD409),
        ["Msg.DamageHitFor"] = new(0x41878, 3), ["Msg.DamageLabel"] = new(0x5D4D7), ["Msg.DamagePoints"] = new(0x4186E, 1),
        ["Msg.Dex"] = new(0x5D066, 2), ["Msg.DkkNoLostLevels"] = new(0x4CE94), ["Msg.DkkNoTreasure"] = new(0x4ADEA),
        ["Msg.DqkBundleFirst"] = new(0x4C6C2), ["Msg.DqkBundleScribe"] = new(0x5DA7A, 1), ["Msg.DqkDefeat1"] = new(0x4283B),
        ["Msg.DqkDefeat2"] = new(0x4285D), ["Msg.DqkDefeat3"] = new(0x4287F), ["Msg.DqkDisarmAttempt"] = new(0x432E6),
        ["Msg.DqkDisarmWho"] = new(0x432FC), ["Msg.DqkDiscardMany"] = new(0x4C5C9, 2), ["Msg.DqkDispose"] = new(0x4C57E, 2),
        ["Msg.DqkForMySon"] = new(0x4C610), ["Msg.DqkPersonalFunds"] = new(0x4BC5E), ["Msg.DqkPooledFunds"] = new(0x4BCBA, 2),
        ["Msg.DqkQuestEmpty"] = new(0x43DB4), ["Msg.DqkScrollsDropped"] = new(0x33C8A), ["Msg.DqkSellIt"] = new(0x4C4FB, 2, 1),
        ["Msg.DqkSellThem"] = new(0x4C51F, 2, 1), ["Msg.DqkTooManyBundles"] = new(0x4BB08),
        ["Msg.DqkTooManyEffects"] = new(0x3488A), ["Msg.DqkTooManyItems"] = new(0x349AD),
        ["Msg.DqkTooMuchMagic"] = new(0x351B4), ["Msg.DqkWillYouSell"] = new(0x4C4D3, 2),
        ["Msg.DqkWorthless"] = new(0x4C552, 2), ["Msg.DqkWorthlessEnd"] = new(0x4C552, 1, 1),
        ["Msg.DqkWorthlessMany"] = new(0x4C59D, 1, 1), ["Msg.DruidSpells"] = new(0x45148, 1),
        ["Msg.EachReceives"] = new(0x4AD3E, 2), ["Msg.Encumbrance"] = new(0x5D2FB), ["Msg.ExperiencePoints"] = new(0x4AD86),
        ["Msg.FineCollection"] = new(0x49C5C), ["Msg.FoundTreasure"] = new(0x4ADCC), ["Msg.GameSpeedIs"] = new(0x23A98, 2),
        ["Msg.GameSpeedPrompt"] = new(0x23A98), ["Msg.GemValued"] = new(0x49E9A, 2), ["Msg.Gems"] = new(0x5F0E9, 1),
        ["Msg.GemsItem"] = new(0x5F0E9, 1), ["Msg.GoldPiecesForYour"] = new(0x4C4A7, 3, 1),
        ["Msg.HasBeenSelected"] = new(0x4627F), ["Msg.HasMemorised"] = new(0x66BD), ["Msg.HasScribed"] = new(0x681E),
        ["Msg.HmenuButton"] = new(0xD409), ["Msg.HmenuEnter"] = new(0xD409), ["Msg.HowCanWeHelp"] = new(0x4D060),
        ["Msg.HowMuch"] = new(0x49A72, 2), ["Msg.IdentifyDeal"] = new(0x4C745, 2), ["Msg.IdentifyNoMoney"] = new(0x4BF2C),
        ["Msg.IdentifyOffer"] = new(0x4C716, 2), ["Msg.IllGiveYou"] = new(0x4C4A7, 2), ["Msg.Int"] = new(0x5D03E, 2),
        ["Msg.Interrupted"] = new(0x6C56), ["Msg.IsCured"] = new(0x88E1), ["Msg.IsItADeal"] = new(0x4C745, 2),
        ["Msg.ItemsHeader"] = new(0x4AEB4, 2), ["Msg.JewelValued"] = new(0x4A1A3, 2), ["Msg.JewelryItem"] = new(0x5F118, 1),
        ["Msg.Level"] = new(0x5CEA4), ["Msg.LooksLike"] = new(0x4C85C, 2), ["Msg.LoseIt"] = new(0x5B7C6, 2),
        ["Msg.LostDuel"] = new(0x4ACDF), ["Msg.MageSpells"] = new(0x45173), ["Msg.MakesCamp"] = new(0x4754D),
        ["Msg.MoneyToPool"] = new(0x49290), ["Msg.Movement"] = new(0x5D3B8), ["Msg.MustBeUnreadied"] = new(0x5D965),
        ["Msg.NoAreaMapHere"] = new(0x43EDD), ["Msg.NoCondition"] = new(0x44DA5, 2), ["Msg.NoCopyableScrolls"] = new(0x456BC),
        ["Msg.NoGems"] = new(0x49B8C), ["Msg.NoMagicHere"] = new(0x44D7D), ["Msg.NoSpellEffects"] = new(0x45D7D, 1),
        ["Msg.NoSpellsMemorised"] = new(0x44EBF), ["Msg.NotBlind"] = new(0x4C91F), ["Msg.NotCursed"] = new(0x4CDA6),
        ["Msg.NotDead"] = new(0x4CC02), ["Msg.NotDiseased"] = new(0x4C9B4), ["Msg.NotPoisoned"] = new(0x4CC79),
        ["Msg.NotStoned"] = new(0x4CDED), ["Msg.NothingNew"] = new(0x4C7F8, 2), ["Msg.NpcTag"] = new(0x3ABDB),
        ["Msg.OkayToLose"] = new(0x5D9FB, 2), ["Msg.Overloaded"] = new(0x497D3), ["Msg.PartyFled"] = new(0x4AC5F),
        ["Msg.PartyHealed"] = new(0x65BA), ["Msg.PartyOrder"] = new(0x461B4, 2), ["Msg.PartyWon"] = new(0x4AD04),
        ["Msg.PicsExit"] = new(0x3B12A), ["Msg.PodNoTreasure"] = new(0x4ADEA), ["Msg.PodPartyLost"] = new(0x4ACDF),
        ["Msg.PodShareEach"] = new(0x4AD3E, 2), ["Msg.PressEnter"] = new(0xD409), ["Msg.QuitToDos"] = new(0x476EE, 2),
        ["Msg.QuitToDosDrop"] = new(0x476EE, 2), ["Msg.RestMenu"] = new(0x646B), ["Msg.RestTime"] = new(0x637C),
        ["Msg.SaveSlots"] = new(0x36207), ["Msg.SaveWhich"] = new(0x36522, 2), ["Msg.Saving"] = new(0x36566),
        ["Msg.ScribeThese"] = new(0x5A554, 2), ["Msg.ScribeTheseAgain"] = new(0x5A554, 2),
        ["Msg.ScribeWarning"] = new(0x5D9D6, 1), ["Msg.SelectCoin"] = new(0x499D9, 2), ["Msg.ShareContinue"] = new(0xD409),
        ["Msg.ShopGoBack"] = new(0x4C15F), ["Msg.ShopMoneyLeft"] = new(0x4C13A, 2), ["Msg.ShopNoMoney"] = new(0x4BF2C),
        ["Msg.ShopOverloaded"] = new(0x497D3), ["Msg.SighOfRelief"] = new(0x486E8, 0, 1), ["Msg.Sold"] = new(0x4C5F8),
        ["Msg.SoldOverloaded"] = new(0x49290), ["Msg.SotsbAgeBody"] = new(0x227A8), ["Msg.SotsbAgeContinue"] = new(0xD409),
        ["Msg.SotsbAgeCrumples"] = new(0x2268D, 1), ["Msg.SotsbAgeDies"] = new(0x226F0),
        ["Msg.SotsbAgeGrief"] = new(0x227BB, 3), ["Msg.SotsbAgeHe"] = new(0x22661), ["Msg.SotsbAgeNoWitness"] = new(0x22760),
        ["Msg.SotsbAgeShe"] = new(0x22678), ["Msg.SotsbAgeStrain"] = new(0x225F9, 2), ["Msg.SotsbAgeWarning"] = new(0x225B2),
        ["Msg.SotsbAgeWeeps"] = new(0x22777, 1), ["Msg.SotsbBuys"] = new(0x4BF11, 3, 1),
        ["Msg.SotsbBuysA"] = new(0x4BE88, 3, 1), ["Msg.SotsbCanSee"] = new(0x566CE), ["Msg.SotsbCannotBeRaised"] = new(0x4CBD6),
        ["Msg.SotsbFixCurse"] = new(0x471F2), ["Msg.SotsbFixDetoxified"] = new(0x46FD8), ["Msg.SotsbFixFlesh"] = new(0x46F29),
        ["Msg.SotsbFixHealed"] = new(0x46EAF), ["Msg.SotsbFixRaised"] = new(0x471A0), ["Msg.SotsbFixSight"] = new(0x47251),
        ["Msg.SotsbFullyHealed"] = new(0xB470), ["Msg.SotsbHealed"] = new(0x46EAF), ["Msg.SotsbIsCured"] = new(0x4CA13),
        ["Msg.SotsbNoMagicalEffects"] = new(0x45D7D, 1), ["Msg.SotsbNotBlind"] = new(0x4C91F),
        ["Msg.SotsbNotCursed"] = new(0x4CDA6), ["Msg.SotsbNotDiseased"] = new(0x4C9B4), ["Msg.SotsbNotPoisoned"] = new(0x4CC79),
        ["Msg.SotsbSheetArmorClass"] = new(0x5D271), ["Msg.SotsbSheetCha"] = new(0x5D08E, 2),
        ["Msg.SotsbSheetCon"] = new(0x5D07A, 2), ["Msg.SotsbSheetDamage"] = new(0x5D4D7),
        ["Msg.SotsbSheetDex"] = new(0x5D066, 2), ["Msg.SotsbSheetEncumbrance"] = new(0x5D2FB),
        ["Msg.SotsbSheetExperience"] = new(0x5CF95), ["Msg.SotsbSheetHitPoints"] = new(0x5D22A, 2),
        ["Msg.SotsbSheetInt"] = new(0x5D03E, 2), ["Msg.SotsbSheetLevel"] = new(0x5CEA4),
        ["Msg.SotsbSheetMovement"] = new(0x5D3B8), ["Msg.SotsbSheetStatus"] = new(0x5CBE1),
        ["Msg.SotsbSheetStr"] = new(0x5D02A, 2), ["Msg.SotsbSheetWis"] = new(0x5D052, 2),
        ["Msg.SotsbSheetYears"] = new(0x5CC64, 1, 1), ["Msg.SpeedExit"] = new(0x3B12A, 1), ["Msg.SpellsWord"] = new(0x5C440, 2),
        ["Msg.Status"] = new(0x5CBE1), ["Msg.StopResting"] = new(0x6B9C, 2), ["Msg.Str"] = new(0x5D02A, 2),
        ["Msg.TakePrompt"] = new(0x4B06F, 2), ["Msg.TempleGoBack"] = new(0x4C15F), ["Msg.TempleMoneyLeft"] = new(0x4C13A, 2),
        ["Msg.TempleNoMoney"] = new(0x4BF2C), ["Msg.ThatItem"] = new(0x5B7ED), ["Msg.TradeHowMuch"] = new(0x49A72, 2),
        ["Msg.TradeOverloaded"] = new(0x497D3), ["Msg.TradeSelectCoin"] = new(0x499D9, 2), ["Msg.TradeTo"] = new(0x5F43F),
        ["Msg.TradeWithWhom"] = new(0x5E829), ["Msg.TreasureLeft"] = new(0x4B437, 2), ["Msg.UseIt"] = new(0x5B828, 2),
        ["Msg.WillYouTake"] = new(0x49A32, 3), ["Msg.WillYouTrade"] = new(0x5F6AF, 2), ["Msg.Wis"] = new(0x5D052, 2),
        ["PartyMsg.AddFrom"] = new(0x48041, 2), ["PartyMsg.AddMark"] = new(0xA08F, 2), ["PartyMsg.AddPrompt"] = new(0x48152, 2),
        ["PartyMsg.AddRangers"] = new(0x482FF), ["PartyMsg.AreYouSure"] = new(0x484B7, 2),
        ["PartyMsg.BidsFarewell"] = new(0x486B7, 1, 1), ["PartyMsg.CantModify"] = new(0x3F1CD, 1),
        ["PartyMsg.ChangeSelect"] = new(0x41270), ["PartyMsg.CharacterName"] = new(0x3BE0F, 2),
        ["PartyMsg.CokOrder1"] = new(0x5CE15, 1), ["PartyMsg.CokOrder2"] = new(0x5CE3D, 1),
        ["PartyMsg.CokOrder3"] = new(0x5CE65, 1), ["PartyMsg.DqkAlready"] = new(0x3EEC3, 2),
        ["PartyMsg.DqkInParty"] = new(0x3EEC3, 1, 1), ["PartyMsg.DqkLoadUnsaved"] = new(0x476C2, 2),
        ["PartyMsg.DqkMenuKnight"] = new(0x47A29), ["PartyMsg.DqkTitle"] = new(0x3193A), ["PartyMsg.Drop"] = new(0x48638, 2),
        ["PartyMsg.Forever"] = new(0x48481, 3, 1), ["PartyMsg.FreeTrainingOff"] = new(0x477EA),
        ["PartyMsg.FreeTrainingOn"] = new(0x477DC), ["PartyMsg.IconFrames"] = new(0x3AE88),
        ["PartyMsg.KnightInexperienced"] = new(0x48AAC, 1), ["PartyMsg.KnightInexperiencedSword"] = new(0x48AAC, 1),
        ["PartyMsg.KnightMayBecome"] = new(0x48A11, 1), ["PartyMsg.KnightNotQualified"] = new(0x48B41, 1),
        ["PartyMsg.KnightOfThe"] = new(0x488F1, 2), ["PartyMsg.KnightPetitions"] = new(0x4888E),
        ["PartyMsg.KnightRose"] = new(0x488D7), ["PartyMsg.KnightSword"] = new(0x488C0),
        ["PartyMsg.LoadWhich"] = new(0x3620F, 2), ["PartyMsg.MenuEntry0"] = new(0x4797A),
        ["PartyMsg.MenuEntry1"] = new(0x47951), ["PartyMsg.MenuEntry10"] = new(0x47A86),
        ["PartyMsg.MenuEntry11"] = new(0x47A5D), ["PartyMsg.MenuEntry2"] = new(0x47928), ["PartyMsg.MenuEntry3"] = new(0x478FF),
        ["PartyMsg.MenuEntry5"] = new(0x47A00), ["PartyMsg.MenuEntry6"] = new(0x479D7), ["PartyMsg.MenuEntry7"] = new(0x479AE),
        ["PartyMsg.MenuEntry8"] = new(0x47AD8), ["PartyMsg.MenuEntry9"] = new(0x47AAF),
        ["PartyMsg.ModifyPrompt"] = new(0x3BECF, 2), ["PartyMsg.NewFileName"] = new(0x35657, 2),
        ["PartyMsg.OutBack"] = new(0x48693, 1, 1), ["PartyMsg.Overwrite"] = new(0x35612, 2),
        ["PartyMsg.OverwriteEnd"] = new(0x35612, 2, 1), ["PartyMsg.PickAlignment"] = new(0x3CDDC),
        ["PartyMsg.PickClass"] = new(0x3CE0E), ["PartyMsg.PickGender"] = new(0x3CDF5), ["PartyMsg.PickRace"] = new(0x3CDC6),
        ["PartyMsg.PickSelect"] = new(0x41270), ["PartyMsg.QuitToDos"] = new(0x476EE, 2),
        ["PartyMsg.QuitUnsaved"] = new(0x47F7F, 2), ["PartyMsg.Reroll"] = new(0x3BEF8, 2),
        ["PartyMsg.SaveCharacter"] = new(0x3D523, 2), ["PartyMsg.SaveCharacterEnd"] = new(0x3D523, 2, 1),
        ["PartyMsg.SighOfRelief"] = new(0x486E8, 1, 1), ["PartyMsg.SotsbMenuSelect"] = new(0x41270, 2),
        ["PartyMsg.SotsbPickCharacter"] = new(0x60016, 2), ["PartyMsg.SotsbPickWords"] = new(0x3DD58),
        ["PartyMsg.StartWord"] = new(0x12D6C), ["PartyMsg.YouDump"] = new(0x48693, 2), ["Pick.Exit"] = new(0x3B12A, 1),
        ["Pick.Select"] = new(0x41270), ["PodCamp.Alter"] = new(0x464BB), ["PodCamp.Difficulty"] = new(0x462EF),
        ["PodCamp.Magic"] = new(0x45E92), ["PodCamp.MakesCamp"] = new(0x4754D), ["PodCamp.Menu"] = new(0x475E7),
        ["PodCamp.Order"] = new(0x461AC), ["PodCamp.OrderPrompt"] = new(0x461B4, 2), ["PodCamp.Speed"] = new(0x23B21),
        ["PodCombat.AimMenu"] = new(0x27A88), ["PodCombat.AimPrompt"] = new(0x27A90), // the prompt is empty: the six words fill the line
        ["PodCombat.Menu"] = new(0x232CE), ["PodExplore.AreaNotHere"] = new(0x43EDD),
        ["PodExplore.CommandLine"] = new(0x43E28), ["PodExplore.JournalEnd"] = new(0x435A1, 0, 1),
        ["PodExplore.JournalEntry"] = new(0x435A1, 2), ["PodSave.LoadFrom"] = new(0x3600E, 2),
        ["PodSave.LoadWhich"] = new(0x3620F, 2), ["PodSave.SaveWhich"] = new(0x36522, 2),
        ["PodStart.AddFrom"] = new(0x48041, 2), ["PodStart.AddPrompt"] = new(0x48152, 2),
        ["PodStart.Unsaved"] = new(0x47F7F, 2), ["PodStart.Version"] = new(0x31956),
        ["PodTemple.CannotBeRaised"] = new(0x4CBD6), ["PodTemple.CastAnyway"] = new(0x4C8DA, 2), ["PodTemple.DoesNotWork"] = new(0x4CE22),
        ["PodTemple.Cured"] = new(0x4CA13), ["PodTemple.Gone"] = new(0x4CBEF), ["PodTemple.Menu"] = new(0x4D3FD),
        ["PodTemple.NotBlind"] = new(0x4C91F), ["PodTemple.NotCursed"] = new(0x4CDA6), ["PodTemple.NotDead"] = new(0x4CC02),
        ["PodTemple.NotDiseased"] = new(0x4C9B4), ["PodTemple.NotDrained"] = new(0x4CE94),
        ["PodTemple.NotPoisoned"] = new(0x4CC79), ["PodTemple.NotStone"] = new(0x4CDED),
    };

    /// <summary>Every text of <paramref name="exe"/> (DQK.EXE of <paramref name="release"/>; <see cref="DqkProgram"/> checks that); a text the release has not is left out.</summary>
    public static Dictionary<string, string> Read(byte[] exe, DqkRelease release)
    {
        var texts = new Dictionary<string, string>(StringComparer.Ordinal);
        // The first far pointer of the release's menu table (dqk-program-tables.md section 6).
        // The German demo and quit keys are capitals inside their words.
        int menu = release.Version switch { "1.0-de" => 0x3EF4, "1.0" => 0x3E60, _ => 0x3E7E };
        texts["PartyMsg.TitleWords"] = At(exe, release, Word(exe, release.DataSegment + menu));
        ReadEffectLines(exe, release, texts); // DqkTextCatalog.Effects.cs
        foreach (var (key, m) in Messages)
        {
            if (release.Code(m.Reader) is not { } reader)
                continue;
            var piece = Specifier().Split(At(exe, release, Passed(exe, release, reader))).ElementAtOrDefault(m.Piece)?.Trim() ?? "";
            var pad = (Pad)m.Spaces;
            if (piece.Length > 0 || key == "PodCombat.AimPrompt") // empty in the program too; left out, the Client's own word would show
                texts[key] = (pad.HasFlag(Pad.Before) ? " " : "") + piece + (pad.HasFlag(Pad.After) ? " " : "");
        }
        foreach (var t in Tables)
        {
            int table = release.Code(t.Reader) is { } at && DqkProgram.Imm(exe, at) is { } own ? own : throw Not(t.Reader);
            for (int i = t.First; i < t.First + t.Count; i++)
                if (At(exe, release, Word(exe, release.DataSegment + table + 4 * i)) is { Length: > 0 } s)
                    texts[t.Key + i] = s;
        }
        ReadSpellLines(exe, release, texts); // DqkTextCatalog.Spells.cs
        return texts;
    }

    /// <summary>The DS offset of the string the instruction at <paramref name="at"/> passes.</summary>
    private static int Passed(byte[] exe, DqkRelease release, int at) => (exe[at], exe[at + 1]) switch
    {
        (0xB8, _) => Word(exe, at + 1),
        (0xFF, 0x36) => Word(exe, release.DataSegment + Word(exe, at + 2)),
        _ => throw Not(at),
    };

    private static int Word(byte[] exe, int at) => BinaryPrimitives.ReadUInt16LittleEndian(exe.AsSpan(at));

    private static string At(byte[] exe, DqkRelease release, int ds)
    {
        var s = exe.AsSpan(release.DataSegment + ds);
        return Encoding.Latin1.GetString(s[..s.IndexOf((byte)0)]);
    }

    /// <summary>The line v1.1 has at <paramref name="place"/>.</summary>
    private static string LineAt(byte[] exe, DqkRelease release, int place) => At(exe, release, release.Line(place)!.Value);

    private static InvalidDataException Not(int at) => new($"DQK.EXE has another instruction at 0x{at:X}");

    [GeneratedRegex("%l?[dusc]")]
    private static partial Regex Specifier();
}

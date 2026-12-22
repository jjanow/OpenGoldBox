using GoldBox.Data.Cok;
using GoldBox.Data.Cotab;
using GoldBox.Data.Por;

namespace GoldBox.Data.Dkk;

/// <summary>
/// DKoK v1.10's program texts by key, as <see cref="CokTextCatalog"/> and under its keys (only offsets, no text). Most of
/// the messages Champions kept in its overlay code are here string tables in the data segment; the rest stay in GAME.OVR.
/// A key left out keeps the Client's own wording: DKoK has no such string, cuts it off at its slot's end, or stores it
/// without the space CoK's has where the Client joins words (docs/re/dkk-program-tables.md section 4).
/// </summary>
public static class DkkTextCatalog
{
    /// <summary>START.EXE's (unpacked) image offset of data segment address 0 (v1.10).</summary>
    public const int DataSegmentImage = 0xBCE0;

    /// <summary>The title's credits page, lines 0..19 in the program's order.</summary>
    public const string CreditKey = "PartyMsg.DkkCredit";

    private static readonly int[] Credits =
    [
        0x167, 0x18C, 0x19E, 0x1BD, 0x1CA, 0x1D5, 0x1E5, 0x202, 0x222, 0x241, 0x251, 0x25F, 0x27F, 0x29B, 0x2BE, 0x2C8, 0x2E8,
        0x307, 0x323, 0x32A,
    ];

    /// <summary>GAME.OVR file offsets.</summary>
    public static readonly IReadOnlyDictionary<string, int> Overlay = new Dictionary<string, int>(
        new Dictionary<string, int>
    {
        ["Msg.DamageDies"] = 0x87E7, ["Msg.DamageHitFor"] = 0x87EF, ["Msg.DamagePoints"] = 0x87FC,
        ["PodExplore.JournalEnd"] = 0x2FB9, // tpov_002f:279c, after the entry's number
        ["Msg.DamageContinue"] = 0x880F, ["Msg.DamageHitContinue"] = 0x880F, ["Msg.HmenuEnter"] = 0x880F,
        ["Msg.PressEnter"] = 0x880F, ["Msg.ShareContinue"] = 0x880F, ["Msg.Funky"] = 0xFA1C, ["EffectLabel.0"] = 0xFA37,
        ["EffectLabel.2"] = 0xFA52, ["EffectLabel.3"] = 0xFA5B, ["EffectLabel.4"] = 0xFA64, ["EffectLabel.5"] = 0xFA6D,
        ["EffectLabel.6"] = 0xFA7B, ["EffectLabel.7"] = 0xFA8B, ["EffectLabel.8"] = 0xFA9C, ["EffectLabel.10"] = 0xFAAF,
        ["EffectLabel.15"] = 0xFABF, ["EffectLabel.16"] = 0xFAC9, ["EffectLabel.11"] = 0xFADE,
        ["EffectLabel.12"] = 0xFAE8, ["EffectLabel.17"] = 0xFAF4, ["EffectLabel.18"] = 0xFB1C,
        ["EffectLabel.13"] = 0xFB24, ["EffectLabel.19"] = 0xFA24, ["EffectLabel.20"] = 0xFA43,
        ["EffectLabel.21"] = 0xFAA5, ["EffectLabel.22"] = 0xFB11, ["Msg.NoSpellEffects"] = 0xFB2E, ["Msg.DropFromParty"] = 0x10459,
        ["Msg.BidsFarewell"] = 0x1046B, ["Msg.DumpedInDitch"] = 0x1047D, ["Msg.SighOfRelief"] = 0x10492,
        ["CombatMsg.DkkLeadership"] = 0x237B8, ["CombatMsg.DkkLeads"] = 0x237D4, ["CombatMsg.DkkLeadsEnd"] = 0x237DC,
        ["CombatMsg.HittingFor"] = 0x1EF12, ["CombatMsg.AlreadyTargeted"] = 0x20CD9,
        ["CombatMsg.SotsbCannotTargetSelf"] = 0x20CEF, ["CombatMsg.CampOnlySpell"] = 0x2127E,
        ["CombatMsg.BeginsCasting"] = 0x2128E, ["CombatMsg.GodsIntervene"] = 0x22BF6,
        [CokTextCatalog.OrderKey + "1"] = 0x23CB1, [CokTextCatalog.OrderKey + "2"] = 0x23CBF,
        [CokTextCatalog.OrderKey + "3"] = 0x23CCD, ["Msg.Level"] = 0x23CDA, ["Msg.Str"] = 0x23CF0,
        ["Msg.Int"] = 0x23CF5, ["Msg.Wis"] = 0x23CFA, ["Msg.Dex"] = 0x23CFF, ["Msg.Con"] = 0x23D04,
        ["Msg.Cha"] = 0x23D09, ["Msg.Encumbrance"] = 0x243C6, ["Msg.Thac0Label"] = 0x243D2, ["Msg.Movement"] = 0x243DB,
        ["Msg.DamageLabel"] = 0x243EA, ["CombatMsg.MustBeUnreadied"] = 0x24B89, ["Msg.MustBeUnreadied"] = 0x24B89,
        ["CombatMsg.Cursed"] = 0x2533D, ["CombatMsg.WrongClass"] = 0x25349, ["CombatMsg.AlreadyUsing"] = 0x25355,
        ["CombatMsg.HandsFull"] = 0x25364, ["CombatMsg.CokWrongOrder"] = 0x25379, ["CombatMsg.CokKenderOnly"] = 0x2538D,
        ["CombatMsg.DkkThiefLevel"] = 0x253A3, ["CombatMsg.SotsbLeftInVault"] = 0x24C80, ["CombatMsg.SotsbScrollOops"] = 0x25A71,
        ["CombatMsg.ViewHealWhom"] = 0x26BBE, ["CombatMsg.ViewHealed"] = 0x26BCA, ["CombatMsg.ViewHealUnaffected"] = 0x26BD8,
        ["Msg.TradeWithWhom"] = 0x256AC, ["CombatMsg.CannotHalve"] = 0x2578E, ["CombatMsg.UsesAnItem"] = 0x25A5E,
        ["CombatMsg.ItemLabel"] = 0x25A6B, ["Msg.InMemory"] = 0x26977, ["Msg.InSpellBook"] = 0x26981,
        ["Msg.OnScroll"] = 0x2698D, ["Msg.OnScrolls"] = 0x26997, ["Hall.ToChooseFrom"] = 0x269A2,
        ["Msg.ToBeMemorised"] = 0x269AC, ["Msg.ToBeScribed"] = 0x269B8, ["CombatMsg.ViewSpells"] = 0x269C2,
        ["Msg.SpellsWord"] = 0x269C2,
    }.Concat(Credits.Select((o, n) => KeyValuePair.Create($"{CreditKey}{n}", o))));

    /// <summary>Data segment addresses of the single messages.</summary>
    public static readonly IReadOnlyDictionary<string, int> Segment = new Dictionary<string, int>
    {
        ["Msg.HmenuButton"] = 0x0868, ["CombatMsg.DkkLeadershipKey"] = 0x0868, ["Msg.CoinCopper"] = 0x0C36, ["Msg.CoinSilver"] = 0x0C41,
        ["Msg.CoinElectrum"] = 0x0C4C, ["Msg.CoinGold"] = 0x0C57, ["Msg.CoinPlatinum"] = 0x0C62,
        ["Msg.CoinGems"] = 0x0C6D, ["Msg.CoinJewelry"] = 0x0C78, ["Msg.LoseIt"] = 0x0F1A, ["Msg.CombatOnly"] = 0x0F25,
        ["Msg.ThatItem"] = 0x0F44, ["Msg.CombatOnlyItem"] = 0x0F4F, ["Msg.UseIt"] = 0x0F6E,
        ["CombatMsg.Casts"] = 0x0F79, ["Msg.Casts"] = 0x0F79, ["CombatMsg.SpellAborted"] = 0x0F99,
        ["Msg.WillYouTake"] = 0x0FB9, ["CombatMsg.HowMuch"] = 0x0FCE, ["Msg.HowMuch"] = 0x0FCE,
        ["Msg.TradeHowMuch"] = 0x0FCE, ["Msg.FineCollection"] = 0x0FEF, ["Msg.GemValued"] = 0x100E,
        ["Msg.JewelValued"] = 0x102D, ["CombatMsg.SelectCoin"] = 0x104C, ["Msg.SelectCoin"] = 0x104C,
        ["Msg.TradeSelectCoin"] = 0x104C, ["Msg.TradeTo"] = 0x1061, ["Msg.WillYouTrade"] = 0x106C,
        ["Msg.NoGems"] = 0x1081, ["Msg.StopResting"] = 0x10A1, ["CombatMsg.ScribeWarning"] = 0x10B6,
        ["Msg.ScribeWarning"] = 0x10B6, ["CombatMsg.ItemsTitle"] = 0x10DF, ["CombatMsg.ItemsHeading"] = 0x10EA,
        ["CombatMsg.Your"] = 0x10FF, ["CombatMsg.GoneForever"] = 0x110A, ["CombatMsg.MustBeReadied"] = 0x111F,
        ["Msg.IllGiveYou"] = 0x1134, ["Msg.GoldPiecesForYour"] = 0x1149, ["Msg.IdentifyDeal"] = 0x1168,
        ["Msg.IsItADeal"] = 0x1168, ["Msg.Sold"] = 0x117D, ["Msg.MoneyToPool"] = 0x1188,
        ["Msg.SoldOverloaded"] = 0x1188, ["Msg.IdentifyOffer"] = 0x11B1, ["Msg.NothingNew"] = 0x11DA,
        ["Msg.LooksLike"] = 0x1203, ["CombatMsg.WillYouDrop"] = 0x1222, ["CombatMsg.SotsbWillYouDeposit"] = 0x1237,
        ["Msg.DkkNoTreasure"] = 0x18D3, ["Msg.DkkNoLostLevels"] = 0x1A91, ["Hall.QuitToDos"] = 0x124C,
        ["Msg.QuitToDos"] = 0x124C, ["Msg.QuitToDosDrop"] = 0x124C, ["PartyMsg.QuitToDos"] = 0x124C,
        ["PartyMsg.QuitUnsaved"] = 0x1261, ["PartyMsg.PickRace"] = 0x1280, ["PartyMsg.PickGender"] = 0x128B,
        ["PartyMsg.PickClass"] = 0x12A0, ["PartyMsg.PickAlignment"] = 0x12B6, ["PartyMsg.Reroll"] = 0x12CB,
        ["PartyMsg.CharacterName"] = 0x12E0, ["CombatMsg.ViewDrop"] = 0x130A, ["PartyMsg.Drop"] = 0x130A,
        ["PartyMsg.Forever"] = 0x1315, ["PartyMsg.AreYouSure"] = 0x1320, ["PartyMsg.BidsFarewell"] = 0x134A,
        ["PartyMsg.CantModify"] = 0x137E, ["PartyMsg.AddPrompt"] = 0x13A8, ["PartyMsg.IconNoColour"] = 0x13BD,
        ["PartyMsg.IconFrames"] = 0x13D2, ["PartyMsg.IconNew"] = 0x13E7, ["PartyMsg.IconOld"] = 0x13F2,
        ["PartyMsg.IconOk"] = 0x13FD, ["Hall.WillBecome"] = 0x1427, ["Hall.ALevel"] = 0x143C,
        ["Hall.AndALevel"] = 0x1451, ["Hall.WishToTrain"] = 0x1466, ["Hall.Congratulations"] = 0x1485,
        ["PartyMsg.KnightPetitions"] = 0x149A, ["PartyMsg.KnightSword"] = 0x14B9, ["PartyMsg.KnightRose"] = 0x14C4,
        ["PartyMsg.KnightOfThe"] = 0x14CF, ["PartyMsg.KnightNotQualified"] = 0x14F9,
        ["PartyMsg.KnightMayBecome"] = 0x150E, ["PartyMsg.AddRangers"] = 0x1523, ["Hall.NotConscious"] = 0x1542,
        ["Hall.WrongClass"] = 0x1561, ["PartyMsg.AddMark"] = 0x15D2, ["PartyMsg.Overwrite"] = 0x164E,
        ["PartyMsg.OverwriteEnd"] = 0x1659, ["PartyMsg.SaveCharacterEnd"] = 0x1659, ["PartyMsg.NewFileName"] = 0x1664,
        ["Msg.HasBeenSelected"] = 0x1679, ["Msg.MakesCamp"] = 0x16B7, ["Msg.NoAreaMapHere"] = 0x16CC,
        ["CombatMsg.AttackAlly"] = 0x16D7, ["CombatMsg.Range"] = 0x16EC, ["CombatMsg.AiMagicOn"] = 0x16F7,
        ["CombatMsg.MagicOn"] = 0x16F7, ["CombatMsg.AiMagicOff"] = 0x1702, ["CombatMsg.MagicOff"] = 0x1702,
        ["Msg.IdentifyNoMoney"] = 0x1743, ["Msg.ShopNoMoney"] = 0x1743, ["Msg.TempleNoMoney"] = 0x1743,
        ["Msg.ShopMoneyLeft"] = 0x1758, ["Msg.TempleMoneyLeft"] = 0x1758, ["Msg.ShopGoBack"] = 0x17A9,
        ["Msg.TempleGoBack"] = 0x17A9, ["Msg.PartyFled"] = 0x17FA, ["Msg.LostDuel"] = 0x180F, ["Msg.WonDuel"] = 0x182E,
        ["Msg.PartyWon"] = 0x184D, ["Msg.CokBankWithdrawal"] = 0x1862, ["Msg.CokBankFee"] = 0x188B,
        ["Msg.FoundTreasure"] = 0x18B4, ["Msg.DuelistReceives"] = 0x18FC, ["Msg.EachReceives"] = 0x191B,
        ["Msg.ExperiencePoints"] = 0x193A, ["Msg.TreasureLeft"] = 0x194F, ["Msg.ClaimTreasure"] = 0x1978,
        ["Msg.CureAnyway"] = 0x19C9, ["Msg.PayForCure"] = 0x19DE, ["CombatMsg.SpellEffectRemoved"] = 0x19F3,
        ["Msg.IsCured"] = 0x19F3, ["Msg.NotBlind"] = 0x19FE, ["Msg.NotDiseased"] = 0x1A13,
        ["Msg.CokCannotBeRaised"] = 0x1A28, ["Msg.NotDead"] = 0x1A3D, ["Msg.NotPoisoned"] = 0x1A52,
        ["Msg.NotCursed"] = 0x1A67, ["Msg.NotStoned"] = 0x1A7C, ["CombatMsg.CokWantsToKill"] = 0x1BF1,
        [Cotab.CotabTextCatalog.DebugWordKey] = 0x3B47, // copied to DS:DB8E at start-up; Alt-X tpov_0089:3efb
        ["EffectMsg.Coughs"] = 0x1C06, ["EffectMsg.Nausea"] = 0x1C1B, ["CombatMsg.LostSpell"] = 0x1C3A,
        ["CombatMsg.SpellLostSpell"] = 0x1C3A, ["EffectMsg.CotabLostSpell"] = 0x1C3A, ["CombatMsg.Takes"] = 0x1C4F,
        ["CombatMsg.TakesOnePoint"] = 0x1C6F, ["CombatMsg.FromFire"] = 0x1C8E, ["CombatMsg.FromCold"] = 0x1C99,
        ["CombatMsg.FromElectricity"] = 0x1CA4, ["CombatMsg.FromAcid"] = 0x1CB9, ["CombatMsg.FromMagic"] = 0x1CC4,
        ["CombatMsg.Poisoned"] = 0x1CCF, ["CombatMsg.IsKilled"] = 0x1CE4, ["CombatMsg.SpellIsKilled"] = 0x1CE4,
        ["CombatMsg.StatusPoisonKilled"] = 0x1CE4, ["CombatMsg.AndIsDying"] = 0x1CEF,
        ["CombatMsg.SpellAndIsDying"] = 0x1CEF, ["CombatMsg.GoesDown"] = 0x1D04, ["CombatMsg.SpellGoesDown"] = 0x1D04,
        ["CombatMsg.Unaffected"] = 0x1D0F, ["EffectMsg.CotabUnaffected"] = 0x1D0F,
        ["CombatMsg.SpellMagicDispelled"] = 0x1D24, ["EffectMsg.Affected"] = 0x1D24, ["EffectMsg.SlowPoison"] = 0x1D24,
        ["EffectMsg.Protected"] = 0x1D39, ["CombatMsg.HandlerAirClears"] = 0x1D4E, ["EffectMsg.CokStunned"] = 0x1D82,
        ["EffectMsg.CotabSnakes"] = 0x1D97, ["CombatMsg.HandlerSilenced"] = 0x1DB6, ["EffectMsg.Silenced"] = 0x1DB6,
        ["CombatMsg.StatusPoisonDeath"] = 0x1DCB, ["CombatMsg.HandlerGainsItem"] = 0x1DEA,
        ["CombatMsg.HandlerLostImage"] = 0x1DFF, ["CombatMsg.HandlerCoughing"] = 0x1E14,
        ["EffectMsg.CotabRunsAway"] = 0x1E5D, ["EffectMsg.CotabConfused"] = 0x1E72, ["EffectMsg.CotabBerserk"] = 0x1E87,
        ["EffectMsg.CotabGoesBerzerk"] = 0x1E87, ["EffectMsg.CotabEnraged"] = 0x1E9C,
        ["CombatMsg.HandlerAges"] = 0x1EA7, ["CombatMsg.HandlerAvoids"] = 0x1EB2, ["EffectMsg.CokReflects"] = 0x1F06,
        ["EffectMsg.CokTerrified"] = 0x1F1B, ["EffectMsg.HealedBy62"] = 0x1F30, ["EffectMsg.CokStench"] = 0x1F3B,
        ["EffectMsg.CokZapped"] = 0x1F65, ["EffectMsg.CotabZapped"] = 0x1F65, ["EffectMsg.CokDisrupted"] = 0x1F7A,
        ["EffectMsg.ColdResistant"] = 0x1FA4, ["EffectMsg.Charmed"] = 0x1FB9, ["EffectMsg.SnakeCharm"] = 0x1FB9,
        ["CombatMsg.SpellReduced"] = 0x1FE3, ["EffectMsg.Friendly"] = 0x1FF8, ["EffectMsg.Shielded"] = 0x200D,
        ["EffectMsg.Asleep"] = 0x2022, ["EffectMsg.Held"] = 0x2037, ["EffectMsg.FireResistant"] = 0x204C,
        ["EffectMsg.Invisible"] = 0x2061, ["EffectMsg.InvisibleItem"] = 0x2061, ["EffectMsg.Duplicated"] = 0x2076,
        ["CombatMsg.HandlerWeakened"] = 0x208B, ["EffectMsg.Weakened"] = 0x208B,
        ["CombatMsg.SpellBlindnessCured"] = 0x20A0, ["EffectMsg.Blind"] = 0x20B5,
        ["CombatMsg.HandlerParalyzed"] = 0x20CA, ["EffectMsg.CotabIsParalyzed"] = 0x20CA,
        ["EffectMsg.CotabParalyzed"] = 0x20CA, ["EffectMsg.Paralyzed"] = 0x20CA, ["EffectMsg.Praying"] = 0x20DF,
        ["CombatMsg.SpellCurseLifted"] = 0x20F4, ["CombatMsg.SpellItemUncursed"] = 0x2109,
        ["EffectMsg.Cursed"] = 0x2128, ["EffectMsg.Blinking"] = 0x213D, ["EffectMsg.Hasted"] = 0x2152,
        ["EffectMsg.DkkDispelled"] = 0x1E29, ["EffectMsg.DkkResistsDispel"] = 0x1E3E, // EffectHandlers.Dkk.cs
        ["EffectMsg.DkkDrained"] = 0x1EBD, ["EffectMsg.DkkDrainDies"] = 0x1ED2, ["EffectMsg.DkkDrainCollapses"] = 0x1EE7,
        ["EffectMsg.DkkSmoke"] = 0x1F50, ["EffectMsg.DkkGazes"] = 0x22CD, ["EffectMsg.DkkWordAcid"] = 0x22E3,
        ["EffectMsg.DkkWordDeath"] = 0x22EE,
        ["EffectMsg.Slowed"] = 0x217C, ["EffectMsg.CotabTeleports"] = 0x2259, ["EffectMsg.CotabClumsy"] = 0x2264,
        ["EffectMsg.CokBreathes"] = 0x22D8, ["EffectMsg.CokWordFire"] = 0x22F9, ["CombatMsg.CastsASpell"] = 0x2304,
        ["CombatMsg.TeammateDying"] = 0x2517, ["CombatMsg.NotWithThatWeapon"] = 0x2536, ["Msg.RestTime"] = 0x2555,
        ["Msg.PartyHealed"] = 0x2560, ["Msg.HasMemorised"] = 0x257F, ["Msg.HasScribed"] = 0x2594,
        ["Msg.Interrupted"] = 0x25A9, ["PartyMsg.SaveNoRoom"] = 0x2639, ["Msg.PressAnyKey"] = 0x2681,
        ["CombatMsg.BattleBegins"] = 0x2A07, ["Msg.PartyKilled"] = 0x2A1C, ["Msg.Overloaded"] = 0x2ACC,
        ["Msg.ShopOverloaded"] = 0x2ACC, ["Msg.TradeOverloaded"] = 0x2ACC, ["CombatMsg.ForcedToFlee"] = 0x2B53,
        ["CombatMsg.Surrenders"] = 0x2B68, ["Msg.MonstersRejoice"] = 0x2B9C, ["CombatMsg.PanelHitpoints"] = 0x2C2E,
        ["CombatMsg.PanelAc"] = 0x2C39, ["CombatMsg.PanelHelpless"] = 0x2C44, ["CombatMsg.FullyHealed"] = 0x2C98,
        ["CombatMsg.PartiallyHealed"] = 0x2CAD, ["CombatMsg.Guarding"] = 0x2CC2, ["CombatMsg.DkkBank"] = 0x2CCD, ["CombatMsg.Backstabs"] = 0x2D0D,
        ["CombatMsg.SlaysHelpless"] = 0x2D22, ["CombatMsg.Attacks"] = 0x2D37, ["CombatMsg.CruelBlow"] = 0x2D57,
        ["CombatMsg.Point"] = 0x2D6C, ["CombatMsg.Points"] = 0x2D77, ["CombatMsg.AndMisses"] = 0x2D8D,
        ["CombatMsg.GotAway"] = 0x2D98, ["CombatMsg.EscapeBlocked"] = 0x2DA3, ["CombatMsg.Sweeps"] = 0x2DB8,
        ["CombatMsg.TurnsUndead"] = 0x2DC3, ["CombatMsg.IsTurned"] = 0x2DD8, ["CombatMsg.IsDestroyed"] = 0x2DE3,
        ["CombatMsg.NothingHappens"] = 0x2DF8, ["Msg.CondCast"] = 0x2E41, ["Msg.CondMemorise"] = 0x2E56,
        ["Msg.NoSpellsMemorised"] = 0x2E80, ["Msg.ClericSpells"] = 0x2E9F, ["Msg.DruidSpells"] = 0x2EB4,
        ["Msg.CokSpecialSpells"] = 0x2EC9, ["Msg.MageSpells"] = 0x2EDE, ["Msg.CokBonusSpells"] = 0x2EF3,
        ["Msg.CannotMemorise"] = 0x2F08, ["Msg.NoCopyableScrolls"] = 0x2F27, ["Msg.AlreadyKnow"] = 0x2F46,
        ["Msg.AlreadyScribing"] = 0x2F65, ["Msg.CannotScribe"] = 0x2F8E, ["EffectMsg.CotabFlameType"] = 0x2FEE,
        ["Msg.AppraisePrompt"] = 0x3003, ["PartyMsg.ModifyPrompt"] = 0x302D, ["PartyMsg.LoadWhich"] = 0x3081,
        ["Msg.SaveWhich"] = 0x3096, ["Msg.ScribeThese"] = 0x30C0, ["Msg.ScribeTheseAgain"] = 0x30C0,
        ["Msg.PartyOrder"] = 0x30DF, ["Msg.GameSpeedIs"] = 0x30F4, ["CombatMsg.AimPrompt"] = 0x3109, ["CombatMsg.UseCursorKeys"] = 0x3114,
        ["CombatMsg.ViewItems"] = 0x315D, ["Msg.ItemsHeader"] = 0x315D, ["Msg.TakePrompt"] = 0x3168,
        ["CombatMsg.AiMoveLeft"] = 0x3173, ["CombatMsg.MoveLeft"] = 0x3173, ["Msg.CastOnWhom"] = 0x3192,
        ["CombatMsg.SpellLabel"] = 0x31B2, ["CombatMsg.YesNo"] = 0x31CB, ["EffectMsg.CotabAbortYesNo"] = 0x31CB,
        ["PartyMsg.PickSelect"] = 0x31D6, ["Pick.Select"] = 0x31D6, ["Msg.CastAction"] = 0x31E1,
        ["Msg.MemoriseAction"] = 0x31EC, ["Msg.ScribeAction"] = 0x3202, ["Hall.Learn"] = 0x320D,
        ["EffectMsg.CotabHotCold"] = 0x3218, ["Menu.Question"] = 0x2BED, ["PodExplore.JournalEntry"] = 0x2A79, ["Menu.SellKeep"] = 0x3238, ["Msg.RestMenu"] = 0x324D,
        // The spell unit tpov_00a3's own (lane E2; keys FightSpells.DkkE2.cs, DkkSpellTexts)
        ["EffectMsg.CotabDisintegrated"] = 0x21A6, ["EffectMsg.CotabRayStoned"] = 0x2204,
        ["EffectMsg.CotabEntangled"] = 0x222F, ["EffectMsg.CotabHighlighted"] = 0x2244, ["EffectMsg.CotabGazes"] = 0x22CD,
        ["EffectMsg.DkkIs"] = 0x4570, ["EffectMsg.DkkBlessed"] = 0x45B5, ["EffectMsg.DkkBarkskin"] = 0x4CAF, ["EffectMsg.DkkRegainsIntellect"] = 0x2167,
        ["EffectMsg.DkkNowEighteen"] = 0x226F, ["EffectMsg.DkkYounger"] = 0x2284, ["EffectMsg.DkkCoveredInFlame"] = 0x2299,
        ["EffectMsg.DkkDances"] = 0x22AE, ["EffectMsg.DkkWordAcid"] = 0x22E3, ["EffectMsg.DkkWordDeath"] = 0x22EE,
        ["Msg.SaveSlots"] = 0x33E0, ["CombatMsg.SpeedExit"] = 0x3448, ["CombatMsg.ViewExit"] = 0x3448,
        ["Msg.PicsExit"] = 0x3448, ["Menu.Shop"] = 0x34F8, ["Menu.LootTake"] = 0x354B, ["Menu.Temple"] = 0x3594,
        ["Msg.SpeedExit"] = 0x37F4, ["Msg.Saving"] = 0x433D,
    };

    /// <summary>START.EXE image offsets: <see cref="Segment"/> and the tables the program indexes: spell level headings
    /// DS:3770 + 11 x level (0 the knight's, <c>tpov_00a3:046f</c>), classes DS:08AD x 27, races DS:0A93 x 16, alignments
    /// DS:0B13 x 17, deities DS:0BAC x 12, robes DS:0C0C x 7, genders DS:0C28 x 7, coins DS:0C36 x 11, statuses
    /// DS:0C83 x 13.</summary>
    public static readonly IReadOnlyDictionary<string, int> Image = new Dictionary<string, int>(
        Segment.Select(kv => KeyValuePair.Create(kv.Key, DataSegmentImage + kv.Value))
            .Concat(Table(CotabTextCatalog.SpellLevelKey, 0, 10, 0x3770, 11))
            .Concat(Table(CotabTextCatalog.ClassKey, 0, 18, 0x08AD, 27))
            .Concat(Table(CotabTextCatalog.RaceKey, 0, 8, 0x0A93, 16))
            .Concat(Table(CotabTextCatalog.AlignmentKey, 0, 9, 0x0B13, 17))
            .Concat(Table(CokTextCatalog.DeityKey, 1, 7, 0x0BAC, 12))
            .Concat(Table(CokTextCatalog.RobeKey, 1, 3, 0x0C0C, 7))
            .Concat(Table(CotabTextCatalog.GenderKey, 0, 2, 0x0C28, 7))
            .Concat(Table(CotabTextCatalog.CoinKey, 0, 7, 0x0C36, 11))
            .Concat(Table(CotabTextCatalog.StatusKey, 0, 9, 0x0C83, 13)));

    private static IEnumerable<KeyValuePair<string, int>> Table(string key, int first, int count, int ds, int stride) =>
        Enumerable.Range(first, count).Select(i => KeyValuePair.Create($"{key}{i}", DataSegmentImage + ds + stride * i));

    private static ProgramTextCatalog? _dkk110;

    /// <summary>This catalogue as a <see cref="ProgramTextCatalog"/> (DKoK DOS v1.10).</summary>
    public static ProgramTextCatalog Dkk110 =>
        _dkk110 ??= new ProgramTextCatalog("dkk-1.10", DkkProgram.V110OverlaySize, Overlay, Image);
}

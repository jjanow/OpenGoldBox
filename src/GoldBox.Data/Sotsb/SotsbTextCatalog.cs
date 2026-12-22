using GoldBox.Data.Cotab;
using GoldBox.Data.Por;

namespace GoldBox.Data.Sotsb;

/// <summary>
/// Secret of the Silver Blades DOS v1.3's text catalogue: Curse's keys (<see cref="CotabTextCatalog"/>, PoR's plus
/// Curse's own) at SotSB's offsets. Built by <c>tools/scripts/sotsb_text_catalog.py</c>: a key takes the copy of Curse's
/// string (same bytes) that SotSB's code references (<c>mov di,imm / push cs / push di</c> in the copy's overlay unit);
/// "context" = several copies, the one with Curse's neighbouring string; the START.EXE tables are found through their
/// readers (<c>mov dx,size / mul dx / mov di,ax / add di,imm / push ds / push di</c>). Keys left out (other wording, not
/// found: docs/re/sotsb-program-tables.md section 1) are absent. Only offsets, no text.
/// </summary>
public static class SotsbTextCatalog
{
    /// <summary>Size of the v1.3 GAME.OVR (<c>TPOV</c>) the offsets belong to.</summary>
    public const int V13OverlaySize = 278528;

    /// <summary>The data segment's paragraph in the unpacked START.EXE image (DS:xxxx = image 0xDE20 + xxxx).</summary>
    public const int DataSegmentImage = 0xDE20;

    public static readonly IReadOnlyDictionary<string, int> Overlay = new Dictionary<string, int>
    {
        ["Msg.CureAnyway"] = 0x32D75,
        ["Msg.HowCanWeHelp"] = 0x64A1,
        ["Msg.TempleMoneyLeft"] = 0x670C,
        ["Msg.TempleGoBack"] = 0x6757,
        // the temple's entries (tpov_006c, CS strings; docs/re/sotsb-town.md section 5) and Buy's purchase line (tpov_0079)
        ["Msg.SotsbNotBlind"] = 0x5AFE,
        ["Msg.SotsbCanSee"] = 0x5B0B,
        ["Msg.SotsbNotDiseased"] = 0x5B91,
        ["Msg.SotsbHealed"] = 0x5C86,
        ["Msg.SotsbMustBeRaised"] = 0x5C90,
        ["Msg.SotsbStonemason"] = 0x5CA9,
        ["Msg.SotsbNotHere"] = 0x5CCC,
        ["Msg.SotsbNoNeed"] = 0x5CD8,
        ["Msg.SotsbFullyHealed"] = 0x5CEF,
        ["Msg.SotsbNotDead"] = 0x5F95,
        ["Msg.SotsbCannotBeRaised"] = 0x5FA5,
        ["Msg.SotsbResurrected"] = 0x5FB6,
        ["Msg.SotsbNoLongerPoisoned"] = 0x620A,
        ["Msg.SotsbNotPoisoned"] = 0x6220,
        ["Msg.SotsbCurseLifted"] = 0x6310,
        ["Msg.SotsbNotCursed"] = 0x6336,
        ["Msg.SotsbNotStoned"] = 0x6405,
        ["Msg.SotsbStoneCured"] = 0x6416,
        // the camp's Fix (tpov_00e1:2876–:28f0; docs/re/sotsb-town.md section 2)
        ["Msg.SotsbFixHealed"] = 0x1C8DB,
        ["Msg.SotsbFixFlesh"] = 0x1C8E5,
        ["Msg.SotsbFixDetoxified"] = 0x1C8FE,
        ["Msg.SotsbFixRaised"] = 0x1C90C,
        ["Msg.SotsbFixCurse"] = 0x1C92A,
        ["Msg.SotsbFixDisease"] = 0x1C941,
        ["Msg.SotsbFixSight"] = 0x1C955,
        ["Msg.SotsbBuys"] = 0x8952,
        ["Msg.SotsbBuysA"] = 0x8959,
        ["Msg.PartyWon"] = 0x740C,
        ["Msg.SotsbSheetStatus"] = 0x27161, // tpov_0100:0000, the character page
        ["Msg.SotsbSheetYears"] = 0x27169, // tpov_0100:0008, the character page
        ["Msg.SotsbSheetLevel"] = 0x27172, // tpov_0100:0011, the character page
        ["Msg.SotsbSheetExperience"] = 0x27178, // tpov_0100:0017, the character page
        ["Msg.SotsbSheetStr"] = 0x27184, // tpov_0100:0023, the character page
        ["Msg.SotsbSheetInt"] = 0x27189, // tpov_0100:0028, the character page
        ["Msg.SotsbSheetWis"] = 0x2718E, // tpov_0100:002d, the character page
        ["Msg.SotsbSheetDex"] = 0x27193, // tpov_0100:0032, the character page
        ["Msg.SotsbSheetCon"] = 0x27198, // tpov_0100:0037, the character page
        ["Msg.SotsbSheetCha"] = 0x2719D, // tpov_0100:003c, the character page
        ["Msg.SotsbSheetHitPoints"] = 0x278AC, // tpov_0100:074b, the character page
        ["Msg.SotsbSheetArmorClass"] = 0x278B8, // tpov_0100:0757, the character page
        ["Msg.SotsbSheetEncumbrance"] = 0x278C4, // tpov_0100:0763, the character page
        ["Msg.SotsbSheetThac0"] = 0x278D0, // tpov_0100:076f, the character page
        ["Msg.SotsbSheetMovement"] = 0x278D9, // tpov_0100:0778, the character page
        ["Msg.SotsbSheetDamage"] = 0x278E8, // tpov_0100:0787, the character page
        ["Msg.SotsbFoundNo"] = 0x744B, // tpov_0072:09d3 "no ", the summary's row 10
        ["Msg.PartyFled"] = 0x73F8,
        ["Msg.EachReceives"] = 0x741F,
        ["Msg.ExperiencePoints"] = 0x7438,
        ["Msg.PressEnter"] = 0x7F80,
        ["Msg.ItemsHeader"] = 0x765F, // context
        ["Msg.TakePrompt"] = 0x784E,
        ["Msg.TreasureLeft"] = 0x79D8,
        ["Msg.ClaimTreasure"] = 0x79F8,
        ["Msg.MonstersRejoice"] = 0x81E0,
        ["Msg.ShareContinue"] = 0x7F80,
        ["Msg.NpcHidesShare"] = 0x7F5D,
        ["Msg.NpcHis"] = 0x7F6F,
        ["Msg.NpcHer"] = 0x7F7B,
        ["Msg.NpcShareEnd"] = 0x7F73,
        ["EffectMsg.CotabSnakes"] = 0x10FB2,
        ["EffectMsg.CotabLostSpell"] = 0x12E7A, // 3 copies, the first
        ["EffectMsg.CotabRunsAway"] = 0x11A8A,
        ["EffectMsg.CotabConfused"] = 0x11A94,
        ["EffectMsg.CotabBerserk"] = 0x11AA0, // context
        ["EffectMsg.CotabEnraged"] = 0x11AAD,
        ["EffectMsg.CotabZapped"] = 0x144E5,
        ["EffectMsg.CotabDispelled"] = 0x11935,
        ["EffectMsg.CotabResistsDispelEvil"] = 0x11942,
        ["EffectMsg.CotabFlameType"] = 0x311DE,
        ["EffectMsg.CotabHotCold"] = 0x311EB,
        ["EffectMsg.CotabAbortSpell"] = 0x311FF,
        ["EffectMsg.CotabAbortYesNo"] = 0x3120D, // context
        ["EffectMsg.CotabTeleports"] = 0x3100B,
        ["EffectMsg.CotabDeadlyCloud"] = 0x3156A,
        ["EffectMsg.CotabGazes"] = 0x12404, // context
        ["EffectMsg.CotabReflects"] = 0x1240D,
        ["EffectMsg.CotabBitesFire"] = 0x12D51, // 2 copies, the first
        ["EffectMsg.CotabRayKilled"] = 0x12728, // 5 copies, the first
        ["EffectMsg.SotsbSwallowed"] = 0x128A6, // tpov_00a4:1bdb
        ["EffectMsg.SotsbBelches"] = 0x128C3, // tpov_00a4:1bf8
        ["EffectMsg.SotsbDigested"] = 0x128DB, // tpov_00a4:1c10
        ["Msg.PressAnyKey"] = 0x8216,
        ["Msg.PartyKilled"] = 0x3971,
        ["Msg.DamageContinue"] = 0x7F80,
        ["Msg.DamageDies"] = 0xB158,
        ["Msg.DamageHitFor"] = 0xB160,
        ["Msg.DamagePoints"] = 0xB16D,
        ["Msg.DamageHitContinue"] = 0x7F80,
        ["Msg.ShopOverloaded"] = 0x8838,
        ["Msg.ShopNoMoney"] = 0x8962,
        ["Msg.ShopMoneyLeft"] = 0x8C91,
        ["Msg.ShopGoBack"] = 0x8CE4,
        ["Msg.MakesCamp"] = 0x1D0FB,
        ["Msg.QuitToDos"] = 0x1D133,
        ["Msg.NoAreaMapHere"] = 0x19909,
        ["Msg.EncounterMenuParley"] = 0x30BF,
        ["Msg.EncounterMenuAdvance"] = 0x30DB,
        ["Msg.BothSidesWait"] = 0x30F8,
        ["Msg.MonstersFlee"] = 0x3109,
        ["Msg.ParleyAttitudes"] = 0x37F6,
        ["Msg.HmenuButton"] = 0x1D43,
        ["Msg.HmenuEnter"] = 0x1D67,
        ["Msg.NoMagicHere"] = 0x1A897,
        ["Msg.NoCondition"] = 0x1A8B7,
        ["Msg.CondCast"] = 0x1A8CE,
        ["Msg.CondMemorise"] = 0x1A8DE,
        ["Msg.CondScribe"] = 0x1A8EE,
        ["Msg.NoSpellsMemorised"] = 0x1AA1E,
        ["Msg.ClericSpells"] = 0x1AAEF,
        ["Msg.DruidSpells"] = 0x1AB02,
        ["Msg.MageSpells"] = 0x1AB15,
        ["Msg.NoCopyableScrolls"] = 0x1B095,
        ["Msg.AlreadyKnow"] = 0x1B0AD,
        ["Msg.CannotScribe"] = 0x1B0ED,
        ["Msg.PartyOrder"] = 0x1BAFD,
        ["Msg.HasBeenSelected"] = 0x1BB2B,
        ["Msg.QuitToDosDrop"] = 0x1BC4A,
        ["Msg.WillBeGone"] = 0x1BC58,
        ["Msg.DropFromParty"] = 0x1BC65,
        ["Msg.BidsFarewell"] = 0x1BC77,
        ["Msg.DumpedInDitch"] = 0x1BC89,
        ["Msg.SighOfRelief"] = 0x1BC9E,
        ["Msg.GameSpeedIs"] = 0x1BED6,
        ["Msg.SpeedRange"] = 0x1BEE4,
        ["Msg.Faster"] = 0x1BEFB,
        ["Msg.Slower"] = 0x1BF03,
        ["Msg.SpeedExit"] = 0x1BF0B, // context
        ["Msg.GameSpeedPrompt"] = 0x1BF11,
        ["Msg.PicsExit"] = 0xCC72, // 4 copies, the first
        ["Msg.RestTime"] = 0x2BC18,
        ["Msg.RestMenu"] = 0x2BD1C,
        ["Msg.PartyHealed"] = 0x2BE99,
        ["Msg.HasMemorised"] = 0x2BF60,
        ["Msg.HasScribed"] = 0x2C024,
        ["Msg.StopResting"] = 0x2C3C3,
        ["Msg.Interrupted"] = 0x2C3D2,
        ["Msg.SaveWhich"] = 0x26791,
        ["Msg.SaveSlots"] = 0x267A3,
        ["Msg.Saving"] = 0x26859,
        ["Msg.SpellsWord"] = 0x2ACB3, // context
        ["Msg.InMemory"] = 0x2AC5E,
        ["Msg.InSpellBook"] = 0x2AC68,
        ["Msg.OnScroll"] = 0x2AC74,
        ["Msg.SotsbInBundle"] = 0x2AC7E, // tpov_0100:3b5a kind 7 (a bundle's list)
        ["Msg.OnScrolls"] = 0x2AC88,
        ["Msg.ToBeMemorised"] = 0x2AC9D,
        ["Msg.ToBeScribed"] = 0x2ACA9,
        ["Msg.ChooseSpell"] = 0x2C821,
        ["Msg.CastAction"] = 0x2C7E6,
        ["Msg.MemoriseAction"] = 0x2C7EB,
        ["Msg.ScribeAction"] = 0x2C7F4,
        ["Msg.CastOnWhom"] = 0x2D88B,
        ["Msg.CombatOnly"] = 0x2D9C0,
        ["Msg.LoseIt"] = 0x2D9D6,
        ["Msg.ThatItem"] = 0x2D9E0,
        ["Msg.CombatOnlyItem"] = 0x2DA0A,
        ["Msg.UseIt"] = 0x2DA23,
        ["Msg.Casts"] = 0x2DA2C,
        ["Msg.Str"] = 0x27184,
        ["Msg.Int"] = 0x27189,
        ["Msg.Wis"] = 0x2718E,
        ["Msg.Dex"] = 0x27193,
        ["Msg.Con"] = 0x27198,
        ["Msg.Cha"] = 0x2719D,
        ["Msg.Level"] = 0x27172,
        ["Msg.Thac0Label"] = 0x278D0,
        ["Msg.MustBeUnreadied"] = 0x281AC,
        ["Msg.ScribeWarning"] = 0x281BE,
        ["Msg.OkayToLose"] = 0x281E4,
        ["Msg.IllGiveYou"] = 0x29C21,
        ["Msg.GoldPiecesForYour"] = 0x29C30,
        ["Msg.IsItADeal"] = 0x2A139,
        ["Msg.Sold"] = 0x29CCE,
        ["Msg.SoldOverloaded"] = 0x29D12,
        ["Msg.IdentifyDeal"] = 0x2A139,
        ["Msg.IdentifyNoMoney"] = 0x2A148,
        ["Msg.NothingNew"] = 0x2A159,
        ["Msg.LooksLike"] = 0x2A17F,
        ["Msg.TradeWithWhom"] = 0x28F9C,
        ["Msg.TradeOverloaded"] = 0x28FAD, // context
        ["Msg.TradeTo"] = 0x2A3AC,
        ["Msg.TradeSelectCoin"] = 0x2A3B8, // 3 copies, the first
        ["Msg.TradeHowMuch"] = 0x2A3D5, // 3 copies, the first
        ["Msg.WillYouTrade"] = 0x2A3DF,
        ["Msg.MoneyToPool"] = 0x33BD0,
        ["Msg.Overloaded"] = 0x28FAD, // 3 copies, the first
        ["Msg.CoinGems"] = 0x345C2,
        ["Msg.CoinGold"] = 0x345C8,
        ["Msg.CoinPlatinum"] = 0x345CE,
        ["Msg.CoinElectrum"] = 0x345D8,
        ["Msg.CoinSilver"] = 0x345E2,
        ["Msg.CoinCopper"] = 0x345EA,
        ["Msg.CoinJewelry"] = 0x345F2,
        ["Msg.SelectCoin"] = 0x2A3B8, // 3 copies, the first
        ["Msg.HowMuch"] = 0x2A3D5, // 3 copies, the first
        ["Msg.WillYouTake"] = 0x3474A, // the pool Take's question (the shop's and the loot's: Curse's order WillYouTake, then HowMuch); DOSBox-X s157
        ["Msg.NoGems"] = 0x352E1,
        ["Msg.OneGem"] = 0x352F4,
        ["Msg.Gems"] = 0x352F9,
        ["Msg.OneJewel"] = 0x352FF,
        ["Msg.Jewels"] = 0x35311,
        ["Msg.FineCollection"] = 0x35324,
        ["Msg.GemsItem"] = 0x35343,
        ["Msg.JewelryItem"] = 0x3534A,
        ["Msg.AppraisePrompt"] = 0x3535A,
        ["Msg.GemValued"] = 0x35366,
        ["Msg.YouCan"] = 0x35390,
        ["Msg.JewelValued"] = 0x3539B,
        ["CombatMsg.Blocked"] = 0xC570,
        ["CombatMsg.MenuMove"] = 0xC0E5,
        ["CombatMsg.MenuViewAim"] = 0xC0EB,
        ["CombatMsg.MenuUse"] = 0xC0F5,
        ["CombatMsg.MenuCast"] = 0xC0FA,
        ["CombatMsg.MenuQuickDone"] = 0xC100,
        ["CombatMsg.MagicOn"] = 0xBDCB, // 2 copies, the first
        ["CombatMsg.MagicOff"] = 0xBDD4, // 2 copies, the first
        ["CombatMsg.DoesNotWork"] = 0xBDDE,
        ["CombatMsg.GodsIntervene"] = 0x18D03,
        ["CombatMsg.TeammateDying"] = 0xC324,
        ["CombatMsg.ContinueBattle"] = 0xC33B,
        ["CombatMsg.MoveLeft"] = 0xD834, // context
        ["CombatMsg.Flee"] = 0xC56A,
        ["CombatMsg.NotWithThatWeapon"] = 0xC8EB,
        ["CombatMsg.DoneGuard"] = 0xC9B8,
        ["CombatMsg.DoneDelayQuit"] = 0xC9BF,
        ["CombatMsg.DoneBandage"] = 0xC9CB,
        ["CombatMsg.DoneSpeedExit"] = 0xC9D4,
        ["CombatMsg.IsBandaged"] = 0x3B710,
        ["CombatMsg.GameSpeed"] = 0xCC50,
        ["CombatMsg.Slower"] = 0xCC62,
        ["CombatMsg.Faster"] = 0xCC6A,
        ["CombatMsg.SpeedExit"] = 0xCC72, // context
        ["CombatMsg.Backstabs"] = 0x150F8,
        ["CombatMsg.SlaysHelpless"] = 0x15104,
        ["CombatMsg.Attacks"] = 0x15113,
        ["CombatMsg.FromBehind"] = 0x1511B,
        ["CombatMsg.HittingFor"] = 0x1513E,
        ["CombatMsg.Point"] = 0x1514B,
        ["CombatMsg.Points"] = 0x15153,
        ["CombatMsg.OfDamage"] = 0x1515C,
        ["CombatMsg.AndMisses"] = 0x15166,
        ["CombatMsg.LostSpell"] = 0x15171, // context
        ["CombatMsg.GoesDown"] = 0x1517E,
        ["CombatMsg.AndIsDying"] = 0x15188,
        ["CombatMsg.IsKilled"] = 0x12728, // 5 copies, the first
        ["CombatMsg.GotAway"] = 0x15C0A,
        ["CombatMsg.EscapeBlocked"] = 0x15C13,
        ["CombatMsg.Sweeps"] = 0x15E29,
        ["CombatMsg.CampOnlySpell"] = 0x17423,
        ["CombatMsg.BeginsCasting"] = 0x17433,
        ["CombatMsg.AttackAlly"] = 0x17A4F,
        ["CombatMsg.Range"] = 0x17B38, // 2 copies, the first
        ["CombatMsg.Target"] = 0x17B44,
        ["CombatMsg.AimNextPrevManual"] = 0x17B4C,
        ["CombatMsg.AimCenterExit"] = 0x17B5E,
        ["CombatMsg.AimPrompt"] = 0x17B6A,
        ["CombatMsg.UseCursorKeys"] = 0x17F04,
        ["CombatMsg.Casts"] = 0x2DA2C,
        ["CombatMsg.CastsASpell"] = 0x32C5E,
        ["CombatMsg.SpellLabel"] = 0x32C6C,
        ["CombatMsg.YesNo"] = 0x3120D, // 2 copies, the first
        ["CombatMsg.AlreadyTargeted"] = 0x16E5E, // tpov_00c9 CS:1F74, the pick's "another" line
        ["CombatMsg.SotsbCannotTargetSelf"] = 0x16E74, // tpov_00c9 CS:1F8A, the pick's caster line (s173)
        ["CombatMsg.AbortSpell"] = 0x2DA32,
        ["CombatMsg.SpellAborted"] = 0x2DA40,
        ["CombatMsg.ViewItems"] = 0x27E1A,
        ["CombatMsg.ViewSpells"] = 0x27E21, // context
        ["CombatMsg.ViewTrade"] = 0x27E29,
        ["CombatMsg.ViewDrop"] = 0x27E39, // context
        ["CombatMsg.ViewHeal"] = 0x27E3F,
        ["CombatMsg.ViewCure"] = 0x27E45,
        ["CombatMsg.ViewHealWhom"] = 0x2AEF8,
        ["CombatMsg.ViewHealed"] = 0x2AF04,
        ["CombatMsg.ViewHealUnaffected"] = 0x2AF12,
        ["CombatMsg.ViewCureWhom"] = 0x2B004,
        ["CombatMsg.ViewNotDiseased"] = 0x2B010,
        ["CombatMsg.ViewCureAnyway"] = 0x2B020,
        ["CombatMsg.ViewCured"] = 0x2B02E,
        ["CombatMsg.SotsbViewCuresHealthy"] = 0x2B038, // tpov_0100:3ed7, the paladin's name + it (no disease)
        ["CombatMsg.SotsbViewDeposit"] = 0x27E30, // tpov_0100:0d0f's money word in mode 8
        ["CombatMsg.SotsbItemsDeposit"] = 0x28445, // tpov_0100:136a's Drop word in mode 8
        ["CombatMsg.SotsbLeftInVault"] = 0x28492, // tpov_0100:136a's item drop in mode 8 (CS:1331)
        ["CombatMsg.SotsbWillYouDeposit"] = 0x2A754, // tpov_0100:35f3, the money drop's question in mode 8
        ["CombatMsg.SotsbMoveDone"] = 0xC564, // tpov_0089:1179, Move's menu word
        ["CombatMsg.ViewExit"] = 0x27E4B, // context
        ["CombatMsg.ItemsReady"] = 0x28433,
        ["CombatMsg.ItemsUse"] = 0x28439,
        ["CombatMsg.ItemsTrade"] = 0x2843E,
        ["CombatMsg.ItemsDrop"] = 0x2844E,
        ["CombatMsg.ItemsHalve"] = 0x28454,
        ["CombatMsg.ItemsJoin"] = 0x2845B,
        ["CombatMsg.ItemsSell"] = 0x28461,
        ["CombatMsg.ItemsId"] = 0x28467,
        ["CombatMsg.ItemsTitle"] = 0x2846B,
        ["CombatMsg.ItemsHeading"] = 0x28471,
        ["CombatMsg.MustBeReadied"] = 0x2847C,
        ["CombatMsg.Your"] = 0x2848C, // context
        ["CombatMsg.GoneForever"] = 0x284AC,
        ["CombatMsg.DropIt"] = 0x284C1,
        ["CombatMsg.MustBeUnreadied"] = 0x281AC,
        ["CombatMsg.ScribeWarning"] = 0x281BE,
        ["CombatMsg.OkayToLose"] = 0x281E4,
        ["CombatMsg.WrongClass"] = 0x28D40,
        ["CombatMsg.AlreadyUsing"] = 0x28D4C,
        ["CombatMsg.HandsFull"] = 0x28D5B,
        ["CombatMsg.CannotHalve"] = 0x29078,
        ["CombatMsg.UsesAnItem"] = 0x298FE,
        ["CombatMsg.SotsbScrollOops"] = 0x29911, // tpov_0100:27b0, the item use's failed scroll read
        ["CombatMsg.ItemLabel"] = 0x2990B,
        ["CombatMsg.SelectCoin"] = 0x2A3B8, // 3 copies, the first
        ["CombatMsg.HowMuch"] = 0x2A3D5, // 3 copies, the first
        ["CombatMsg.WillYouDrop"] = 0x2A767,
        ["CombatMsg.FleesInPanic"] = 0xCF82,
        ["CombatMsg.AiMagicOn"] = 0xBDCB, // 2 copies, the first
        ["CombatMsg.AiMagicOff"] = 0xBDD4, // 2 copies, the first
        ["CombatMsg.ForcedToFlee"] = 0xE211,
        ["CombatMsg.Surrenders"] = 0xE223,
        ["CombatMsg.CruelBlow"] = 0x1512A,
        ["CombatMsg.AiMoveLeft"] = 0xD834, // context
        ["CombatMsg.Takes"] = 0x37AAF,
        ["CombatMsg.PointsOfDamage"] = 0x37AB6,
        ["CombatMsg.TakesOnePoint"] = 0x37AC9,
        ["CombatMsg.FromFire"] = 0x37AE2,
        ["CombatMsg.FromCold"] = 0x37AEC,
        ["CombatMsg.FromElectricity"] = 0x37AF6,
        ["CombatMsg.FromAcid"] = 0x37B07,
        ["CombatMsg.FromMagic"] = 0x37B11,
        ["CombatMsg.SpellLostSpell"] = 0x37B1C, // context
        ["CombatMsg.SpellGoesDown"] = 0x37B29,
        ["CombatMsg.SpellAndIsDying"] = 0x37B33,
        ["CombatMsg.SpellIsKilled"] = 0x12728, // 5 copies, the first
        ["CombatMsg.Unaffected"] = 0x37EA2,
        ["CombatMsg.HandlerGazes"] = 0x12404, // context
        ["CombatMsg.HandlerGazeReflected"] = 0x1240D,
        ["CombatMsg.BattleBegins"] = 0x10016,
        ["CombatMsg.StatusPoisonDeath"] = 0x11434,
        ["CombatMsg.Poisoned"] = 0x36A24,
        ["CombatMsg.StatusPoisonKilled"] = 0x36A30, // context
        ["CombatMsg.HandlerAirClears"] = 0x11D46, // 2 copies, the first
        ["CombatMsg.HandlerLostImage"] = 0x11740,
        ["CombatMsg.HandlerCoughing"] = 0x1184E,
        ["CombatMsg.HandlerAges"] = 0x11CC8,
        ["CombatMsg.HandlerAvoids"] = 0x11FC9,
        ["CombatMsg.SpellReduced"] = 0x2E930,
        ["CombatMsg.SpellCloudFormed"] = 0x2EFF8,
        ["CombatMsg.SpellBlindnessCured"] = 0x2F808,
        ["CombatMsg.SpellItemUncursed"] = 0x2FDA0,
        ["EffectMsg.Knock"] = 0x2EF28,
        ["EffectMsg.BestowCurse"] = 0x2FEBB,
        ["EffectMsg.Coughs"] = 0x369F8,
        ["EffectMsg.Nausea"] = 0x36A08,
        ["PartyMsg.QuitToDos"] = 0x1D6EE,
        ["PartyMsg.PickRace"] = 0x1DCDC,
        ["PartyMsg.SaveNoRoom"] = 0x267E3, // context
        ["PartyMsg.PickSelect"] = 0x1DCEA, // context
        ["PartyMsg.PickGender"] = 0x1DCF1,
        ["PartyMsg.PickClass"] = 0x1DCFD,
        ["PartyMsg.PickAlignment"] = 0x1DD08,
        ["PartyMsg.CharacterName"] = 0x1DD48,
        ["PartyMsg.Drop"] = 0x1F8F2, // context
        ["PartyMsg.Forever"] = 0x1F8F8,
        ["PartyMsg.AreYouSure"] = 0x1F903,
        ["PartyMsg.YouDump"] = 0x1F912,
        ["PartyMsg.OutBack"] = 0x1F91C,
        ["PartyMsg.BidsFarewell"] = 0x1F927,
        ["PartyMsg.SighOfRelief"] = 0x1F93B,
        ["PartyMsg.CantModify"] = 0x1FB9B,
        ["PartyMsg.ModifyPrompt"] = 0x1FBCF,
        ["PartyMsg.AddPrompt"] = 0x20A03,
        ["PartyMsg.IconOld"] = 0x21326,
        ["PartyMsg.IconFrames"] = 0x2132A,
        ["PartyMsg.IconNew"] = 0x21339,
        ["PartyMsg.IconSmall"] = 0x2133D,
        ["PartyMsg.IconLarge"] = 0x21343,
        ["PartyMsg.IconHair"] = 0x2135C,
        ["PartyMsg.IconFace"] = 0x21361,
        ["PartyMsg.IconOk"] = 0x21386,
        ["PartyMsg.IconNoColour"] = 0x2134A,
        ["PartyMsg.LoadWhich"] = 0x2609A,
        ["PartyMsg.AddFrom"] = 0x209E0,
        ["PartyMsg.AddWord"] = 0x20A15,
        ["PartyMsg.AddMark"] = 0x20A1A,
        ["PartyMsg.AddSavedGame"] = 0x238F2,
        ["PartyMsg.AddPaladinEvil"] = 0x20A1D,
        ["PartyMsg.AddRangers"] = 0x20A41,
        ["PartyMsg.AddNoEvil"] = 0x20A5B,
        ["PartyMsg.Overwrite"] = 0x24665,
        ["PartyMsg.OverwriteEnd"] = 0x24670, // context
        ["PartyMsg.NewFileName"] = 0x24673,
        ["PartyMsg.Reroll"] = 0x1DD39,
        ["PartyMsg.SaveCharacter"] = 0x1DD59,
        ["PartyMsg.SaveCharacterEnd"] = 0x1DD5F, // context
        ["CotabIntro.21"] = 0x247,
        ["CotabIntro.24"] = 0x264,
        ["CotabIntro.28"] = 0x2DD,
        ["PartyMsg.FreeTrainingOn"] = 0x1D71A,
        ["PartyMsg.FreeTrainingOff"] = 0x1D72B,
        ["PartyMsg.ChangeHeading"] = 0x3CD66,
        ["PartyMsg.ChangeNotQualified"] = 0x3CD54,
        ["PartyMsg.ChangeSelect"] = 0x3CD76, // context
        ["PartyMsg.ChangeIsNow"] = 0x3CD7D,
        ["PartyMsg.ChangeIsNowEnd"] = 0x3CD92, // context
        ["Hall.QuitToDos"] = 0x1D6EE,
        // SotSB's own (s156): the start menu tpov_00ef:01a1 (prompt, word, the second quit question), Add's sources
        // (tpov_00ef:3455), the character gate tpov_0100:40c8 (prompt and words, tpov_0100 CS:408C / 409C)
        ["PartyMsg.SotsbChooseFunction"] = 0x1D6B3,
        ["PartyMsg.SotsbMenuSelect"] = 0x1D6C6,
        ["PartyMsg.SotsbQuitUnsaved"] = 0x1D6FB,
        ["PartyMsg.SotsbAddSources"] = 0x209F1,
        ["PartyMsg.SotsbPickCharacter"] = 0x2B1ED,
        ["PartyMsg.SotsbPickWords"] = 0x2B1FD,
        ["PartyMsg.SotsbModifyWords"] = 0x1FBD8, // Modify tpov_00ef:2653's menu words (CS:263C)
        ["PartyMsg.SotsbCredit0"] = 0x16D, // tpov_0047:009b, the title's credits page
        ["PartyMsg.SotsbCredit1"] = 0x189, // tpov_0047:00b7, the title's credits page
        ["PartyMsg.SotsbCredit2"] = 0x1A7, // tpov_0047:00d5, the title's credits page
        ["PartyMsg.SotsbCredit3"] = 0x1B3, // tpov_0047:00e1, the title's credits page
        ["PartyMsg.SotsbCredit4"] = 0x1C3, // tpov_0047:00f1, the title's credits page
        ["PartyMsg.SotsbCredit5"] = 0x1E4, // tpov_0047:0112, the title's credits page
        ["PartyMsg.SotsbCredit6"] = 0x206, // tpov_0047:0134, the title's credits page
        ["PartyMsg.SotsbCredit7"] = 0x227, // tpov_0047:0155, the title's credits page
        ["PartyMsg.SotsbCredit8"] = 0x247, // tpov_0047:0175, the title's credits page
        ["PartyMsg.SotsbCredit9"] = 0x252, // tpov_0047:0180, the title's credits page
        ["PartyMsg.SotsbCredit10"] = 0x264, // tpov_0047:0192, the title's credits page
        ["PartyMsg.SotsbCredit11"] = 0x26E, // tpov_0047:019c, the title's credits page
        ["PartyMsg.SotsbCredit12"] = 0x28F, // tpov_0047:01bd, the title's credits page
        ["PartyMsg.SotsbCredit13"] = 0x2B1, // tpov_0047:01df, the title's credits page
        ["PartyMsg.SotsbCredit14"] = 0x2CE, // tpov_0047:01fc, the title's credits page
        ["PartyMsg.SotsbCredit15"] = 0x2DD, // tpov_0047:020b, the title's credits page
        ["PartyMsg.SotsbCredit16"] = 0x2E8, // tpov_0047:0216, the title's credits page
        ["PartyMsg.SotsbCredit17"] = 0x2F7, // tpov_0047:0225, the title's credits page
        ["PartyMsg.SotsbCredit18"] = 0x305, // tpov_0047:0233, the title's credits page
        ["PartyMsg.SotsbCredit19"] = 0x30F, // tpov_0047:023d, the title's credits page
        ["PartyMsg.SotsbCredit20"] = 0x328, // tpov_0047:0256, the title's credits page
        ["PartyMsg.SotsbCredit21"] = 0x34B, // tpov_0047:0279, the title's credits page
        ["Hall.NotConscious"] = 0x21F82,
        ["Hall.WrongClass"] = 0x21FA1,
        ["Hall.NotEnoughXp"] = 0x21FC0,
        ["Hall.WillBecome"] = 0x21FD6,
        ["Hall.ALevel"] = 0x21FE4,
        ["Hall.AndALevel"] = 0x21FF3,
        ["Hall.WishToTrain"] = 0x22000,
        ["Hall.Congratulations"] = 0x22017,
        ["Hall.Learn"] = 0x2C7FB,
        ["Hall.ToChooseFrom"] = 0x2AC93,
        ["Menu.Shop"] = 0x8C45,
        ["Menu.ShopNoMoney"] = 0x8C6C,
        ["Menu.Temple"] = 0x66BD,
        ["Menu.TempleNoMoney"] = 0x66E5,
        ["Menu.LootTake"] = 0x7855,
        ["Menu.Loot"] = 0x7989,
        ["Menu.LootDetect"] = 0x799E,
        ["Menu.LootMoney"] = 0x79AB,
        ["Menu.LootItems"] = 0x79C0,
        ["Menu.SellKeep"] = 0x35386,
        ["CombatMsg.PanelHitpoints"] = 0x38DBE,
        ["CombatMsg.PanelAc"] = 0x38DC8,
        ["CombatMsg.PanelHelpless"] = 0x38DCB,
        ["CombatMsg.Guarding"] = 0x3AF83,
        ["CombatMsg.FullyHealed"] = 0x3ABA2, // context
        ["CombatMsg.PartiallyHealed"] = 0x3ABB2,
        ["Pick.Select"] = 0x3B7EC, // context
        ["Pick.Exit"] = 0x7998, // 6 copies, the first
        // the effect handlers' own strings (tpov_00a4, CS strings, read s156: EffectHandlers.SotsbEffectTexts)
        ["EffectMsg.SotsbTurnedToStone"] = 0x1241A, // tpov_00a4:174f (and :1b66)
        ["EffectMsg.SotsbBlastGoesOff"] = 0x13D5C, // tpov_00a4:3091 (handler 0x64)
        // Delayed Blast Fireball tpov_0113:5d90: the delay prompt (tpov_013c:02cc) and the bead's line
        ["EffectMsg.SotsbBlastDelay"] = 0x3239A, // tpov_0113:5d4f
        ["EffectMsg.SotsbBlastSet"] = 0x323BC, // tpov_0113:5d71
        // the monsters' breath tpov_0113:61ae: "breathes " + the word
        ["EffectMsg.SotsbBreathes"] = 0x327EF, // tpov_0113:61a4
        ["EffectMsg.SotsbCold"] = 0x327E5, // tpov_0113:619a
        ["EffectMsg.SotsbFire"] = 0x327EA, // tpov_0113:619f
        // the spell routines' own CS strings (s173, sotsb13): the resolution texts (call :1046) of 21, 30 / 50, 31, 44, 61
        ["EffectMsg.SotsbFalls"] = 0x2EB0C, // tpov_0113:24c1 (21: + DS:2A05)
        ["EffectMsg.SotsbInvisibleWord"] = 0x2EEE5, // tpov_0113:289a (30, 50: DS:1B4D + it)
        ["EffectMsg.SotsbKnockKnock"] = 0x2EF28, // tpov_0113:28dd (31)
        ["EffectMsg.SotsbHasBeenCursed"] = 0x2FEBB, // tpov_0113:3870 (44)
        ["EffectMsg.SotsbParalyzedWord"] = 0x30752, // tpov_0113:4107 (61: DS:1B4D + it)
        ["EffectMsg.SotsbProtectedWord"] = 0x311F4, // tpov_0113:4ba9 (85 Fire Shield: DS:1B4D + it)
        // ... and their tpov_0151:173f / :270f messages
        ["EffectMsg.SotsbReduced"] = 0x2E930, // tpov_0113:22e5 (13)
        ["EffectMsg.SotsbCured"] = 0x2F671, // tpov_0113:3026 (36, 90: DS:1B4D + it)
        ["EffectMsg.SotsbNoLongerBlind"] = 0x2F677, // tpov_0113:302c (36, 90: DS:1B4D + it)
        ["EffectMsg.SotsbRegainsIntellect"] = 0x2F687, // tpov_0113:303c (36, 90)
        ["EffectMsg.SotsbUncursed"] = 0x2FD96, // tpov_0113:374b (43, 89: DS:1B4D + it)
        ["EffectMsg.SotsbItemUncursed"] = 0x2FDA0, // tpov_0113:3755 (43, 89)
        ["EffectMsg.SotsbNow18"] = 0x307EF, // tpov_0113:41a4 (63)
        ["EffectMsg.SotsbYounger"] = 0x30803, // tpov_0113:41b8 (63)
        ["EffectMsg.SotsbUnpoisoned"] = 0x30914, // tpov_0113:42c9 (67: DS:1B4D + it)
        ["EffectMsg.SotsbRaised"] = 0x30CAD, // tpov_0113:4662 (75: DS:1B4D + it)
        ["EffectMsg.SotsbSticksToSnakes"] = 0x30A9D, // tpov_0113:4452 (70)
        ["EffectMsg.SotsbNoLongerStatue"] = 0x32100, // tpov_0113:5ab5 (113: DS:1B4D + it)
        ["EffectMsg.SotsbUnaffectedWord"] = 0x3091F, // tpov_0113:42d4 (67 without poison: DS:1B4D + it)
        ["EffectMsg.SotsbSmashesFlat"] = 0x30AB7, // tpov_0113:446c (70, a big target)
        // ADD EP's message (tpov_0050:37f4, s173)
        ["EffectMsg.SotsbXpParty"] = 0x43AF, // tpov_0050:37a4
        ["EffectMsg.SotsbXpMember"] = 0x43DB, // tpov_0050:37d0 (+ the name)
        ["EffectMsg.SotsbXpMemberEnd"] = 0x43EC, // tpov_0050:37e1
        // the camp Display tpov_00e1:158d's none line (its own wording; s173)
        ["Msg.SotsbNoMagicalEffects"] = 0x1B5DB, // tpov_00e1:1576
        ["EffectMsg.SotsbParalyzedByPoison"] = 0x10CCB, // tpov_00a4:0000
        ["EffectMsg.SotsbTerrified"] = 0x136F4, // tpov_00a4:2a29
        ["EffectMsg.SotsbStaresBlankly"] = 0x12FA0, // tpov_00a4:22d5
        ["EffectMsg.SotsbSpits"] = 0x1356D, // tpov_00a4:28a2
        ["EffectMsg.SotsbSpitsAndMisses"] = 0x13576, // tpov_00a4:28ab
        ["EffectMsg.SotsbWeakened"] = 0x12121, // tpov_00a4:1456
        ["EffectMsg.SotsbMadeStupid"] = 0x12E6B, // tpov_00a4:21a0
        ["EffectMsg.SotsbAnItem"] = 0x114CD, // tpov_00a4:0802
        // the ageing test at a fight's end tpov_0089:0387 (CS strings; Core SotsbAging)
        ["Msg.SotsbAgeWarning"] = 0xB60A, // tpov_0089:021f
        ["Msg.SotsbAgeStrain"] = 0xB61E, // :0233
        ["Msg.SotsbAgeStrainEnd"] = 0xB652, // :0267
        ["Msg.SotsbAgeHe"] = 0xB656, // :026b
        ["Msg.SotsbAgeShe"] = 0xB659, // :026e
        ["Msg.SotsbAgeCrumples"] = 0xB65D, // :0272
        ["Msg.SotsbAgeDies"] = 0xB698, // :02ad
        ["Msg.SotsbAgeNoWitness"] = 0xB6A6, // :02bb
        ["Msg.SotsbAgeWeeps"] = 0xB6E4, // :02f9
        ["Msg.SotsbAgeGrief"] = 0xB716, // :032b
        ["Msg.SotsbAgeBody"] = 0xB75B, // :0370
    };

    /// <summary>
    /// START.EXE strings (image offsets): the start menu (string[40]s at DS:06C0 + 42·i, thirteen entries: Curse's twelve
    /// keys by their text, entry 11 SotSB's own <see cref="MenuInputKey"/>); the name tables Create and the character
    /// page index with the record byte: races DS:0D71 + 9·code (string[8], codes 0..7 in SotSB's own order: the reader
    /// at OVR 0x272D4 indexes it with record +0x6B), classes DS:0B8B + 27·code, genders DS:0E52 + 7·g, alignments
    /// DS:0DB9 + 17·a, status DS:0EAD + 13·s, coins DS:0E60 + 11·k; the temple's heal names DS:0123 + 41·k (k = 1..10);
    /// the icon editor's menu lines DS:08B9 + 41·state; the spell lists' heading parts (<see cref="SpellOrdinalKey"/>,
    /// <see cref="SpellLevelWordKey"/>); the main program's title screen (<see cref="TitleLineKey"/>) and the open's message.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, int> Image = new Dictionary<string, int>
    {
        ["PartyMsg.Race0"] = 0xEB91, // DS:0D71, reader DS:0D71+9*i, 1 of 8 reworded
        ["PartyMsg.Race1"] = 0xEB9A, // DS:0D7A, reader DS:0D71+9*i, 1 of 8 reworded
        ["PartyMsg.Race2"] = 0xEBA3, // DS:0D83, reader DS:0D71+9*i, 1 of 8 reworded
        ["PartyMsg.Race3"] = 0xEBAC, // DS:0D8C, reader DS:0D71+9*i, 1 of 8 reworded
        ["PartyMsg.Race4"] = 0xEBB5, // DS:0D95, reader DS:0D71+9*i, 1 of 8 reworded
        ["PartyMsg.Race5"] = 0xEBBE, // DS:0D9E, reader DS:0D71+9*i, 1 of 8 reworded
        ["PartyMsg.Race6"] = 0xEBC7, // DS:0DA7, reader DS:0D71+9*i, 1 of 8 reworded
        ["PartyMsg.Race7"] = 0xEBD0, // DS:0DB0, reader DS:0D71+9*i, 1 of 8 reworded
        ["PartyMsg.Class0"] = 0xE9AB, // DS:0B8B, reader DS:0B8B+27*i, 1 of 18 reworded
        ["PartyMsg.Class1"] = 0xE9C6, // DS:0BA6, reader DS:0B8B+27*i, 1 of 18 reworded
        ["PartyMsg.Class2"] = 0xE9E1, // DS:0BC1, reader DS:0B8B+27*i, 1 of 18 reworded
        ["PartyMsg.Class3"] = 0xE9FC, // DS:0BDC, reader DS:0B8B+27*i, 1 of 18 reworded
        ["PartyMsg.Class4"] = 0xEA17, // DS:0BF7, reader DS:0B8B+27*i, 1 of 18 reworded
        ["PartyMsg.Class5"] = 0xEA32, // DS:0C12, reader DS:0B8B+27*i, 1 of 18 reworded
        ["PartyMsg.Class6"] = 0xEA4D, // DS:0C2D, reader DS:0B8B+27*i, 1 of 18 reworded
        ["PartyMsg.Class7"] = 0xEA68, // DS:0C48, reader DS:0B8B+27*i, 1 of 18 reworded
        ["PartyMsg.Class8"] = 0xEA83, // DS:0C63, reader DS:0B8B+27*i, 1 of 18 reworded
        ["PartyMsg.Class9"] = 0xEA9E, // DS:0C7E, reader DS:0B8B+27*i, 1 of 18 reworded
        ["PartyMsg.Class10"] = 0xEAB9, // DS:0C99, reader DS:0B8B+27*i, 1 of 18 reworded
        ["PartyMsg.Class11"] = 0xEAD4, // DS:0CB4, reader DS:0B8B+27*i, 1 of 18 reworded
        ["PartyMsg.Class12"] = 0xEAEF, // DS:0CCF, reader DS:0B8B+27*i, 1 of 18 reworded
        ["PartyMsg.Class13"] = 0xEB0A, // DS:0CEA, reader DS:0B8B+27*i, 1 of 18 reworded
        ["PartyMsg.Class14"] = 0xEB25, // DS:0D05, reader DS:0B8B+27*i, 1 of 18 reworded
        ["PartyMsg.Class15"] = 0xEB40, // DS:0D20, reader DS:0B8B+27*i, 1 of 18 reworded
        ["PartyMsg.Class16"] = 0xEB5B, // DS:0D3B, reader DS:0B8B+27*i, 1 of 18 reworded
        ["PartyMsg.Class17"] = 0xEB76, // DS:0D56, reader DS:0B8B+27*i, 1 of 18 reworded
        ["PartyMsg.Gender0"] = 0xEC72, // DS:0E52, reader DS:0E52+7*i
        ["PartyMsg.Gender1"] = 0xEC79, // DS:0E59, reader DS:0E52+7*i
        ["PartyMsg.Alignment0"] = 0xEBD9, // DS:0DB9, reader DS:0DB9+17*i
        ["PartyMsg.Alignment1"] = 0xEBEA, // DS:0DCA, reader DS:0DB9+17*i
        ["PartyMsg.Alignment2"] = 0xEBFB, // DS:0DDB, reader DS:0DB9+17*i
        ["PartyMsg.Alignment3"] = 0xEC0C, // DS:0DEC, reader DS:0DB9+17*i
        ["PartyMsg.Alignment4"] = 0xEC1D, // DS:0DFD, reader DS:0DB9+17*i
        ["PartyMsg.Alignment5"] = 0xEC2E, // DS:0E0E, reader DS:0DB9+17*i
        ["PartyMsg.Alignment6"] = 0xEC3F, // DS:0E1F, reader DS:0DB9+17*i
        ["PartyMsg.Alignment7"] = 0xEC50, // DS:0E30, reader DS:0DB9+17*i
        ["PartyMsg.Alignment8"] = 0xEC61, // DS:0E41, reader DS:0DB9+17*i
        ["PartyMsg.Status0"] = 0xECCD, // DS:0EAD, reader DS:0EAD+13*i, 1 of 10 reworded
        ["PartyMsg.Status1"] = 0xECDA, // DS:0EBA, reader DS:0EAD+13*i, 1 of 10 reworded
        ["PartyMsg.Status2"] = 0xECE7, // DS:0EC7, reader DS:0EAD+13*i, 1 of 10 reworded
        ["PartyMsg.Status3"] = 0xECF4, // DS:0ED4, reader DS:0EAD+13*i, 1 of 10 reworded
        ["PartyMsg.Status4"] = 0xED01, // DS:0EE1, reader DS:0EAD+13*i, 1 of 10 reworded
        ["PartyMsg.Status5"] = 0xED0E, // DS:0EEE, reader DS:0EAD+13*i, 1 of 10 reworded
        ["PartyMsg.Status6"] = 0xED1B, // DS:0EFB, reader DS:0EAD+13*i, 1 of 10 reworded
        ["PartyMsg.Status7"] = 0xED28, // DS:0F08, reader DS:0EAD+13*i, 1 of 10 reworded
        ["PartyMsg.Status8"] = 0xED35, // DS:0F15, reader DS:0EAD+13*i, 1 of 10 reworded
        ["PartyMsg.Status9"] = 0xED42, // DS:0F22, reader DS:0EAD+13*i, 1 of 10 reworded
        ["PartyMsg.Coin0"] = 0xEC80, // DS:0E60, reader DS:0E60+11*i
        ["PartyMsg.Coin1"] = 0xEC8B, // DS:0E6B, reader DS:0E60+11*i
        ["PartyMsg.Coin2"] = 0xEC96, // DS:0E76, reader DS:0E60+11*i
        ["PartyMsg.Coin3"] = 0xECA1, // DS:0E81, reader DS:0E60+11*i
        ["PartyMsg.Coin4"] = 0xECAC, // DS:0E8C, reader DS:0E60+11*i
        ["PartyMsg.Coin5"] = 0xECB7, // DS:0E97, reader DS:0E60+11*i
        ["PartyMsg.Coin6"] = 0xECC2, // DS:0EA2, reader DS:0E60+11*i
        ["Msg.TempleName0"] = 0xDF6C, // DS:014C, reader DS:0123+41*i
        ["Msg.TempleName1"] = 0xDF95, // DS:0175, reader DS:0123+41*i
        ["Msg.TempleName2"] = 0xDFBE, // DS:019E, reader DS:0123+41*i
        ["Msg.TempleName3"] = 0xDFE7, // DS:01C7, reader DS:0123+41*i
        ["Msg.TempleName4"] = 0xE010, // DS:01F0, reader DS:0123+41*i
        ["Msg.TempleName5"] = 0xE039, // DS:0219, reader DS:0123+41*i
        ["Msg.TempleName6"] = 0xE062, // DS:0242, reader DS:0123+41*i
        ["Msg.TempleName7"] = 0xE08B, // DS:026B, reader DS:0123+41*i
        ["Msg.TempleName8"] = 0xE0B4, // DS:0294, reader DS:0123+41*i
        ["Msg.TempleName9"] = 0xE0DD, // DS:02BD, reader DS:0123+41*i
        ["Msg.SotsbFoundTreasure"] = 0xE130, // DS:0310, the summary tpov_0072:09d7 row 10
        ["Msg.SotsbFoundEnd"] = 0xE146, // DS:0326, the same row's end
        ["Msg.SotsbAgeContinue"] = 0xE974, // DS:0B54, root:5e1d's prompt after each ageing page (tpov_0089:0387)
        ["Msg.TempleName10"] = 0xE106, // DS:02E6, reader DS:0123+41*i: SotSB's eleventh row, Exit
        ["Msg.SotsbIsCured"] = 0xDF62, // DS:0142, the disease entry and Heal (tpov_006c:00a3, :0201)
        ["PartyMsg.IconMenu1"] = 0xE702, // DS:08E2, reader DS:08B9+41*i
        ["PartyMsg.IconMenu2"] = 0xE72B, // DS:090B, reader DS:08B9+41*i
        ["PartyMsg.IconMenu3"] = 0xE754, // DS:0934, reader DS:08B9+41*i
        ["PartyMsg.IconMenu4"] = 0xE77D, // DS:095D, reader DS:08B9+41*i
        ["PartyMsg.IconMenu5"] = 0xE7A6, // DS:0986, reader DS:08B9+41*i
        ["PartyMsg.MenuEntry0"] = 0xE4E0, // DS:06C0, start menu entry 0
        ["PartyMsg.MenuEntry1"] = 0xE50A, // DS:06EA, start menu entry 1
        ["PartyMsg.MenuEntry2"] = 0xE534, // DS:0714, start menu entry 2
        ["PartyMsg.MenuEntry3"] = 0xE55E, // DS:073E, start menu entry 3
        ["PartyMsg.MenuEntry4"] = 0xE588, // DS:0768, start menu entry 4
        ["PartyMsg.MenuEntry5"] = 0xE5B2, // DS:0792, start menu entry 5
        ["PartyMsg.MenuEntry6"] = 0xE5DC, // DS:07BC, start menu entry 6
        ["PartyMsg.MenuEntry7"] = 0xE606, // DS:07E6, start menu entry 7
        ["PartyMsg.MenuEntry8"] = 0xE630, // DS:0810, start menu entry 8
        ["PartyMsg.MenuEntry9"] = 0xE65A, // DS:083A, start menu entry 9
        ["PartyMsg.MenuEntry10"] = 0xE684, // DS:0864, start menu entry 10
        ["PartyMsg.SotsbMenuEntryInput"] = 0xE6AE, // DS:088E, start menu entry 11
        ["PartyMsg.MenuEntry11"] = 0xE6D8, // DS:08B8, start menu entry 12
        ["Msg.SotsbSpellOrdinal1"] = 0xE805, // DS:09E5, spell list heading, ordinal (DS:09E1+4*level)
        ["Msg.SotsbSpellOrdinal2"] = 0xE809, // DS:09E9, spell list heading, ordinal (DS:09E1+4*level)
        ["Msg.SotsbSpellOrdinal3"] = 0xE80D, // DS:09ED, spell list heading, ordinal (DS:09E1+4*level)
        ["Msg.SotsbSpellOrdinal4"] = 0xE811, // DS:09F1, spell list heading, ordinal (DS:09E1+4*level)
        ["Msg.SotsbSpellOrdinal5"] = 0xE815, // DS:09F5, spell list heading, ordinal (DS:09E1+4*level)
        ["Msg.SotsbSpellOrdinal6"] = 0xE819, // DS:09F9, spell list heading, ordinal (DS:09E1+4*level)
        ["Msg.SotsbSpellOrdinal7"] = 0xE81D, // DS:09FD, spell list heading, ordinal (DS:09E1+4*level)
        ["Msg.SotsbSpellOrdinal8"] = 0xE821, // DS:0A01, spell list heading, ordinal (DS:09E1+4*level)
        ["Msg.SotsbSpellOrdinal9"] = 0xE825, // DS:0A05, spell list heading, ordinal (DS:09E1+4*level)
        ["Msg.SotsbSpellLevelWord"] = 0xE7FA, // DS:09DA, spell list heading, the word after the ordinal
        // the camp's Memorize / Scribe question (tpov_00e1:10a7, :0e92): verb + " these spells?" (s158)
        ["Msg.SotsbMemorizeWord"] = 0xE47C, // DS:065C
        ["Msg.SotsbScribeWord"] = 0xE486, // DS:0666
        ["Msg.SotsbTheseSpells"] = 0xE1E8, // DS:03C8
        ["PartyMsg.CouldntFind"] = 0x6690, // root:6690, content
        ["PartyMsg.CouldntFindEnd"] = 0x669F, // root:669f, content
        ["PartyMsg.StartWord"] = 0x0, // root:0000, compared with ParamStr(1)
        ["PartyMsg.DebugWord"] = 0xF72F, // DS:190F, copied to DS:A5E6 at start-up (root:b770); compared with ParamStr(2)
        ["PartyMsg.SotsbTitleLine1"] = 0x5, // root:0005, title screen, row 0x16
        ["PartyMsg.SotsbTitleLine2"] = 0x2D, // root:002d, title screen, row 0x17
        ["PartyMsg.TitlePrompt"] = 0x55, // root:0055, title menu prompt
        ["PartyMsg.TitleWords"] = 0x64, // root:0064, title menu words
        ["PartyMsg.SotsbDemoPrompt"] = 0x6E, // root:006e, the demo loop's menu prompt (the same words)
        // the effect handlers' DS strings (read s156: EffectHandlers.SotsbEffectTexts)
        ["EffectMsg.SotsbIs"] = 0xF96D, // DS:1B4D
        ["EffectMsg.SotsbGains"] = 0xFE6D, // DS:204D
        ["EffectMsg.SotsbPoisoned"] = 0x10871, // DS:2A51
        ["EffectMsg.SotsbHealed"] = 0xFA6D, // DS:1C4D
        ["EffectMsg.SotsbSlowed"] = 0x10683, // DS:2863
        ["EffectMsg.SotsbGiantStrength"] = 0x1110D, // DS:32ED
        ["EffectMsg.SotsbBlessed"] = 0x1006D, // DS:224D, spell routine text (s158)
        ["EffectMsg.SotsbCursed"] = 0x10093, // DS:2273, spell routine text (s158)
        ["EffectMsg.SotsbAffected"] = 0xFB6D, // DS:1D4D, spell routine text (s158)
        ["EffectMsg.SotsbProtected"] = 0xFD6D, // DS:1F4D, spell routine text (s158)
        ["EffectMsg.SotsbResistCold"] = 0x101C3, // DS:23A3, spell routine text (s158)
        ["EffectMsg.SotsbFriendly"] = 0x1025B, // DS:243B, spell routine text (s158)
        ["EffectMsg.SotsbShielded"] = 0x102CD, // DS:24AD, spell routine text (s158)
        ["EffectMsg.SotsbHeld"] = 0x107FF, // DS:29DF, spell routine text (s158)
        ["EffectMsg.SotsbResistFire"] = 0x1033F, // DS:251F, spell routine text (s158)
        ["EffectMsg.SotsbSilenced"] = 0x10365, // DS:2545, spell routine text (s158)
        ["EffectMsg.SotsbCharmed"] = 0x101E9, // DS:23C9, spell routine text (s158)
        ["EffectMsg.SotsbDuplicated"] = 0x1046F, // DS:264F, spell routine text (s158)
        ["EffectMsg.SotsbWeakenedSpell"] = 0x10495, // DS:2675, spell routine text (s158)
        ["EffectMsg.SotsbBlind"] = 0x1052D, // DS:270D, spell routine text (s158)
        ["EffectMsg.SotsbDiseased"] = 0x10553, // DS:2733, spell routine text (s158)
        ["EffectMsg.SotsbPrayer"] = 0x1078D, // DS:296D, spell routine text (s158)
        ["EffectMsg.SotsbBlinking"] = 0x105C5, // DS:27A5, spell routine text (s158)
        ["EffectMsg.SotsbHastened"] = 0x10611, // DS:27F1, spell routine text (s158)
        ["EffectMsg.SotsbHighlighted"] = 0x10AD1, // DS:2CB1, spell routine text (s158)
        ["EffectMsg.SotsbInvisible"] = 0x103FD, // DS:25DD, spell routine text (s158)
        ["EffectMsg.SotsbConfused"] = 0x10579, // DS:2759, spell routine text (s158)
        ["EffectMsg.SotsbStunned"] = 0x11003, // DS:31E3, spell routine text (s158)
        ["EffectMsg.SotsbAsleep"] = 0x10825, // DS:2A05, spell 21's resolution text after tpov_0113:24c1 (s173)
    };

    /// <summary>
    /// The main program's title screen (root:008b, s155; the strings are constants of START's code segment 0, each found
    /// by its reader): the word ParamStr(1) is compared with (root:0000, Curse's <c>PartyMsg.StartWord</c>: equal skips
    /// the introduction), two title lines written at column 10, rows 0x16 and 0x17 (root:0005, root:002D: SotSB's own,
    /// <see cref="TitleLineKey"/> + 1, 2), the title menu's prompt and words (root:0055, root:0064: Curse's
    /// <c>PartyMsg.TitlePrompt</c>, <c>PartyMsg.TitleWords</c>; colours 13, 10, 15) and the demo loop's menu prompt with
    /// the same words (root:006E, <see cref="DemoPromptKey"/>).
    /// </summary>
    public const string TitleLineKey = "PartyMsg.SotsbTitleLine", DemoPromptKey = "PartyMsg.SotsbDemoPrompt";

    /// <summary>The start menu's entry Curse has no key for (DS:088E, entry 11 of 13; the mouse / joystick set-up).</summary>
    public const string MenuInputKey = "PartyMsg.SotsbMenuEntryInput";

    /// <summary>The spell lists' level heading, in two parts (Curse: one string per level, <c>Msg.SpellLevelN</c>): the
    /// ordinal string[3] DS:09E1 + 4·level (keys <c>Msg.SotsbSpellOrdinal1</c> … <c>9</c>), then the word DS:09DA
    /// (OVR 0x2CB3B: the ordinal is copied first, the word appended).</summary>
    public const string SpellOrdinalKey = "Msg.SotsbSpellOrdinal", SpellLevelWordKey = "Msg.SotsbSpellLevelWord";

    /// <summary>
    /// The camp Display's effect names (s173, <c>tpov_00e1:158d</c>): string[37]s at DS:2227 + 38·id, by effect id, read
    /// while the entries are strings (v1.3: ids 0..0x79), keys <c>EffectLabel.Sotsb0</c> … (empty names left out).
    /// </summary>
    public const string EffectNameKey = "EffectLabel.Sotsb";

    /// <summary>The effect-name table's DS offset (<see cref="EffectNameKey"/>) and entry size.</summary>
    public const int EffectNamesDs = 0x2227, EffectNameSize = 38;

    /// <summary>The item name words (string[20]s at DS:0F0D + 21·w, read through the located array:
    /// <see cref="SotsbProgram.ItemWords"/>), keys <c>Item.Word1</c> … (Curse's key).</summary>
    public const string ItemWordKey = CotabTextCatalog.ItemWordKey;

    /// <summary>SotSB's own keys (no Curse string to pair them with).</summary>
    public static IReadOnlySet<string> OwnKeys { get; } = new HashSet<string>(
        Overlay.Keys.Concat(Image.Keys).Where(k => k.StartsWith("Msg.Sotsb", StringComparison.Ordinal)
            || k.StartsWith("PartyMsg.Sotsb", StringComparison.Ordinal) || k.StartsWith("EffectMsg.Sotsb", StringComparison.Ordinal)
            || k.StartsWith("CombatMsg.Sotsb", StringComparison.Ordinal)
            || k == "Msg.TempleName10" || k == "Msg.WillYouTake" /* SotSB's string has a leading space */),
        StringComparer.Ordinal);

    /// <summary>The keys paired with Curse's catalogue.</summary>
    public static int PairedWithCotab =>
        Overlay.Keys.Concat(Image.Keys).Count(k => CotabTextCatalog.Overlay.ContainsKey(k) || CotabTextCatalog.Image.ContainsKey(k));

    private static ProgramTextCatalog? _sotsb13;

    /// <summary>This catalogue as a <see cref="ProgramTextCatalog"/> (SotSB DOS v1.3).</summary>
    public static ProgramTextCatalog Sotsb13 => _sotsb13 ??= new ProgramTextCatalog("sotsb-1.3", V13OverlaySize, Overlay, Image);
}

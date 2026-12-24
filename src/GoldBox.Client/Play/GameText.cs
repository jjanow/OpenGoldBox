using GoldBox.Data.Por;

namespace GoldBox.Client.Play;

/// <summary>The program's messages the Client's screens show (where each is used: the routine in the comment).</summary>
public enum Msg
{
    // Temple (0x4577–0x4F44, 0x5205)
    CureAnyway, WillOnlyCost, GoldPieces, PayForCure, TempleNoMoney, IsCured, HowCanWeHelp,
    NotBlind, NotDiseased, NotDead, NotPoisoned, NotCursed, NotStoned, DkkNoLostLevels, TempleMoneyLeft, TempleGoBack,
    // CoK's temple where it differs (tpov_0044 CS:00B9 the price's coin, CS:065F Raise Dead's race refusal)
    CokSteelPieces, CokCannotBeRaised,
    // CoK's after-combat summary with $4CF5 set (tpov_0047:0b23): the bank's two lines on rows 5 and 7
    CokBankWithdrawal, CokBankFee,
    // CoK's Memorize box (tpov_009a:0b24): the cleric's special spells' row and the moons' bonus row
    CokSpecialSpells, CokBonusSpells,
    // SotSB's temple (tpov_006c, free) and Buy's purchase line (tpov_0079:0469)
    SotsbCanSee, SotsbHealed, SotsbMustBeRaised, SotsbStonemason, SotsbNotHere, SotsbNoNeed, SotsbFullyHealed,
    SotsbCannotBeRaised, SotsbResurrected, SotsbNoLongerPoisoned, SotsbCurseLifted, SotsbStoneCured, SotsbBuys, SotsbBuysA,
    SotsbNotBlind, SotsbNotDiseased, SotsbNotDead, SotsbNotPoisoned, SotsbNotCursed, SotsbNotStoned, SotsbIsCured,
    // SotSB's camp Fix (tpov_00e1:2876–:28f0)
    SotsbFixHealed, SotsbFixFlesh, SotsbFixDetoxified, SotsbFixRaised, SotsbFixCurse, SotsbFixDisease, SotsbFixSight,
    // SotSB's camp Memorize / Scribe question (tpov_00e1:10a7): the verb DS:065C / DS:0666, then DS:03C8
    SotsbMemorizeWord, SotsbScribeWord, SotsbTheseSpells,
    // SotSB's after-combat summary tpov_0072:09d7, row 10: DS:0310, CS:09D3 (when nothing was found), DS:0326
    SotsbFoundTreasure, SotsbFoundNo, SotsbFoundEnd,
    // SotSB's character page tpov_0100:0041 / :078e labels (CS strings of tpov_0100)
    SotsbSheetStatus, SotsbSheetYears, SotsbSheetLevel, SotsbSheetExperience, SotsbSheetStr, SotsbSheetInt, SotsbSheetWis, SotsbSheetDex, SotsbSheetCon, SotsbSheetCha, SotsbSheetHitPoints, SotsbSheetArmorClass, SotsbSheetEncumbrance, SotsbSheetThac0, SotsbSheetMovement, SotsbSheetDamage,
    // After combat (0x5DBB–0x6A8B)
    LostDuel, WonDuel, PartyWon, PartyFled, FoundTreasure, DkkNoTreasure, GtsfNoTreasure, GtsfMissionDone, GtsfMissionItems, GtsfRing,
    GtsfStatuetteEast, GtsfStatuetteWest, GtsfStatuetteNorth, GtsfStatuetteSouth, DuelistReceives, EachReceives, ExperiencePoints, PressEnter,
    LootTitle, ItemsHeader, TakePrompt, TreasureLeft, ClaimTreasure, TakesShare, ShareContinue, EndTitle, MonstersRejoice,
    PressAnyKey,
    // Curse's NPC share line (tpov_0045:150e): name, the verb, his / her by the record's sex, the end
    NpcHidesShare, NpcHis, NpcHer, NpcShareEnd,
    // ECL DAMAGE (0x2729–0x2752 of unit 0xD46; 0x959F of unit 0x74D3)
    PartyKilled, DamageContinue, DamageDies, DamageHitFor, DamagePoints, DamageHitContinue,
    // Shop (0x6CF3–0x71E7)
    ShopTitle, ShopOverloaded, ShopNoMoney, ShopMoneyLeft, ShopGoBack,
    // Camp (0x19654)
    MakesCamp, CampPrompt, QuitToDos,
    // Command routine 0x17054: the overland step's river (0x16EBF), A where there is no area map (0x17046)
    RiverBlocks, NoAreaMapHere,
    // HMENU (0x1E17)
    HmenuButton, HmenuEnter,
    // ENCMENU and PARLEY (0x2BE1–0x2C3D, 0x32EE)
    EncounterMenuParley, EncounterMenuAdvance, BothSidesWait, MonstersFlee, ParleyAttitudes,
    // Camp spells (0x17B33–0x18376)
    NoMagicHere, NoCondition, CondCast, CondMemorise, CondScribe, NoSpellsMemorised, CanMemorise, ClericSpells,
    MageSpells, MemoriseThese, CannotMemorise, MemoriseTheseAgain, ScribeThese, NoCopyableScrolls, AlreadyKnow,
    AlreadyScribing, CannotScribe, ScribeTheseAgain,
    // Camp display (0x186F1–0x187E4)
    Funky, NoSpellEffects, DisplayTitle,
    // Alter (0x18F71–0x19485)
    PartyOrder, HasBeenSelected, QuitToDosDrop, WillBeGone, DropFromParty, BidsFarewell, DumpedInDitch, SighOfRelief,
    GameSpeedIs, SpeedRange, Faster, Slower, SpeedExit, GameSpeedPrompt, AlterPrompt, MonstersOn, MonstersOff,
    PortraitsOn, PortraitsOff, PicsExit,
    // Rest (0x243AF–0x24A45)
    RestTime, RestMenu, PartyHealed, HasMemorised, HasScribed, StopResting, Interrupted,
    // Save (0x1FCAB–0x1FD11)
    SaveWhich, SaveSlots, Saving,
    // Spell lists and the cast (0x23973–0x27C16)
    SpellsWord, InMemory, InSpellBook, OnScroll, OnScrolls, ToBeMemorised, ToBeScribed, ChooseSpell, CastAction, MemoriseAction,
    ScribeAction, CastOnWhom, CombatOnly, LoseIt, Casts, ThatItem, CombatOnlyItem, UseIt,
    // SotSB's list title for a bundle's spells (tpov_0100:3b5a kind 7, CS:3B1D)
    SotsbInBundle,
    // Character view (0x2103A–0x21AC7)
    Age, Str, Int, Wis, Dex, Con, Cha, Level, Exp, Status, Encumbrance, Movement, ViewPrompt,
    NpcTag, WeaponLabel, ArmorLabel, AcLabel, HpLabel, Thac0Label, DamageLabel,
    // Items (0x21D5A–0x22F70)
    MustBeUnreadied, ScribeWarning, OkayToLose, IllGiveYou, GoldPiecesForYour, IsItADeal, Sold, SoldOverloaded,
    IdentifyOffer, IdentifyDeal, IdentifyNoMoney, NothingNew, LooksLike,
    // Trade (0x22752–0x2317F: the item Trade 0x2276E, the money Trade 0x23190)
    TradeWithWhom, TradeOverloaded, TradeTo, TradeSelectCoin, TradeHowMuch, WillYouTrade,
    // Money (0x24E64–0x25964)
    MoneyToPool, Overloaded, CoinGems, CoinGold, CoinPlatinum, CoinElectrum, CoinSilver, CoinCopper, CoinJewelry,
    SelectCoin, HowMuch, WillYouTake,
    // Appraise (0x26569–0x26623)
    NoGems, OneGem, Gems, OneJewel, Jewels, FineCollection, GemsItem, JewelryItem, AppraisePrompt, GemValued, YouCan,
    JewelValued,
    // Curse's Memorize: the druid row (tpov_009d:05d4, CS:05AE)
    DruidSpells,
    // Curse's Alter Pics (tpov_009d:1d38, CS:1CFF–1D32): pictures on / off, animation on / off (offered with pictures on)
    CotabPicsOn, CotabPicsOff, CotabAnimationOn, CotabAnimationOff,
}

/// <summary>
/// The program's own texts, read from the player's GAME.OVR (PoR DOS v1.3: Pascal strings in the overlay units' code
/// segments, at the offsets of <see cref="PorTextCatalog"/>; nothing of the text is in our code), or from a module's
/// <c>text/en.json</c>. For another GAME.OVR, or an offset that does not hold a string, a short wording of ours is used.
/// </summary>
public sealed class GameText
{
    /// <summary>Keys only Curse's program has (its own catalogue entries, <c>CotabTextCatalog.OwnKeys</c>): PoR finds none.</summary>
    public static readonly IReadOnlySet<Msg> CotabOnly = new HashSet<Msg> { Msg.NpcHidesShare, Msg.NpcHis, Msg.NpcHer, Msg.NpcShareEnd, Msg.DruidSpells,
        Msg.CotabPicsOn, Msg.CotabPicsOff, Msg.CotabAnimationOn, Msg.CotabAnimationOff };

    /// <summary>Keys only SotSB's program has (the temple's and Buy's <c>Msg.Sotsb*</c> texts, s156): PoR and Curse find none.</summary>
    public static readonly IReadOnlySet<Msg> SotsbOnly =
        Enum.GetValues<Msg>().Where(m => m.ToString().StartsWith("Sotsb", StringComparison.Ordinal)).ToHashSet();

    /// <summary>Keys only the Krynn programs have (CokTextCatalog, DkkTextCatalog): PoR, Curse and SotSB find none.</summary>
    public static readonly IReadOnlySet<Msg> CokOnly =
        Enum.GetValues<Msg>().Where(m => m.ToString() is var n && (n.StartsWith("Cok", StringComparison.Ordinal) || n.StartsWith("Dkk", StringComparison.Ordinal))).ToHashSet();

    /// <summary>Keys only Gateway's program has (GtsfTextCatalog).</summary>
    public static readonly IReadOnlySet<Msg> GtsfOnly =
        Enum.GetValues<Msg>().Where(m => m.ToString().StartsWith("Gtsf", StringComparison.Ordinal)).ToHashSet();

    private static readonly Dictionary<Msg, string> Table = new()
    {
        [Msg.CureAnyway] = "CAST THE CURE ANYWAY:",
        [Msg.WillOnlyCost] = " COSTS",
        [Msg.GoldPieces] = " GOLD.",
        [Msg.CokSteelPieces] = " STEEL.",
        [Msg.CokCannotBeRaised] = "CANNOT BE RAISED.",
        [Msg.CokBankWithdrawal] = "THE PARTY DRAWS ON ITS FUNDS.",
        [Msg.CokBankFee] = "THE BANK CHARGES A SMALL FEE.",
        [Msg.CokSpecialSpells] = "SPECIAL SPELLS:",
        [Msg.CokBonusSpells] = "MOON SPELLS:",
        [Msg.PayForCure] = "PAY:",
        [Msg.TempleNoMoney] = "NOT ENOUGH MONEY.",
        [Msg.IsCured] = " IS HEALED.",
        [Msg.HowCanWeHelp] = ", WHAT SHALL WE DO?",
        [Msg.NotBlind] = "IS NOT BLIND.",
        [Msg.NotDiseased] = "IS NOT SICK.",
        [Msg.NotDead] = "IS NOT DEAD.",
        [Msg.NotPoisoned] = "IS NOT POISONED.",
        [Msg.NotCursed] = "IS NOT CURSED.",
        [Msg.NotStoned] = "IS NOT STONE.",
        [Msg.DkkNoLostLevels] = "HAS LOST NO LEVELS.",
        [Msg.TempleMoneyLeft] = "THERE IS MONEY LEFT IN THE POOL.",
        [Msg.TempleGoBack] = "GO BACK FOR IT?",
        [Msg.SotsbSheetStatus] = "STATE:",
        [Msg.SotsbSheetYears] = " OLD",
        [Msg.SotsbSheetLevel] = "LVL",
        [Msg.SotsbSheetExperience] = "EXP:",
        [Msg.SotsbSheetStr] = "ST  ",
        [Msg.SotsbSheetInt] = "IN  ",
        [Msg.SotsbSheetWis] = "WI  ",
        [Msg.SotsbSheetDex] = "DX  ",
        [Msg.SotsbSheetCon] = "CN  ",
        [Msg.SotsbSheetCha] = "CH  ",
        [Msg.SotsbSheetHitPoints] = "HP ",
        [Msg.SotsbSheetArmorClass] = "AC",
        [Msg.SotsbSheetEncumbrance] = "LOAD",
        [Msg.SotsbSheetThac0] = "TO HIT  ",
        [Msg.SotsbSheetMovement] = "MOVE",
        [Msg.SotsbSheetDamage] = "DMG",
        [Msg.SotsbFoundTreasure] = "THE PARTY GETS ",
        [Msg.SotsbFoundNo] = "NO ",
        [Msg.SotsbFoundEnd] = "LOOT!",
        [Msg.SotsbCanSee] = "SEES AGAIN.",
        [Msg.SotsbFixHealed] = "IS MADE WHOLE.",
        [Msg.SotsbMemorizeWord] = "Learn",
        [Msg.SotsbScribeWord] = "Copy",
        [Msg.SotsbTheseSpells] = " the marked spells?",
        [Msg.SotsbFixFlesh] = "IS FLESH ONCE MORE.",
        [Msg.SotsbFixDetoxified] = "IS RID OF POISON.",
        [Msg.SotsbFixRaised] = "RETURNS TO LIFE.",
        [Msg.SotsbFixCurse] = "IS FREED OF A CURSE.",
        [Msg.SotsbFixDisease] = "IS RID OF DISEASE.",
        [Msg.SotsbFixSight] = "CAN SEE ONCE MORE.",
        [Msg.SotsbHealed] = "IS HEALED.",
        [Msg.SotsbMustBeRaised] = "IS DEAD: RAISE FIRST.",
        [Msg.SotsbStonemason] = "IS STONE: NOT HEALED HERE.",
        [Msg.SotsbNotHere] = "IS GONE.",
        [Msg.SotsbNoNeed] = "IS NOT WOUNDED.",
        [Msg.SotsbFullyHealed] = "IS WHOLLY HEALED.",
        [Msg.SotsbCannotBeRaised] = "CANNOT RISE AGAIN.",
        [Msg.SotsbResurrected] = "LIVES AGAIN.",
        [Msg.SotsbNoLongerPoisoned] = "IS FREE OF POISON.",
        [Msg.SotsbCurseLifted] = "IS FREE OF THE CURSE.",
        [Msg.SotsbStoneCured] = "IS FLESH AGAIN.",
        [Msg.SotsbBuys] = " TAKES ",
        [Msg.SotsbBuysA] = " TAKES A ",
        [Msg.SotsbNotBlind] = "IS NOT BLIND.",
        [Msg.SotsbNotDiseased] = "IS NOT SICK.",
        [Msg.SotsbNotDead] = "IS NOT DEAD.",
        [Msg.SotsbNotPoisoned] = "IS NOT POISONED.",
        [Msg.SotsbNotCursed] = "IS NOT CURSED.",
        [Msg.SotsbNotStoned] = "IS NOT STONE.",
        [Msg.SotsbIsCured] = "IS HEALED.",
        [Msg.LostDuel] = "THE DUEL IS LOST.",
        [Msg.RiverBlocks] = "THE RIVER BLOCKS THE WAY.",
        [Msg.NoAreaMapHere] = "NO AREA MAP HERE.",
        [Msg.HmenuButton] = "",
        [Msg.HmenuEnter] = "",
        [Msg.EncounterMenuParley] = "~FIGHT ~WAIT ~RUN ~TALK",
        [Msg.EncounterMenuAdvance] = "~FIGHT ~WAIT ~RUN ~APPROACH",
        [Msg.BothSidesWait] = "NOBODY MOVES.",
        [Msg.MonstersFlee] = "THE ENEMY RUNS.",
        [Msg.ParleyAttitudes] = "~PROUD ~CUNNING ~KIND ~HUMBLE ~RUDE",
        [Msg.WonDuel] = "THE DUEL IS WON.",
        [Msg.PartyWon] = "VICTORY.",
        [Msg.PartyFled] = "THE PARTY RAN.",
        [Msg.FoundTreasure] = "THERE IS TREASURE.",
        [Msg.DkkNoTreasure] = "THERE IS NO TREASURE.",
        [Msg.GtsfNoTreasure] = "NO TREASURE.",
        [Msg.GtsfMissionDone] = "THE MISSION IS DONE.",
        [Msg.GtsfMissionItems] = "THE PARTY HOLDS:",
        [Msg.GtsfRing] = "THE RING",
        [Msg.GtsfStatuetteEast] = "THE EAST STATUETTE",
        [Msg.GtsfStatuetteWest] = "THE WEST STATUETTE",
        [Msg.GtsfStatuetteNorth] = "THE NORTH STATUETTE",
        [Msg.GtsfStatuetteSouth] = "THE SOUTH STATUETTE",
        [Msg.DuelistReceives] = "THE DUELIST GETS",
        [Msg.EachReceives] = "EACH ONE GETS",
        [Msg.ExperiencePoints] = "XP.",
        [Msg.PressEnter] = "press enter", // lower case like the program's: no menu entries (KeyRequest.MenuEntries)
        [Msg.LootTitle] = "TREASURE",
        [Msg.ItemsHeader] = "ITEMS:",
        [Msg.TakePrompt] = "TAKE:",
        [Msg.TreasureLeft] = "TREASURE REMAINS.",
        [Msg.ClaimTreasure] = "GO BACK FOR IT?",
        [Msg.TakesShare] = " TAKES A SHARE.",
        [Msg.NpcHidesShare] = " KEEPS ",
        [Msg.NpcHis] = "HIS",
        [Msg.NpcHer] = "HER",
        [Msg.NpcShareEnd] = " PART.",
        [Msg.MonstersRejoice] = "THE PARTY IS LOST.",
        [Msg.ShareContinue] = "press enter",
        [Msg.EndTitle] = "THE END",
        [Msg.PressAnyKey] = "PRESS A KEY",
        [Msg.PartyKilled] = "NOBODY IN THE PARTY LIVES.",
        [Msg.DamageContinue] = "press enter",
        [Msg.DamageDies] = " IS SLAIN. ",
        [Msg.DamageHitFor] = " TAKES ",
        [Msg.DamagePoints] = " DAMAGE.",
        [Msg.DamageHitContinue] = "press enter",
        [Msg.ShopTitle] = "STORE",
        [Msg.ShopOverloaded] = "TOO HEAVY",
        [Msg.ShopNoMoney] = "NOT ENOUGH MONEY.",
        [Msg.ShopMoneyLeft] = "THERE IS MONEY LEFT IN THE POOL.",
        [Msg.ShopGoBack] = "GO BACK FOR IT?",
        [Msg.MakesCamp] = "CAMPING...",
        [Msg.CampPrompt] = "CAMP: ",
        [Msg.QuitToDos] = "Quit the game ",
        [Msg.NoMagicHere] = "no magic works here",
        [Msg.NoCondition] = "is unable to ",
        [Msg.CondCast] = "cast",
        [Msg.CondMemorise] = "learn spells",
        [Msg.CondScribe] = "copy scrolls",
        [Msg.NoSpellsMemorised] = "has no spells ready",
        [Msg.CanMemorise] = "free spell slots:",
        [Msg.ClericSpells] = "            Cleric:",
        [Msg.MageSpells] = "              Mage:",
        [Msg.DruidSpells] = "             Druid:",
        [Msg.CotabPicsOn] = "Pics on  ",
        [Msg.CotabPicsOff] = "Pics off  ",
        [Msg.CotabAnimationOn] = "Anim on  ",
        [Msg.CotabAnimationOff] = "Anim off  ",
        [Msg.MemoriseThese] = "Keep These? ",
        [Msg.CannotMemorise] = "has no spell slots",
        [Msg.MemoriseTheseAgain] = "Keep These? ",
        [Msg.ScribeThese] = "Keep These? ",
        [Msg.NoCopyableScrolls] = "has no scrolls to copy",
        [Msg.AlreadyKnow] = "Already in the book",
        [Msg.AlreadyScribing] = "Already being copied",
        [Msg.CannotScribe] = "Cannot copy it.",
        [Msg.ScribeTheseAgain] = "Keep These? ",
        [Msg.Funky] = "Effect ",
        [Msg.NoSpellEffects] = " (none)",
        [Msg.DisplayTitle] = "Effects",
        [Msg.PartyOrder] = "Order: ",
        [Msg.HasBeenSelected] = "is picked",
        [Msg.QuitToDosDrop] = "Quit the game: ",
        [Msg.WillBeGone] = "will leave",
        [Msg.DropFromParty] = "Remove? ",
        [Msg.BidsFarewell] = "leaves the party",
        [Msg.DumpedInDitch] = "is left behind",
        [Msg.SighOfRelief] = "Stays",
        [Msg.GameSpeedIs] = "Speed ",
        [Msg.SpeedRange] = " (0 fast, 9 slow)",
        [Msg.Faster] = " Fast",
        [Msg.Slower] = " Slow",
        [Msg.SpeedExit] = " Exit",
        [Msg.GameSpeedPrompt] = "Speed:",
        [Msg.AlterPrompt] = "Alter: ",
        [Msg.MonstersOn] = "Mon pics on  ",
        [Msg.MonstersOff] = "Mon pics off  ",
        [Msg.PortraitsOn] = "Port on  ",
        [Msg.PortraitsOff] = "Port off  ",
        [Msg.PicsExit] = "Exit",
        [Msg.RestTime] = "Resting:",
        [Msg.RestMenu] = "Rest daYs Hrs Mins Inc Dec Exit",
        [Msg.PartyHealed] = "Everyone heals",
        [Msg.HasMemorised] = "learned",
        [Msg.HasScribed] = "copied",
        [Msg.StopResting] = "Stop? ",
        [Msg.Interrupted] = "The rest is cut short!",
        [Msg.SaveWhich] = "Save slot: ",
        [Msg.SaveSlots] = "A B C D E F G H I J",
        [Msg.Saving] = "Saving",
        [Msg.SpellsWord] = "Spells ",
        [Msg.InMemory] = "ready",
        [Msg.InSpellBook] = "in the book",
        [Msg.OnScroll] = "on scroll",
        [Msg.SotsbInBundle] = "in bundle",
        [Msg.OnScrolls] = "on scrolls",
        [Msg.ToBeMemorised] = "to learn",
        [Msg.ToBeScribed] = "to copy",
        [Msg.ChooseSpell] = "Spell: ",
        [Msg.CastAction] = "Cast",
        [Msg.MemoriseAction] = "Learn",
        [Msg.ScribeAction] = "Copy",
        [Msg.CastOnWhom] = "Target",
        [Msg.CombatOnly] = "works only in a fight",
        [Msg.LoseIt] = "Forget it? ",
        [Msg.ThatItem] = "This item",
        [Msg.CombatOnlyItem] = "works only in a fight",
        [Msg.UseIt] = "Spend it? ",
        [Msg.Casts] = "casts",
        [Msg.Age] = "AGE",
        [Msg.Str] = "STR",
        [Msg.Int] = "INT",
        [Msg.Wis] = "WIS",
        [Msg.Dex] = "DEX",
        [Msg.Con] = "CON",
        [Msg.Cha] = "CHA",
        [Msg.Level] = "LVL",
        [Msg.Exp] = "XP",
        [Msg.Status] = "STATE",
        [Msg.Encumbrance] = "LOAD",
        [Msg.Movement] = "MOVE",
        [Msg.ViewPrompt] = "VIEW:",
        [Msg.NpcTag] = "(NPC)",
        [Msg.WeaponLabel] = "WEAPON",
        [Msg.ArmorLabel] = "ARMOUR",
        [Msg.AcLabel] = "AC    ",
        [Msg.HpLabel] = "HP    ",
        [Msg.Thac0Label] = "THAC0   ",
        [Msg.DamageLabel] = "DMG           ",
        [Msg.MustBeUnreadied] = "UNREADY IT FIRST.",
        [Msg.ScribeWarning] = " MEANT TO SCRIBE FROM IT.",
        [Msg.OkayToLose] = "LOSE IT?",
        [Msg.IllGiveYou] = "OFFER: ",
        [Msg.GoldPiecesForYour] = " GOLD FOR ",
        [Msg.IsItADeal] = "AGREED?",
        [Msg.Sold] = "DONE.",
        [Msg.SoldOverloaded] = "TOO HEAVY: THE REST GOES TO THE POOL.",
        [Msg.IdentifyOffer] = "IDENTIFY FOR 200 GOLD:",
        [Msg.IdentifyDeal] = "AGREED?",
        [Msg.IdentifyNoMoney] = "NOT ENOUGH MONEY.",
        [Msg.NothingNew] = "NOTHING MORE TO LEARN ABOUT",
        [Msg.LooksLike] = "IDENTIFIED: ",
        [Msg.TradeWithWhom] = "GIVE IT TO:",
        [Msg.TradeOverloaded] = "TOO HEAVY",
        [Msg.TradeTo] = "GIVE TO:",
        [Msg.TradeSelectCoin] = "WHICH COINS?",
        [Msg.TradeHowMuch] = "HOW MANY ",
        [Msg.WillYouTrade] = "TO GIVE? ",
        [Msg.MoneyToPool] = "TOO HEAVY: THE REST GOES TO THE POOL.",
        [Msg.Overloaded] = "TOO HEAVY",
        [Msg.CoinGems] = "GEMS",
        [Msg.CoinGold] = "GP",
        [Msg.CoinPlatinum] = "PP",
        [Msg.CoinElectrum] = "EP",
        [Msg.CoinSilver] = "SP",
        [Msg.CoinCopper] = "CP",
        [Msg.CoinJewelry] = "JEWELS",
        [Msg.SelectCoin] = "WHICH COINS?",
        [Msg.HowMuch] = "HOW MANY",
        [Msg.WillYouTake] = " TO TAKE?",
        [Msg.NoGems] = "NOTHING TO APPRAISE",
        [Msg.OneGem] = " GEM",
        [Msg.Gems] = " GEMS",
        [Msg.OneJewel] = " JEWEL",
        [Msg.Jewels] = " JEWELS",
        [Msg.FineCollection] = "YOU HAVE:",
        [Msg.GemsItem] = "GEMS",
        [Msg.JewelryItem] = "JEWELS",
        [Msg.AppraisePrompt] = "APPRAISE:",
        [Msg.GemValued] = "THE GEM IS WORTH",
        [Msg.YouCan] = "CHOOSE:",
        [Msg.JewelValued] = "THE JEWEL IS WORTH",
    };

    private readonly Dictionary<Msg, string> _texts = [];

    /// <summary>Our wordings only (no game files, or another version of GAME.OVR).</summary>
    public GameText()
    {
    }

    public GameText(PorProgramData? program)
    {
        if (program is null)
            return;
        foreach (var id in Table.Keys)
            if (program.Text("Msg." + id) is { } s)
                _texts[id] = s;
        for (int i = 0; i < _effectLabels.Length; i++)
            _effectLabels[i] = program.Text("EffectLabel." + i);
    }

    /// <summary>
    /// A game without PoR's program (a Curse module): the module's text keys (<c>text/en.json</c>, the program's strings
    /// by PoR's keys, CotabTextCatalog); a key the module lacks keeps our wording.
    /// </summary>
    public GameText(IReadOnlyDictionary<string, string>? keyed)
    {
        if (keyed is null)
            return;
        foreach (var id in Table.Keys)
            if (keyed.TryGetValue("Msg." + id, out var s))
                _texts[id] = s;
        for (int i = 0; i < _effectLabels.Length; i++)
            _effectLabels[i] = keyed.TryGetValue("EffectLabel." + i, out var l) ? l : null;
        for (int id = 0; id < 256; id++)
            if (keyed.TryGetValue(SotsbEffectNameKey + id, out var n))
                _sotsbEffectNames[id] = n;
        _sotsbNoEffects = keyed.TryGetValue(SotsbNoEffectsKey, out var none) ? none : null;
    }

    /// <summary>How many of the texts came from the game files.</summary>
    public int FromGame => _texts.Count;

    /// <summary>A menu line's words (spaces between, '~' before a hotkey dropped), upper case.</summary>
    public IReadOnlyList<string> Words(Msg id) =>
        [.. Raw(id).ToUpperInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(w => w.Replace("~", ""))];

    /// <summary>The text as read from the game files (original case), or null when it was not read.</summary>
    public string? FromFiles(Msg id) => _texts.TryGetValue(id, out var s) ? s : null;

    /// <summary>The text with its original case (menu lines whose capitals are the hotkeys).</summary>
    public string Original(Msg id) => _texts.TryGetValue(id, out var s) ? s : Table[id];

    /// <summary>
    /// The camp Display list's fixed effect texts (0x187ED: code-segment strings, catalogue keys EffectLabel.0..13, in
    /// the order of <see cref="GoldBox.Core.Game.CampSpells.LabelledEffects"/>); null where the game files do not hold them.
    /// </summary>
    private readonly string?[] _effectLabels = new string?[GoldBox.Core.Game.CampSpells.AllLabelledEffects.Length];

    /// <summary>SotSB's Display names by effect id (<c>EffectLabel.SotsbN</c>, DS:2227 + 38·id; s173) and its none line.</summary>
    public const string SotsbEffectNameKey = "EffectLabel.Sotsb", SotsbNoEffectsKey = "Msg.SotsbNoMagicalEffects";

    private readonly Dictionary<int, string> _sotsbEffectNames = [];
    private string? _sotsbNoEffects;

    /// <summary>Whether the module carries SotSB's Display names (<see cref="SotsbEffectName"/>).</summary>
    public bool HasSotsbDisplay => _sotsbEffectNames.Count > 0 && _sotsbNoEffects is not null;

    /// <summary>SotSB's Display name of effect <paramref name="id"/> (empty: none), as the screen draws it.</summary>
    public string? SotsbEffectName(byte id) => _sotsbEffectNames.TryGetValue(id, out var s) ? Cased(s) : null;

    /// <summary>SotSB's Display line for a member with no named effect (its own leading space).</summary>
    public string SotsbNoEffects => Cased(_sotsbNoEffects ?? "");

    /// <summary>The Display list's text for a labelled effect id (upper case), or null when not read.</summary>
    public string? EffectLabel(byte id)
    {
        int i = Array.IndexOf(GoldBox.Core.Game.CampSpells.AllLabelledEffects, id);
        return i >= 0 && _effectLabels[i] is { } label ? Cased(label) : null;
    }

    /// <summary>The text as the screen draws it, in capitals (<see cref="Cased"/>).</summary>
    public string this[Msg id] => Cased(Raw(id));

    /// <summary>A program text as the DOS programs draw it: every character in capitals (glyph UpCase(c) mod 64).</summary>
    public static string Cased(string text) => text.ToUpperInvariant();

    /// <summary>A text in the program's own case.</summary>
    public string Raw(Msg id) => _texts.TryGetValue(id, out var s) ? s : Table[id];

    /// <summary>Two texts with one space between them (the program's strings often carry their own).</summary>
    public static string Cat(string a, object b)
    {
        string t = Convert.ToString(b, System.Globalization.CultureInfo.InvariantCulture) ?? "";
        return a.EndsWith(' ') || t.StartsWith(' ') || a.Length == 0 ? a + t : a + " " + t;
    }

    /// <summary>A coin kind's name (pool and money index 0..6: copper, silver, electrum, gold, platinum, gems, jewellery).</summary>
    public string Coin(int kind) => this[CoinMsg(kind)].Trim();

    private static Msg CoinMsg(int kind) => kind switch
    {
        0 => Msg.CoinCopper,
        1 => Msg.CoinSilver,
        2 => Msg.CoinElectrum,
        3 => Msg.CoinGold,
        4 => Msg.CoinPlatinum,
        5 => Msg.CoinGems,
        _ => Msg.CoinJewelry,
    };
}

using GoldBox.Data.Por;

namespace GoldBox.Data.Cotab;

/// <summary>
/// Curse of the Azure Bonds DOS v1.3's text catalogue: PoR's keys (<see cref="PorTextCatalog"/>) at Curse's GAME.OVR
/// offsets. Built by <c>tools/scripts/cotab_text_catalog.py</c>: each PoR key's printing routine is paired with its Curse
/// partner (docs/re/cotab-routine-ledger.md) and the key takes the string that partner references with PoR's bytes;
/// "content" = the one string in Curse's overlay with PoR's bytes, "accepted" = other wording for the same job, read in
/// both routines. PoR's START.EXE strings (the status panel, Guard, the heal message, the member pick) sit in Curse's
/// overlay unit <c>tpov_00ed</c>, so every entry is a GAME.OVR offset. Keys left out (PoR-only, other wording, not
/// found: docs/re/cotab-program-tables.md §1) are absent. Only offsets, no text.
/// </summary>
public static class CotabTextCatalog
{
    /// <summary>Size of the v1.3 GAME.OVR (<c>FBOV</c>) the offsets belong to.</summary>
    public const int V13OverlaySize = 272137;

    public static readonly IReadOnlyDictionary<string, int> Overlay = new Dictionary<string, int>
    {
        ["Msg.CureAnyway"] = 0x4BA5,
        ["Msg.WillOnlyCost"] = 0x4C1B,
        ["Msg.GoldPieces"] = 0x4C2C,
        ["Msg.PayForCure"] = 0x4C3A,
        ["Msg.TempleNoMoney"] = 0x4C48,
        ["Msg.IsCured"] = 0x4C5A,
        ["Msg.HowCanWeHelp"] = 0x5662,
        ["Msg.NotBlind"] = 0x4DD4,
        ["Msg.NotDiseased"] = 0x4E77,
        ["Msg.NotDead"] = 0x5191,
        ["Msg.NotPoisoned"] = 0x53DB,
        ["Msg.NotCursed"] = 0x54CB,
        ["Msg.NotStoned"] = 0x55B7,
        ["Msg.TempleMoneyLeft"] = 0x58D1,
        ["Msg.TempleGoBack"] = 0x591C,
        ["Msg.LostDuel"] = 0x6673, // hand: the summary tpov_0045:0abc's lost line, also outside a duel
        ["Duel.CopyName"] = 0x9C6D, // CALL $8000's copy (the mirror duel routine's string assign)
        ["Msg.WonDuel"] = 0x668C,
        ["Msg.PartyWon"] = 0x66A3,
        ["Msg.PartyFled"] = 0x665F,
        ["Msg.FoundTreasure"] = 0x66B6,
        ["Msg.DuelistReceives"] = 0x66D4,
        ["Msg.EachReceives"] = 0x66EA,
        ["Msg.ExperiencePoints"] = 0x6703,
        ["Msg.PressEnter"] = 0x6716,
        ["Msg.ItemsHeader"] = 0x699B,
        ["Msg.TakePrompt"] = 0x6B93,
        ["Msg.TreasureLeft"] = 0x6CF0,
        ["Msg.ClaimTreasure"] = 0x6D10,
        ["Msg.MonstersRejoice"] = 0x73CF,
        ["Msg.ShareContinue"] = 0x7168,
        ["Msg.NpcHidesShare"] = 0x7145, // Curse's own: the NPC share line tpov_0045:150e, in four parts
        ["Msg.NpcHis"] = 0x7157,
        ["Msg.NpcHer"] = 0x7163,
        ["Msg.NpcShareEnd"] = 0x715B,
        ["EffectMsg.CotabSnakes"] = 0xFFAB, // Curse own: the effect handlers tpov_0064 (cotab-spells.md §10)
        ["EffectMsg.CotabStupid"] = 0x11465,
        ["EffectMsg.CotabLostSpell"] = 0x1146F,
        ["EffectMsg.CotabUnaffected"] = 0x115AB,
        ["EffectMsg.CotabRunsAway"] = 0x10892,
        ["EffectMsg.CotabConfused"] = 0x1089C,
        ["EffectMsg.CotabBerserk"] = 0x108A8,
        ["EffectMsg.CotabEnraged"] = 0x108B5,
        ["EffectMsg.CotabZapped"] = 0x12850,
        ["EffectMsg.CotabDispelled"] = 0x128DF,
        ["EffectMsg.CotabResistsDispelEvil"] = 0x128EC,
        ["EffectMsg.CotabSuffocates"] = 0x10255,
        ["EffectMsg.CotabGoesBerzerk"] = 0x1168D,
        ["EffectMsg.CotabParalyzed"] = 0x123FD,
        ["EffectMsg.CotabEngulfs"] = 0x17391,
        ["EffectMsg.CotabHugs"] = 0x17B6E,
        ["EffectMsg.CotabFlameType"] = 0x32BBE,
        ["EffectMsg.CotabHotCold"] = 0x32BCB,
        ["EffectMsg.CotabAbortSpell"] = 0x32BE2,
        ["EffectMsg.CotabAbortYesNo"] = 0x32BF0,
        ["EffectMsg.CotabMiscasts"] = 0x2F26B,
        ["EffectMsg.CotabTeleports"] = 0x328DC, // Curse own: Dimension Door tpov_00c2:4931 (cotab-spells.md §15)
        ["EffectMsg.CotabDeadlyCloud"] = 0x32F30, // Cloud Kill tpov_00c2:4f95
        // Curse's monster specials tpov_00c2:585e–:62a4 and the rays tpov_008d:42f2 (cotab-spells.md §10)
        ["EffectMsg.CotabGazes"] = 0x337F3,
        ["EffectMsg.CotabReflects"] = 0x337FC,
        ["EffectMsg.CotabStoned"] = 0x33809,
        ["EffectMsg.CotabBreathes"] = 0x33A08,
        ["EffectMsg.CotabSpitsAcid"] = 0x33B82,
        ["EffectMsg.CotabSpitsAndMisses"] = 0x33B8D,
        ["EffectMsg.CotabBreathesAcid"] = 0x33CCB,
        ["EffectMsg.CotabBreathesFire"] = 0x33EAB,
        ["EffectMsg.CotabBitesFire"] = 0x34038,
        ["EffectMsg.CotabThrowsLightning"] = 0x34155,
        ["EffectMsg.CotabIsParalyzed"] = 0x3424C,
        ["EffectMsg.CotabDisintegrateRay"] = 0x175E3,
        ["EffectMsg.CotabDisintegrated"] = 0x175FC,
        ["EffectMsg.CotabStoneRay"] = 0x1760E,
        ["EffectMsg.CotabRayStoned"] = 0x17629,
        ["EffectMsg.CotabDeathRay"] = 0x17633,
        ["EffectMsg.CotabRayKilled"] = 0x17645,
        ["EffectMsg.CotabWoundsYou"] = 0x1764F,
        ["Msg.PressAnyKey"] = 0x7405,
        ["Msg.PartyKilled"] = 0x3222,
        ["Msg.DamageContinue"] = 0x323E,
        ["Msg.DamageDies"] = 0xA28D,
        ["Msg.DamageHitFor"] = 0xA295,
        ["Msg.DamagePoints"] = 0xA2A2,
        ["Msg.DamageHitContinue"] = 0xA2B5,
        ["Msg.ShopOverloaded"] = 0x7A3C,
        ["Msg.ShopNoMoney"] = 0x7B5D,
        ["Msg.ShopMoneyLeft"] = 0x7D64,
        ["Msg.ShopGoBack"] = 0x7DB7,
        ["Msg.MakesCamp"] = 0x1B34A,
        ["Msg.CampPrompt"] = 0x1B382, // hand: "Camp:" with no trailing space (PoR's has one); the items follow at column 5 (DOSBox-X s121)
        ["Msg.QuitToDos"] = 0x1B388,
        ["Msg.NoAreaMapHere"] = 0x18902,
        ["Msg.EncounterMenuParley"] = 0x2969,
        ["Msg.EncounterMenuAdvance"] = 0x2985,
        ["Msg.BothSidesWait"] = 0x29A2,
        ["Msg.MonstersFlee"] = 0x29B3,
        ["Msg.ParleyAttitudes"] = 0x309D,
        ["Msg.HmenuButton"] = 0x1972, // accepted
        ["Msg.HmenuEnter"] = 0x1996,
        ["Msg.NoMagicHere"] = 0x192A4,
        ["Msg.NoCondition"] = 0x192C4,
        ["Msg.CondCast"] = 0x192DB,
        ["Msg.CondMemorise"] = 0x192EB,
        ["Msg.CondScribe"] = 0x192FB,
        ["Msg.NoSpellsMemorised"] = 0x1942B,
        ["Msg.CanMemorise"] = 0x194FB,
        ["Msg.ClericSpells"] = 0x19509,
        ["Msg.DruidSpells"] = 0x1951C,
        ["Msg.MageSpells"] = 0x1952F,
        ["Msg.MemoriseThese"] = 0x19878, // content
        ["Msg.CannotMemorise"] = 0x19890,
        ["Msg.MemoriseTheseAgain"] = 0x198AB,
        ["Msg.ScribeThese"] = 0x19A77,
        ["Msg.NoCopyableScrolls"] = 0x19A8D,
        ["Msg.AlreadyKnow"] = 0x19AA5,
        ["Msg.AlreadyScribing"] = 0x19AC1,
        ["Msg.CannotScribe"] = 0x19AE4, // content
        ["Msg.ScribeTheseAgain"] = 0x19B03, // content
        ["Msg.Funky"] = 0x19E80,
        ["Msg.NoSpellEffects"] = 0x19F93,
        ["Msg.PartyOrder"] = 0x1A792,
        ["Msg.HasBeenSelected"] = 0x1A7C0,
        ["Msg.QuitToDosDrop"] = 0x1A8C9,
        ["Msg.WillBeGone"] = 0x1A8D7,
        ["Msg.DropFromParty"] = 0x1A8E4,
        ["Msg.BidsFarewell"] = 0x1A8F6,
        ["Msg.DumpedInDitch"] = 0x1A908,
        ["Msg.SighOfRelief"] = 0x1A91D,
        ["Msg.GameSpeedIs"] = 0x1AA82,
        ["Msg.SpeedRange"] = 0x1AA90,
        ["Msg.Faster"] = 0x1AAA7,
        ["Msg.Slower"] = 0x1AAAF,
        ["Msg.SpeedExit"] = 0x1AAB7,
        ["Msg.GameSpeedPrompt"] = 0x1AABD,
        ["Msg.AlterPrompt"] = 0x1AC65,
        ["Msg.PicsExit"] = 0x1ACA1,
        ["Msg.CotabPicsOn"] = 0x1AC6D, // hand: Alter's Pics tpov_009d:1d38 (CS:1CFF–1D32), Curse's own words
        ["Msg.CotabAnimationOn"] = 0x1AC77,
        ["Msg.CotabAnimationOff"] = 0x1AC86,
        ["Msg.CotabPicsOff"] = 0x1AC96,
        ["Msg.RestTime"] = 0x2B35E,
        ["Msg.RestMenu"] = 0x2B460, // hand: the rest-time menu tpov_00b6:0751 (CS:070A), Curse's own words and keys
        ["Msg.PartyHealed"] = 0x2B5DD,
        ["Msg.HasMemorised"] = 0x2B6A8,
        ["Msg.HasScribed"] = 0x2B76C,
        ["Msg.StopResting"] = 0x2BA11,
        ["Msg.Interrupted"] = 0x2BA20, // accepted
        ["Msg.SaveWhich"] = 0x1F5AB,
        ["Msg.SaveSlots"] = 0x1F5BD,
        ["Msg.Saving"] = 0x1F673,
        ["Msg.SpellsWord"] = 0x2A4D1,
        ["Msg.InMemory"] = 0x2A486,
        ["Msg.InSpellBook"] = 0x2A490, // "in Grimoire" (tpov_00af:347c kind 1)
        ["Msg.OnScroll"] = 0x2A49C,
        ["Msg.OnScrolls"] = 0x2A4A6,
        ["Msg.ToBeMemorised"] = 0x2A4BB, // "to Memorize" (kind 5); kind 4's "to Choose" 0x2A4B1 is Hall.ToChooseFrom
        ["Msg.ToBeScribed"] = 0x2A4C7, // "to Scribe" (kind 6)
        ["Msg.ChooseSpell"] = 0x2E177,
        ["Msg.CastAction"] = 0x2E13C,
        ["Msg.MemoriseAction"] = 0x2E141,
        ["Msg.ScribeAction"] = 0x2E14A,
        ["Msg.CastOnWhom"] = 0x2F0EF,
        ["Msg.CombatOnly"] = 0x2F21F, // "can't be cast here..." (tpov_00c2:12e1, the first string, then Lose it?; s151)
        ["Msg.LoseIt"] = 0x2F235,
        ["Msg.ThatItem"] = 0x2F23F,
        ["Msg.CombatOnlyItem"] = 0x2F249,
        ["Msg.UseIt"] = 0x2F262,
        ["Msg.Casts"] = 0x2F274,
        ["Msg.Age"] = 0x2709A,
        ["Msg.Str"] = 0x2709F,
        ["Msg.Int"] = 0x270A4,
        ["Msg.Wis"] = 0x270A9,
        ["Msg.Dex"] = 0x270AE,
        ["Msg.Con"] = 0x270B3,
        ["Msg.Cha"] = 0x270B8,
        ["Msg.Level"] = 0x270BD,
        ["Msg.Exp"] = 0x270C5,
        ["Msg.Status"] = 0x270D7,
        ["Msg.Encumbrance"] = 0x276D6,
        ["Msg.Movement"] = 0x276E8,
        ["Msg.NpcTag"] = 0x27094,
        ["Msg.WeaponLabel"] = 0x270CA,
        ["Msg.ArmorLabel"] = 0x270D1,
        ["Msg.AcLabel"] = 0x276AA,
        ["Msg.HpLabel"] = 0x276B1,
        ["Msg.Thac0Label"] = 0x276B8,
        ["Msg.DamageLabel"] = 0x276C7,
        ["Msg.MustBeUnreadied"] = 0x27ECE,
        ["Msg.ScribeWarning"] = 0x27EE0,
        ["Msg.OkayToLose"] = 0x27F06,
        ["Msg.IllGiveYou"] = 0x297BC,
        ["Msg.GoldPiecesForYour"] = 0x297CB,
        ["Msg.IsItADeal"] = 0x297E2, // the sell routine's own copy (tpov_00af:27c2), between GoldPiecesForYour and Sold; the 0x29A24 copy is IdentifyDeal (s151)
        ["Msg.Sold"] = 0x297F1, // content
        ["Msg.SoldOverloaded"] = 0x297F7, // content
        ["Msg.IdentifyOffer"] = 0x299FC,
        ["Msg.IdentifyDeal"] = 0x29A24,
        ["Msg.IdentifyNoMoney"] = 0x29A33,
        ["Msg.NothingNew"] = 0x29A44,
        ["Msg.LooksLike"] = 0x29A6A,
        ["Msg.TradeWithWhom"] = 0x2915D,
        ["Msg.TradeOverloaded"] = 0x2916E,
        ["Msg.TradeTo"] = 0x29C57, // content
        ["Msg.TradeSelectCoin"] = 0x29C63, // neighbours: between TradeTo and TradeHowMuch, as PoR's (s117)
        ["Msg.TradeHowMuch"] = 0x29C80,
        ["Msg.WillYouTrade"] = 0x29C8A,
        ["Msg.MoneyToPool"] = 0x2BE8D,
        ["Msg.Overloaded"] = 0x2C0F9,
        ["Msg.CoinGems"] = 0x2C80B,
        ["Msg.CoinGold"] = 0x2C811,
        ["Msg.CoinPlatinum"] = 0x2C817,
        ["Msg.CoinElectrum"] = 0x2C821,
        ["Msg.CoinSilver"] = 0x2C82B,
        ["Msg.CoinCopper"] = 0x2C833,
        ["Msg.CoinJewelry"] = 0x2C83B,
        ["Msg.SelectCoin"] = 0x2C96D, // neighbours: before HowMuch, as PoR's (s117)
        ["Msg.HowMuch"] = 0x2C989,
        ["Msg.WillYouTake"] = 0x2C993,
        ["Msg.NoGems"] = 0x2D4EF,
        ["Msg.OneGem"] = 0x2D502,
        ["Msg.Gems"] = 0x2D507,
        ["Msg.OneJewel"] = 0x2D50D,
        ["Msg.Jewels"] = 0x2D51F,
        ["Msg.FineCollection"] = 0x2D532,
        ["Msg.GemsItem"] = 0x2D551,
        ["Msg.JewelryItem"] = 0x2D558,
        ["Msg.AppraisePrompt"] = 0x2D568,
        ["Msg.GemValued"] = 0x2D574,
        ["Msg.YouCan"] = 0x2D59E,
        ["Msg.JewelValued"] = 0x2D5A9,
        ["CombatMsg.Blocked"] = 0xB06F, // "can't go there" (tpov_0057:0b26, Move: a step over +6); PoR's word is "Blocked" (s151)
        ["CombatMsg.MenuMove"] = 0xAC73,
        ["CombatMsg.MenuViewAim"] = 0xAC79,
        ["CombatMsg.MenuUse"] = 0xAC83,
        ["CombatMsg.MenuCast"] = 0xAC88,
        ["CombatMsg.MenuTurn"] = 0xAC8E,
        ["CombatMsg.MenuQuickDone"] = 0xAC94,
        ["CombatMsg.MagicOn"] = 0xA91F,
        ["CombatMsg.MagicOff"] = 0xA928,
        ["CombatMsg.DoesNotWork"] = 0xA932,
        ["CombatMsg.GodsIntervene"] = 0x17C2D,
        ["CombatMsg.TeammateDying"] = 0xAEE3,
        ["CombatMsg.ContinueBattle"] = 0xAEFA,
        ["CombatMsg.MoveLeft"] = 0xB04C,
        ["CombatMsg.Flee"] = 0xB069,
        ["CombatMsg.NotWithThatWeapon"] = 0xB446,
        ["CombatMsg.DoneGuard"] = 0xB514,
        ["CombatMsg.DoneDelayQuit"] = 0xB51B,
        ["CombatMsg.DoneBandage"] = 0xB527,
        ["CombatMsg.DoneSpeedExit"] = 0xB530,
        ["CombatMsg.IsBandaged"] = 0x3A9F8,
        ["CombatMsg.GameSpeed"] = 0xB72B,
        ["CombatMsg.Slower"] = 0xB73D,
        ["CombatMsg.Faster"] = 0xB745,
        ["CombatMsg.SpeedExit"] = 0xB74D,
        ["CombatMsg.Backstabs"] = 0x135B9,
        ["CombatMsg.SlaysHelpless"] = 0x135C5,
        ["CombatMsg.Attacks"] = 0x135D4,
        ["CombatMsg.FromBehind"] = 0x135DC,
        ["CombatMsg.HittingFor"] = 0x135FF,
        ["CombatMsg.Point"] = 0x1360C,
        ["CombatMsg.Points"] = 0x13614,
        ["CombatMsg.OfDamage"] = 0x1361D,
        ["CombatMsg.AndMisses"] = 0x13627,
        ["CombatMsg.LostSpell"] = 0x13632,
        ["CombatMsg.GoesDown"] = 0x1363F,
        ["CombatMsg.AndIsDying"] = 0x13649,
        ["CombatMsg.IsKilled"] = 0x13676,
        ["CombatMsg.GotAway"] = 0x14068,
        ["CombatMsg.EscapeBlocked"] = 0x14071,
        ["CombatMsg.Sweeps"] = 0x1429E,
        ["CombatMsg.TurnsUndead"] = 0x14556,
        ["CombatMsg.IsTurned"] = 0x14566,
        ["CombatMsg.IsDestroyed"] = 0x14570,
        ["CombatMsg.NothingHappens"] = 0x1457D,
        ["CombatMsg.CampOnlySpell"] = 0x15AB6,
        ["CombatMsg.BeginsCasting"] = 0x15AC6,
        ["CombatMsg.AttackAlly"] = 0x16279,
        ["CombatMsg.Range"] = 0x16358,
        ["CombatMsg.Target"] = 0x16364,
        ["CombatMsg.AimNextPrevManual"] = 0x1636C,
        ["CombatMsg.AimCenterExit"] = 0x1637E,
        ["CombatMsg.AimPrompt"] = 0x1638A,
        ["CombatMsg.UseCursorKeys"] = 0x166EA,
        ["CombatMsg.Casts"] = 0x2F274,
        ["CombatMsg.CastsASpell"] = 0x3442D,
        ["CombatMsg.SpellLabel"] = 0x3443B,
        ["CombatMsg.YesNo"] = 0x3D24A,
        ["CombatMsg.AlreadyTargeted"] = 0x15583,
        ["CombatMsg.AbortSpell"] = 0x2F27A,
        ["CombatMsg.SpellAborted"] = 0x2F288,
        ["CombatMsg.ViewItems"] = 0x27B80,
        ["CombatMsg.ViewSpells"] = 0x27B87,
        ["CombatMsg.ViewTrade"] = 0x27B8F,
        ["CombatMsg.ViewDrop"] = 0x27B96,
        ["CombatMsg.ViewHeal"] = 0x27B9C, // tpov_00af:0b3f, the paladin's Heal (tpov_00af:0b70)
        ["CombatMsg.ViewCure"] = 0x27BA2, // tpov_00af:0b45, the paladin's Cure
        // Heal's and Cure's own pools (tpov_00af:36ae / :37b8; s116, read from the disassembly of :36d7 / :37ec)
        ["CombatMsg.ViewHealWhom"] = 0x2A70B, // tpov_00af:36ae, the member pick's prompt
        ["CombatMsg.ViewHealed"] = 0x2A717, // :36ba, name + it on row 24 (tpov_00ed:172c)
        ["CombatMsg.ViewHealUnaffected"] = 0x2A725, // :36c8
        ["CombatMsg.ViewCureWhom"] = 0x2A815, // :37b8
        ["CombatMsg.ViewNotDiseased"] = 0x2A821, // :37c4, the panel line under the name (tpov_00ed:1788)
        ["CombatMsg.ViewCureAnyway"] = 0x2A831, // :37d4, the yes/no's text (tpov_0104:11e4)
        ["CombatMsg.ViewCured"] = 0x2A83F, // :37e2, name + it on row 24
        ["CombatMsg.ViewExit"] = 0x27BA8,
        ["CombatMsg.ItemsReady"] = 0x2856B,
        ["CombatMsg.ItemsUse"] = 0x28571,
        ["CombatMsg.ItemsTrade"] = 0x28576,
        ["CombatMsg.ItemsDrop"] = 0x2857D,
        ["CombatMsg.ItemsHalve"] = 0x28583,
        ["CombatMsg.ItemsJoin"] = 0x2858A,
        ["CombatMsg.ItemsSell"] = 0x28590,
        ["CombatMsg.ItemsId"] = 0x28596,
        ["CombatMsg.ItemsTitle"] = 0x2859A,
        ["CombatMsg.ItemsHeading"] = 0x285A0,
        ["CombatMsg.MustBeReadied"] = 0x285AB,
        ["CombatMsg.Your"] = 0x285BB,
        ["CombatMsg.GoneForever"] = 0x285C1,
        ["CombatMsg.DropIt"] = 0x285D6,
        ["CombatMsg.MustBeUnreadied"] = 0x27ECE,
        ["CombatMsg.ScribeWarning"] = 0x27EE0,
        ["CombatMsg.OkayToLose"] = 0x27F06,
        ["CombatMsg.Cursed"] = 0x28EF7,
        ["CombatMsg.WrongClass"] = 0x28F03,
        ["CombatMsg.AlreadyUsing"] = 0x28F0F,
        ["CombatMsg.HandsFull"] = 0x28F1E,
        ["CombatMsg.CannotHalve"] = 0x29221,
        ["CombatMsg.UsesAnItem"] = 0x294BC,
        ["CombatMsg.ItemLabel"] = 0x294C9,
        ["CombatMsg.SelectCoin"] = 0x29FBD, // accepted
        ["CombatMsg.HowMuch"] = 0x29FDA,
        ["CombatMsg.WillYouDrop"] = 0x29FE4,
        ["CombatMsg.FleesInPanic"] = 0xBA77,
        ["CombatMsg.AiMagicOn"] = 0xCC91,
        ["CombatMsg.AiMagicOff"] = 0xCC9A,
        ["CombatMsg.ForcedToFlee"] = 0xCD9D,
        ["CombatMsg.Surrenders"] = 0xCDAF,
        ["CombatMsg.CruelBlow"] = 0x135EB,
        ["CombatMsg.AiMoveLeft"] = 0xC3F0,
        ["CombatMsg.Takes"] = 0x36F1F,
        ["CombatMsg.PointsOfDamage"] = 0x36F26,
        ["CombatMsg.TakesOnePoint"] = 0x36F39,
        ["CombatMsg.FromFire"] = 0x36F52,
        ["CombatMsg.FromCold"] = 0x36F5C,
        ["CombatMsg.FromElectricity"] = 0x36F66,
        ["CombatMsg.FromAcid"] = 0x36F77,
        ["CombatMsg.FromMagic"] = 0x36F81,
        ["CombatMsg.SpellLostSpell"] = 0x36F8C,
        ["CombatMsg.SpellGoesDown"] = 0x36F99,
        ["CombatMsg.SpellAndIsDying"] = 0x36FA3,
        ["CombatMsg.SpellIsKilled"] = 0x36FD2,
        ["CombatMsg.Unaffected"] = 0x372F5,
        ["CombatMsg.HandlerGazes"] = 0x337F3,
        ["CombatMsg.HandlerGazeReflected"] = 0x337FC,
        ["CombatMsg.HandlerStoned"] = 0x33809,
        ["CombatMsg.HandlerBreathes"] = 0x33A08,
        ["CombatMsg.HandlerSpitsAcid"] = 0x122D2,
        ["CombatMsg.BattleBegins"] = 0xF349,
        ["CombatMsg.StatusPoisonDeath"] = 0x103ED,
        ["CombatMsg.StatusCollapses"] = 0x1077B,
        ["CombatMsg.Poisoned"] = 0x112D8,
        ["CombatMsg.StatusPoisonKilled"] = 0x112E4,
        ["CombatMsg.StatusFallsDead"] = 0x11CE2,
        ["CombatMsg.StatusRevivedEnemy"] = 0x374C8,
        ["CombatMsg.StatusRevived"] = 0x374DC,
        ["CombatMsg.HandlerAirClears"] = 0x10AE9,
        ["CombatMsg.HandlerSilenced"] = 0x1038C,
        ["CombatMsg.HandlerGainsItem"] = 0x1045C,
        ["CombatMsg.HandlerLostImage"] = 0x10618,
        ["CombatMsg.HandlerCoughing"] = 0x106C3,
        ["CombatMsg.HandlerAges"] = 0x10A87,
        ["CombatMsg.HandlerAvoids"] = 0x10DE3,
        ["CombatMsg.HandlerWeakened"] = 0x10F13,
        ["CombatMsg.HandlerParalyzed"] = 0x11388,
        ["CombatMsg.SpellReduced"] = 0x300DE,
        ["CombatMsg.SpellEffectRemoved"] = 0x36666,
        ["CombatMsg.SpellCloudFormed"] = 0x30788,
        ["CombatMsg.SpellBlindnessCured"] = 0x30F71,
        ["CombatMsg.SpellMagicDispelled"] = 0x3118D,
        ["CombatMsg.SpellCurseLifted"] = 0x31597,
        ["CombatMsg.SpellItemUncursed"] = 0x315A4, // neighbours: after SpellCurseLifted, as PoR's; other wording (s117)
        ["CombatMsg.SpellLevelRestored"] = 0x31D11,
        ["EffectMsg.Blessed"] = 0x2FD0A,
        ["EffectMsg.Cursed"] = 0x2FD3C,
        ["EffectMsg.Affected"] = 0x2FDE3,
        ["EffectMsg.Protected"] = 0x2FE1C,
        ["EffectMsg.ColdResistant"] = 0x2FE56,
        ["EffectMsg.Charmed"] = 0x2FED8,
        ["EffectMsg.Friendly"] = 0x30183,
        ["EffectMsg.Shielded"] = 0x3022D,
        ["EffectMsg.Asleep"] = 0x302AE, // content
        ["EffectMsg.Held"] = 0x303F1, // content
        ["EffectMsg.FireResistant"] = 0x3044A,
        ["EffectMsg.Silenced"] = 0x30489,
        ["EffectMsg.SlowPoison"] = 0x304C2,
        ["EffectMsg.SnakeCharm"] = 0x30577,
        ["EffectMsg.Invisible"] = 0x3067C,
        ["EffectMsg.Knock"] = 0x306B6,
        ["EffectMsg.Duplicated"] = 0x306EF,
        ["EffectMsg.Weakened"] = 0x3074F,
        ["EffectMsg.Animated"] = 0x30DC2,
        ["EffectMsg.Blind"] = 0x30FB6,
        ["EffectMsg.Diseased"] = 0x310A2,
        ["EffectMsg.Praying"] = 0x31544,
        ["EffectMsg.BestowCurse"] = 0x316BF,
        ["EffectMsg.Blinking"] = 0x316FD,
        ["EffectMsg.Hasted"] = 0x31907,
        ["EffectMsg.Slowed"] = 0x31CD9,
        ["EffectMsg.Speedy"] = 0x31ED7,
        ["EffectMsg.Paralyzed"] = 0x32033,
        ["EffectMsg.CotabTerror"] = 0x32A7A, // Fear tpov_00c2:4ae2
        ["EffectMsg.CotabClumsy"] = 0x32D97, // Fumble :4df6
        ["EffectMsg.CotabEntangled"] = 0x32663, // Entangle :46bb
        ["EffectMsg.CotabHighlighted"] = 0x3271D, // Faerie Fire :4777
        ["EffectMsg.HealedBy62"] = 0x3206D, // spells 62 and 99 (a second copy at 0x3379C)
        ["EffectMsg.InvisibleItem"] = 0x320C4,
        ["EffectMsg.Coughs"] = 0x35E27,
        ["EffectMsg.Nausea"] = 0x35E37,
        ["PartyMsg.ChooseFunction"] = 0x20111,
        ["PartyMsg.QuitToDos"] = 0x20164,
        ["PartyMsg.PickRace"] = 0x206B3,
        ["PartyMsg.SaveNoRoom"] = 0x1F5FD, // the save writer tpov_00a1:3f5e's disk-space refusal (s122)
        ["PartyMsg.PickSelect"] = 0x206C1, // Create's lists: the word handed to the list menu tpov_0104:0e9f (s122)
        ["PartyMsg.PickGender"] = 0x206C8,
        ["PartyMsg.PickClass"] = 0x206D4,
        ["PartyMsg.PickAlignment"] = 0x206DF,
        ["PartyMsg.CharacterName"] = 0x2071F,
        ["PartyMsg.Drop"] = 0x2255C,
        ["PartyMsg.Forever"] = 0x22562,
        ["PartyMsg.AreYouSure"] = 0x2256D,
        ["PartyMsg.YouDump"] = 0x2257C,
        ["PartyMsg.OutBack"] = 0x22586,
        ["PartyMsg.BidsFarewell"] = 0x22591,
        ["PartyMsg.SighOfRelief"] = 0x225A5,
        ["PartyMsg.CantModify"] = 0x227F0,
        ["PartyMsg.ModifyPrompt"] = 0x22804, // accepted
        ["PartyMsg.KeepExit"] = 0x2280D,
        ["PartyMsg.AddPrompt"] = 0x235BF,
        ["PartyMsg.IconOld"] = 0x23E3B,
        ["PartyMsg.IconFrames"] = 0x23E3F,
        ["PartyMsg.IconNew"] = 0x23E4E,
        ["PartyMsg.IconSmall"] = 0x23E52,
        ["PartyMsg.IconLarge"] = 0x23E58,
        ["PartyMsg.IconHair"] = 0x23E71,
        ["PartyMsg.IconFace"] = 0x23E76,
        ["PartyMsg.IconOk"] = 0x23E9B,
        ["PartyMsg.IconNoColour"] = 0x23E5F, // the icon editor tpov_00a7:3ec6: color-1 / color-2 refused on CGA (DS:5000 = 0)
        ["PartyMsg.LoadWhich"] = 0x1EE80,
        // The start menu tpov_00a7:01cc and its entries (docs/re/cotab-start-menu.md), Curse's own (no PoR pair)
        ["PartyMsg.QuitUnsaved"] = 0x20171, // Exit's second question
        ["PartyMsg.AddFrom"] = 0x23595, // Add's source menu: its prompt and its words (tpov_00a7:3648)
        ["PartyMsg.AddSources"] = 0x235A6,
        ["PartyMsg.AddWord"] = 0x235D1,
        ["PartyMsg.AddMark"] = 0x235D6,
        ["PartyMsg.AddSavedGame"] = 0x1B7AB, // the list scan tpov_00a1:008b: a *.SAV row's note before the slot letter (s120)
        ["PartyMsg.AddPaladinEvil"] = 0x235D9, // Add's three refusals
        ["PartyMsg.AddRangers"] = 0x235FD,
        ["PartyMsg.AddNoEvil"] = 0x23617,
        ["PartyMsg.Overwrite"] = 0x1C506, // the roster writer tpov_00a1:0dfc: overwrite question, new name
        ["PartyMsg.OverwriteEnd"] = 0x1C511,
        ["PartyMsg.NewFileName"] = 0x1C514,
        ["PartyMsg.Reroll"] = 0x20710, // Create tpov_00a7:0752: the roll's question and the save question around the name
        ["PartyMsg.SaveCharacter"] = 0x20730,
        ["PartyMsg.SaveCharacterEnd"] = 0x20736,
        // The introduction's credits page tpov_0039:01dd, in the order of the unit's constants (Core CotabIntro.CreditLines
        // holds the positions; s117)
        ["CotabIntro.0"] = 0x129,
        ["CotabIntro.1"] = 0x14E,
        ["CotabIntro.2"] = 0x152,
        ["CotabIntro.3"] = 0x15D,
        ["CotabIntro.4"] = 0x161,
        ["CotabIntro.5"] = 0x16C,
        ["CotabIntro.6"] = 0x181,
        ["CotabIntro.7"] = 0x18B,
        ["CotabIntro.8"] = 0x18F,
        ["CotabIntro.9"] = 0x1A1,
        ["CotabIntro.10"] = 0x1B2,
        ["CotabIntro.11"] = 0x1C7,
        ["CotabIntro.12"] = 0x1D7,
        ["CotabIntro.13"] = 0x1E4,
        ["CotabIntro.14"] = 0x1F1,
        ["CotabIntro.15"] = 0x1FC,
        ["CotabIntro.16"] = 0x20C,
        ["CotabIntro.17"] = 0x219,
        ["CotabIntro.18"] = 0x227,
        ["CotabIntro.19"] = 0x233,
        ["CotabIntro.20"] = 0x241,
        ["CotabIntro.21"] = 0x24A,
        ["CotabIntro.22"] = 0x255,
        ["CotabIntro.23"] = 0x262,
        ["CotabIntro.24"] = 0x26F,
        ["CotabIntro.25"] = 0x279,
        ["CotabIntro.26"] = 0x286,
        ["CotabIntro.27"] = 0x293,
        ["CotabIntro.28"] = 0x2A0,
        ["CotabIntro.29"] = 0x2AB,
        ["PartyMsg.FreeTrainingOn"] = 0x20190, // the start menu's J (OVR 0x2064D): DS:75A1 set / cleared
        ["PartyMsg.FreeTrainingOff"] = 0x201A1,
        ["PartyMsg.ChangeHeading"] = 0x3BB0D, // H, the class change tpov_00fe:0eed: the list's heading and prompt word,
        ["PartyMsg.ChangeNotQualified"] = 0x3BB1C, // the refusal after the name, the message around the class name
        ["PartyMsg.ChangeSelect"] = 0x3BB2F,
        ["PartyMsg.ChangeIsNow"] = 0x3BB36,
        ["PartyMsg.ChangeIsNowEnd"] = 0x3BB4B,
        // The camp Display's labels (tpov_009d:103a, strings CS:0F1A..): key n is the label of the id at index n of
        // CampSpells.AllLabelledEffects (4, 7, 27, 31, 35, 44, 50, 54, 55, 59, 61, 71, 72, 89, then Curse's 63, 68, 69, 73, 77).
        ["EffectLabel.0"] = 0x19E88, // id 4 Dispel Evil
        ["EffectLabel.1"] = 0x19E94, // 7 Faerie Fire
        ["EffectLabel.2"] = 0x19EA0, // 27 Fumbling
        ["EffectLabel.3"] = 0x19EA9,
        ["EffectLabel.4"] = 0x19EB2, // 35 Confused
        ["EffectLabel.6"] = 0x19EC9, // 50 Hot Fire Shield
        ["EffectLabel.7"] = 0x19ED9, // 54 Cold Fire Shield
        ["EffectLabel.14"] = 0x19F10, // 63 Minor Globe of Invulnerability
        ["EffectLabel.15"] = 0x19F2F, // 68 enfeebled
        ["EffectLabel.16"] = 0x19F39, // 69 invisible to animals
        ["EffectLabel.17"] = 0x19F64, // 73 protected from dragon breath
        ["EffectLabel.18"] = 0x19F81, // 77 berserk
        ["EffectLabel.5"] = 0x19EBB,
        ["EffectLabel.8"] = 0x19EEA,
        ["EffectLabel.9"] = 0x19EF3,
        ["EffectLabel.10"] = 0x19F00,
        ["EffectLabel.11"] = 0x19F4E,
        ["EffectLabel.12"] = 0x19F58,
        ["EffectLabel.13"] = 0x19F89,
        ["Hall.ChooseFunction"] = 0x20111,
        ["Hall.QuitToDos"] = 0x20164,
        ["Hall.NotConscious"] = 0x24C2E,
        ["Hall.Costs"] = 0x24C4D,
        ["Hall.WrongClass"] = 0x24C65,
        ["Hall.NotEnoughXp"] = 0x24C84,
        ["Hall.WillBecome"] = 0x24C9A,
        ["Hall.ALevel"] = 0x24CA8,
        ["Hall.AndALevel"] = 0x24CB7,
        ["Hall.WishToTrain"] = 0x24CC4,
        ["Hall.Congratulations"] = 0x24CDB,
        ["Hall.Learn"] = 0x2E151,
        ["Hall.ToChooseFrom"] = 0x2A4B1, // "to Choose": tpov_00af:347c kind 4, training's learn list
        ["Menu.Shop"] = 0x7D18,
        ["Menu.ShopNoMoney"] = 0x7D3F,
        ["Menu.Temple"] = 0x5882,
        ["Menu.TempleNoMoney"] = 0x58AA,
        ["Menu.LootTake"] = 0x6B9A,
        ["Menu.Loot"] = 0x6CA1,
        ["Menu.LootDetect"] = 0x6CB6,
        ["Menu.LootMoney"] = 0x6CC3,
        ["Menu.LootItems"] = 0x6CD8,
        ["Menu.SellKeep"] = 0x2D594,
        ["CombatMsg.PanelHitpoints"] = 0x380BA, // routine (START → overlay)
        ["CombatMsg.PanelAc"] = 0x380C4, // routine (START → overlay)
        ["CombatMsg.PanelHelpless"] = 0x380C7, // routine (START → overlay)
        ["CombatMsg.Guarding"] = 0x39ECF, // routine (START → overlay)
        ["CombatMsg.FullyHealed"] = 0x39B78, // routine (START → overlay)
        ["CombatMsg.PartiallyHealed"] = 0x39B88, // routine (START → overlay)
        ["Pick.Select"] = 0x3A4C1, // routine (START → overlay)
        ["Pick.Exit"] = 0x3A499, // routine (START → overlay)
    };

    /// <summary>The keys paired with PoR's catalogue (<see cref="Overlay"/> keys PoR's catalogue also has).</summary>
    public static int PairedWithPor => Overlay.Keys.Count(k => PorTextCatalog.Overlay.ContainsKey(k) || PorTextCatalog.Image.ContainsKey(k));

    private static ProgramTextCatalog? _cotab13;

    /// <summary>This catalogue as a <see cref="ProgramTextCatalog"/> (Curse DOS v1.3).</summary>
    public static ProgramTextCatalog Cotab13 =>
        _cotab13 ??= new ProgramTextCatalog("cotab-1.3", V13OverlaySize, Overlay, Image);

    /// <summary>Curse's own keys (its start menu and the routines under it: no PoR string to pair them with).</summary>
    public static IReadOnlySet<string> OwnKeys => _own ??= new HashSet<string>(
        Overlay.Keys.Where(k => k is "PartyMsg.QuitUnsaved" or "PartyMsg.Overwrite" or "PartyMsg.OverwriteEnd"
            or "PartyMsg.NewFileName" or "PartyMsg.Reroll" or "PartyMsg.SaveCharacter" or "PartyMsg.SaveCharacterEnd"
            or "PartyMsg.IconNoColour" or "PartyMsg.ChangeHeading" or "PartyMsg.ChangeNotQualified" or "PartyMsg.ChangeSelect"
            or "PartyMsg.ChangeIsNow" or "PartyMsg.ChangeIsNowEnd" or "PartyMsg.PickSelect" or "PartyMsg.SaveNoRoom"
            or "Msg.NpcHidesShare" or "Msg.NpcHis" or "Msg.NpcHer" or "Msg.NpcShareEnd" or "Msg.DruidSpells" || k.StartsWith("Msg.Cotab", StringComparison.Ordinal) || k.StartsWith("PartyMsg.Add", StringComparison.Ordinal) && k != "PartyMsg.AddPrompt"
            || k is "CombatMsg.ViewHeal" or "CombatMsg.ViewCure" || k.StartsWith("CombatMsg.ViewHeal", StringComparison.Ordinal)
            || k.StartsWith("CombatMsg.ViewCure", StringComparison.Ordinal) || k is "CombatMsg.ViewNotDiseased" or "CombatMsg.ViewCured" || k.StartsWith("EffectMsg.Cotab", StringComparison.Ordinal)
            || k.StartsWith(IntroKey, StringComparison.Ordinal) || k is "PartyMsg.FreeTrainingOn" or "PartyMsg.FreeTrainingOff"
            || k is "EffectLabel.14" or "EffectLabel.15" or "EffectLabel.16" or "EffectLabel.17" or "EffectLabel.18")
            .Concat(Image.Keys), StringComparer.Ordinal);

    private static HashSet<string>? _own;

    /// <summary>The data segment's paragraph in the unpacked START.EXE image (DS:xxxx = image 0xABE0 + xxxx).</summary>
    public const int DataSegmentImage = 0xABE0;

    /// <summary>START.EXE data-segment strings (image offsets): the start menu's twelve entries (string[40]s at DS:0553 +
    /// 42·i, the enabled byte after each) and its hotkey line DS:052A; the name tables Create's lists and the character
    /// page (<c>tpov_00af:0081</c>) index with the record byte: the race names DS:0E9E + 10·code (0..7, record 0x74),
    /// the class names DS:0CB8 + 27·code (0..17, 0x75), the genders DS:0F87 + 7·g (0..1, 0x119), the alignments DS:0EEE
    /// + 17·a (0..8, 0x11B) and the status names DS:0FE2 + 13·s (0..9, 0x195); the temple's heal names DS:00BD + 41·k (k = 1..10);
    /// the spell lists' level headings DS:0877 + 41·level (1..9); the icon editor's menu lines DS:0723 + 41·state
    /// (1..5; <c>tpov_00a7:3ec6</c>). Each table ends where the next begins
    /// (the genders end at the coin names DS:0F95, 11 bytes each, whose seventh ends at DS:0FE2); the status table's
    /// entry 10 is empty (docs/re/cotab-program-tables.md §4a).</summary>
    public static readonly IReadOnlyDictionary<string, int> Image = new Dictionary<string, int>(
        Enumerable.Range(0, 12).Select(i => KeyValuePair.Create($"PartyMsg.MenuEntry{i}", DataSegmentImage + 0x553 + 42 * i))
            .Append(KeyValuePair.Create("PartyMsg.CouldntFind", 0x5E97)) // the open root:5eb7's message on a hard disk (s122)
            .Append(KeyValuePair.Create("PartyMsg.CouldntFindEnd", 0x5EA6))
            .Append(KeyValuePair.Create(StartWordKey, 0x0))
            .Append(KeyValuePair.Create(TitlePromptKey, 0x6))
            .Append(KeyValuePair.Create(TitleWordsKey, 0x25))
            .Append(KeyValuePair.Create(DebugWordKey, DataSegmentImage + 0x24EE))
            .Append(KeyValuePair.Create("PartyMsg.MenuHotkeys", DataSegmentImage + 0x52A))
            .Concat(Enumerable.Range(0, 8).Select(c => KeyValuePair.Create($"PartyMsg.Race{c}", DataSegmentImage + 0xE9E + 10 * c)))
            .Concat(Enumerable.Range(0, 18).Select(c => KeyValuePair.Create($"PartyMsg.Class{c}", DataSegmentImage + 0xCB8 + 27 * c)))
            .Concat(Enumerable.Range(0, 2).Select(g => KeyValuePair.Create($"PartyMsg.Gender{g}", DataSegmentImage + 0xF87 + 7 * g)))
            .Concat(Enumerable.Range(0, 9).Select(a => KeyValuePair.Create($"PartyMsg.Alignment{a}", DataSegmentImage + 0xEEE + 17 * a)))
            .Concat(Enumerable.Range(0, 10).Select(k => KeyValuePair.Create($"{StatusKey}{k}", DataSegmentImage + 0xFE2 + 13 * k)))
            .Concat(Enumerable.Range(0, 7).Select(k => KeyValuePair.Create($"{CoinKey}{k}", DataSegmentImage + 0xF95 + 11 * k)))
            .Concat(Enumerable.Range(0, 10).Select(k => KeyValuePair.Create($"{TempleKey}{k}", DataSegmentImage + 0xBD + 41 * (k + 1))))
            .Concat(Enumerable.Range(1, 9).Select(l => KeyValuePair.Create($"{SpellLevelKey}{l}", DataSegmentImage + 0x877 + 41 * l)))
            .Concat(Enumerable.Range(1, 5).Select(s => KeyValuePair.Create($"{IconMenuKey}{s}", DataSegmentImage + 0x723 + 41 * s))));

    /// <summary>The icon editor's five menu lines (string[40]s at DS:0723 + 41·state, states 1..5: main, parts, colours,
    /// size, step; <c>tpov_00a7:3ec6</c>), keys <c>PartyMsg.IconMenu1</c> … <c>5</c> (<see cref="Image"/>).</summary>
    public const string IconMenuKey = "PartyMsg.IconMenu";

    /// <summary>The main program's own constants (START's code segment 0, s117): the start word ParamStr(1) is compared
    /// with (root:0000; equal skips the introduction), the title menu's prompt (root:0006) and its two words (root:0025).
    /// <see cref="DebugWordKey"/>: the word ParamStr(2) is compared with (DS:24EE, copied to DS:8C94 at start-up; equal
    /// skips the code wheel and lets the start menu's J toggle DS:75A1). <see cref="IntroKey"/> + n: the credits page's
    /// texts (<see cref="Overlay"/>).</summary>
    public const string StartWordKey = "PartyMsg.StartWord", TitlePromptKey = "PartyMsg.TitlePrompt",
        TitleWordsKey = "PartyMsg.TitleWords", DebugWordKey = "PartyMsg.DebugWord", IntroKey = "CotabIntro.";

    /// <summary>The name tables' text keys (<see cref="Image"/>), each followed by the record byte's value.</summary>
    public const string RaceKey = "PartyMsg.Race", ClassKey = "PartyMsg.Class", GenderKey = "PartyMsg.Gender",
        AlignmentKey = "PartyMsg.Alignment", StatusKey = "PartyMsg.Status";

    /// <summary>The character page's coin names DS:0F95 + 11·kind (0 Copper .. 4 Platinum, 5 Gems, 6 Jewelry; the money
    /// lines <c>tpov_00af:0596</c> read the table, the immediate 0x0F95 at <c>tpov_00af:05dc</c>), keys
    /// <c>PartyMsg.Coin0</c> … <c>6</c> (<see cref="Image"/>). PoR's page has DS:0FFA (CP, SP, … PP).</summary>
    public const string CoinKey = "PartyMsg.Coin";

    /// <summary>The item name words (string[20]s at DS:1042 + 21·w, w = 1..255, read through the located array:
    /// <see cref="CotabProgram.ItemWords"/>), keys <c>Item.Word1</c> … <c>255</c>; an empty word has no key.</summary>
    public const string ItemWordKey = "Item.Word";

    /// <summary>The temple's ten heal names (string[40]s at DS:00BD + 41·k, k = 1..10; <c>tpov_0042:0b11</c>), keys
    /// <c>Msg.TempleName0</c> … <c>9</c> (<see cref="Image"/>).</summary>
    public const string TempleKey = "Msg.TempleName";

    /// <summary>The spell lists' level headings (string[40]s at DS:0877 + 41·level, levels 1..9; <c>tpov_00c2:0a74</c>),
    /// keys <c>Msg.SpellLevel1</c> … <c>9</c> (<see cref="Image"/>).</summary>
    public const string SpellLevelKey = "Msg.SpellLevel";
}

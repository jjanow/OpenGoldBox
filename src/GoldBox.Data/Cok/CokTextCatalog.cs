using GoldBox.Data.Cotab;
using GoldBox.Data.Por;

namespace GoldBox.Data.Cok;

/// <summary>
/// CoK v1.2's program texts by key (GAME.OVR file offsets of the Pascal strings in the overlay units' code segments;
/// only offsets, no text): every message of the overlay the Client has a key for, under Curse's keys where the two games
/// share the routine and under <c>Cok...</c> keys for CoK's own. A key left out keeps the Client's own wording (the menu
/// lines the shell words itself). How the offsets were found: docs/re/cok-program-tables.md section 1.
/// </summary>
public static class CokTextCatalog
{
    /// <summary>Size of the v1.2 GAME.OVR the offsets belong to.</summary>
    public const int V12OverlaySize = 269031;

    /// <summary>The character page's own names in the class line (<c>tpov_00a8:00a3</c>), each key followed by the record
    /// byte: a cleric's deity (0x5D: DS:1259 + 12·d), a mage's robe (0x5E: DS:12B9 + 7·r), a knight's order (0x5C).</summary>
    public const string DeityKey = "PartyMsg.CokDeity", RobeKey = "PartyMsg.CokRobe", OrderKey = "PartyMsg.CokOrder";

    /// <summary>The title's credits lines, n = 0..28.</summary>
    public const string CreditKey = "PartyMsg.CokCredit";

    public static readonly IReadOnlyDictionary<string, int> Overlay = new Dictionary<string, int>
    {
        // the title's credits page tpov_003b:0267 (unit file base 0xDA; CokTitle.CreditLines has the cells)
        [CreditKey + "0"] = 0x171, [CreditKey + "1"] = 0x190, [CreditKey + "2"] = 0x199, [CreditKey + "3"] = 0x1A8,
        [CreditKey + "4"] = 0x1AC, [CreditKey + "5"] = 0x1B9, [CreditKey + "6"] = 0x1CA, [CreditKey + "7"] = 0x1DF,
        [CreditKey + "8"] = 0x1F1, [CreditKey + "9"] = 0x1FD, [CreditKey + "10"] = 0x20B, [CreditKey + "11"] = 0x216,
        [CreditKey + "12"] = 0x223, [CreditKey + "13"] = 0x231, [CreditKey + "14"] = 0x23A, [CreditKey + "15"] = 0x24B,
        [CreditKey + "16"] = 0x256, [CreditKey + "17"] = 0x263, [CreditKey + "18"] = 0x273, [CreditKey + "19"] = 0x27D,
        [CreditKey + "20"] = 0x28B, [CreditKey + "21"] = 0x298, [CreditKey + "22"] = 0x2A2, [CreditKey + "23"] = 0x2BB,
        [CreditKey + "24"] = 0x2DF, [CreditKey + "25"] = 0x304, [CreditKey + "26"] = 0x313, [CreditKey + "27"] = 0x323,
        [CreditKey + "28"] = 0x331,
        // the character page tpov_00a8:00a3, a knight's order (record 0x5C = 1..3) after the class
        [OrderKey + "1"] = 0x26DB3, // tpov_00a8:0048
        [OrderKey + "2"] = 0x26DC1, // tpov_00a8:0056
        [OrderKey + "3"] = 0x26DCF, // tpov_00a8:0064
        ["CombatMsg.Cursed"] = 0x28BAC,        // tpov_00a8:1e41
        ["CombatMsg.WrongClass"] = 0x28BB8,    // tpov_00a8:1e4d
        ["CombatMsg.AlreadyUsing"] = 0x28BC4,  // tpov_00a8:1e59
        ["CombatMsg.HandsFull"] = 0x28BD3,     // tpov_00a8:1e68
        ["CombatMsg.CokWrongOrder"] = 0x28BE8, // tpov_00a8:1e7d
        ["CombatMsg.CokKenderOnly"] = 0x28BFC, // tpov_00a8:1e91
        ["CombatMsg.AlreadyTargeted"] = 0x17074,      // tpov_0088:230a, the spell's pick tpov_0088:2337
        ["CombatMsg.SotsbCannotTargetSelf"] = 0x1708A, // tpov_0088:2320, the same pick refusing the caster
        ["CombatMsg.CokWantsToKill"] = 0x33FBF, // tpov_00db:0014, the yell tpov_00db:0023 (Fight.CokYelled)
        ["CombatMsg.CokExplodes"] = 0x36316,    // tpov_00db:236b, the death throes tpov_00db:2375
        ["CombatMsg.GodsIntervene"] = 0x18F38, // tpov_0088:41ce, Alt-X tpov_0088:41e2
        ["CombatMsg.SpellEffectRemoved"] = 0x35459, // tpov_00db:14ae, the line of tpov_00db:14b7 (FightSpells.RemoveWithMessage)
        ["CombatMsg.SpellCurseLifted"] = 0x311DD,  // tpov_00ba:35d2, Remove Curse tpov_00ba:35f5 after 14b7's line
        ["CombatMsg.SpellItemUncursed"] = 0x311EA, // tpov_00ba:35df, Remove Curse on a cursed item
        // The after-combat summary tpov_0047:0b23 (GAME.OVR 0x6E21; its strings just before it in the unit's code
        // segment, read s221): Curse's keys (tpov_0045:0abc) and CoK's two bank lines shown while $4CF5 is set.
        ["Msg.PartyFled"] = 0x6CFE,
        ["Msg.LostDuel"] = 0x6D12,
        ["Msg.WonDuel"] = 0x6D2B,
        ["Msg.PartyWon"] = 0x6D42,
        ["Msg.CokBankWithdrawal"] = 0x6D55, // row 5
        ["Msg.CokBankFee"] = 0x6D7B,        // row 7
        ["Msg.FoundTreasure"] = 0x6D9E,
        ["Msg.DuelistReceives"] = 0x6DBC,
        ["Msg.EachReceives"] = 0x6DD2,
        ["Msg.ExperiencePoints"] = 0x6DEB,
        ["Msg.PressEnter"] = 0x6DFE,
        // The start menu's Drop tpov_00a4:2668, Add :37a2 and the roster writer tpov_009e:0bed (read s221): the strings in
        // their units' code segments; Curse's and SotSB's keys.
        ["PartyMsg.Drop"] = 0x2280C,          // tpov_00a4:2668
        ["PartyMsg.Forever"] = 0x22812,
        ["PartyMsg.AreYouSure"] = 0x2281D,
        ["PartyMsg.YouDump"] = 0x2282C,
        ["PartyMsg.OutBack"] = 0x22836,
        ["PartyMsg.BidsFarewell"] = 0x22841,  // CS:2638
        ["PartyMsg.SighOfRelief"] = 0x22855,
        ["PartyMsg.AddPaladinEvil"] = 0x23955, // tpov_00a4:37a2
        ["PartyMsg.AddRangers"] = 0x23979,
        ["PartyMsg.AddNoEvil"] = 0x23993,
        ["PartyMsg.Overwrite"] = 0x1E2A0,     // tpov_009e:0bed
        ["PartyMsg.OverwriteEnd"] = 0x1E2AB,
        ["PartyMsg.NewFileName"] = 0x1E2AE,
        // K, the knight orders' page tpov_00a4:5812 (read s227): the strings before it in the unit's code segment.
        ["PartyMsg.KnightPetitions"] = 0x25964, // tpov_00a4:575b
        ["PartyMsg.KnightSword"] = 0x2597F, // tpov_00a4:5776
        ["PartyMsg.KnightRose"] = 0x25985, // tpov_00a4:577c
        ["PartyMsg.KnightOfThe"] = 0x2598A, // tpov_00a4:5781
        ["PartyMsg.KnightInexperienced"] = 0x25999, // tpov_00a4:5790
        ["PartyMsg.KnightNotQualified"] = 0x259B0, // tpov_00a4:57a7
        ["PartyMsg.KnightMayBecome"] = 0x259C3, // tpov_00a4:57ba
        ["PartyMsg.KnightOfTheSword"] = 0x259D1, // tpov_00a4:57c8
        ["PartyMsg.KnightInexperiencedSword"] = 0x259F1, // tpov_00a4:57e8, a Sword knight's (no full stop)
        ["PartyMsg.KnightOfTheRose"] = 0x25A07, // tpov_00a4:57fe
        // Take's coin labels: the coin row parser tpov_00b3:0b95 (read s222) copies kind k's label for the amount
        // question. CoK's kinds are 0 silver, 1 Copper, 2 bronze, 3 platinum, 4 steel, 5 Gems, 6 Jewelry (START.EXE's
        // name table in the same order). The keys are the Client's coin slots by kind (GameText.Coin: slot k is
        // Msg.Coin{Copper, Silver, Electrum, Gold, Platinum, Gems, Jewelry}[k], PoR's names), so each holds CoK's kind k.
        ["Msg.CoinCopper"] = 0x2C467,   // kind 0: "silver " (tpov_00b3:0b75)
        ["Msg.CoinSilver"] = 0x2C476,   // kind 1: "Copper " (:0b84)
        ["Msg.CoinElectrum"] = 0x2C45F, // kind 2: "bronze " (:0b6d)
        ["Msg.CoinGold"] = 0x2C455,     // kind 3: "platinum " (:0b63)
        ["Msg.CoinPlatinum"] = 0x2C46F, // kind 4: "steel " (:0b7d)
        ["Msg.CoinGems"] = 0x2C44F,     // kind 5: "Gems " (:0b5d)
        ["Msg.CoinJewelry"] = 0x2C47E,  // kind 6: "Jewelry " (:0b8c)
        // The camp's Scribe tpov_009a:132b and Display :17ae (read s227; effect 7 has no name here).
        ["Msg.ScribeThese"] = 0x1B8F7,
        ["Msg.NoCopyableScrolls"] = 0x1B90D,
        ["Msg.AlreadyKnow"] = 0x1B925,
        ["Msg.AlreadyScribing"] = 0x1B941,
        ["Msg.CannotScribe"] = 0x1B964,
        ["Msg.ScribeTheseAgain"] = 0x1B983,
        ["Msg.Funky"] = 0x1BD00,
        ["Msg.NoSpellEffects"] = 0x1BE07,
        ["EffectLabel.0"] = 0x1BD08,
        ["EffectLabel.2"] = 0x1BD14,
        ["EffectLabel.3"] = 0x1BD1D,
        ["EffectLabel.4"] = 0x1BD26,
        ["EffectLabel.5"] = 0x1BD2F,
        ["EffectLabel.6"] = 0x1BD3D,
        ["EffectLabel.7"] = 0x1BD4D,
        ["EffectLabel.8"] = 0x1BD5E,
        ["EffectLabel.9"] = 0x1BD67,
        ["EffectLabel.10"] = 0x1BD74,
        ["EffectLabel.11"] = 0x1BDC2,
        ["EffectLabel.12"] = 0x1BDCC,
        ["EffectLabel.13"] = 0x1BDFD,
        ["EffectLabel.14"] = 0x1BD84,
        ["EffectLabel.15"] = 0x1BDA3,
        ["EffectLabel.16"] = 0x1BDAD,
        ["EffectLabel.17"] = 0x1BDD8,
        ["EffectLabel.18"] = 0x1BDF5,
        // the rest of the overlay's messages under Curse's keys (s227: matched by routine and position, then read)
        ["Msg.HmenuButton"] = 0x01A8E, // before 1a32:000d
        ["Msg.HmenuEnter"] = 0x01AB2, // before 1a32:000d
        ["Msg.EncounterMenuParley"] = 0x02CF4, // before 1b5a:0005
        ["Msg.EncounterMenuAdvance"] = 0x02D10, // before 1b5a:0005
        ["Msg.BothSidesWait"] = 0x02D2D, // before 1b5a:0005
        ["Msg.MonstersFlee"] = 0x02D3E, // before 1b5a:0005
        ["Msg.ParleyAttitudes"] = 0x03428, // before 1bc9:000f
        ["Msg.PartyKilled"] = 0x035AD, // before 1be4:0000
        ["Msg.DamageContinue"] = 0x035C9, // before 1be4:0000
        ["Msg.CureAnyway"] = 0x05167, // before 1d5a:0005
        ["Msg.WillOnlyCost"] = 0x051DD, // before 1d65:0002
        ["Msg.GoldPieces"] = 0x051EE,
        ["Msg.CokSteelPieces"] = 0x051EE,
        ["Msg.CokCannotBeRaised"] = 0x05794,
        ["Msg.PayForCure"] = 0x051FD, // before 1d65:0002
        ["Msg.TempleNoMoney"] = 0x0520B, // before 1d65:0002
        ["Msg.IsCured"] = 0x0521D, // before 1d65:0002
        ["Msg.NotBlind"] = 0x05397, // before 1d7d:000f
        ["Msg.NotDiseased"] = 0x0543A, // before 1d88:0003
        ["Msg.NotDead"] = 0x057A5, // before 1dbe:0008
        ["Msg.NotPoisoned"] = 0x05A36, // before 1de8:0004
        ["Msg.NotCursed"] = 0x05B5D, // before 1dfa:0004
        ["Msg.NotStoned"] = 0x05C49, // before 1e09:0002
        ["Msg.HowCanWeHelp"] = 0x05CF4,
        ["Menu.Temple"] = 0x05F14,
        ["Menu.TempleNoMoney"] = 0x05F3C,
        ["Msg.TempleMoneyLeft"] = 0x05F63, // before 1e40:0009
        ["Msg.TempleGoBack"] = 0x05FAE, // before 1e40:0009
        ["Msg.ItemsHeader"] = 0x070E2, // before 1f43:0001
        ["Msg.TakePrompt"] = 0x072DD, // before 1f63:0007
        ["Menu.LootTake"] = 0x072E4, // before 1f63:0007
        ["Menu.Loot"] = 0x073EB, // before 1f7c:000c
        ["Menu.LootDetect"] = 0x07400, // before 1f7c:000c
        ["Menu.LootMoney"] = 0x0740D, // before 1f7c:000c
        ["Menu.LootItems"] = 0x07422, // before 1f7c:000c
        ["Msg.TreasureLeft"] = 0x0743A, // before 1f7c:000c
        ["Msg.ClaimTreasure"] = 0x0745A, // before 1f7c:000c
        ["Msg.NpcHidesShare"] = 0x078D0,
        ["Msg.NpcHis"] = 0x078E2,
        ["Msg.NpcShareEnd"] = 0x078E6,
        ["Msg.NpcHer"] = 0x078EE,
        ["Msg.ShareContinue"] = 0x078F3, // before 1fc5:0008
        ["Msg.MonstersRejoice"] = 0x07C16, // before 1ffa:0008
        ["Msg.PressAnyKey"] = 0x07C4C, // before 1ffa:0008
        ["Msg.ShopOverloaded"] = 0x082A3, // before 204d:000c
        ["Msg.ShopNoMoney"] = 0x083D4, // before 2061:0004
        ["Menu.Shop"] = 0x08672, // before 2096:000a
        ["Menu.ShopNoMoney"] = 0x08699, // before 2096:000a
        ["Msg.ShopMoneyLeft"] = 0x086BE, // before 2096:000a
        ["Msg.ShopGoBack"] = 0x08711, // before 2096:000a
        ["Msg.DamageDies"] = 0x0AA9C, // before 22c8:0006
        ["Msg.DamageHitFor"] = 0x0AAA4, // before 22c8:0006
        ["Msg.DamagePoints"] = 0x0AAB1, // before 22c8:0006
        ["Msg.DamageHitContinue"] = 0x0AAC4, // before 22c8:0006
        ["CombatMsg.MagicOn"] = 0x0B2A5, // before 2335:0003
        ["CombatMsg.MagicOff"] = 0x0B2AE, // before 2335:0003
        ["CombatMsg.DoesNotWork"] = 0x0B2B8, // before 2335:0003
        ["CombatMsg.MenuMove"] = 0x0B5BD,
        ["CombatMsg.MenuViewAim"] = 0x0B5C3,
        ["CombatMsg.MenuUse"] = 0x0B5CD,
        ["CombatMsg.MenuCast"] = 0x0B5D2,
        ["CombatMsg.MenuTurn"] = 0x0B5D8,
        ["CombatMsg.TeammateDying"] = 0x0B89C, // before 2394:000d
        ["CombatMsg.ContinueBattle"] = 0x0B8B3, // before 2394:000d
        ["CombatMsg.MoveLeft"] = 0x0BABE, // before 23b7:000c
        ["CombatMsg.Flee"] = 0x0BADE, // before 23b7:000c
        ["CombatMsg.Blocked"] = 0x0BAE4, // before 23b7:000c
        ["CombatMsg.NotWithThatWeapon"] = 0x0BE59, // before 23ef:0007
        ["CombatMsg.DoneGuard"] = 0x0BF27,
        ["CombatMsg.DoneDelayQuit"] = 0x0BF2E,
        ["CombatMsg.DoneBandage"] = 0x0BF3A,
        ["CombatMsg.GameSpeed"] = 0x0C1FF, // before 242a:000f
        ["CombatMsg.Slower"] = 0x0C211, // before 242a:000f
        ["CombatMsg.Faster"] = 0x0C219, // before 242a:000f
        ["CombatMsg.SpeedExit"] = 0x0C221, // before 242a:000f
        ["CombatMsg.FleesInPanic"] = 0x0C563, // before 2448:000b
        ["CombatMsg.AiMoveLeft"] = 0x0CE65, // before 24d9:000a
        ["CombatMsg.AiMagicOn"] = 0x0D714, // before 2564:0000
        ["CombatMsg.AiMagicOff"] = 0x0D71D, // before 2564:0000
        ["CombatMsg.ForcedToFlee"] = 0x0D820, // before 2575:0006
        ["CombatMsg.Surrenders"] = 0x0D832, // before 2575:0006
        ["CombatMsg.BattleBegins"] = 0x0FDDF, // before 27c0:0008
        ["CombatMsg.HandlerParalyzed"] = 0x10BE8, // before 288d:000d
        ["EffectMsg.CotabSnakes"] = 0x10D3A, // before 28a3:000a
        ["EffectMsg.CokGoesMad"] = 0x110A0,
        ["CombatMsg.HandlerSilenced"] = 0x1128E, // before 28f8:0002
        ["CombatMsg.StatusPoisonDeath"] = 0x112FC, // before 28ff:0005
        ["CombatMsg.HandlerGainsItem"] = 0x1138F, // before 2908:0005
        ["CombatMsg.HandlerLostImage"] = 0x11609, // before 292f:000f
        ["CombatMsg.HandlerCoughing"] = 0x116BC, // before 293b:0000
        ["EffectMsg.CokNewForm"] = 0x1179C,
        ["EffectMsg.CotabRunsAway"] = 0x11936, // before 2964:000c
        ["EffectMsg.CotabConfused"] = 0x11940, // before 2964:000c
        ["EffectMsg.CotabBerserk"] = 0x1194C, // before 2964:000c
        ["EffectMsg.CotabEnraged"] = 0x11959, // before 2964:000c
        ["CombatMsg.HandlerAges"] = 0x11B5B, // before 2984:0008
        ["CombatMsg.HandlerAirClears"] = 0x11BC4, // before 298c:0007
        ["CombatMsg.HandlerAvoids"] = 0x11F0E, // before 29c0:0000
        ["CombatMsg.HandlerWeakened"] = 0x12045, // before 29d3:0009
        ["EffectMsg.CokImmolates"] = 0x121AB,
        ["EffectMsg.CokExplodes"] = 0x1248C,
        ["EffectMsg.CokStunned"] = 0x12496,
        ["CombatMsg.Poisoned"] = 0x12727, // before 2a42:0005
        ["CombatMsg.StatusPoisonKilled"] = 0x12733, // before 2a42:0005
        ["EffectMsg.CokZapped"] = 0x1282F,
        ["EffectMsg.CokLosesWeapon"] = 0x1299C,
        ["EffectMsg.CokAcid"] = 0x12C0A,
        ["EffectMsg.CokReflects"] = 0x12F79,
        ["EffectMsg.CokTerrified"] = 0x130CF,
        ["EffectMsg.CotabUnaffected"] = 0x1323F, // before 2af3:0005
        ["EffectMsg.CokGatesIn"] = 0x13309,
        ["EffectMsg.CotabGoesBerzerk"] = 0x135B0,
        ["EffectMsg.CokStench"] = 0x13726,
        ["EffectMsg.CokAcidGone"] = 0x1387E,
        ["EffectMsg.CokAfraid"] = 0x13C1A,
        ["EffectMsg.CotabZapped"] = 0x142BD, // before 2bfb:0001
        ["EffectMsg.CokDisrupted"] = 0x143D7,
        ["CombatMsg.Backstabs"] = 0x14FE1,
        ["CombatMsg.SlaysHelpless"] = 0x14FED,
        ["CombatMsg.Attacks"] = 0x14FFC,
        ["CombatMsg.FromBehind"] = 0x15004,
        ["CombatMsg.CruelBlow"] = 0x15013,
        ["CombatMsg.HittingFor"] = 0x15027,
        ["CombatMsg.Point"] = 0x15034,
        ["CombatMsg.Points"] = 0x1503C,
        ["CombatMsg.OfDamage"] = 0x15045,
        ["CombatMsg.AndMisses"] = 0x1504F,
        ["CombatMsg.LostSpell"] = 0x1505A,
        ["CombatMsg.GoesDown"] = 0x15067,
        ["CombatMsg.AndIsDying"] = 0x15071,
        ["CombatMsg.IsKilled"] = 0x1509E, // before 2cab:000e
        ["CombatMsg.GotAway"] = 0x15B16, // before 2d54:0007
        ["CombatMsg.EscapeBlocked"] = 0x15B1F, // before 2d54:0007
        ["CombatMsg.Sweeps"] = 0x15D31, // before 2d74:000e
        ["CombatMsg.TurnsUndead"] = 0x15FE7, // before 2da3:0007
        ["CombatMsg.IsTurned"] = 0x15FF7, // before 2da3:0007
        ["CombatMsg.IsDestroyed"] = 0x16001, // before 2da3:0007
        ["CombatMsg.NothingHappens"] = 0x1600E, // before 2da3:0007
        ["CombatMsg.CampOnlySpell"] = 0x17608, // before 2f03:000d
        ["CombatMsg.BeginsCasting"] = 0x17618, // before 2f03:000d
        ["CombatMsg.AttackAlly"] = 0x17C6E, // before 2f69:0002
        ["CombatMsg.Range"] = 0x17D59, // before 2f7a:0006
        ["CombatMsg.Target"] = 0x17D65, // before 2f7a:0006
        ["CombatMsg.AimNextPrevManual"] = 0x17D6D, // before 2f7a:0006
        ["CombatMsg.AimCenterExit"] = 0x17D7F, // before 2f7a:0006
        ["CombatMsg.AimPrompt"] = 0x17D8B, // before 2f7a:0006
        ["CombatMsg.UseCursorKeys"] = 0x18125, // before 2fb4:000e
        ["Msg.NoAreaMapHere"] = 0x19C97, // before 3143:000c
        ["Msg.NoMagicHere"] = 0x1AEDC,
        ["Msg.NoCondition"] = 0x1AEFC,
        ["Msg.CondCast"] = 0x1AF13,
        ["Msg.CondMemorise"] = 0x1AF23,
        ["Msg.CondScribe"] = 0x1AF33,
        ["Msg.NoSpellsMemorised"] = 0x1B063, // before 3271:000d
        ["Msg.ClericSpells"] = 0x1B134, // before 3283:0004
        ["Msg.DruidSpells"] = 0x1B147, // before 3283:0004
        ["Msg.CokSpecialSpells"] = 0x1B15A,
        ["Msg.MageSpells"] = 0x1B16D, // before 3283:0004
        ["Msg.CokBonusSpells"] = 0x1B180,
        ["Msg.MemoriseThese"] = 0x1B6BB,
        ["Msg.CannotMemorise"] = 0x1B6D3,
        ["Msg.MemoriseTheseAgain"] = 0x1B6EE,
        ["Msg.PartyOrder"] = 0x1C5EF,
        ["Msg.HasBeenSelected"] = 0x1C61D, // before 33cd:0001
        ["Msg.QuitToDosDrop"] = 0x1C726, // before 33e3:0006
        ["Msg.WillBeGone"] = 0x1C734, // before 33e3:0006
        ["Msg.DropFromParty"] = 0x1C741, // before 33e3:0006
        ["Msg.BidsFarewell"] = 0x1C753, // before 33e3:0006
        ["Msg.DumpedInDitch"] = 0x1C765, // before 33e3:0006
        ["Msg.SighOfRelief"] = 0x1C77A, // before 33e3:0006
        ["Msg.GameSpeedIs"] = 0x1C98B,
        ["Msg.SpeedRange"] = 0x1C999,
        ["Msg.Faster"] = 0x1C9B0,
        ["Msg.Slower"] = 0x1C9B8,
        ["Msg.SpeedExit"] = 0x1C9C0,
        ["Msg.GameSpeedPrompt"] = 0x1C9C6,
        ["Msg.CotabPicsOn"] = 0x1CB6E, // before 3424:0009
        ["Msg.CotabAnimationOn"] = 0x1CB78, // before 3424:0009
        ["Msg.CotabAnimationOff"] = 0x1CB87, // before 3424:0009
        ["Msg.CotabPicsOff"] = 0x1CB97, // before 3424:0009
        ["Msg.PicsExit"] = 0x1CBA2, // before 3424:0009
        ["Msg.MakesCamp"] = 0x1D256,
        ["Msg.QuitToDos"] = 0x1D28E, // before 3494:0001
        ["PartyMsg.AddSavedGame"] = 0x1D755, // before 34be:000b
        ["PartyMsg.LoadWhich"] = 0x1F1A9,
        ["Msg.SaveWhich"] = 0x1F8B2,
        ["Msg.SaveSlots"] = 0x1F8C4,
        ["PartyMsg.SaveNoRoom"] = 0x1F904,
        ["Msg.Saving"] = 0x1F97A, // before 36e3:000e
        ["PartyMsg.QuitToDos"] = 0x2036E, // before 3753:0004
        ["Hall.QuitToDos"] = 0x2036E, // before 3753:0004
        ["PartyMsg.QuitUnsaved"] = 0x2037B, // before 3753:0004
        ["PartyMsg.FreeTrainingOn"] = 0x2039A, // before 3753:0004
        ["PartyMsg.FreeTrainingOff"] = 0x203AB, // before 3753:0004
        ["PartyMsg.PickRace"] = 0x20857,
        ["PartyMsg.PickSelect"] = 0x20865,
        ["PartyMsg.PickGender"] = 0x2086C,
        ["PartyMsg.PickClass"] = 0x20878,
        ["PartyMsg.PickAlignment"] = 0x2088C,
        ["PartyMsg.Reroll"] = 0x208BD, // before 37a5:000d
        ["PartyMsg.CharacterName"] = 0x208CC, // before 37a5:000d
        ["PartyMsg.SaveCharacter"] = 0x208DD, // before 37a5:000d
        ["PartyMsg.SaveCharacterEnd"] = 0x208E3, // before 37a5:000d
        ["PartyMsg.CantModify"] = 0x22AAF,
        ["PartyMsg.ModifyPrompt"] = 0x22AE3, // before 39c7:000a
        ["PartyMsg.AddPrompt"] = 0x2393B, // before 3ab2:0002
        ["PartyMsg.AddWord"] = 0x2394D, // before 3ab2:0002
        ["PartyMsg.AddMark"] = 0x23952, // before 3ab2:0002
        ["PartyMsg.IconOld"] = 0x24222,
        ["PartyMsg.IconFrames"] = 0x24226,
        ["PartyMsg.IconNew"] = 0x24235,
        ["PartyMsg.IconSmall"] = 0x24239,
        ["PartyMsg.IconLarge"] = 0x2423F,
        ["PartyMsg.IconNoColour"] = 0x24246,
        ["PartyMsg.IconHair"] = 0x24258,
        ["PartyMsg.IconFace"] = 0x2425D,
        ["PartyMsg.IconOk"] = 0x24282, // before 3b40:000b
        ["Hall.NotConscious"] = 0x24EFF, // before 3c11:000e
        ["Hall.WrongClass"] = 0x24F1E, // before 3c11:000e
        ["Hall.NotEnoughXp"] = 0x24F3D, // before 3c11:000e
        ["Hall.WillBecome"] = 0x24F53, // before 3c11:000e
        ["Hall.ALevel"] = 0x24F61, // before 3c11:000e
        ["Hall.AndALevel"] = 0x24F70, // before 3c11:000e
        ["Hall.WishToTrain"] = 0x24F7D, // before 3c11:000e
        ["Hall.Congratulations"] = 0x24F94, // before 3c11:000e
        ["Msg.Level"] = 0x26DDC, // before 3dbf:0003
        ["Msg.Str"] = 0x26DF0, // before 3dbf:0003
        ["Msg.Int"] = 0x26DF5, // before 3dbf:0003
        ["Msg.Wis"] = 0x26DFA, // before 3dbf:0003
        ["Msg.Dex"] = 0x26DFF, // before 3dbf:0003
        ["Msg.Con"] = 0x26E04, // before 3dbf:0003
        ["Msg.Cha"] = 0x26E09, // before 3dbf:0003
        ["Msg.Encumbrance"] = 0x274FB, // before 3e30:000b
        ["Msg.Thac0Label"] = 0x27507, // before 3e30:000b
        ["Msg.Movement"] = 0x27510, // before 3e30:000b
        ["Msg.DamageLabel"] = 0x2751F, // before 3e30:000b
        ["CombatMsg.ViewItems"] = 0x27A92,
        ["CombatMsg.ViewSpells"] = 0x27A99,
        ["CombatMsg.ViewTrade"] = 0x27AA1,
        ["CombatMsg.ViewDrop"] = 0x27AA8,
        ["CombatMsg.ViewHeal"] = 0x27AAE,
        ["CombatMsg.ViewCure"] = 0x27AB4,
        ["CombatMsg.ViewExit"] = 0x27ABA,
        ["Msg.MustBeUnreadied"] = 0x27DE6, // before 3ec1:000b
        ["CombatMsg.MustBeUnreadied"] = 0x27DE6, // before 3ec1:000b
        ["Msg.ScribeWarning"] = 0x27DF8, // before 3ec1:000b
        ["CombatMsg.ScribeWarning"] = 0x27DF8, // before 3ec1:000b
        ["Msg.OkayToLose"] = 0x27E1E, // before 3ec1:000b
        ["CombatMsg.OkayToLose"] = 0x27E1E, // before 3ec1:000b
        ["CombatMsg.ItemsReady"] = 0x284EF, // before 3f34:0009
        ["CombatMsg.ItemsUse"] = 0x284F5, // before 3f34:0009
        ["CombatMsg.ItemsTrade"] = 0x284FA, // before 3f34:0009
        ["CombatMsg.ItemsDrop"] = 0x28501, // before 3f34:0009
        ["CombatMsg.ItemsHalve"] = 0x28507, // before 3f34:0009
        ["CombatMsg.ItemsJoin"] = 0x2850E, // before 3f34:0009
        ["CombatMsg.ItemsSell"] = 0x28514, // before 3f34:0009
        ["CombatMsg.ItemsId"] = 0x2851A, // before 3f34:0009
        ["CombatMsg.ItemsTitle"] = 0x2851E, // before 3f34:0009
        ["CombatMsg.ItemsHeading"] = 0x28524, // before 3f34:0009
        ["CombatMsg.MustBeReadied"] = 0x2852F, // before 3f34:0009
        ["CombatMsg.Your"] = 0x2853F, // before 3f34:0009
        ["CombatMsg.GoneForever"] = 0x28545, // before 3f34:0009
        ["CombatMsg.DropIt"] = 0x2855A, // before 3f34:0009
        ["Msg.TradeWithWhom"] = 0x28EC7, // before 3fcc:0008
        ["Msg.TradeOverloaded"] = 0x28ED8, // before 3fcc:0008
        ["CombatMsg.CannotHalve"] = 0x28F8E, // before 3fd8:0004
        ["CombatMsg.UsesAnItem"] = 0x29229, // before 4002:0007
        ["CombatMsg.ItemLabel"] = 0x29236, // before 4002:0007
        ["Msg.IllGiveYou"] = 0x29529, // before 4037:0002
        ["Msg.GoldPiecesForYour"] = 0x29538,
        ["Msg.IsItADeal"] = 0x29550, // before 4037:0002
        ["Msg.Sold"] = 0x2955F, // before 4037:0002
        ["Msg.SoldOverloaded"] = 0x29565, // before 4037:0002
        ["Msg.IdentifyOffer"] = 0x29739,
        ["Msg.IdentifyDeal"] = 0x29762,
        ["Msg.IdentifyNoMoney"] = 0x29771,
        ["Msg.NothingNew"] = 0x29782,
        ["Msg.LooksLike"] = 0x297A8,
        ["Msg.TradeTo"] = 0x2999C,
        ["Msg.TradeSelectCoin"] = 0x299A8,
        ["Msg.TradeHowMuch"] = 0x299C5,
        ["Msg.WillYouTrade"] = 0x299CF,
        ["CombatMsg.SelectCoin"] = 0x29D16, // before 40b3:0002
        ["CombatMsg.HowMuch"] = 0x29D33, // before 40b3:0002
        ["CombatMsg.WillYouDrop"] = 0x29D3D, // before 40b3:0002
        ["Msg.InMemory"] = 0x2A204, // before 4103:000c
        ["Msg.InSpellBook"] = 0x2A20E, // before 4103:000c
        ["Msg.OnScroll"] = 0x2A21A, // before 4103:000c
        ["Msg.OnScrolls"] = 0x2A224, // before 4103:000c
        ["Hall.ToChooseFrom"] = 0x2A22F, // before 4103:000c
        ["Msg.ToBeMemorised"] = 0x2A239, // before 4103:000c
        ["Msg.ToBeScribed"] = 0x2A245, // before 4103:000c
        ["Msg.SpellsWord"] = 0x2A24F, // before 4103:000c
        ["Msg.RestTime"] = 0x2AFB5, // before 41a3:0004
        ["Msg.RestMenu"] = 0x2B0B7,
        ["Msg.PartyHealed"] = 0x2B234, // before 41cc:0000
        ["Msg.HasMemorised"] = 0x2B2FF, // before 41d7:000f
        ["Msg.HasScribed"] = 0x2B3C3, // before 41e4:0001
        ["Msg.StopResting"] = 0x2B668, // before 4210:000e
        ["Msg.Interrupted"] = 0x2B677, // before 4210:000e
        ["Msg.MoneyToPool"] = 0x2BABC, // before 424f:0002
        ["Msg.Overloaded"] = 0x2BD32, // before 4274:000b
        ["Msg.SelectCoin"] = 0x2C5B2, // before 4300:0001
        ["Msg.WillYouTake"] = 0x2C5D8, // before 4300:0001
        ["Msg.HowMuch"] = 0x2C5E9, // before 4300:0001
        ["Msg.NoGems"] = 0x2D146, // before 43c2:0009
        ["Msg.OneGem"] = 0x2D159, // before 43c2:0009
        ["Msg.Gems"] = 0x2D15E, // before 43c2:0009
        ["Msg.OneJewel"] = 0x2D164, // before 43c2:0009
        ["Msg.Jewels"] = 0x2D176, // before 43c2:0009
        ["Msg.FineCollection"] = 0x2D189, // before 43c2:0009
        ["Msg.GemsItem"] = 0x2D1A8, // before 43c2:0009
        ["Msg.JewelryItem"] = 0x2D1AF, // before 43c2:0009
        ["Msg.AppraisePrompt"] = 0x2D1BF, // before 43c2:0009
        ["Msg.GemValued"] = 0x2D1CB, // before 43c2:0009
        ["Menu.SellKeep"] = 0x2D1EE, // before 43c2:0009
        ["Msg.YouCan"] = 0x2D1F8, // before 43c2:0009
        ["Msg.JewelValued"] = 0x2D203, // before 43c2:0009
        ["Msg.CastAction"] = 0x2DDFB,
        ["Msg.MemoriseAction"] = 0x2DE00,
        ["Msg.ScribeAction"] = 0x2DE09,
        ["Hall.Learn"] = 0x2DE10,
        ["Msg.ChooseSpell"] = 0x2DE36,
        ["Msg.CastOnWhom"] = 0x2EE76, // before 4574:000e
        ["Msg.CombatOnly"] = 0x2EFA9, // before 458e:0005
        ["Msg.LoseIt"] = 0x2EFBF, // before 458e:0005
        ["Msg.ThatItem"] = 0x2EFC9, // before 458e:0005
        ["Msg.CombatOnlyItem"] = 0x2EFD3, // before 458e:0005
        ["Msg.UseIt"] = 0x2EFEC, // before 458e:0005
        ["EffectMsg.CotabMiscasts"] = 0x2EFF5, // before 458e:0005
        ["Msg.Casts"] = 0x2EFFE, // before 458e:0005
        ["CombatMsg.Casts"] = 0x2EFFE, // before 458e:0005
        ["CombatMsg.AbortSpell"] = 0x2F004, // before 458e:0005
        ["CombatMsg.SpellAborted"] = 0x2F012, // before 458e:0005
        ["EffectMsg.Blessed"] = 0x2FAFB, // before 463c:000b
        ["EffectMsg.Cursed"] = 0x2FB2D, // before 463f:000c
        ["EffectMsg.Affected"] = 0x2FC03, // before 464d:0004
        ["EffectMsg.Protected"] = 0x2FC3C, // before 4650:000e
        ["EffectMsg.ColdResistant"] = 0x2FC76, // before 4654:000d
        ["EffectMsg.Charmed"] = 0x2FCF8, // before 465c:0008
        ["CombatMsg.SpellReduced"] = 0x2FF06, // before 467d:000c
        ["EffectMsg.Friendly"] = 0x2FFAB, // before 4687:000c
        ["EffectMsg.Shielded"] = 0x30055, // before 4692:0006
        ["EffectMsg.Asleep"] = 0x300D6, // before 469a:0008
        ["EffectMsg.Held"] = 0x30219, // before 46ae:0006
        ["EffectMsg.FireResistant"] = 0x30272, // before 46b4:0009
        ["EffectMsg.Silenced"] = 0x302B1, // before 46b8:0002
        ["EffectMsg.SlowPoison"] = 0x302EA, // before 46bb:000b
        ["EffectMsg.SnakeCharm"] = 0x3039A, // before 46c6:000a
        ["EffectMsg.Invisible"] = 0x304C5, // before 46d9:0007
        ["EffectMsg.Knock"] = 0x304FF, // before 46dd:0000
        ["EffectMsg.Duplicated"] = 0x30538, // before 46e0:000b
        ["EffectMsg.Weakened"] = 0x30598, // before 46e6:0009
        ["CombatMsg.SpellCloudFormed"] = 0x305D1, // before 46ea:000e
        ["CombatMsg.SpellBlindnessCured"] = 0x30C10, // before 474d:000d
        ["EffectMsg.Blind"] = 0x30C55, // before 4752:0003
        ["EffectMsg.Diseased"] = 0x30D23, // before 475f:0004
        ["CombatMsg.SpellMagicDispelled"] = 0x30E0E, // before 476d:000f
        ["EffectMsg.Praying"] = 0x3118A, // before 47a5:000a
        ["EffectMsg.BestowCurse"] = 0x312FF, // before 47bd:0005
        ["EffectMsg.Blinking"] = 0x3133D, // before 47c0:000e
        ["EffectMsg.Hasted"] = 0x31592, // before 47e6:0001
        ["EffectMsg.Slowed"] = 0x3195F, // before 4822:000e
        ["EffectMsg.Speedy"] = 0x3199C, // before 4826:000b
        ["EffectMsg.Paralyzed"] = 0x31B2A, // before 483f:000c
        ["EffectMsg.CotabParalyzed"] = 0x31B2A,
        ["EffectMsg.CotabIsParalyzed"] = 0x31B2A,
        ["EffectMsg.CotabTerror"] = 0x320DB, // Fear tpov_00ba:44ed
        ["EffectMsg.CotabClumsy"] = 0x323F8, // Fumble :4801
        ["EffectMsg.HealedBy62"] = 0x31B64, // spells 62 and 99 (a second copy at 0x32641)
        ["EffectMsg.InvisibleItem"] = 0x31BBB, // before 4848:000d
        ["EffectMsg.CotabTeleports"] = 0x32047, // before 4891:0006
        ["EffectMsg.CotabFlameType"] = 0x3221F,
        ["EffectMsg.CotabHotCold"] = 0x3222C,
        ["EffectMsg.CotabAbortSpell"] = 0x32243, // before 48b1:000d
        ["EffectMsg.CotabAbortYesNo"] = 0x32251, // before 48b1:000d
        ["EffectMsg.CokEnergyBolt"] = 0x326AD,
        ["EffectMsg.CokThrowsFireball"] = 0x329BA,
        ["EffectMsg.CokBreathesPoison"] = 0x32AE5,
        ["EffectMsg.CotabBreathes"] = 0x32CD0, // before 4959:000f
        ["CombatMsg.HandlerBreathes"] = 0x32CD0, // before 4959:000f
        ["EffectMsg.CotabBreathesAcid"] = 0x32E24, // before 496f:0007
        ["EffectMsg.CokWordCold"] = 0x33065,
        ["EffectMsg.CokWordFire"] = 0x3306A,
        ["EffectMsg.CokBreathes"] = 0x3306F,
        ["CombatMsg.CastsASpell"] = 0x333E1, // before 49cb:000b
        ["CombatMsg.SpellLabel"] = 0x333EF, // before 49cb:000b
        ["EffectMsg.Coughs"] = 0x34D42, // before 4b19:0003
        ["EffectMsg.Nausea"] = 0x34D52, // before 4b19:0003
        ["CombatMsg.Takes"] = 0x35CA5,
        ["CombatMsg.PointsOfDamage"] = 0x35CAC,
        ["CombatMsg.TakesOnePoint"] = 0x35CBF,
        ["CombatMsg.FromFire"] = 0x35CD8,
        ["CombatMsg.FromCold"] = 0x35CE2,
        ["CombatMsg.FromElectricity"] = 0x35CEC,
        ["CombatMsg.FromAcid"] = 0x35CFD,
        ["CombatMsg.FromMagic"] = 0x35D07,
        ["CombatMsg.SpellLostSpell"] = 0x35D12,
        ["EffectMsg.CotabLostSpell"] = 0x35D12,
        ["CombatMsg.SpellGoesDown"] = 0x35D1F,
        ["CombatMsg.SpellAndIsDying"] = 0x35D29,
        ["CombatMsg.SpellIsKilled"] = 0x35D58, // before 4c18:0007
        ["CombatMsg.Unaffected"] = 0x36094, // before 4c4c:0007
        ["CombatMsg.PanelHitpoints"] = 0x3707A, // before 4d3e:0006
        ["CombatMsg.PanelAc"] = 0x37084, // before 4d3e:0006
        ["CombatMsg.PanelHelpless"] = 0x37087, // before 4d3e:0006
        ["CombatMsg.FullyHealed"] = 0x38B7B, // before 4eee:0009
        ["CombatMsg.PartiallyHealed"] = 0x38B8B, // before 4eee:0009
        ["CombatMsg.Guarding"] = 0x38F50, // before 4f2a:0003
        ["CombatMsg.IsBandaged"] = 0x39783, // before 4fad:0009
        ["Pick.Select"] = 0x39866, // before 4fbb:0007
        ["CombatMsg.YesNo"] = 0x3C597,
    };

    /// <summary>START.EXE's (unpacked) image offset of data segment address 0 (v1.2).</summary>
    public const int DataSegmentImage = 0xBC60;

    /// <summary>START.EXE data-segment strings (image offsets) under Curse's keys (<see cref="CotabTextCatalog.Image"/>),
    /// read s227: the temple's ten names DS:01CC + 41·k (row 11, Exit, is the list's own last word), the spell lists'
    /// level headings DS:0BFA + 41·level (0, the knight's spells 101..107, to 9), the names the character page tpov_00a8:00a3 indexes with the record
    /// byte (classes DS:0F5A + 27·c, races DS:1140 + 16·r, alignments DS:11C0 + 17·a, genders DS:12D5 + 7·g, coins
    /// DS:12E3 + 11·kind in CoK's own order, statuses DS:1330 + 13·s).
    /// The debug word DS:16ED: the start-up copies it to DS:896A (image 0x9600), and ParamStr(2) is compared with that by
    /// the fight's Alt-X <c>tpov_0088:41e2</c>, the start menu's J and the code-wheel skip (image 0x20C), as Curse's.</summary>
    public static readonly IReadOnlyDictionary<string, int> Image = new Dictionary<string, int>(
        Table(CotabTextCatalog.TempleKey, 0, 10, 0x1CC, 41)
            .Concat(Table(CotabTextCatalog.SpellLevelKey, 0, 10, 0xBFA, 41))
            .Concat(Table(CotabTextCatalog.ClassKey, 0, 18, 0xF5A, 27))
            .Concat(Table(CotabTextCatalog.RaceKey, 0, 8, 0x1140, 16))
            .Concat(Table(CotabTextCatalog.AlignmentKey, 0, 9, 0x11C0, 17))
            .Concat(Table(CotabTextCatalog.GenderKey, 0, 2, 0x12D5, 7))
            .Concat(Table(CotabTextCatalog.CoinKey, 0, 7, 0x12E3, 11))
            .Concat(Table(CotabTextCatalog.StatusKey, 0, 9, 0x1330, 13))
            .Concat(Table(DeityKey, 1, 7, 0x1259, 12))
            .Concat(Table(RobeKey, 1, 3, 0x12B9, 7))
            .Append(KeyValuePair.Create(CotabTextCatalog.StartWordKey, 0x0)) // root:0000, compared with ParamStr(1)
            .Append(KeyValuePair.Create(CotabTextCatalog.DebugWordKey, DataSegmentImage + 0x16ED)));

    private static IEnumerable<KeyValuePair<string, int>> Table(string key, int first, int count, int ds, int stride) =>
        Enumerable.Range(first, count).Select(i => KeyValuePair.Create($"{key}{i}", DataSegmentImage + ds + stride * i));

    private static ProgramTextCatalog? _cok12;

    /// <summary>This catalogue as a <see cref="ProgramTextCatalog"/> (CoK DOS v1.2).</summary>
    public static ProgramTextCatalog Cok12 =>
        _cok12 ??= new ProgramTextCatalog("cok-1.2", V12OverlaySize, Overlay, Image);
}

using GoldBox.Data.Por;

namespace GoldBox.Data.Cok;

/// <summary>
/// CoK v1.2's program texts by key (GAME.OVR file offsets of the Pascal strings in the overlay units' code segments;
/// only offsets, no text). So far the after-combat summary (<c>tpov_0047:0b23</c>) and the Ready refusals of the Items page, <c>tpov_00a8:1e41</c>..<c>1e91</c> (Ready
/// <c>tpov_00a8:1ea7</c>, <see cref="Core.Game.CokItems.Ready"/>): Curse's four keys at CoK's offsets and CoK's two own
/// (<c>CombatMsg.CokWrongOrder</c>, <c>CombatMsg.CokKenderOnly</c>), and the yell's line <c>tpov_00db:0014</c>
/// (<c>CombatMsg.CokWantsToKill</c>), the "is Cured" line <c>tpov_00db:14ae</c> of <c>tpov_00db:14b7</c>
/// (<c>CombatMsg.SpellEffectRemoved</c>), Remove Curse's two lines <c>tpov_00ba:35d2</c>/<c>35df</c>, and the start menu's Drop, Add and roster writer lines (<c>PartyMsg.*</c>). The rest of the overlay's messages are not
/// catalogued yet (docs/re/cok-program-tables.md section 1).
/// </summary>
public static class CokTextCatalog
{
    /// <summary>Size of the v1.2 GAME.OVR the offsets belong to.</summary>
    public const int V12OverlaySize = 269031;

    public static readonly IReadOnlyDictionary<string, int> Overlay = new Dictionary<string, int>
    {
        ["CombatMsg.Cursed"] = 0x28BAC,        // tpov_00a8:1e41
        ["CombatMsg.WrongClass"] = 0x28BB8,    // tpov_00a8:1e4d
        ["CombatMsg.AlreadyUsing"] = 0x28BC4,  // tpov_00a8:1e59
        ["CombatMsg.HandsFull"] = 0x28BD3,     // tpov_00a8:1e68
        ["CombatMsg.CokWrongOrder"] = 0x28BE8, // tpov_00a8:1e7d
        ["CombatMsg.CokKenderOnly"] = 0x28BFC, // tpov_00a8:1e91
        ["CombatMsg.CokWantsToKill"] = 0x33FBF, // tpov_00db:0014, the yell tpov_00db:0023 (Fight.CokYelled)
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
    };

    private static ProgramTextCatalog? _cok12;

    /// <summary>This catalogue as a <see cref="ProgramTextCatalog"/> (CoK DOS v1.2).</summary>
    public static ProgramTextCatalog Cok12 =>
        _cok12 ??= new ProgramTextCatalog("cok-1.2", V12OverlaySize, Overlay, new Dictionary<string, int>());
}

using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;

namespace GoldBox.Core.Game;

// Gateway to the Savage Frontier v1.2's after-combat step (tpov_004d:1969, results :0566, share :0020, removal :15a1;
// docs/re/gtsf-fight.md "After the fight") where it is not Curse's.
public sealed partial class AfterCombat
{
    /// <summary>The effects a member loses after a fight (DS:037A, twenty ids): Curse's and 0x96. Every record of each goes, not
    /// only the first (the lock DS:825C).</summary>
    public static readonly byte[] GtsfEndedEffects = [.. CotabEndedEffects, 0x96];

    /// <summary>Item types that never reach the treasure (the set tested at <c>tpov_004d:0020</c>).</summary>
    public static readonly byte[] GtsfNotTreasure = [0x57, 0x58, 0x59, 0x62];

    private bool IsGtsf => EclProfiles.IsGtsf(_memory.Profile);

    private ushort GtsfCell(ushort cell) => _memory.Cells4900[cell - 0x4B00];

    /// <summary>$4CFA = 1: the script does without the NPCs' share, the summary and the loot after this fight.</summary>
    public bool GtsfNoResults => IsGtsf && GtsfCell(Fight.GtsfNoResultsCell) == 1;

    /// <summary>The summary <c>tpov_004d:0bd1</c>: Curse's lines and state; no experience lines for a share of 0, and with neither
    /// coins nor items (<c>:0a97</c>) its own line on row 9. The step then runs the loot menu <c>:122b</c> only with some.</summary>
    public AfterCombatOutcome GtsfSummary(AfterCombatOutcome outcome)
    {
        var shown = CotabSummary(outcome);
        return shown with { NothingFoundLine = true, ExperienceShown = shown.ExperienceShare != 0 };
    }

    /// <summary>The magic item of a creature that only serves it in the fight: type 0x14 with these name words.</summary>
    private static bool GtsfFightOnly(byte[] item) => item[0x2E] == 0x14 && item[0x30] == 0x14 && item[0x31] == 0xF3;

    /// <summary>On the loot path: the items that do not outlast a fight leave the treasure and every pack; after a special fight
    /// the party faces the side its first member left by.</summary>
    private void GtsfBeforeLoot()
    {
        _state.TreasureItems.RemoveAll(GtsfFightOnly);
        foreach (var c in List)
            if (c.Items.RemoveAll(GtsfFightOnly) > 0)
            {
                c[CreatureField.ItemCount] = (byte)c.Items.Count;
                Recalculate?.Invoke(c);
            }
        if (GtsfCell(Fight.GtsfSpecialCell) == 1)
            _memory.Position.Facing = (byte)GtsfCell(Fight.GtsfFledSideCell);
    }
}

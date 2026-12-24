using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// The Dark Queen of Krynn v1.1's effect numbers over Pools' engine (docs/re/dqk-routine-ledger.md "Effect handlers" and "Effect
// classes"; the handler table DS:BEE8, 4 bytes an id). Ids 1..127 are Pools' (EffectHandlers.Pod.cs) but
// for DqkEffects.Changed, 128..148 and 155 Death Knights' under new numbers, the rest are Dark Queen's own. DqkHandler is the one dispatch point for everything that is not Pools'.
public sealed partial class EffectHandlers
{
    /// <summary>Dark Queen's effect engine (set by the fight kit); implies <see cref="PodRolls"/>. Test it before the Pools flag
    /// where the two games differ.</summary>
    public bool Dqk { get; init; }

    /// <summary>The highest id of the handler table.</summary>
    public const byte DqkLastEffect = 215;

    /// <summary>Pools' ids whose routine is empty in Dark Queen.</summary>
    public static readonly IReadOnlySet<byte> DqkEmptied = new HashSet<byte> { 7, 48 };

    /// <summary>Ids that are flags other rules test: the empty routine 0x52DBF.</summary>
    public static readonly IReadOnlySet<byte> DqkFlags =
        new HashSet<byte> { 146, 150, 159, 164, 183, 190, 191, 194, 210, 213 };

    /// <summary>What a blow runs on the creature struck at the end of classes 2 and 3; id 212 runs on the other creature.</summary>
    private static readonly byte[] DqkBlowTail = [139, 184, 206, 208, 211, 212, 199];

    /// <summary>0x07202(creature, class): the ids each class runs, in order. Classes 6 and 9 roll magic resistance first, 6 tests
    /// the immunities last (0x0975D); classes 22 and 23 are empty. In classes 2 and 3 id 212 runs on the creature the first
    /// one's combat record names (+0x0B).</summary>
    public static readonly IReadOnlyDictionary<int, byte[]> DqkClasses = new Dictionary<int, byte[]>
    {
        [1] = [25, 69, 37],
        [2] = [86, 101, 102, 121, 65, 115, 32, 88, 170, 176, 132, 129, .. DqkBlowTail],
        [3] = [64, 86, 101, 102, 121, 65, 32, 104, 108, 170, 176, 132, .. DqkBlowTail],
        [4] = [29, 105, 120, 75, 116, 149, 131, 147, 186, 200, 201, 214],
        [5] = [28, 41, 60, 66, 67, 80, 81, 112, 82, 103, 125, 168, 169, 159, 165, 174, 175, 187, 193, 197],
        [6] = [10, 17, 20, 28, 6, 40, 50, 54, 61, 73, 79, 93, 98, 63, 57, 168, 165, 173, 174, 134, 135, 192, 205, 119],
        [7] = [3, 27, 31, 52, 53, 106, 51, 130],
        [8] = [56, 89, 100, 171, 195],
        [9] = [18, 28, 40, 57, 63, 76, 79, 92, 95, 123, 158, 165, 93, 141, 143, 138, 142],
        [10] = [1, 2, 26, 33, 36, 49, 120, 162, 131, 148],
        [11] = [4, 8, 9, 13, 17, 30, 33, 45, 46, 118, 71, 122, 214],
        [12] = [8, 9, 10, 13, 17, 20, 33, 36, 45, 46, 49, 50, 54, 61, 94, 97, 126, 143, 205],
        [13] = [154, 153, 152, 160, 156, 182, 188, 189, 179],
        [14] = [70, 83, 84, 85, 90, 91, 96, 58, 117, 114, 152, 179, 180, 203, 198, 202, 88, 204, 209],
        [15] = [11, 21, 30, 68, 82, 161, 167, 177, 137],
        [16] = [25, 69, 37, 47, 48, 89, 207],
        [17] = [1, 11],
        [18] = [74, 39, 42, 99, 178],
        [19] = [11, 23, 181],
        [20] = [50, 54],
        [21] = [35],
        [24] = [100],
    };

    /// <summary>[Test seam] Class 14 as the program lists it: 152 where the aurak's turn 151 belongs, so auraks never breathe
    /// (docs/re/original-bugs.md; user, s236).</summary>
    internal bool DqkAuraksAsProgram { get; set; }

    /// <summary>0x07202: Dark Queen's class dispatch, in place of <see cref="PodClasses"/>.</summary>
    private void DqkTrigger(int trigger, EclCharacter c)
    {
        if (trigger is 6 or 9)
            PodMagicResistance(c); // 0x06FDD, record 0xCC (Pools' 0x1EB)
        if (DqkClasses.TryGetValue(trigger, out var ids))
            foreach (byte id in ids)
            {
                if (trigger == 14 && id == 152 && !DqkAuraksAsProgram)
                    TriggerEffect(c, 151);
                else if (id != 212)
                    TriggerEffect(c, id);
                else if (F.Record(c).Other is { } other)
                    TriggerEffect(other, id);
            }
        if (trigger == 6)
            PodImmunity(c); // 0x0975D
    }

    /// <summary>Whether <paramref name="id"/>'s routine is not Pools'.</summary>
    private bool DqkOwns(byte id) => Dqk && (id > 127 || DqkEmptied.Contains(id) || DqkEffects.Changed.Contains(id) || !InCombat && DqkNeedCombat.Contains(id));

    /// <summary>The routines 0x53xxx begin with a look at the combat record (+0x40) and do nothing without one; the rest of Pools' do not
    /// ask.</summary>
    private static readonly HashSet<byte> DqkNeedCombat = [3, 26, 111, 115];

    /// <summary>The one dispatch point for the ids that are not Pools' (from <see cref="PodRun"/>, so from an effect on a creature and
    /// from an item's power alike): <see cref="DqkEffects"/>, on the fight's cells (EffectHandlers.DqkHost.cs).</summary>
    private void DqkHandler(byte id, EclCharacter c, byte[]? node, bool removed)
    {
        if (!DqkEmptied.Contains(id) && !DqkFlags.Contains(id) && !DqkNeedCombat.Contains(id))
            DqkRunUnit(id, c, node, removed);
    }
}

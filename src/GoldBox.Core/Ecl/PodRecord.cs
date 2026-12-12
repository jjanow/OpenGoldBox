namespace GoldBox.Core.Ecl;

/// <summary>
/// The PoD record and item offsets the VM handlers use that <see cref="CreatureLayout.Pod"/> leaves out (docs/re/pod-ecl.md
/// section 3.1, docs/re/pod-records.md). Every other field goes through <see cref="CreatureField"/>.
/// </summary>
public static class PodRecord
{
    /// <summary>The three money words (platinum, gems, jewelry) at 0x14B, 0x14D, 0x14F (ROB, the record-window whitelist).</summary>
    public const int Money = 0x14B;
    /// <summary>Byte 0x13A: LOADMON counts records with it set (DS:C592); undead by analogy `[?]`.</summary>
    public const int Undead = 0x13A;
    /// <summary>Byte 0x1EC: "can train", set by ADD EXP from <c>tpov_00ec:38fa</c>.</summary>
    public const int CanTrain = 0x1EC;

    /// <summary>Item byte 0x2E: the item type (FINDITEM, DESTROY ITEMS; TREASURE's template lands at 0x2E–0x3E).</summary>
    public const int ItemType = 0x2E;
    /// <summary>Item byte 0x32: DESTROY ITEMS' bit-0x80 test; presumably the magic bonus `[?]`.</summary>
    public const int ItemMagic = 0x32;
    /// <summary>Item word 0x37: ROB's value test (≥ 256, &gt; 24).</summary>
    public const int ItemValue = 0x37;
}

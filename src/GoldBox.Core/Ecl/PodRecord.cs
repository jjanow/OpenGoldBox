namespace GoldBox.Core.Ecl;

/// <summary>
/// The PoD record and item offsets the VM handlers use that <see cref="CreatureLayout.Pod"/> leaves out (docs/re/pod-ecl.md
/// section 3.1, docs/re/pod-records.md). Every other field goes through <see cref="CreatureField"/>.
/// </summary>
public static class PodRecord
{
    /// <summary>The three money words (platinum, gems, jewelry) at 0x14B, 0x14D, 0x14F (ROB, the record-window whitelist).</summary>
    public const int Money = 0x14B;
    /// <summary>Byte 0x13A: the undead type, the row of the turning table DS:09FB (1..13, 0 = not undead; signed).
    /// Read by LOADMON's count DS:C592 (<c>tpov_0040:0474</c>), Turn (<c>tpov_00a1:11e0</c>, <c>:13a2</c>..<c>:13ca</c>) and the
    /// Stinking Cloud skip (<c>tpov_00e2:0d4b</c>); no code writes it (only the record file or the SotSB import's 0xF2).
    /// Shipped MON1CHA: skeleton 1 .. death tyrant 13, the other 107 records 0 (s214).</summary>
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

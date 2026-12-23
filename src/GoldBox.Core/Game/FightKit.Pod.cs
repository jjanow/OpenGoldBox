namespace GoldBox.Core.Game;

/// <summary>
/// Pools of Darkness v1.10's fight kit (docs/re/pod-combat.md). The shape, for every lane that ports a PoD fight part:
/// <list type="bullet">
/// <item>A PoD kit is built by GoldBox.Data's <c>Pod.PodFight.Kit</c> (from a game folder or a module's rules files under
/// <c>pod-1.10</c>) with <see cref="Program"/> = <see cref="FightProgram.Cotab"/>, <see cref="Sotsb"/> = true and
/// <see cref="Pod"/> = true: every routine PoD shares with SotSB runs SotSB's port; a PoD variant tests
/// <see cref="Fight.Pod"/> / <see cref="CombatMap.Pod"/> (or the kit's <see cref="Pod"/>) in a <c>*.Pod.cs</c> partial and
/// cites its <c>tpov_XXXX:YYYY</c> PoD address.</item>
/// <item>The creature record is <see cref="Ecl.CreatureLayout.Pod"/> (510 bytes); fields it lacks throw.</item>
/// <item>The combat record (<see cref="CombatRecord"/>) keeps PoR's / SotSB's offsets in our code. PoD allocates 0x16
/// bytes (<c>tpov_0065:0f66</c>) and has no sweep budget (SotSB's +5, copied from the record's sweep level by the round
/// start; PoD's round start <c>tpov_00a1:0000</c> writes none): PoD's raw byte r is our r below 5 and our r + 1 from 5 on
/// (<see cref="PodCombatRecord"/>). Read PoD disassembly through that map: PoD +6 guarding = our +7, +8 facing = our +9,
/// +0x12 not-party = our +0x13, +0x15 may-cast = our +0x16 (<see cref="CombatRecord.SotsbMayCast"/>).</item>
/// <item>PoD's fight start, round and turn loop are in <c>Fight.Pod.cs</c>, <c>FightPlacement.Pod.cs</c>; the combat map
/// tables come from the program (<see cref="Tables"/>, DS:3EAC on).</item>
/// </list>
/// </summary>
public sealed partial class FightKit
{
    /// <summary>Pools of Darkness's fight: SotSB's routines (<see cref="Sotsb"/> is set too) with PoD's variants.</summary>
    public bool Pod { get => _pod || Dqk; init => _pod = value; }

    private readonly bool _pod;

    /// <summary>The Dark Queen of Krynn's fight: Pools' (<see cref="Pod"/> reads true) on the 414-byte record, with her effect and
    /// spell numbers. Test it before <see cref="Pod"/> where the two games differ.</summary>
    public bool Dqk { get; init; }

    /// <summary>PoD's icon cell table DS:3FC6 (72 bytes, six cells a size; PoD <c>tpov_0135:0000</c>) the kit's maps get
    /// as <see cref="CombatMap.PodIconCells"/>; null outside PoD.</summary>
    public byte[]? PodIconCells { get; init; }

    /// <summary>The bytes of DS:3FC6 PoD's icon routine reads: icon sizes 0..5, 12 bytes each.</summary>
    public const int PodIconCellBytes = 72;
}

/// <summary>
/// PoD's 0x16-byte combat record against our <see cref="CombatRecord"/> (see <see cref="FightKit"/>'s summary): PoD has
/// no sweep budget (our +5), so its bytes from +5 on are ours one higher (<c>tpov_0065:0f66</c> GetMem(0x16); the round
/// start <c>tpov_00a1:0000</c>: +7 = 0 where SotSB's <c>tpov_00c9:0000</c> clears +8). For fixtures and oracles.
/// </summary>
public static class PodCombatRecord
{
    /// <summary>PoD's record size (<c>tpov_0065:0f66</c>).</summary>
    public const int Size = 0x16;

    /// <summary>Our offset of PoD's raw byte <paramref name="raw"/>.</summary>
    public static int ToModel(int raw) => raw < CombatRecord.SweepBudget ? raw : raw + 1;

    /// <summary>PoD's raw offset of our <paramref name="model"/> byte; −1 for the sweep budget (PoD has none).</summary>
    public static int ToRaw(int model) =>
        model < CombatRecord.SweepBudget ? model : model == CombatRecord.SweepBudget ? -1 : model - 1;

    /// <summary>Our record from PoD's <see cref="Size"/> raw bytes (the sweep budget 0).</summary>
    public static void Load(CombatRecord rec, ReadOnlySpan<byte> raw)
    {
        for (int r = 0; r < Size && r < raw.Length; r++)
            rec[ToModel(r)] = raw[r];
        rec[CombatRecord.SweepBudget] = 0;
    }

    /// <summary>PoD's <see cref="Size"/> raw bytes of our record.</summary>
    public static byte[] Raw(CombatRecord rec)
    {
        var b = new byte[Size];
        for (int r = 0; r < Size; r++)
            b[r] = rec[ToModel(r)];
        return b;
    }
}

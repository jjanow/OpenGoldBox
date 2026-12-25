using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Games;
using GoldBox.Data.Module.Sotsb;
using GoldBox.Data.Sotsb;

namespace GoldBox.Characters;

/// <summary>
/// Secret of the Silver Blades' rules (<see cref="DualClassRulesCheck"/>), from the tables Create, Train and H read
/// (docs/re/sotsb-start-menu.md): classes by race DS:4DFF, alignments by class DS:4FAB, ability limits DS:4D9D, class
/// minimums DS:4F45, the experience table DS:5064 and the level limits of <c>tpov_00ef:4a8e</c>. The load
/// recalculation is LoadChar's pair <c>tpov_0151:2141</c> / <c>tpov_0164:0366</c> (<see cref="SotsbRecalc.Load"/>).
/// </summary>
/// <param name="ds">SotSB v1.30's data segment, or an imported module's (<see cref="SotsbProgram.StartMenuSegment"/>).</param>
/// <param name="recalc">The record recalculations, on the same tables with the item table.</param>
public sealed class SotsbRulesCheck(byte[] ds, SotsbRecalc recalc) : DualClassRulesCheck(ds)
{
    private readonly SotsbTraining _training = new(ds);

    // a thief's skills as the program itself leaves them (original-bugs.md: a human's Half-Orc row, two mistyped entries)
    private readonly SotsbRecalc _program = new(WithItems(ds, recalc.Items)) { FaithfulHumanThiefRow = true, FaithfulAttackRate = true, ThiefDexAsProgram = true };

    /// <summary>The check on a SotSB game folder or imported module; null when the program's tables are not there.</summary>
    public static SotsbRulesCheck? For(IGameContent content) =>
        SotsbProgram.StartMenuSegment(content) is { } ds && SotsbProgram.RecalcFor(content) is { } recalc
            ? new SotsbRulesCheck(ds, recalc) : null;

    public override string Rules => "sotsb";
    protected override string Game => "Silver Blades";
    protected override ICharacterCodec Codec { get; } = new SotsbCharacterCodec();
    protected override IReadOnlyList<string> Races => SotsbCharacterCodec.Races;
    protected override int SpellCount => SotsbCharacterCodec.SpellCount;
    protected override Layout At { get; } = new(0x6B, 0x111, 0x118, 6, 7, SotsbCharacterCreation.ClassesByRace,
        SotsbCharacterCreation.AlignmentsByClass, SotsbCharacterCreation.AbilityLimits, SotsbCharacterCreation.ClassMinimums);

    protected override int ExperienceFor(int slot, int level) => _training.ExperienceFor(slot, level);

    protected override bool AtRaceLimit(byte[] record, int slot, int level) => SotsbTraining.AtRaceLimit(record, slot, (byte)level);

    public override int MaxLevel(int slot)
    {
        int max = 1;
        while (max < 40 && _training.ExperienceFor(slot, max + 1) > 0) // -1 ends the row
            max++;
        return max;
    }

    /// <summary>The movement 0x1B6 is left out: it holds the party's movement modifier ($7F72), which is the save game's.</summary>
    protected override IReadOnlyList<(string Name, int Offset, int Length)> Derived { get; } =
    [
        ("THAC0 base", 0x6A, 1), ("sweep level", 0xE6, 1), ("saves", 0xE8, 5), ("thief skills", 0xF3, 8), ("attacks", 0x121, 1),
        ("usability", 0x130, 1), ("spell slots", 0x132, 0x1C), ("item count", 0x160, 1), ("hands", 0x199, 1), ("save bonus", 0x19A, 1),
        ("weight", 0x19B, 2), ("THAC0", 0x1AA, 1), ("AC", 0x1AB, 2), ("attack dice", 0x1AF, 6),
    ];

    protected override IReadOnlyList<byte[]> Listed(NativeCharacter n) => SotsbSaveGame.ReadItems([.. n.Items.SelectMany(i => i)]);

    protected override IReadOnlyList<EclCharacter> Loaded(NativeCharacter n)
    {
        EclCharacter Load(SotsbRecalc by, bool fixes)
        {
            var e = new EclCharacter([.. n.Record], SotsbCharacterCodec.RecordSize);
            e.Items.AddRange(Listed(n));
            e.Effects.AddRange(n.Effects.Select(x => x.ToArray()));
            by.Load(e, 0, fixes);
            return e;
        }
        return [Load(_program, false), Load(recalc, true)];
    }

    private static byte[] WithItems(byte[] ds, BaseItemTable items)
    {
        var b = new byte[0x10000];
        ds.AsSpan(0, Math.Min(ds.Length, b.Length)).CopyTo(b);
        for (int t = 0; t < BaseItemTable.Count; t++)
            for (int k = 0; k < BaseItemTable.EntrySize; k++)
                b[SotsbRecalc.ItemTable + t * BaseItemTable.EntrySize + k] = items[t, k];
        return b;
    }
}

using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Games;
using GoldBox.Data.Module.Pod;
using GoldBox.Data.Pod;

namespace GoldBox.Characters;

/// <summary>
/// Pools of Darkness' rules (<see cref="DualClassRulesCheck"/>), from the tables Create, Train and H read
/// (docs/re/pod-start-menu.md): classes by race DS:6F57, alignments by class DS:70F5, ability limits DS:6EF7, class
/// minimums DS:708F, the experience <c>tpov_0102:12d1</c> (levels up to 40) and the level limits of
/// <c>tpov_0075:4638</c>. The load recalculation is the game load's own (<see cref="PodMemberLoad"/>).
/// </summary>
/// <param name="ds">PoD v1.10's data segment with the item table, or an imported module's (<see cref="PodProgram.SegmentFor"/>).</param>
public sealed class PodRulesCheck(byte[] ds) : DualClassRulesCheck(ds)
{
    private readonly PodTraining _training = new(ds);
    private readonly PodRecalc _recalc = new(ds);
    private readonly PodRecalc _program = new(ds) { FaithfulAttackRate = true, ThiefDexAsProgram = true };

    /// <summary>The check on a PoD game folder or imported module; null when the program's tables are not there.</summary>
    public static PodRulesCheck? For(IGameContent content) => PodProgram.SegmentFor(content) is { } ds ? new PodRulesCheck(ds) : null;

    public override string Rules => "pod";
    protected override string Game => "Pools of Darkness";
    protected override ICharacterCodec Codec { get; } = new PodCharacterCodec();
    protected override IReadOnlyList<string> Races => PodCharacterCodec.Races;
    protected override int SpellCount => PodCharacterCodec.SpellCount;
    protected override Layout At { get; } = new(0xAD, 0x151, 0x158, PodClassChange.Human, 6, PodCharacterCreation.ClassesByRace,
        PodCharacterCreation.AlignmentsByClass, PodCharacterCreation.AbilityLimits, PodCharacterCreation.ClassMinimums);

    protected override int ExperienceFor(int slot, int level) => _training.ExperienceFor(slot, (byte)level);

    /// <summary>Level 40 is every race's last (<see cref="MaxLevel"/>), not a demi-human limit.</summary>
    protected override bool AtRaceLimit(byte[] record, int slot, int level) =>
        level < PodTraining.TopLevel && PodTraining.AtRaceLimit(record, slot, (byte)level);

    public override int MaxLevel(int slot) => PodTraining.TopLevel;

    /// <summary>The movement 0x1FD is left out: it holds the party's movement modifier (global byte 0x1B), the save game's.</summary>
    protected override IReadOnlyList<(string Name, int Offset, int Length)> Derived { get; } =
    [
        ("strength", 0x11, 1), ("exceptional strength", 0x1C, 1), ("THAC0 base", 0xAC, 1), ("saves", 0x132, 5), ("thief skills", 0x13B, 8),
        ("attacks", 0x168, 1), ("usability", 0x17B, 1), ("spell slots", 0x17D, 0x1B), ("item count", 0x1A6, 1), ("hands", 0x1DF, 1),
        ("save bonus", 0x1E0, 1), ("weight", 0x1E1, 2), ("THAC0", 0x1F1, 1), ("AC", 0x1F2, 2), ("attack dice", 0x1F6, 6),
    ];

    protected override IReadOnlyList<EclCharacter> Loaded(NativeCharacter n)
    {
        static byte[]? Joined(IReadOnlyList<byte[]> records) => records.Count == 0 ? null : [.. records.SelectMany(x => x)];
        EclCharacter Load(bool faithful) => PodMemberLoad.Member(
            new PodMemberFiles("", [.. n.Record], Joined(n.Items), Joined(n.Effects)), faithful ? _program : _recalc, 0, faithful);
        return [Load(true), Load(false)];
    }
}

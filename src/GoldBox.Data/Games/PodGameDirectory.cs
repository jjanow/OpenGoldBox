using GoldBox.Data.Por;

namespace GoldBox.Data.Games;

/// <summary>
/// The player's Pools of Darkness (DOS v1.10) folder (docs/re/survey-pod.md, docs/re/pod-records.md): no disks, one file
/// per kind with the digit fixed (<c>ECL1</c>, <c>GEO1</c>, <c>MON1CHA</c> …), scripts under <c>ecl-pod-1.10</c>. The DAX
/// item lists hold 17-byte records (the 63-byte item's bytes 0x2E–0x3E), so a monster's items come back as 17-byte
/// records. The program's tables, texts and sound are not read here yet (<see cref="Program"/> answers null).
/// </summary>
public sealed class PodGameDirectory(string root) : DaxGameDirectory(root, GameProfiles.Pod), IGameContent
{
    /// <summary>The DAX item record: 17 bytes (<see cref="Module.Por.PorRecordFields.PodItem"/>).</summary>
    public const int DaxItemRecordSize = 17;

    protected override int ItemRecordSize => DaxItemRecordSize;

    // TODO(program lane): PodProgramImport reads GAME.EXE / GAME.OVR's tables, texts and sound; answer them here.
    public override PorProgramData? Program() => null;

    /// <summary>No script is marked as reading 0 off the map here; PoD's off-map rule is <c>PodExplore.Bounded</c> at play.</summary>
    public override bool NoWrapOffMap(int script) => false;

    /// <summary>
    /// <c>ITEM0.DAX</c> block 1, the item templates: up to 254 records of 17 bytes, template <c>i</c> at
    /// <c>(i − 1) × 17</c> (the loader <c>tpov_0079:0024</c>), or null without the file.
    /// </summary>
    public byte[]? ItemTemplates() => Dax("ITEM0.DAX")?.Block(1);
}

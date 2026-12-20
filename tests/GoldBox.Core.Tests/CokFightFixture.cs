using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Cok;
using GoldBox.Data.Dax;
using GoldBox.Data.Module.Cok;

namespace GoldBox.Core.Tests;

/// <summary>
/// A headless CoK v1.2 fight for the CoK lanes' tests (s219 lane K): the shipped party (CHRDATA1–6 .SAV/.STF/.SFX, loaded
/// as LoadChar does, <see cref="CokSaveGame.LoadRecord"/>) against copies of one monster of <c>MON&lt;disk&gt;CHA.DAX</c>
/// (its SPC/ITM blocks chained), on CoK's kit from the game folder (<see cref="CokFight.Kit(DaxGameDirectory)"/>), in an
/// open dungeon arena (empty map planes, view mode 1). Needs <c>GOLDBOX_COK_DIR</c> (<see cref="CokData"/>).
/// </summary>
/// <remarks>
/// The monster loader's own steps (the difficulty scaling, the icon load, the record recalculations
/// <c>tpov_00e6:0d20</c> / <c>tpov_00f7:0433</c>) are not run here [?]: the records are the files' bytes with the list
/// pointers cleared.
/// </remarks>
public sealed class CokFightFixture
{
    /// <summary>A record's size (0x199).</summary>
    public const int Rec = CokSaveGame.RecordFileSize;

    public EclMemory Memory { get; }
    public EncounterState State { get; } = new();
    public FightKit Kit { get; }
    public List<EclCharacter> Party { get; } = [];
    public List<EclCharacter> Monsters { get; } = [];
    public TurboPascalRandom Rng { get; }
    public FightStartArea Area { get; init; } = new()
    {
        ViewMode = 1, PartyX = 8, PartyY = 8, PartyFacing = 0, EclBlock = 10, Map = new AreaMap(new byte[AreaMap.PlanesLength]),
    };

    /// <param name="monster">The monster's block id in <c>MON{disk}CHA.DAX</c> (1 Baaz, 4 Bozak, 9 Goblin, 11 Hill giant
    /// on disk 1).</param>
    /// <param name="count">Copies of it (1..).</param>
    /// <param name="seed">The Turbo Pascal RandSeed the fight draws from.</param>
    public CokFightFixture(int monster = 9, int count = 2, int disk = 1, uint seed = 1, int distance = 1)
    {
        Kit = CokFight.Kit(CokData.Open()) ?? throw new InvalidOperationException("no CoK kit in " + CokData.Dir);
        Rng = new TurboPascalRandom(seed);
        Memory = new EclMemory(profile: EclProfiles.Cok12) { Party = new EclParty { CurrentIndex = 0 } };
        for (int n = 1; n <= 6; n++)
        {
            var c = new EclCharacter(CokSaveGame.LoadRecord(Read($"CHRDATA{n}.SAV")!), Rec, CreatureLayout.Cok)
                { Name = $"CHRDATA{n}" };
            if (Read($"CHRDATA{n}.STF") is { } stf)
                c.Items.AddRange(CokSaveGame.ReadItems(stf));
            if (Read($"CHRDATA{n}.SFX") is { } sfx)
                c.Effects.AddRange(CokSaveGame.ReadEffects(sfx));
            Party.Add(c);
            Memory.Party.Members.Add(c);
        }
        var cha = Block($"MON{disk}CHA.DAX", monster) ?? throw new InvalidOperationException($"no monster {monster} on disk {disk}");
        var spc = Block($"MON{disk}SPC.DAX", monster);
        var itm = Block($"MON{disk}ITM.DAX", monster);
        for (int k = 0; k < count; k++)
        {
            var m = new EclCharacter(CokSaveGame.LoadRecord(cha[..Rec]), Rec, CreatureLayout.Cok) { Name = $"M{k}" };
            if (itm is not null)
                m.Items.AddRange(CokSaveGame.ReadItems(itm));
            if (spc is not null)
                m.Effects.AddRange(CokSaveGame.ReadEffects(spc));
            m[CreatureField.IconOrder] = 0;
            Monsters.Add(m);
        }
        EncounterHost.WriteCell(Memory, FightPlacement.PartySizeCell, (ushort)Party.Count);
        EncounterHost.WriteCell(Memory, FightPlacement.DistanceCell, (ushort)distance);
        EncounterHost.WriteCell(Memory, EncounterHost.MoraleThreshold, 50);
        foreach (var m in Monsters)
        {
            State.Monsters.Add(m);
            Memory.Party.Members.Add(m);
        }
        State.MonsterCount = Monsters.Count;
        EncounterHost.StartFight(Memory, State);
    }

    /// <summary>The fight on <see cref="Kit"/> (<see cref="FightKit.Create"/>: the arena, the placement, the start effects).</summary>
    public Fight Create() => Kit.Create(Memory, State, Rng.Next, Area);

    private static byte[]? Read(string name) =>
        Directory.EnumerateFiles(CokData.Dir!).FirstOrDefault(f => Path.GetFileName(f).Equals(name, StringComparison.OrdinalIgnoreCase))
            is { } path ? File.ReadAllBytes(path) : null;

    private static byte[]? Block(string file, int id) =>
        Read(file) is { } bytes && new DaxFile(bytes, file).Block(id) is { Length: > 0 } b ? b : null;
}

using System.IO.Compression;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Por;
using GoldBox.Data.Por.Dosbox;

namespace GoldBox.Core.Tests;

/// <summary>
/// The monster loader 0x1EEAA against the program itself: the private fixture <c>program-v1.3/monsters.json.gz</c>
/// (<c>tools/scripts/por_monster_oracle.py</c>) loads every MON&lt;d&gt;CHA block of every disk (twice, different
/// RandSeeds) with the DAX reader serving the player's blocks. <see cref="EncounterHost.LoadMonster"/> (its
/// <c>LoadMonsterRecord</c>, on <see cref="PorEncounterData"/>) must give the same record (the list pointers, the
/// party link and the combat pointer the program zeroes left out: Core keeps the lists apart; +0xBF is LOADMON's own
/// icon slot), the same effect and item entries (links left out) and the same RandSeed.
/// </summary>
public class MonsterLoadProgramTests
{
    private static readonly string? File_ = PorGoldenCaptures.FindFixtures(AppContext.BaseDirectory) is { } d
        ? Path.Combine(d, "..", "program-v1.3", "monsters.json.gz") : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_) || !PorData.Present)
                Skip = "needs the private fixture program-v1.3/monsters.json.gz and the game files";
        }
    }

    private static bool Skipped(int i) => i is >= 0x7F and <= 0x82 or >= 0xC8 and <= 0xCB or >= 0x104 and <= 0x10B or 0xBF;

    [OracleFact]
    public void Monster_loader_matches_the_program()
    {
        var game = PorData.Open()!;
        using var gz = new GZipStream(File.OpenRead(File_!), CompressionMode.Decompress);
        using var doc = JsonDocument.Parse(gz);
        var fails = new List<string>();
        int n = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            int disk = k.GetProperty("disk").GetInt32(), id = k.GetProperty("id").GetInt32();
            string where = $"MON{disk} {id}";
            var memory = new EclMemory { Disk = (byte)disk, Party = new EclParty() };
            var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
            var host = new EncounterHost(memory, new ScriptedEclHost { Rng = rng }, new ScriptedEncounterUi(),
                new RecordingCombatRunner(), new PorEncounterData(game));
            host.LoadMonster((ushort)id, 1, 0);
            var c = host.State.Monsters[^1];
            var want = Convert.FromHexString(k.GetProperty("record").GetString()!);
            for (int i = 0; i < want.Length; i++)
                if (!Skipped(i) && c.Record[i] != want[i])
                {
                    fails.Add($"{where}: record +{i:X} {c.Record[i]:X2} vs {want[i]:X2}");
                    break;
                }
            void Lists(string what, List<byte[]> got, JsonElement exp, int linkAt)
            {
                var w = exp.EnumerateArray().Select(e => Convert.FromHexString(e.GetString()!)).ToList();
                if (got.Count != w.Count)
                {
                    fails.Add($"{where}: {what} count {got.Count} vs {w.Count}");
                    return;
                }
                for (int j = 0; j < w.Count; j++)
                    for (int i = 0; i < w[j].Length; i++)
                        if ((i < linkAt || i >= linkAt + 4) && got[j][i] != w[j][i])
                        {
                            fails.Add($"{where}: {what} {j} +{i:X}");
                            return;
                        }
            }
            Lists("effect", c.Effects, k.GetProperty("effects"), 5);
            Lists("item", c.Items, k.GetProperty("items"), 0x2A);
            if (rng.Seed != k.GetProperty("seedAfter").GetUInt32())
                fails.Add($"{where}: RandSeed");
            n++;
        }
        Assert.True(n >= 300, $"{n} cases");
        Assert.True(fails.Count == 0, $"{fails.Count} differ:\n" + string.Join("\n", fails.Take(30)));
    }

    /// <summary>
    /// The GEO loader 0x2F9BE (the same fixture, "geo"): every GEO&lt;d&gt; block read into the map buffer over whatever
    /// it held, and $49C5 := the id. <see cref="AreaLoop.LoadMap"/> on <see cref="PorGameDirectory.LoadMap"/> must give
    /// the same four planes and cell.
    /// </summary>
    [OracleFact]
    public void Geo_loader_matches_the_program()
    {
        var game = PorData.Open();
        using var gz = new GZipStream(File.OpenRead(File_!), CompressionMode.Decompress);
        using var doc = JsonDocument.Parse(gz);
        int n = 0;
        foreach (var k in doc.RootElement.GetProperty("geo").EnumerateArray())
        {
            int disk = k.GetProperty("disk").GetInt32(), id = k.GetProperty("id").GetInt32();
            var m = new EclMemory { Disk = (byte)disk };
            var vm = new EclVm(m, new ScriptedEclHost());
            var loop = new GoldBox.Core.Explore.AreaLoop(vm, new TurboPascalRandom(0), new NoAreaUi()) { MapSource = game.LoadMap };
            loop.LoadMap(id);
            Assert.True(loop.Map is not null, $"GEO{disk} {id}: no map");
            Assert.Equal(k.GetProperty("planes").GetString(), Convert.ToHexString(loop.Map!.Planes).ToLowerInvariant());
            // The loader writes $49C5 := id; Core's LOADFILES writes it before the load (EclVm, handler 0x19BA) and
            // a save's Load reads the map named by it, so the cell holds the id either way.
            Assert.Equal(id, k.GetProperty("cell49C5").GetInt32());
            Assert.Equal(id, loop.Map.Id);
            n++;
        }
        Assert.True(n >= 25, $"{n} blocks");
    }

    private sealed class NoAreaUi : GoldBox.Core.Explore.IAreaUi
    {
        public GoldBox.Core.Doors.DoorAction? ChooseDoorAction(GoldBox.Core.Doors.DoorBarrier barrier, IReadOnlyList<GoldBox.Core.Doors.DoorAction> choices) => null;
        public void Bump() { }
        public void Message(GoldBox.Core.Explore.AreaMessage message) { }
        public bool Camp() => false;
    }

    /// <summary>
    /// ADDNPC's routine 0x1F248 (the same fixture, "npc"): with the party size $6E3E below 8 it builds the record
    /// (0x1EEAA, morale +0xAB, class pick, body +0xBC and head +0xBB from the program's tables) as
    /// <see cref="EncounterHost.CreateNpc"/> does, RandSeed included; at 8 or more it does nothing, as the VM's ADDNPC
    /// (no member added, no draw).
    /// </summary>
    [OracleFact]
    public void Addnpc_record_matches_the_program()
    {
        var game = PorData.Open()!;
        using var gz = new GZipStream(File.OpenRead(File_!), CompressionMode.Decompress);
        using var doc = JsonDocument.Parse(gz);
        var fails = new List<string>();
        int built = 0, refused = 0;
        foreach (var k in doc.RootElement.GetProperty("npc").EnumerateArray())
        {
            int disk = k.GetProperty("disk").GetInt32(), id = k.GetProperty("id").GetInt32(), size = k.GetProperty("size").GetInt32();
            string where = $"ADDNPC MON{disk} {id} size {size}";
            var memory = new EclMemory { Disk = (byte)disk, Party = new EclParty() };
            memory.Write(EclPartyRules.PartySizeCell, (ushort)size);
            var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
            var host = new EncounterHost(memory, new ScriptedEclHost { Rng = rng }, new ScriptedEncounterUi(),
                new RecordingCombatRunner(), new PorEncounterData(game));
            var rec = k.GetProperty("record");
            if (rec.ValueKind == JsonValueKind.Null)
            {
                refused++;
                if (size < 8)
                    fails.Add($"{where}: the program built nothing");
                var vm = new EclVm(memory, host);
                memory.LoadScriptBlock(new EclAsm().Op(EclOpcodes.AddNpc, Opnd.Imm8(id), Opnd.Imm8(0)).Op(EclOpcodes.Exit).Build());
                vm.ReadVectors();
                vm.RunFrom(EclAsm.CodeStart);
                if (memory.Party.Members.Count != 0 || rng.Draws != 0)
                    fails.Add($"{where}: the VM added a member or drew");
                continue;
            }
            built++;
            var c = host.CreateNpc((ushort)id)!;
            var want = Convert.FromHexString(rec.GetString()!);
            for (int i = 0; i < want.Length; i++)
                if (!Skipped(i) && c.Record[i] != want[i])
                {
                    fails.Add($"{where}: record +{i:X} {c.Record[i]:X2} vs {want[i]:X2}");
                    break;
                }
            if (rng.Seed != k.GetProperty("seedAfter").GetUInt32())
                fails.Add($"{where}: RandSeed");
        }
        Assert.True(built > 300 && refused > 20, $"{built} built, {refused} refused");
        Assert.True(fails.Count == 0, $"{fails.Count} differ:\n" + string.Join("\n", fails.Take(30)));
    }
}

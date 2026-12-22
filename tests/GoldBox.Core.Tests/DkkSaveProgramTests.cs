using System.IO.Compression;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Data.Module.Dkk;
using GoldBox.Data.Module.Pod;
using GoldBox.Data.Module.Sotsb;

namespace GoldBox.Core.Tests;

/// <summary>
/// Death Knights' save writer, loader, vault files and monster loader against the program itself on made-up disks
/// (tools/scripts/dkk_save_oracle.py, fixture dkk/program-v1.10/save.json.gz; docs/re/dkk-save.md). Heap pointers and the
/// leftovers between the name slots are 0 on both sides.
/// </summary>
public class DkkSaveProgramTests
{
    private const string Fixture = "save.json.gz";
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
            if (Path.Combine(d.FullName, "tests", "fixtures-private", "dkk", "program-v1.10", Fixture) is var p && File.Exists(p))
                return p;
        return null;
    }

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture dkk/program-v1.10/" + Fixture;
        }
    }

    private static readonly Lazy<JsonDocument> Doc = new(() =>
    {
        using var z = new GZipStream(File.OpenRead(File_!), CompressionMode.Decompress);
        return JsonDocument.Parse(z);
    });

    private static JsonElement[] Part(string name) => [.. Doc.Value.RootElement.GetProperty(name).EnumerateArray()];
    private static int Int(JsonElement t, string name) => t.GetProperty(name).GetInt32();
    private static string Str(JsonElement t, string name) => t.GetProperty(name).GetString()!;
    private static byte[] Hex(JsonElement t) => Convert.FromHexString(t.GetString()!);
    private static byte[]? HexOrNull(JsonElement t) => t.ValueKind == JsonValueKind.Null ? null : Hex(t);
    private static List<byte[]> List(JsonElement t, string name) => [.. t.GetProperty(name).EnumerateArray().Select(Hex)];
    private static short[] Shorts(JsonElement t, string name) => [.. t.GetProperty(name).EnumerateArray().Select(x => x.GetInt16())];
    private static string S(byte[]? b) => b is null ? "-" : Convert.ToHexString(b);

    private static Dictionary<string, byte[]> Files(JsonElement t) => t.EnumerateObject().ToDictionary(p => p.Name, p => Hex(p.Value));

    private static EclVm Vm() => new(new EclMemory(profile: EclProfiles.Dkk110), new ScriptedEclHost());

    private static byte[] Joined(JsonElement m) => DkkRecord.Join(Hex(m.GetProperty("rec")), HexOrNull(m.GetProperty("wiz")));

    private static EclCharacter Member(JsonElement m)
    {
        var c = new EclCharacter(Joined(m), DkkRecord.Size, CreatureLayout.Dkk);
        c.Items.AddRange(List(m, "items"));
        c.Effects.AddRange(List(m, "effects"));
        return c;
    }

    private static void Areas(EclMemory m, JsonElement cells)
    {
        var a = cells.EnumerateArray().Select(Hex).ToArray();
        for (int i = 0; i < 0x400; i++)
            (m.Cells4900[i], m.Cells6B00[i]) = (a[0][i], a[1][i]);
        for (int i = 0; i < 0x200; i++)
            m.Cells9700[i] = a[2][i];
    }

    private static string[] Areas(EclMemory m) =>
        [S([.. m.Cells4900[..0x400].ToArray().Select(x => (byte)x)]), S([.. m.Cells6B00[..0x400].ToArray().Select(x => (byte)x)]),
            S([.. m.Cells9700[..0x200].ToArray().Select(x => (byte)x)])];

    /// <summary>Two saves in a row from one memory: the disk's files after each (<c>:2808</c>, <c>:0abc</c>, <c>:09dc</c>, <c>:2e1d</c>,
    /// <c>:302d</c>).</summary>
    [OracleFact]
    public void Every_file_of_a_save_matches_the_program()
    {
        int cases = 0;
        foreach (var t in Part("save"))
        {
            var vm = Vm();
            var m = vm.Memory;
            Areas(m, t.GetProperty("cells"));
            var st = t.GetProperty("state");
            m.GameSpeed = (byte)Int(st, "speed");
            m.Disk = (byte)Int(st, "disk");
            m.PreviousGameMode = (byte)Int(st, "prev");
            m.GameMode = (byte)Int(st, "mode");
            var pos = Shorts(st, "pos");
            (m.Position.X, m.Position.Y, m.Position.Facing, m.Position.WallAhead, m.Position.EventByte) =
                ((byte)pos[0], (byte)pos[1], (byte)pos[2], (byte)pos[3], (byte)pos[4]);
            var w = Shorts(st, "walls");
            var party = new EclParty();
            party.Members.AddRange(t.GetProperty("party").EnumerateArray().Select(Member));
            var disk = Files(t.GetProperty("before"));
            char slot = Str(t, "slot")[0];
            bool changed = t.GetProperty("dirty").GetBoolean();
            ushort bank = (ushort)(m.Cells4900[0x133] | m.Cells4900[0x134] << 8);
            foreach (var s in t.GetProperty("saves").EnumerateArray())
            {
                char letter = (char)('A' + Int(s, "letter"));
                var files = DkkSaveGame.Build(m, party, letter, (byte)Int(st, "pics"), (byte)Int(st, "anim"),
                    [.. Enumerable.Range(0, 4).Select(k => (w[2 * k], w[2 * k + 1]))]);
                // :0abc erases the three optional files of each stem it writes; a bigger older party's other files stay
                foreach (var stem in Enumerable.Range(1, party.Members.Count).Select(k => DkkSaveGame.Stem(letter, k)))
                    foreach (var ext in new[] { DkkSaveGame.CasterExtension, DkkSaveGame.ItemExtension, DkkSaveGame.EffectExtension })
                        disk.Remove(stem + ext);
                disk[files.SaveName] = files.Pty;
                foreach (var (name, bytes) in files.Files)
                    disk[name] = bytes;
                switch (PodVault.SaveStep(letter, changed, slot))
                {
                    case PodVaultStep.RenameTemp:
                        disk.Remove(PodVault.TempFileName.ToUpperInvariant(), out var temp);
                        disk[PodVault.FileName(letter)] = temp!;
                        break;
                    case PodVaultStep.CopyCurrentSlot:
                        var (money, items, _) = DkkVault.Load(disk.GetValueOrDefault(PodVault.FileName(slot)), bank);
                        disk[PodVault.FileName(letter)] = PodVault.Write(money, items);
                        break;
                }
                (slot, changed) = (letter, false);
                var want = Files(s.GetProperty("files"));
                Assert.Equal(want.Keys.Order(StringComparer.Ordinal), disk.Keys.Order(StringComparer.Ordinal));
                foreach (var (name, bytes) in want)
                    Assert.True(bytes.AsSpan().SequenceEqual(Unlinked(name, disk[name])), $"case {cases}, slot {letter}: {name}");
                Assert.Equal((letter, 0), ((char)Int(s, "slot"), Int(s, "changed")));
            }
            cases++;
        }
        Assert.Equal(60, cases);
    }

    /// <summary>An item file's next pointers as 0, the way the fixture stores them.</summary>
    private static byte[] Unlinked(string name, byte[] file)
    {
        if (!name.EndsWith(".DAT", StringComparison.Ordinal))
            return file;
        var b = file.ToArray();
        for (int at = PodVault.MoneySize; at + 0x3F <= b.Length; at += 0x3F)
            b.AsSpan(at + 0x2A, 4).Clear();
        return b;
    }

    /// <summary>The loader <c>:1ef0</c> with <c>:10d7</c> and <c>:1d90</c>: the memory, the members, and what is loaded after them.</summary>
    [OracleFact]
    public void A_loaded_save_matches_the_program()
    {
        int cases = 0;
        foreach (var t in Part("load"))
        {
            var sg = new DkkSaveGame(Hex(t.GetProperty("pty")));
            var vm = Vm();
            var log = new List<string>();
            vm.CokStatRecalc = _ => log.Add("stat");
            vm.CokClassRecalc = _ => log.Add("class");
            sg.ApplyTo(vm.Memory);
            var members = t.GetProperty("party").EnumerateArray().ToArray();
            var gone = Shorts(t, "gone").Select(x => (int)x).ToHashSet();
            var party = new EclParty();
            bool missing = false;
            Assert.Equal(members.Length, sg.PartyFileStems.Count);
            for (int k = 0; k < members.Length; k++)
            {
                if (gone.Contains(k))
                    continue;
                var (items, effects) = (List(members[k], "items"), List(members[k], "effects"));
                var c = DkkSaveGame.LoadChar(vm, Hex(members[k].GetProperty("rec")), HexOrNull(members[k].GetProperty("wiz")),
                    items.Count > 0 ? [.. items.SelectMany(b => b)] : null, effects.Count > 0 ? [.. effects.SelectMany(b => b)] : null,
                    _ => log.Add("strength"), ref missing);
                DkkSaveGame.Join(vm, party, c, ref missing);
            }
            var load = sg.Load();
            if (load.BigPicture112)
                log.Add("bigpic 112");
            if (load.ReadsMap)
                log.Add($"map {sg.MapId}");
            if (load.WallSetLoad is { } w)
                log.Add($"walls {w.Slot & 0xFF} {w.Id & 0xFF}");
            var o = t.GetProperty("out");
            var m = vm.Memory;
            string at = $"case {cases}";
            Assert.Equal(o.GetProperty("cells").EnumerateArray().Select(x => S(Hex(x))), Areas(m));
            Assert.Equal(Shorts(o, "pos").Select(x => (byte)x), sg.Position.ToArray());
            Assert.Equal((Int(o, "speed"), Int(o, "disk"), Int(o, "prev"), Int(o, "mode")),
                ((int)m.GameSpeed, (int)m.Disk, (int)m.PreviousGameMode, (int)m.GameMode));
            Assert.Equal((Int(o, "pics"), Int(o, "anim")), (sg.Cell(0x4BFF) >> 1, sg.Cell(0x4BFF) & 1));
            Assert.Equal(Shorts(o, "walls"), sg.WallSets.SelectMany(x => new[] { x.Id, x.Slot }));
            Assert.Equal('A' + Int(t, "letter"), Int(o, "slot"));
            Assert.Equal(o.GetProperty("log").EnumerateArray().Select(e => string.Join(' ', e.EnumerateArray().Select(x => x.ToString()))), log);
            var want = o.GetProperty("party").EnumerateArray().ToArray();
            Assert.Equal(want.Length, party.Members.Count);
            for (int k = 0; k < want.Length; k++)
            {
                Assert.True(S(Joined(want[k])) == S(party.Members[k].Record), $"{at}, member {k}");
                Assert.Equal(List(want[k], "items").Select(S), party.Members[k].Items.Select(S));
                Assert.Equal(List(want[k], "effects").Select(S), party.Members[k].Effects.Select(S));
            }
            cases++;
        }
        Assert.Equal(80, cases);
    }

    /// <summary>The vault reader <c>:2e1d</c> (Champions' bank money without a file) and writer <c>:302d</c>.</summary>
    [OracleFact]
    public void The_vault_files_match_the_program()
    {
        int cases = 0;
        foreach (var t in Part("vault"))
        {
            var files = Files(t.GetProperty("files"));
            var (name, _) = PodVault.LoadName(files.ContainsKey("TMPVAULT.DAT"), 'B');
            var (money, items, _) = DkkVault.Load(files.GetValueOrDefault(name.ToUpperInvariant()), (ushort)Int(t, "bank"));
            var written = PodVault.Write(money, items);
            Assert.Equal(S(Hex(t.GetProperty("money"))), S(written[..PodVault.MoneySize]));
            Assert.Equal(List(t, "items").Select(S), items.Select(i => S([.. i[..0x2A], 0, 0, 0, 0, .. i[0x2E..]])));
            Assert.Equal(S(Hex(t.GetProperty("written"))), S(Unlinked("X.DAT", written)));
            Assert.Equal(1, Int(t, "changed"));
            cases++;
        }
        Assert.Equal(120, cases);
    }

    /// <summary>The monster loader <c>:19a2</c>: the record with its caster part, items and effects; no rolls.</summary>
    [OracleFact]
    public void A_loaded_monster_matches_the_program()
    {
        int cases = 0;
        foreach (var t in Part("monster"))
        {
            var b = Files(t.GetProperty("blocks"));
            List<byte[]> Cut(string k, int n) => b.TryGetValue(k, out var x) ? [.. x.Chunk(n)] : [];
            var got = DkkEclMonsters.Load(new MonsterData(DkkRecord.Join(b["CHA"], b.GetValueOrDefault("WIZ")), Cut("ITM", 0x3F), Cut("SPC", 9)))!;
            var want = t.GetProperty("out");
            Assert.True(S(Joined(want)) == S(got.Record), $"case {cases}");
            Assert.Equal(List(want, "items").Select(S), got.Items.Select(S));
            Assert.Equal(List(want, "effects").Select(S), got.Effects.Select(S));
            cases++;
        }
        Assert.Equal(100, cases);
    }

    /// <summary>The camp Save's count <c>tpov_0057:3106</c>, key 0: byte 0x1F6 of the first area up to 9, then 0.</summary>
    [Fact]
    public void The_camp_save_counts_to_nine_and_starts_over()
    {
        var m = Vm().Memory;
        for (int k = 1; k < 10; k++)
            Assert.Equal(k, GoldBox.Data.Por.PorGame.DkkCampSaveCount(m));
        Assert.Equal(9, SotsbSaveGame.Stored(m, 0x4CF6));
        Assert.Equal(0, GoldBox.Data.Por.PorGame.DkkCampSaveCount(m));
        Assert.Equal(1, GoldBox.Data.Por.PorGame.DkkCampSaveCount(m));
    }
}

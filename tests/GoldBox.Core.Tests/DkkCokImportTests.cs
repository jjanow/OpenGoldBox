using System.Text.Json;
using GoldBox.Characters;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dkk;
using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Cok;
using GoldBox.Data.Module.Dkk;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Module.Sotsb;
using GoldBox.Data.Pod;

namespace GoldBox.Core.Tests;

/// <summary>
/// Champions of Krynn's characters in Death Knights (docs/re/dkk-cok-import.md): the import against the program's routine
/// (<c>cok_import.json</c>) and against the files the program itself made of Champions' shipped party and roster
/// (<c>dosbox-v1.10/import</c>), then the codec, the files, the transfer and the manager.
/// </summary>
public sealed class DkkCokImportTests
{
    private static string? Fixture(params string[] name)
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine([d.FullName, "tests", "fixtures-private", "dkk", .. name]);
            if (Path.Exists(p))
                return p;
        }
        return null;
    }

    private static string Made(string folder) => Fixture("dosbox-v1.10", "import", folder)!;

    /// <summary>A fact on a private fixture (and, with <paramref name="game"/>, the Death Knights folder).</summary>
    private sealed class ImportFactAttribute : FactAttribute
    {
        public ImportFactAttribute(string fixture, bool game = false)
        {
            if (Fixture(fixture.Split('/')) is null)
                Skip = $"needs the private fixture tests/fixtures-private/dkk/{fixture}";
            else if (game && !DkkData.Present)
                Skip = DkkData.SkipReason;
        }
    }

    /// <summary>Pointer bytes of a saved record, heap addresses of the program's run.</summary>
    private static readonly (int At, int Length)[] Pointers = [(0x3A, 4), (0x7D, 16), (0xAD, 4), (0xB9, 8), (0xC2, 4)];

    private static byte[] Clean(byte[] record)
    {
        var r = record.ToArray();
        foreach (var (at, n) in Pointers)
            r.AsSpan(at, n).Clear();
        return r;
    }

    private static List<byte[]> Clean(byte[]? file, int size, int next) =>
        [.. PodCharacterFiles.Split(file, size).Select(r => { r = r.ToArray(); r.AsSpan(next, 4).Clear(); return r; })];

    [ImportFact("program-v1.10/cok_import.json")]
    public void The_import_and_the_own_load_match_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Fixture("program-v1.10", "cok_import.json")!));
        int own = 0, imported = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            byte[]? Hex(string name) => k.GetProperty(name).GetString() is { } s ? Convert.FromHexString(s) : null;
            string[] List(string name) => [.. k.GetProperty(name).EnumerateArray().Select(v => v.GetString()!)];
            var calls = new List<string>();
            bool missing = false;
            EclCharacter c;
            if (k.GetProperty("own").GetBoolean())
            {
                own++;
                var vm = new EclVm(new EclMemory(profile: EclProfiles.Dkk110), new ScriptedEclHost())
                {
                    CokStatRecalc = _ => calls.Add("stat"),
                    CokClassRecalc = _ => calls.Add("class"),
                };
                c = DkkSaveGame.LoadChar(vm, Hex("record")!, Hex("wiz"), Hex("items"), Hex("effects"), _ => calls.Add("strength"), ref missing);
            }
            else
            {
                imported++;
                c = DkkCokImport.Import(Hex("record"), Hex("items"), Hex("effects"), null);
            }
            Assert.False(missing);
            var (record, caster) = DkkRecord.Split(c.Record);
            Assert.Equal(k.GetProperty("out").GetString(), Convert.ToHexStringLower(Flag(record)));
            Assert.Equal(k.GetProperty("outWiz").GetString(), caster is null ? null : Convert.ToHexStringLower(caster));
            Assert.Equal(List("outItems"), c.Items.Select(Convert.ToHexStringLower));
            Assert.Equal(List("outEffects"), c.Effects.Select(Convert.ToHexStringLower));
            Assert.Equal(["stat", "strength", "class"], k.GetProperty("calls").EnumerateArray().Select(v => v[0].GetString()));
            if (k.GetProperty("own").GetBoolean())
                Assert.Equal(["stat", "strength", "class"], calls);
        }
        Assert.Equal((60, 180), (own, imported));

        static byte[] Flag(byte[] record)
        {
            bool has = DkkRecord.HasCaster(record);
            record.AsSpan(DkkRecord.CasterPointer, 4).Clear();
            record[DkkRecord.CasterPointer] = (byte)(has ? 1 : 0);
            return record;
        }
    }

    private static EclVm Vm(CokRecalc? recalc) => new(new EclMemory(profile: EclProfiles.Dkk110), new ScriptedEclHost())
    {
        CokStatRecalc = recalc is null ? null : c => recalc.Stat(c),
        CokClassRecalc = recalc is null ? null : c => recalc.Class(c),
    };

    /// <summary>The program's order on an import (<c>cok_import.json</c>'s calls); the strength step between them changes the record.</summary>
    [Fact]
    public void The_import_recalculates_statistics_strength_and_class_in_this_order()
    {
        var calls = new List<string>();
        var vm = Vm(null);
        Assert.Null(DkkCokImport.Recalculations(vm)); // a step is missing
        vm.CokStatRecalc = _ => calls.Add("stat");
        vm.CokClassRecalc = _ => calls.Add("class");
        DkkCokImport.Import(Cok("X"), null, null, DkkCokImport.Recalculations(vm));
        Assert.Equal(["stat", "class"], calls);
    }

    private static CokRecalc? Recalc() => DkkFight.Kit(new DkkGameDirectory(DkkData.Dir!))?.CokRecalc;

    /// <summary>What the three recalculations change on Champions' shipped party (joined offsets): the knight's saves, the kender's
    /// thief skills, one known spell of the two mages.</summary>
    private static readonly Dictionary<int, int[]> Recalculated = new()
    {
        [0] = [0x2A, 0x2B, 0x2C, 0x2D, 0x2E],
        [3] = [0x32, 0x33, 0x34, 0x35, 0x36, 0x37, 0x38, 0x39],
        [4] = [0xD8 + 0x51],
        [5] = [0xD8 + 0x51],
    };

    /// <summary>Load > Champions on the save the program was given: the saved files are the program's, byte for byte up to its heap
    /// pointers; without the recalculations (a kit without them) only the bytes they set differ.</summary>
    [ImportFact("dosbox-v1.10/import/dkk", game: true)]
    public void The_shipped_champions_party_becomes_the_programs_files()
    {
        var recalc = Recalc();
        var vm = Vm(recalc);
        var party = new EclParty();
        bool missing = false;
        var read = PodSecretLoad.FolderReader(Made("cok"));
        var members = DkkCokLoad.Load(vm, party, read("SAVGAMA.DAT")!, read, ref missing);
        Assert.Equal((6, recalc is null), (members.Count, missing));
        CheckParty(party, "dkk", 'B', recalc is null ? Recalculated : [], recalc is null ? -1 : 3);
    }

    /// <summary>Add > Champions on two <c>.WHO</c> files: the members of the program's save C.</summary>
    [ImportFact("dosbox-v1.10/import/dkk-roster", game: true)]
    public void The_champions_roster_becomes_the_programs_files()
    {
        var recalc = Recalc();
        var vm = Vm(recalc);
        var party = new EclParty();
        bool missing = false;
        var who = PodSecretLoad.FolderReader(Made("cok-roster"));
        foreach (var stem in new[] { "ISTANHOR", "SIRSTRON" })
            DkkSaveGame.Join(vm, party, DkkCokImport.Import(who(stem + ".WHO"), who(stem + ".STF"), who(stem + ".SFX"),
                DkkCokImport.Recalculations(vm)), ref missing);
        CheckParty(party, "dkk-roster", 'C', recalc is null ? new() { [1] = Recalculated[0] } : []);
    }

    /// <summary>Remove, then Add: the knight of the program's save B is written as the program wrote its roster file, and the file
    /// loads as the save's member does.</summary>
    [ImportFact("dosbox-v1.10/import/roster")]
    public void The_roster_file_is_the_programs()
    {
        var saved = DkkCharacterFiles.Read(PorCharacterFiles.Find(Made("dkk"), "CHRDATB1.GAM")!);
        var roster = PodSecretLoad.FolderReader(Made("roster"));
        var files = DkkSaveGame.MemberFiles("SIRSTRON", saved.Record, saved.Items, saved.Effects);
        Assert.Equal(roster("SIRSTRON.PC"), files[0].Bytes);
        Assert.Equal(["SIRSTRON.GAM", "SIRSTRON.WIZ", "SIRSTRON.JNK"], files.Select(f => f.Name));
        Assert.All(files.Skip(1), f => Assert.Equal(roster(f.Name), f.Bytes));
        var vm = Vm(null);
        bool missing = false;
        var c = DkkSaveGame.LoadChar(vm, roster("SIRSTRON.PC")!, roster("SIRSTRON.WIZ"), roster("SIRSTRON.JNK"), roster("SIRSTRON.EFF"), null, ref missing);
        Assert.Equal(Clean(saved.Record), Clean(c.Record));
        Assert.Equal(saved.Items.Count, c.Items.Count);
    }

    /// <param name="party">The party as loaded.</param>
    /// <param name="folder">The program's files.</param>
    /// <param name="slot">Their slot.</param>
    /// <param name="differ">Per member the bytes that may (and must) differ.</param>
    /// <param name="thief">The member whose thief skills are not compared: the kit fixes the program's race rows for them (original-bugs.md
    /// "CoK thief race rows"); with the program's own rows (<c>FaithfulThiefRaceRows</c>, <c>FaithfulThiefWrap</c>) they are equal too.</param>
    private static void CheckParty(EclParty party, string folder, char slot, Dictionary<int, int[]> differ, int thief = -1)
    {
        var read = PodSecretLoad.FolderReader(Made(folder));
        var stems = new DkkSaveGame(read(DkkSaveGame.FileName(slot))!).PartyFileStems;
        Assert.Equal(stems.Count, party.Members.Count);
        for (int i = 0; i < stems.Count; i++)
        {
            var files = DkkSaveGame.MemberFiles(stems[i], party.Members[i].Record, party.Members[i].Items, party.Members[i].Effects)
                .ToDictionary(f => f.Name, f => f.Bytes);
            byte[]? Ours(string extension) => files.GetValueOrDefault(stems[i] + extension);
            var theirs = DkkRecord.Join(read(stems[i] + ".GAM")!, read(stems[i] + ".WIZ"));
            var ours = DkkRecord.Join(Ours(".GAM")!, Ours(".WIZ"));
            Assert.Equal(DkkRecord.HasCaster(theirs), DkkRecord.HasCaster(ours));
            Assert.Equal(read(stems[i] + ".WIZ") is null, Ours(".WIZ") is null);
            (theirs, ours) = (Clean(theirs), Clean(ours));
            if (i == thief)
                theirs.AsSpan(0x32, 8).CopyTo(ours.AsSpan(0x32));
            var off = Enumerable.Range(0, DkkRecord.Size).Where(o => theirs[o] != ours[o]).ToArray();
            Assert.Equal(differ.GetValueOrDefault(i, []), off);
            Assert.Equal(Clean(read(stems[i] + ".JNK"), 0x3F, 0x2A), Clean(Ours(".JNK"), 0x3F, 0x2A));
            Assert.Equal(Clean(read(stems[i] + ".EFF"), 9, 5), Clean(Ours(".EFF"), 9, 5));
        }
    }

    // ---- made-up characters (no game data)

    private static byte[] Cok(string name, byte cls = 2, byte race = 6, byte age = 20)
    {
        var r = CokCharacterCodec.Template();
        r[0] = (byte)name.Length;
        System.Text.Encoding.Latin1.GetBytes(name).CopyTo(r, 1);
        (r[0x5A], r[0x5B], r[0x60]) = (race, cls, age);
        return r;
    }

    /// <summary>The program lets Champions' NPCs through (it tests the byte the import never fills): fixed, they stay behind.</summary>
    [ImportFact("dosbox-v1.10/import/cok")]
    public void A_champions_npc_stays_behind_and_the_bank_balance_comes_along()
    {
        var read = PodSecretLoad.FolderReader(Made("cok"));
        var save = read("SAVGAMA.DAT")!;
        (save[DkkCokImport.BankFileOffset], save[DkkCokImport.BankFileOffset + 1]) = (0x34, 0x12);
        byte[]? WithNpc(string name)
        {
            var b = read(name)?.ToArray();
            if (name.StartsWith("CHRDATA2.SAV", StringComparison.OrdinalIgnoreCase))
                b![DkkCokImport.CokNpcByte] = 0x84;
            return b;
        }
        var vm = Vm(null);
        var party = new EclParty();
        bool missing = false;
        var members = DkkCokLoad.Load(vm, party, save, WithNpc, ref missing);
        Assert.Equal(5, members.Count);
        Assert.Equal([0, 1, 2, 3, 4], party.Members.Select(m => (int)m[DkkSaveGame.IconSlot]));
        Assert.Equal(5, SotsbSaveGame.Stored(vm.Memory, DkkSaveGame.PartySizeCell));
        Assert.Equal((0x34, 0x12), (SotsbSaveGame.Stored(vm.Memory, 0x4C33), SotsbSaveGame.Stored(vm.Memory, 0x4C34)));
        Assert.Equal(0, vm.Memory.GameMode);
        var npc = WithNpc("CHRDATA2.SAV")!;
        Assert.True(DkkCokImport.LoadDrops(npc));
        Assert.False(DkkCokImport.LoadDrops(npc, faithful: true));
        Assert.Equal(0, DkkCokImport.Record(npc)[DkkSaveGame.NpcByte]); // why the program never drops one
    }

    [Theory]
    [InlineData(0, 1500, 1200)]
    [InlineData(2, 201, 200)]
    [InlineData(3, 301, 300)]
    [InlineData(5, 199, 199)]
    [InlineData(5, 200, 70)]
    [InlineData(6, 51, 50)]
    [InlineData(7, 999, 999)]
    public void The_age_is_capped_by_race(int race, int age, int after) =>
        Assert.Equal(after, DkkCokImport.Age((byte)race, (ushort)age));

    [Fact]
    public void Only_champions_goes_to_death_knights_and_only_the_dark_queen_takes_from_it()
    {
        const string cok = "cok-dos", dkk = "dkk-dos";
        Assert.True(Transfers.Takes(dkk, cok));
        Assert.Null(Transfers.NoneBetween(cok, dkk));
        foreach (var other in CharacterFormats.All.Select(f => f.Format).Where(f => f != dkk))
        {
            Assert.Equal(other == "dqk-dos", Transfers.Takes(other, dkk));
            Assert.Equal(other == "dqk-dos", Transfers.NoneBetween(dkk, other) is null);
            if (other != cok)
            {
                Assert.False(Transfers.Takes(dkk, other));
                Assert.Equal(Transfers.NoneToDkk, Transfers.NoneBetween(other, dkk));
            }
        }
    }

    [Fact]
    public void The_managers_transfer_is_the_import_and_keeps_wide_hit_points()
    {
        var mage = Cok("RAISTLIN", cls: 5);
        mage[0x63 + 7] = 1; // knows spell 8
        var sword = new byte[63];
        var left = new byte[63];
        (sword[0x2E], left[0x2E]) = (35, 47);
        var c = new CokCharacterCodec().Decode(new NativeCharacter(mage, [sword, left], []));
        c = c with { HitPoints = c.HitPoints with { Current = 300, Max = 310 } };
        var d = Transfers.Apply(c, "dkk-dos").Character;
        Assert.Equal(("dkk-dos", "RAISTLIN", 300, 310), (d.Native!.Format, d.Name, d.HitPoints.Current, d.HitPoints.Max));
        Assert.Equal([35], d.Items.Select(i => i.Type));
        Assert.Equal(c.Spells!.Known, d.Spells!.Known);
        Assert.Equal(c.Classes, d.Classes);
        Assert.Equal(c.Race, d.Race);
        var npc = Cok("NPC");
        npc[DkkCokImport.CokNpcByte] = 0x90;
        Assert.Contains("NPC", Assert.Throws<ArgumentException>(() =>
            Transfers.Apply(new CokCharacterCodec().Decode(new NativeCharacter(npc, [], [])), "dkk-dos")).Message);
    }

    [Fact]
    public void A_fighter_has_no_caster_part_until_a_spell_is_given()
    {
        var c = new DkkCharacterCodec().Decode(DkkCharacterFiles.FromCok(new NativeCharacter(Cok("CARAMON"), [], [])));
        Assert.False(DkkRecord.HasCaster(new DkkCharacterCodec().Encode(c).Record));
        var (e, _) = CharacterEditor.Apply(c, ["spell+=114", "money.steel=70"]);
        var n = new DkkCharacterCodec().Encode(e);
        Assert.True(DkkRecord.HasCaster(n.Record));
        var back = new DkkCharacterCodec().Decode(n);
        Assert.Equal([114], back.Spells!.Known);
        Assert.Equal(70, back.Money["steel"]);
        Assert.Throws<ArgumentException>(() => CharacterEditor.Apply(c, ["money.gold=1"]));
        // a mage built from a document alone has one before the first spell
        var mage = new DkkCharacterCodec().Decode(DkkCharacterFiles.FromCok(new NativeCharacter(Cok("DALAMAR", cls: 5), [], []))) with { Native = null };
        Assert.True(DkkRecord.HasCaster(new DkkCharacterCodec().Encode(mage).Record));
        Assert.False(DkkRecord.HasCaster(new DkkCharacterCodec().Encode(c with { Native = null }).Record));
    }

    [DkkFact]
    public void The_shipped_party_reads_encodes_and_exports_as_its_own_files()
    {
        var dir = Directory.CreateTempSubdirectory("goldbox-dkk-export-");
        try
        {
            var party = CharacterImport.Read(Path.Combine(DkkData.Dir!, "SAVGAMA.PTY"));
            Assert.Equal(["SIR DRYDEN", "LILLITH", "TANAR", "FLAVIUS", "NEACAIL", "CELESTE"], party.Select(c => c.Name));
            var native = DkkCharacterFiles.ReadSaveGameParty(Path.Combine(DkkData.Dir!, "SAVGAMA.PTY"));
            foreach (var (c, n) in party.Zip(native))
            {
                Assert.Equal(n.Record, new DkkCharacterCodec().Encode(c).Record);
                var written = CharacterExport.Write(CharacterExport.Plan(c, "dkk-dos", ExportKind.Roster, dir.FullName), false);
                var back = DkkCharacterFiles.Read(Path.Combine(dir.FullName, written[0]));
                Assert.EndsWith(".PC", written[0]);
                Assert.Equal(DkkRecord.CharacterSize, new FileInfo(Path.Combine(dir.FullName, written[0])).Length);
                Assert.Equal(n.Record, back.Record);
                Assert.Equal(n.Items, back.Items);
                Assert.Equal(n.Effects, back.Effects);
            }
            Assert.Equal(party.Select(c => c.Name), CharacterExport.SaveMembers("dkk-dos", DkkData.Dir!).Select(m => m.Name));
        }
        finally
        {
            dir.Delete(true);
        }
    }

    [CokFact]
    public void The_tool_imports_a_champions_character_and_moves_it()
    {
        var dir = CharacterManagerTests.TempDir();
        var lib = Path.Combine(dir, "lib");
        (int Code, string Out, string Err) Run(params string[] a)
        {
            var (o, e) = (new StringWriter(), new StringWriter());
            return (new CharacterCli(o, e).Run(["--library", lib, .. a]), o.ToString(), e.ToString());
        }
        Assert.Equal(0, Run("import", CokData.Dir!).Code);
        var first = new CharacterLibrary(lib).List().First();
        var moved = Run("transfer", first.Id, "--to", "dkk-dos", "--apply");
        Assert.True(moved.Code == 0, moved.Err);
        Assert.Contains(".GAM", Run("export", first.Id, Path.Combine(dir, "out"), "--format", "dkk-dos").Out);
    }
}

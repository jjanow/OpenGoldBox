using GoldBox.Characters;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Cok;

namespace GoldBox.Core.Tests;

/// <summary>
/// The character manager's Champions of Krynn format (<see cref="CokCharacterCodec"/>, <see cref="CokCharacterFiles"/>,
/// <see cref="CokRulesCheck"/>): the 409-byte record (docs/re/cok-records.md), the files of a save game and the roster
/// (docs/re/cok-save.md), export, the editor, the rules check on the program's tables, and no transfer in or out.
/// </summary>
public class CokCharacterTests
{
    private static readonly CokCharacterCodec Codec = new();

    private static CharacterDocument Built(string name, Action<byte[]>? set = null, params byte[][] items)
    {
        var r = CokCharacterCodec.Template();
        r[0x142] = (byte)items.Length;
        set?.Invoke(r);
        return Codec.Decode(new NativeCharacter(r, items, [])) with { Name = name };
    }

    private static string Stem(int n) => $"CHRDATA{n}";

    private static CharacterDocument Shipped(int n) =>
        CharacterImport.Read(PorCharacterFiles.Find(CokData.Dir!, Stem(n) + ".SAV")!).Single();

    [Fact]
    public void Decode_then_encode_gives_any_record_back()
    {
        var rng = new Random(228);
        for (int n = 0; n < 300; n++)
        {
            var r = new byte[CokCharacterCodec.RecordSize];
            rng.NextBytes(r);
            r[0] = (byte)rng.Next(0, 16);
            r[0x5B] = (byte)rng.Next(0, 19);
            var items = Enumerable.Range(0, rng.Next(0, 3)).Select(_ => { var b = new byte[63]; rng.NextBytes(b); return b; }).ToList();
            r[0x142] = (byte)items.Count;
            var effects = Enumerable.Range(0, rng.Next(0, 3)).Select(_ => { var b = new byte[9]; rng.NextBytes(b); return b; }).ToList();
            var doc = Codec.Decode(new NativeCharacter(r, items, effects));
            var back = Codec.Encode(CharacterLibrary.FromJson(CharacterLibrary.ToJson(doc)));
            Assert.Equal(r, back.Record);
            Assert.Equal(items, back.Items);
            Assert.Equal(effects, back.Effects);
        }
    }

    [Fact]
    public void Edits_land_on_the_records_offsets()
    {
        var doc = Built("STURM") with
        {
            Race = "human", Gender = "female", Alignment = "lawful-good", Age = 30, Experience = 123456,
            Classes = [new ClassLevel { Class = "knight", Level = 5 }],
            HitPoints = new HitPoints { Max = 300, Current = 35, Rolled = 38 },
            Money = new SortedDictionary<string, int>
                { ["silver"] = 1, ["copper"] = 2, ["bronze"] = 3, ["platinum"] = 4, ["steel"] = 500, ["gems"] = 6, ["jewelry"] = 7 },
            Krynn = new KrynnInfo { Order = "rose", Deity = "kiri-jolith", Robe = "black" },
            Drain = new Drain { Levels = 1, HitPoints = 9 }, MagicResistance = 15,
            Spells = new SpellBook { Table = "cok", Known = [1, 107], Memorized = [7, 3], Pending = [5], Slots = [.. Enumerable.Range(1, 15)] },
        };
        var r = Codec.Encode(doc).Record;
        Assert.Equal((6, 7, 3, 3, 3), (r[0x5A], r[0x5B], r[0x5C], r[0x5D], r[0x5E]));
        Assert.Equal((1, 0, 5), (r[0x109], r[0x10A], r[0x100]));
        Assert.Equal(30, BitConverter.ToUInt16(r, 0x60));
        Assert.Equal(123456u, BitConverter.ToUInt32(r, 0x116));
        Assert.Equal((255, 35, 38), (r[0x62], r[0x197], r[0x11B]));     // one byte: the report names the cut
        Assert.Equal([1, 2, 3, 4, 500, 6, 7], Enumerable.Range(0, 7).Select(i => (int)BitConverter.ToUInt16(r, 0xEB + 2 * i)));
        Assert.Equal((1, 9, 15), (r[0xD8], r[0xD9], r[0x187]));
        Assert.Equal((1, 1), (r[0x63], r[0x62 + 107]));
        Assert.Equal([3, 0x85, 7], r[0x1E..(0x1E + 58)].Where(b => b != 0).Select(b => (int)b)); // CoK's sort tpov_009a:0fb2
        Assert.Equal([1, 2, 3, 4, 5], r[0x11C..0x121].Select(b => (int)b));
        Assert.Equal([11, 12, 13, 14, 15], r[0x12B..0x130].Select(b => (int)b));
    }

    [Fact]
    public void Codes_without_a_term_are_kept_by_number()
    {
        var c = Built("ODD", r => { r[0x5A] = 9; r[0x5C] = 6; r[0x5D] = 12; r[0x5E] = 4; });
        Assert.Equal(("code-9", "code-6", "code-12", "code-4"), (c.Race, c.Krynn!.Order, c.Krynn.Deity, c.Krynn.Robe));
        var r = Codec.Encode(c with { Age = 3 }).Record;
        Assert.Equal((9, 6, 12, 4), (r[0x5A], r[0x5C], r[0x5D], r[0x5E]));
        Assert.Null(Built("PLAIN").Krynn);
        Assert.Throws<FormatException>(() => Codec.Encode(c with { Krynn = new KrynnInfo { Order = "thorn" } }));
    }

    [Fact]
    public void Another_games_ids_are_refused_not_written()
    {
        var c = Built("RAIST");
        Assert.Throws<FormatException>(() => Codec.Encode(c with { Spells = new SpellBook { Table = "por", Known = [1] } }));
        Assert.Throws<FormatException>(() => Codec.Encode(c with { Items = [new CharacterItem { Table = "por", Type = 1 }] }));
        Assert.Throws<FormatException>(() => Codec.Encode(c with { Effects = [new CharacterEffect { Table = "cotab", Id = 1 }] }));
    }

    [CokFact]
    public void The_shipped_party_reads_as_a_whole_save_and_writes_back_byte_for_byte()
    {
        var party = CharacterImport.Read(PorCharacterFiles.Find(CokData.Dir!, "SAVGAMA.DAT")!);
        Assert.Equal(6, party.Count);
        Assert.All(party, c => Assert.Equal(CokCharacterCodec.FormatId, c.Native!.Format));
        Assert.Contains(party, c => c is { Race: "kender", Krynn: null });
        Assert.Contains(party, c => c is { Krynn: { Order: "crown", Deity: null, Robe: null }, Classes: [{ Class: "knight", Level: 1 }] });
        Assert.Contains(party, c => c is { Krynn: { Deity: "mishakal", Robe: "white" } });
        var dir = CharacterManagerTests.TempDir();
        for (int n = 1; n <= 6; n++)
        {
            var written = CharacterExport.Write(CharacterExport.Plan(Shipped(n), "cok-dos", ExportKind.Save, dir, Stem(n)), false);
            var there = new[] { ".SAV", ".STF", ".SFX" }.Select(x => PorCharacterFiles.Find(CokData.Dir!, Stem(n) + x)).OfType<string>().ToList();
            Assert.Equal(there.Select(f => Path.GetFileName(f)!.ToUpperInvariant()), written);
            foreach (var f in there)
                Assert.Equal(File.ReadAllBytes(f), File.ReadAllBytes(Path.Combine(dir, Path.GetFileName(f).ToUpperInvariant())));
        }
    }

    [Fact]
    public void A_folder_tells_silver_blades_who_files_from_champions()
    {
        var dir = CharacterManagerTests.TempDir();
        var kit = Built("KITIARA", null, new byte[63]);
        Assert.Equal(["KITIARA.WHO", "KITIARA.STF"],
            CharacterExport.Write(CharacterExport.Plan(kit, "cok-dos", ExportKind.Roster, dir), false));
        var sotsb = new byte[SotsbCharacterCodec.RecordSize];
        (sotsb[0], sotsb[1]) = (1, (byte)'S');
        File.WriteAllBytes(Path.Combine(dir, "S.WHO"), sotsb);
        Assert.Equal([("KITIARA", "cok-dos", 1), ("S", "sotsb-dos", 0)],
            CharacterImport.ReadGameFolder(dir).Select(x => (x.Character.Name, x.Character.Native!.Format, x.Character.Items.Count)));
    }

    [Fact]
    public void An_engine_save_gives_its_party_with_wide_hit_points_whole()
    {
        var dir = CharacterManagerTests.TempDir();
        var n = Codec.Encode(Built("TANIS", null, new byte[63]) with { HitPoints = new HitPoints { Max = 300, Current = 280, Rolled = 20 } });
        var saved = new SavedCharacter
        {
            Raw = n.Record, Items = [new RecordDocument { Raw = n.Items[0] }],
            HitPoints = new SavedHitPoints { Current = 280, Max = 300, Rolled = 20 },
        };
        var file = Path.Combine(dir, "TANIS.json");
        ModuleJson.Write(file, saved);
        var c = CharacterImport.Read(file).Single();
        Assert.Equal(("TANIS", "cok-dos", 1), (c.Name, c.Native!.Format, c.Items.Count));
        Assert.Equal(new HitPoints { Max = 300, Current = 280, Rolled = 20 }, c.HitPoints);
        var plan = CharacterExport.Plan(c, "cok-dos", ExportKind.Roster, dir);
        Assert.Equal(["TANIS: HP 280 written as 255", "TANIS: max HP 300 written as 255"], plan.Cuts);
    }

    [CokFact]
    public void A_client_save_of_champions_gives_the_party()
    {
        var dir = CharacterManagerTests.TempDir();
        var file = Path.Combine(dir, "save.json");
        ModuleJson.Write(file, CokEngineSave.FromFolders(File.ReadAllBytes(PorCharacterFiles.Find(CokData.Dir!, "SAVGAMA.DAT")!), "SAVGAMA.DAT",
            new SaveModuleRef { Id = "cok", Version = "1" }, CokData.Dir!));
        var party = CharacterImport.Read(file);
        Assert.Equal(6, party.Count);
        for (int n = 1; n <= 6; n++)
            Assert.Equal(Codec.Encode(Shipped(n)).Record, Codec.Encode(party[n - 1]).Record);
    }

    [CokFact]
    public void Save_members_lists_the_party_unless_the_save_is_silver_blades()
    {
        var dir = CharacterManagerTests.TempDir();
        File.Copy(PorCharacterFiles.Find(CokData.Dir!, "SAVGAMA.DAT")!, Path.Combine(dir, "SAVGAMA.DAT"));
        File.Copy(PorCharacterFiles.Find(CokData.Dir!, "CHRDATA1.SAV")!, Path.Combine(dir, "CHRDATA1.SAV"));
        var m = CharacterExport.SaveMembers("cok-dos", dir);
        Assert.Equal(6, m.Count);
        Assert.Equal((Shipped(1).Name, null), (m[0].Name, m[1].Name));
        File.WriteAllBytes(Path.Combine(dir, "CHRDATA2.SAV"), new byte[SotsbCharacterCodec.RecordSize]);
        Assert.Empty(CharacterExport.SaveMembers("cok-dos", dir));
    }

    [CokFact]
    public void The_shipped_party_is_legal_from_the_folder()
    {
        var check = CokRulesCheck.FromGame(CokData.Dir!);
        for (int n = 1; n <= 6; n++)
            Assert.Empty(check.Check(Shipped(n)));
    }

    [CokFact]
    public void The_shipped_party_is_legal_from_the_imported_module()
    {
        var dir = TestImportCache.Import("cok-module", CokData.Dir!, importer: (g, o) => CokImporter.Import(g, o)).Dir;
        var check = CokRulesCheck.FromModule(GameModule.Open(dir));
        for (int n = 1; n <= 6; n++)
            Assert.Empty(check.Check(Shipped(n)));
    }

    [CokFact]
    public void The_rules_check_names_what_the_game_would_not_make()
    {
        var check = CokRulesCheck.FromGame(CokData.Dir!);
        var party = Enumerable.Range(1, 6).Select(Shipped).ToList();
        var knight = party.First(c => c.Classes[0].Class == "knight");
        var cleric = party.First(c => c.Krynn?.Deity == "mishakal");
        var kender = party.First(c => c.Race == "kender");
        string[] Errors(CharacterDocument c) => [.. check.Check(c).Where(i => i.Severity == "error").Select(i => i.Field).Distinct()];

        Assert.Equal(["krynn.order"], Errors(knight with { Krynn = null }));
        Assert.Contains("classes", Errors(knight with { Race = "kender" }));
        Assert.Contains("alignment", Errors(knight with { Alignment = "chaotic-good" }));
        Assert.Contains("classes.knight", Errors(knight with { Classes = [new ClassLevel { Class = "knight", Level = 30 }] }));
        Assert.Equal(["krynn.deity"], Errors(cleric with { Krynn = cleric.Krynn! with { Deity = null } }));
        Assert.Equal(["alignment"], Errors(cleric with { Alignment = "true-neutral", Krynn = cleric.Krynn! with { Robe = "red" } }));   // of a good god
        Assert.Equal(["krynn.robe"], Errors(cleric with { Krynn = cleric.Krynn! with { Robe = "red" } }));
        Assert.Equal(["krynn.deity"], Errors(kender with { Krynn = new KrynnInfo { Deity = "reorx" } }));
        Assert.Contains("classes.fighter", Errors(kender with { Classes = [new ClassLevel { Class = "fighter", Level = 8 }, kender.Classes[1]] }));
        Assert.Contains("abilities.int", Errors(knight with { Abilities = knight.Abilities with { Original = knight.Abilities.Original! with { Int = 2 } } }));
        Assert.Contains("hitPoints.current", Errors(knight with { HitPoints = knight.HitPoints with { Current = 99 } }));
        Assert.Contains("spells", Errors(cleric with { Spells = cleric.Spells! with { Known = [108] } }));
        // the program never clears the three bytes: a former level of the class may hold its own, and only its own
        CharacterDocument Former(CharacterDocument c, int slot)
        {
            var r = c.Native!.Record.ToArray();
            r[0x101 + slot] = 3;
            return c with { Native = c.Native with { Record = r } };
        }
        foreach (var (slot, field, extra) in new[]
                 {
                     (0, "krynn.deity", new KrynnInfo { Deity = "reorx" }), (5, "krynn.robe", new KrynnInfo { Robe = "black" }),
                     (7, "krynn.order", new KrynnInfo { Order = "rose" }),
                 })
        {
            var c = kender with { Krynn = extra };
            Assert.Equal([field], Errors(c));
            Assert.Empty(Errors(Former(c, slot)));
            Assert.Equal([field], Errors(Former(c, slot == 0 ? 5 : 0)));
        }
        Assert.Equal(["krynn.deity"], Errors(Former(cleric with { Krynn = cleric.Krynn! with { Deity = null } }, 0)));   // a current cleric needs one
        // too little experience and an edit are warnings
        var low = check.Check(cleric with { Experience = 1, Edited = true });
        Assert.All(low, i => Assert.Equal("warning", i.Severity));
        Assert.Contains(low, i => i.Field == "edited");
        Assert.Equal(["game"], Errors(new PorCharacterCodec().Decode(new NativeCharacter(PorCharacterCodec.Template(), [], []))));
    }

    [Fact]
    public void The_editor_knows_champions_money_spells_and_krynn_fields()
    {
        var scroll = new byte[63];
        (scroll[0x2E], scroll[0x35]) = (0x27, 0x24);   // a white robe scroll, unread
        var c = Built("DALAMAR", null, scroll);
        var (e, changes) = CharacterEditor.Apply(c, ["money.steel=900", "spells=all", "robe=black", "deity=sirrion", "order=none", "item.1.identified=yes"]);
        Assert.Equal((900, 107, "black", "sirrion", null), (e.Money["steel"], e.Spells!.Known.Count, e.Krynn!.Robe, e.Krynn.Deity, e.Krynn.Order));
        Assert.Equal(0x20, e.Items[0].HiddenMask);      // the scroll keeps its robe (Identify: AND F8)
        Assert.Contains(changes, x => x.ToString() == "robe: none -> black");
        Assert.DoesNotContain(changes, x => x.Field == "order");
        Assert.Equal(0x24, CharacterEditor.Apply(e, ["item.1.identified=no"]).Character.Items[0].HiddenMask);
        Assert.Null(CharacterEditor.Apply(e, ["robe=none", "deity=none"]).Character.Krynn);
        Assert.Throws<ArgumentException>(() => CharacterEditor.Apply(c, ["money.gold=1"]));
        Assert.Throws<ArgumentException>(() => CharacterEditor.Apply(c, ["robe=green"]));
        var por = new PorCharacterCodec().Decode(new NativeCharacter(PorCharacterCodec.Template(), [], [])) with { Name = "X" };
        Assert.Throws<ArgumentException>(() => CharacterEditor.Apply(por, ["robe=white"]));
    }

    [Fact]
    public void Only_death_knights_takes_a_champion_and_the_manager_says_so()
    {
        var cok = Built("FLINT");
        var por = new PorCharacterCodec().Decode(new NativeCharacter(PorCharacterCodec.Template(), [], [])) with { Name = "ALDO" };
        foreach (var other in CharacterFormats.All.Select(f => f.Format).Where(f => f != "cok-dos"))
        {
            Assert.False(Transfers.Takes("cok-dos", other));
            Assert.Equal(other == "dkk-dos", Transfers.Takes(other, "cok-dos"));
            if (other == "dkk-dos")
                continue;
            Assert.Contains(Transfers.NoneFromCok, Assert.Throws<ArgumentException>(() => Transfers.Apply(cok, other)).Message);
        }
        Assert.Contains(Transfers.NoneToCok, Assert.Throws<ArgumentException>(() => Transfers.Apply(por, "cok-dos")).Message);
        Assert.Equal($"ALDO is a por-dos character: {Transfers.NoneToCok}", CharacterExport.NeedsTransfer(por, "cok-dos"));
        Assert.Equal($"FLINT is a cok-dos character: {Transfers.NoneFromCok}", CharacterExport.NeedsTransfer(cok, "por-dos"));
        Assert.Contains("transfer it to cotab-dos first", CharacterExport.NeedsTransfer(por, "cotab-dos"));

        // a rules file of one's own is refused the same way, by its target and by the record its steps make
        var dir = CharacterManagerTests.TempDir();
        string Rules(string target, string? codec = null)
        {
            var path = Path.Combine(dir, $"{target}-{codec}.json");
            File.WriteAllText(path, $$"""{"format":"goldbox-transfer/1","target":"{{target}}","accepts":[{"from":"*","steps":[{{(codec is null ? "" : $$"""{"op":"encode","codec":"{{codec}}"}""")}}]}]}""");
            return path;
        }
        foreach (var other in new[] { "por-dos", "pod-dos", "my-module" })
            Assert.Equal($"FLINT: {Transfers.NoneFromCok}", Assert.Throws<ArgumentException>(() => Transfers.Apply(cok, Rules(other))).Message);
        Assert.Equal($"ALDO: {Transfers.NoneToCok}", Assert.Throws<ArgumentException>(() => Transfers.Apply(por, Rules("cok-dos"))).Message);
        Assert.Equal("cok-dos", Transfers.Apply(cok, Rules("cok-dos")).Character.Native!.Format);
        Assert.Throws<ArgumentException>(() => Transfers.Apply(cok, Rules("cok-dos", "por-dos")));
        Assert.Equal("ALDO", Transfers.Apply(por, Rules("my-module")).Character.Name);
    }

    [CokFact]
    public void The_tool_imports_checks_edits_and_exports()
    {
        var dir = CharacterManagerTests.TempDir();
        var lib = Path.Combine(dir, "lib");
        (int Code, string Out, string Err) Run(params string[] a)
        {
            var (o, e) = (new StringWriter(), new StringWriter());
            return (new CharacterCli(o, e).Run(["--library", lib, .. a]), o.ToString(), e.ToString());
        }
        Assert.Equal(0, Run("import", CokData.Dir!).Code);
        var all = new CharacterLibrary(lib).List().ToList();
        Assert.Equal(6, all.Count);         // the save game and its members once
        var knight = all.First(c => c.Krynn?.Order == "crown");
        var check = Run("check", knight.Id, "--game", CokData.Dir!);
        Assert.Equal((0, true), (check.Code, check.Out.Contains("legal under cok rules")));
        Assert.Contains("order crown", Run("show", knight.Id).Out);
        var files = Path.Combine(dir, "out");
        Assert.Contains(".WHO", Run("export", knight.Id, files, "--roster").Out);
        Assert.Contains(Transfers.NoneFromCok, Run("transfer", knight.Id, "--to", "pod-dos").Err);
        Assert.Equal(0, Run("edit", knight.Id, "order=rose", "str=3", "--apply").Code);
        Assert.Equal(3, Run("check", knight.Id, "--game", CokData.Dir!).Code);
    }
}

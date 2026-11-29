using GoldBox.Characters;
using GoldBox.Data.Module;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// The character manager's canonical document, the PoR codec and the roster library (docs/character-format.md).
/// The PoR round trips on made-up records need no game files; the shipped characters need GOLDBOX_POR_DIR.
/// </summary>
public class CharacterManagerTests
{
    private static readonly PorCharacterCodec Por = new();

    private static NativeCharacter RandomPor(int seed, int items = 2, int effects = 1)
    {
        var rng = new Random(seed);
        byte[] Bytes(int n)
        {
            var b = new byte[n];
            rng.NextBytes(b);
            return b;
        }
        return new NativeCharacter(Bytes(PorCharacterCodec.RecordSize),
            [.. Enumerable.Range(0, items).Select(_ => Bytes(PorCharacterCodec.ItemSize))],
            [.. Enumerable.Range(0, effects).Select(_ => Bytes(PorCharacterCodec.EffectSize))]);
    }

    private static void Same(NativeCharacter a, NativeCharacter b)
    {
        Assert.Equal(a.Record, b.Record);
        Assert.Equal(a.Items.Count, b.Items.Count);
        for (int i = 0; i < a.Items.Count; i++)
            Assert.Equal(a.Items[i], b.Items[i]);
        Assert.Equal(a.Effects.Count, b.Effects.Count);
        for (int i = 0; i < a.Effects.Count; i++)
            Assert.Equal(a.Effects[i], b.Effects[i]);
    }

    [Fact]
    public void PorRandomRecordsRoundTripThroughJson()
    {
        for (int seed = 0; seed < 200; seed++)
        {
            var n = RandomPor(seed);
            n.Record[0xC7] = 2; // the item count byte is written from the list
            var doc = Por.Decode(n);
            Same(n, Por.Encode(doc));
            Same(n, Por.Encode(CharacterLibrary.FromJson(CharacterLibrary.ToJson(doc))));
        }
    }

    [Fact]
    public void PorEditTouchesOnlyItsBytes()
    {
        var n = RandomPor(7);
        n.Record[0x2F] = 13; // fighter / magic-user
        n.Record[0xC7] = 2;
        var doc = Por.Decode(n);
        Assert.Equal(["fighter", "magic-user"], doc.Classes.Select(c => c.Class));
        var edited = doc with
        {
            Abilities = doc.Abilities with { Str = 18, StrExc = 76 },
            Classes = [doc.Classes[0] with { Level = 5 }, doc.Classes[1]],
            Money = new(doc.Money) { ["gold"] = 1234 },
        };
        var r = Por.Encode(edited).Record;
        var changed = Enumerable.Range(0, r.Length).Where(i => r[i] != n.Record[i]).ToHashSet();
        Assert.Subset(new HashSet<int> { 0x10, 0x16, 0x98, 0x8E, 0x8F }, changed);
        Assert.Equal(18, r[0x10]);
        Assert.Equal(76, r[0x16]);
        Assert.Equal(5, r[0x98]);
        Assert.Equal(1234, r[0x8E] | r[0x8F] << 8);
    }

    [Fact]
    public void PorClassCodeFollowsTheClassList()
    {
        var n = RandomPor(9, 0, 0);
        n.Record[0x2F] = 2;
        n.Record[0xC7] = 0;
        var doc = Por.Decode(n);
        var multi = doc with { Classes = [new() { Class = "fighter", Level = 3 }, new() { Class = "thief", Level = 4 }] };
        var r = Por.Encode(multi).Record;
        Assert.Equal(14, r[0x2F]);
        Assert.Equal(3, r[0x98]);
        Assert.Equal(4, r[0x9C]);
        Assert.Throws<FormatException>(() => Por.Encode(doc with { Classes = [new() { Class = "paladin" }, new() { Class = "thief" }] }));
    }

    [Fact]
    public void PorTemplateBuildsAFreshCharacter()
    {
        var doc = new CharacterDocument
        {
            Id = Guid.NewGuid().ToString(), Name = "TESTER", Gender = "female", Race = "elf", Alignment = "chaotic-good",
            Age = 120, Abilities = new() { Str = 12, Int = 17, Wis = 10, Dex = 16, Con = 14, Cha = 11 },
            Classes = [new() { Class = "magic-user", Level = 1 }], Experience = 0,
            HitPoints = new() { Max = 4, Current = 4, Rolled = 4 }, Money = new() { ["gold"] = 50 },
        };
        var n = Por.Encode(doc);
        Assert.Equal(PorCharacterCodec.RecordSize, n.Record.Length);
        Assert.Equal("TESTER", PorCharacterCodec.Name(n.Record));
        Assert.Equal(5, n.Record[0x2F]);
        Assert.Equal(2, n.Record[0x2E]);
        Assert.Equal(1, n.Record[0x9E]);
        Assert.Equal(6, n.Record[0xA0]);
        Assert.Equal(1, n.Record[0x9B]);
        var back = Por.Decode(n, doc.Id);
        Assert.Equal(doc.Name, back.Name);
        Assert.Equal(doc.Abilities, back.Abilities with { });
        Assert.Equal(50, back.Money["gold"]);
    }

    [Fact]
    public void LibraryKeepsVersionsAndUndoes()
    {
        var dir = TempDir();
        var t = new DateTime(2026, 11, 29, 12, 0, 0, DateTimeKind.Utc);
        var lib = new CharacterLibrary(dir) { Now = () => t = t.AddSeconds(1) };
        var doc = Por.Decode(RandomPor(3) with { }, "11111111-2222-3333-4444-555555555555");
        var v1 = lib.Put(doc, "import", "por-dos");
        Assert.Single(v1.History);
        var v2 = lib.Put(v1 with { Experience = 99 }, "edit");
        Assert.Equal(2, v2.History.Count);
        Assert.Single(lib.Versions(doc.Id));
        Assert.Equal(99, lib.Get(doc.Id)!.Experience);
        Assert.Equal(v1.Experience, lib.Undo(doc.Id)!.Experience);
        Assert.True(lib.Delete(doc.Id));
        Assert.Null(lib.Get(doc.Id));
        Assert.Empty(lib.List());
        Assert.NotNull(lib.Undo(doc.Id));
        Assert.Single(lib.List());
        Assert.Single(lib.Find("11111111"));
        var party = lib.SaveParty("My Party", lib.List());
        var other = new CharacterLibrary(TempDir());
        var added = other.ImportParty(CharacterLibrary.ReadParty(party), party);
        Assert.Single(added);
        Assert.Equal(doc.Id, added[0].Id);
    }

    private static (int Code, string Out) Cli(params string[] args)
    {
        var o = new StringWriter();
        var e = new StringWriter();
        int code = new CharacterCli(o, e).Run(args);
        return (code, o + e.ToString());
    }

    [Fact]
    public void ToolImportsExportsAndTransfers()
    {
        var dir = TempDir();
        var lib = Path.Combine(dir, "lib");
        var n = RandomPor(21, 2, 1);
        n.Record[0xC7] = 2;
        n.Record[0x2F] = 13;
        n.Record[0x98] = 12;
        n.Record[0x9B] = 11;
        n.Record[0] = 4;
        "ZORA"u8.ToArray().CopyTo(n.Record, 1);
        var src = Path.Combine(dir, "src");
        CharacterExport.Write(CharacterExport.PlanNative(n, PorCharacterCodec.FormatId, ExportKind.Save, src, "CHRDATA1"), false);
        var (code, text) = Cli("--library", lib, "import", Path.Combine(src, "CHRDATA1.SAV"));
        Assert.Equal(0, code);
        Assert.Contains("imported", text);
        Assert.Contains("already in the library", Cli("--library", lib, "import", Path.Combine(src, "CHRDATA1.SAV")).Out);
        Assert.Contains("ZORA", Cli("--library", lib, "list").Out);
        Assert.Equal(0, Cli("--library", lib, "export", "ZORA", Path.Combine(dir, "out"), "--stem", "X").Code);
        Same(n, PorCharacterFiles.Read(Path.Combine(dir, "out", "X.SAV")));
        Assert.NotEqual(0, Cli("--library", lib, "export", "ZORA", Path.Combine(dir, "out"), "--stem", "X").Code); // no overwrite

        var rules = Path.Combine(dir, "transfer.json");
        GoldBox.Data.Module.ModuleJson.Write(rules, new TransferDocument
        {
            Target = "test",
            Accepts =
            [
                new()
                {
                    From = PorCharacterCodec.FormatId,
                    Steps =
                    [
                        new() { Op = "capLevel", Max = 9 }, new() { Op = "setMoney", Value = 0 }, new() { Op = "dropItems" },
                        new() { Op = "clearEffects" }, new() { Op = "setStatus", Status = "okay" },
                    ],
                },
            ],
        });
        var preview = Cli("--library", lib, "transfer", "ZORA", "--to", rules);
        Assert.Equal(0, preview.Code);
        Assert.Contains("fighter level 12 → 9", preview.Out);
        Assert.Contains("magic-user level 11 → 9", preview.Out);
        Assert.Contains("2 items dropped", preview.Out);
        Assert.Contains("preview only", preview.Out);
        Assert.Equal(0, Cli("--library", lib, "transfer", "ZORA", "--to", rules, "--apply").Code);
        var after = new CharacterLibrary(lib).Find("ZORA").Single();
        Assert.All(after.Classes, c => Assert.Equal(9, c.Level));
        Assert.Empty(after.Items);
        Assert.All(after.Money.Values, v => Assert.Equal(0, v));
        Assert.Equal("transfer", after.History[^1].Event);
        Assert.Equal(2, Cli("--library", lib, "bogus").Code);
    }

    [Fact]
    public void SchemasMatchTheTypes()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d is not null && !Directory.Exists(Path.Combine(d.FullName, "src", "GoldBox.Characters", "Schemas")))
            d = d.Parent;
        Assert.NotNull(d);
        var folder = Path.Combine(d!.FullName, "src", "GoldBox.Characters", "Schemas");
        foreach (var (file, type) in CharacterSchemas.Documents)
            Assert.True(ModuleSchemas.Generate(type) == File.ReadAllText(Path.Combine(folder, file)),
                $"{file} is stale: run goldbox-chars schemas src/GoldBox.Characters/Schemas");
    }

    [PorFact]
    public void PorShippedCharactersRoundTrip()
    {
        int n = 0;
        foreach (var sav in Directory.EnumerateFiles(PorData.ReleaseDir, "CHRDAT*.SAV"))
        {
            var native = PorCharacterFiles.Read(sav);
            var doc = Por.Decode(native);
            Same(native, Por.Encode(doc));
            Same(native, Por.Encode(CharacterLibrary.Read(WriteTemp(doc))));
            Assert.Equal(native.Items.Count, native.Record[0xC7]);
            Assert.NotEmpty(doc.Classes);
            n++;
        }
        Assert.Equal(12, n);
        var party = PorCharacterFiles.ReadSaveGameParty(Path.Combine(PorData.ReleaseDir, "SAVGAMA.DAT"));
        Assert.Equal(6, party.Count);
    }

    [PorFact]
    public void PorShippedCharactersAreLegal()
    {
        var check = new PorRulesCheck(GoldBox.Data.Por.PorProgramData.Open(PorData.Open())!);
        foreach (var sav in Directory.EnumerateFiles(PorData.ReleaseDir, "CHRDAT*.SAV"))
        {
            var doc = Por.Decode(PorCharacterFiles.Read(sav));
            var errors = check.Check(doc).Where(i => i.Severity == "error").ToList();
            Assert.True(errors.Count == 0, $"{Path.GetFileName(sav)} {doc.Name}: {string.Join("; ", errors)}");
            var bad = check.Check(doc with
            {
                Race = "half-orc", Abilities = doc.Abilities with { Cha = 30 },
                Classes = [.. doc.Classes.Select(c => c with { Level = 12 })],
            });
            Assert.Contains(bad, i => i.Field == "race");
            Assert.Contains(bad, i => i.Field == "abilities.cha");
            Assert.Contains(bad, i => i.Field.StartsWith("classes.", StringComparison.Ordinal));
        }
        Assert.Equal(8, PorRulesCheck.RaceLimit(1, 2, 17));
        Assert.Equal(7, PorRulesCheck.RaceLimit(1, 2, 16));
        Assert.Null(PorRulesCheck.RaceLimit(7, 2, 18));
    }

    /// <summary>
    /// The PoR check reads abilities as PoR's own values: a shipped dwarf fighter (Str 17) under a Strength spell
    /// (18/50, effect 38) and wearing gauntlets of ogre power (item kind 131: 18/00 through another effect 38), with
    /// Friends (effect 14, Charisma + 3), all made by the engine's ports of the program's handlers. The stored 18/00 is
    /// above a dwarf's 99, but removing the effects gives back 17 and the old Charisma: warnings, no errors. The
    /// stats PoR's recalculation (START 0x1758) would change after the Strength change are a warning until it runs.
    /// </summary>
    [PorFact]
    public void PorCheckReadsAbilitiesUnderEffectsAsPorsOwn()
    {
        var game = PorData.Open();
        var types = game.ItemTypes()!;
        var check = new PorRulesCheck(GoldBox.Data.Por.PorProgramData.Open(game)!, types);
        var native = PorCharacterFiles.Read(Path.Combine(PorData.ReleaseDir, "CHRDATA1.SAV"));
        var plain = Por.Decode(native);
        Assert.Equal(17, plain.Abilities.Str);
        Assert.DoesNotContain(check.Check(plain), i => i.Field is "derived" or "abilities.str" or "abilities.cha");

        var c = new GoldBox.Core.Ecl.EclCharacter(native.Record.ToArray());
        c.Items.AddRange(native.Items.Select(i => i.ToArray()));
        c.Effects.AddRange(native.Effects.Select(e => e.ToArray()));
        var fx = new GoldBox.Core.Game.EffectHandlers(_ => 0);
        Assert.True(fx.RaiseStrength(c, 18, 50, out byte code));          // the Strength spell's path (0x2C046)
        GoldBox.Core.Game.EffectHandlers.AddEffect(c, 38, 60, code, true);
        var gauntlets = new byte[63];
        gauntlets[0x2E] = 63;                                             // gauntlets: base slot 3
        gauntlets[0x3E] = 131;
        var r = GoldBox.Core.Game.ItemCommands.Ready(types, c, AddItem(c, gauntlets), 0,
            (who, it, removed) => fx.CallHandler(it[0x3E], who, it, removed));
        Assert.Equal(GoldBox.Core.Game.ReadyRefusal.None, r.Refusal);
        Assert.Equal((18, 100), (c[0x10], c[0x16]));
        byte cha = c[0x15];
        GoldBox.Core.Game.EffectHandlers.AddEffect(c, 14, 60, cha, true);   // Friends keeps the old Charisma
        c.Record[0x15] = (byte)(cha + 3);

        var doc = Por.Decode(new NativeCharacter(c.Record, c.Items, c.Effects));
        Assert.Equal(17, PorRulesCheck.NaturalAbilities(doc).Str);
        Assert.Equal(0, PorRulesCheck.NaturalAbilities(doc).StrExc);
        Assert.Equal(cha, PorRulesCheck.NaturalAbilities(doc).Cha);
        var issues = check.Check(doc);
        Assert.DoesNotContain(issues, i => i.Severity == "error");
        Assert.Contains(issues, i => i.Field == "abilities.str" && i.Severity == "warning");
        Assert.Contains(issues, i => i.Field == "abilities.cha" && i.Severity == "warning");
        Assert.Contains(issues, i => i.Field == "derived");              // THAC0 and damage not yet rebuilt for 18/00
        GoldBox.Core.Game.StatRecalc.Recalculate(c, types);
        var rebuilt = check.Check(Por.Decode(new NativeCharacter(c.Record, c.Items, c.Effects)));
        Assert.DoesNotContain(rebuilt, i => i.Field == "derived");
    }

    private static byte[] AddItem(GoldBox.Core.Ecl.EclCharacter c, byte[] item)
    {
        c.Items.Add(item);
        c.Record[0xC7] = (byte)c.Items.Count;
        return item;
    }

    private static string WriteTemp(CharacterDocument doc)
    {
        var path = Path.Combine(TempDir(), "c.json");
        CharacterLibrary.Write(path, doc);
        return path;
    }

    /// <summary>A new folder the test run's prune removes later (<see cref="TestImportCache.Prune"/>).</summary>
    internal static string TempDir()
    {
        var d = Path.Combine(TestImportCache.Root, $"test-{Guid.NewGuid()}");
        Directory.CreateDirectory(d);
        return d;
    }
}

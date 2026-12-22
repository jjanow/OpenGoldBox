using GoldBox.Characters;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Games;
using GoldBox.Data.Pod;
using GoldBox.Data.Module.Sotsb;
using GoldBox.Data.Sotsb;

namespace GoldBox.Core.Tests;

/// <summary>
/// The character manager's export to Silver Blades and Pools of Darkness (<see cref="CharacterExport"/>) and their rules
/// checks (<see cref="SotsbRulesCheck"/>, <see cref="PodRulesCheck"/>) on the shipped parties: written back byte for
/// byte, legal as shipped, and one changed field gives that field's error.
/// </summary>
public class SotsbPodCharacterRulesTests
{
    private static string Stem(int n) => $"CHRDATA{n}";

    private static List<CharacterDocument> Party(string dir) =>
        [.. Enumerable.Range(1, 6).Select(n => CharacterImport.Read(PorCharacterFiles.Find(dir, Stem(n) + ".SAV")!).Single())];

    private static void RoundTrip(string game, string target, params string[] extensions)
    {
        var dir = CharacterManagerTests.TempDir();
        var party = Party(game);
        for (int n = 1; n <= 6; n++)
        {
            var written = CharacterExport.Write(CharacterExport.Plan(party[n - 1], target, ExportKind.Save, dir, Stem(n)), false);
            var there = extensions.Select(x => PorCharacterFiles.Find(game, Stem(n) + x)).OfType<string>().ToList();
            Assert.Equal(there.Select(f => Path.GetFileName(f).ToUpperInvariant()), written);
            foreach (var f in there)
                Assert.Equal(File.ReadAllBytes(f), File.ReadAllBytes(Path.Combine(dir, Path.GetFileName(f).ToUpperInvariant())));
        }
    }

    private static string[] Errors(IRulesCheck check, CharacterDocument c) =>
        [.. check.Check(c).Where(i => i.Severity == "error").Select(i => i.Field).Distinct()];

    /// <summary>The fields both games check, each broken alone on a single-class human.</summary>
    private static void OneBrokenFieldEach(IRulesCheck check, IReadOnlyList<CharacterDocument> party, int topSpell)
    {
        Assert.All(party, c => Assert.Empty(Errors(check, c)));
        var c = party.First(p => p is { Race: "human", Classes: [{ FormerLevel: null }] });
        string cls = c.Classes[0].Class;
        CharacterDocument Classes(params ClassLevel[] l) => c with { Classes = [.. l] };
        Assert.Equal(["race"], Errors(check, c with { Race = "code-9" }));
        Assert.Contains("classes", Errors(check, Classes(new ClassLevel { Class = "fighter", Level = 5 }, new ClassLevel { Class = "thief", Level = 5 })));
        Assert.Contains($"classes.{cls}", Errors(check, Classes(c.Classes[0] with { Level = check is PodRulesCheck ? 41 : 100 })));
        Assert.Contains($"classes.{cls}", Errors(check, Classes(c.Classes[0] with { Level = 0 })));
        Assert.Equal(["hitPoints.current"], Errors(check, c with { HitPoints = c.HitPoints with { Current = c.HitPoints.Max + 1 } }));
        Assert.Equal(["abilities.int"], Errors(check, c with
        {
            Abilities = c.Abilities with { Int = 26, Original = c.Abilities.Original is { } o ? o with { Int = 26 } : null },
        }));
        var book = c.Spells!;
        Assert.Empty(Errors(check, c with { Spells = book with { Known = [topSpell] } }));
        Assert.Equal(["spells"], Errors(check, c with { Spells = book with { Known = [topSpell + 1] } }));
        Assert.Contains("items.0", Errors(check, c with { Items = [new CharacterItem { Table = c.Spells!.Table, Type = 128 }] }));
        Assert.Equal(["game"], Errors(check, c with { Native = c.Native! with { Format = "por-dos" } }));
        var paladin = c with { Classes = [new ClassLevel { Class = "paladin", Level = 5 }], Alignment = "chaotic-evil" };
        Assert.Contains("alignment", Errors(check, paladin));

    }

    /// <summary>A human who changed class: the class byte names the new class alone and the old level stays in the
    /// record's second seven bytes. Legal, and only for a human with one old class that is not the current one.</summary>
    private static void OldLevels(IRulesCheck check, ICharacterCodec codec, CharacterDocument human, int levels, int old, int race, int elf)
    {
        var c = human with { Classes = [new ClassLevel { Class = "magic-user", Level = 1 }], Spells = human.Spells! with { Memorized = [], Pending = [] } };
        c = c with { Abilities = c.Abilities with { Str = 17, StrExc = 0, Int = 17, Original = new Abilities { Str = 17, Int = 17, Wis = 15, Dex = 17, Con = 16, Cha = 15 } } };
        CharacterDocument With(Action<byte[]> set)
        {
            var n = codec.Encode(c);
            n.Record.AsSpan(levels, 14).Clear();
            n.Record[levels + 5] = 1;
            set(n.Record);
            return codec.Decode(n);
        }
        Assert.Empty(Errors(check, With(r => r[old + 2] = 9)));
        Assert.Equal(["formerLevel"], Errors(check, With(r => r[old + 5] = 9)));
        Assert.Equal(["formerLevel"], Errors(check, With(r => (r[old + 2], r[old + 6]) = (9, 9))));
        Assert.Contains("formerLevel", Errors(check, With(r => (r[old + 2], r[race]) = (9, (byte)elf))));
    }

    [SotsbFact]
    public void Silver_blades_names_each_broken_field()
    {
        var party = Party(SotsbData.Dir!);
        var check = SotsbRulesCheck.For(new SotsbGameDirectory(SotsbData.Dir!))!;
        Assert.All(party, c => Assert.Empty(check.Check(c)));
        OneBrokenFieldEach(check, party, 0x75);
        OldLevels(check, new SotsbCharacterCodec(), party.First(p => p.Race == "human"), 0x111, 0x118, 0x6B, SotsbCharacterCodec.Races.ToList().IndexOf("elf"));
    }

    [PodFact]
    public void Pools_of_darkness_names_each_broken_field()
    {
        var party = Party(PodData.Dir!);
        var check = PodRulesCheck.For(new PodGameDirectory(PodData.Dir!))!;
        // the two with a mace +3: their files hold the damage of a 1d6 mace, ITEMS has 1d6+1, so the load adds one
        var issues = party.SelectMany(c => check.Check(c).Select(i => (c.Name, i.Severity, i.Field))).ToList();
        Assert.Equal([("DOMINIC", "warning", "derived"), ("ABAGAIL", "warning", "derived")], issues);
        Assert.Contains(party, c => c.Native!.Record.AsSpan(0x158, 7).ContainsAnyExcept((byte)0)); // two shipped humans changed class
        OneBrokenFieldEach(check, party, 0x7E);
        OldLevels(check, new PodCharacterCodec(), party.First(p => p.Race == "human"), 0x151, 0x158, 0xAD, PodCharacterCodec.Races.ToList().IndexOf("elf"));
    }

    [SotsbFact]
    public void A_silver_blades_scroll_bundle_counts_as_one_item()
    {
        // tpov writes the list's length at 0x160; the pieces inside a bundle (its +0x39 of them) are not in it
        var c = Party(SotsbData.Dir!)[0];
        var bundle = new byte[SotsbCharacterCodec.ItemSize];
        (bundle[0x2E], bundle[0x39]) = (SotsbSaveGame.ContainerType, 2);
        var piece = new byte[SotsbCharacterCodec.ItemSize];
        piece[0x2E] = 0x3D;
        var codec = new SotsbCharacterCodec();
        var n = codec.Encode(c);
        int listed = n.Record[0x160];
        var record = n.Record.ToArray();
        record[0x160] = (byte)(listed + 1);
        var held = codec.Decode(new NativeCharacter(record, [.. n.Items, bundle, piece, piece], n.Effects));
        Assert.Equal(record, codec.Encode(held).Record);
    }

    [SotsbFact]
    public void Silver_blades_save_members_are_told_from_champions_by_the_record()
    {
        var dir = CharacterManagerTests.TempDir();
        foreach (var name in new[] { "SAVGAMA.DAT", "CHRDATA1.SAV" })
            File.Copy(PorCharacterFiles.Find(SotsbData.Dir!, name)!, Path.Combine(dir, name));
        var m = CharacterExport.SaveMembers(SotsbCharacterCodec.FormatId, dir);
        Assert.Equal(6, m.Count);
        Assert.Equal((Stem(1), Party(SotsbData.Dir!)[0].Name, null), (m[0].Stem, m[0].Name, m[1].Name));
        Assert.Empty(CharacterExport.SaveMembers(CokCharacterCodec.FormatId, dir));
    }

    [PodFact]
    public void Pools_of_darkness_save_members_are_listed()
    {
        var m = CharacterExport.SaveMembers(PodCharacterCodec.FormatId, PodData.Dir!);
        Assert.Equal(Party(PodData.Dir!).Select(c => c.Name), m.Take(6).Select(x => x.Name));
    }

    [SotsbFact]
    public void The_tool_checks_a_silver_blades_character() => Tool(SotsbData.Dir!, 0);

    [PodFact]
    public void The_tool_checks_a_pools_of_darkness_character() => Tool(PodData.Dir!, 0);

    private static void Tool(string game, int expected)
    {
        var lib = Path.Combine(CharacterManagerTests.TempDir(), "lib");
        var c = new CharacterLibrary(lib).Put(Party(game)[0], "import");
        var o = new StringWriter();
        Assert.Equal(expected, new CharacterCli(o, o).Run(["--library", lib, "check", c.Id, "--game", game]));
        Assert.DoesNotContain("no rules check", o.ToString());
    }

    [SotsbFact]
    public void The_shipped_silver_blades_party_writes_back_byte_for_byte() =>
        RoundTrip(SotsbData.Dir!, SotsbCharacterCodec.FormatId, ".SAV", ".STF", ".SFX");

    [PodFact]
    public void The_shipped_pools_of_darkness_party_writes_back_byte_for_byte() =>
        RoundTrip(PodData.Dir!, PodCharacterCodec.FormatId, ".SAV", ".THG", ".EFX");
}

using GoldBox.Characters;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// The PoR Amiga v1.0 character codec (docs/re/save-format.md "Amiga character record"). Made-up records need no game
/// files; disk A's own party and the FS-UAE runs are private fixtures (tests/fixtures-private/por/amiga-v1.0/
/// characters); the DOS ⇄ Amiga moves of the shipped DOS characters need GOLDBOX_POR_DIR and GOLDBOX_POR_AMIGA_DIR.
/// </summary>
public class PorAmigaCharacterTests
{
    private static readonly PorAmigaCharacterCodec Amiga = new();

    /// <summary>The creation defaults (hunk 31 +0x210F..0x2114), the pair bytes every check below needs.</summary>
    private static readonly byte[] Pairs = [0x19, 0x2A, 0x3B, 0x76, 0x85, 0xEF];

    private static readonly string? Fixtures = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "por", "amiga-v1.0", "characters");
            if (Directory.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (Fixtures is null)
                Skip = "needs the private fixtures tests/fixtures-private/por/amiga-v1.0/characters";
        }
    }

    public sealed class BothFactAttribute : FactAttribute
    {
        public BothFactAttribute()
        {
            if (!PorAmigaData.Present)
                Skip = PorAmigaData.SkipReason;
        }
    }

    private static NativeCharacter RandomAmiga(int seed, int items = 2, int effects = 1)
    {
        var rng = new Random(seed);
        byte[] Bytes(int n)
        {
            var b = new byte[n];
            rng.NextBytes(b);
            return b;
        }
        var r = Bytes(PorAmigaLayout.RecordSize);
        r[0xC9] = (byte)items;
        return new NativeCharacter(r, [.. Enumerable.Range(0, items).Select(_ => Bytes(PorAmigaLayout.ItemSize))],
            [.. Enumerable.Range(0, effects).Select(_ => Bytes(PorAmigaLayout.EffectSize))]);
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
    public void Random_records_round_trip_byte_for_byte()
    {
        for (int seed = 0; seed < 200; seed++)
        {
            var n = RandomAmiga(seed);
            var doc = Amiga.Decode(n);
            Same(n, Amiga.Encode(doc));
            Same(n, Amiga.Encode(CharacterLibrary.FromJson(CharacterLibrary.ToJson(doc))));
        }
    }

    [Fact]
    public void Fields_sit_at_the_Amiga_places_big_endian()
    {
        var n = RandomAmiga(3, 1, 1);
        var doc = Amiga.Decode(n);
        var r = n.Record;
        Assert.Equal(r[0x30] << 8 | r[0x31], doc.Age);
        Assert.Equal((long)((uint)r[0xAE] << 24 | (uint)r[0xAF] << 16 | (uint)r[0xB0] << 8 | r[0xB1]), doc.Experience);
        Assert.Equal(r[0x90] << 8 | r[0x91], doc.Money["gold"]);
        Assert.Equal(r[0x11D], doc.HitPoints.Current);
        Assert.Equal(r[0xB3], doc.HitPoints.Rolled);
        Assert.Equal(r[0xA0] == 0 ? "male" : r[0xA0] == 1 ? "female" : $"code-{r[0xA0]}", doc.Gender);
        Assert.Equal(r[0x10E] < 9 ? CharacterTerms.Statuses[r[0x10E]] : $"code-{r[0x10E]}", doc.Status);
        Assert.Equal(r[0xC3], doc.Appearance!.IconColors[0]);
        var it = n.Items[0];
        Assert.Equal(it[0x38] << 8 | it[0x39], doc.Items[0].Weight);
        Assert.Equal(it[0x3C] << 8 | it[0x3D], doc.Items[0].Value);
        var e = n.Effects[0];
        Assert.Equal(e[2] << 8 | e[3], doc.Effects[0].Minutes);
        Assert.Equal(e[4], doc.Effects[0].Param);

        // an edit changes its own bytes only
        var edited = Amiga.Encode(doc with { Experience = 0x01020304, Age = 0x0506 });
        var diff = Enumerable.Range(0, r.Length).Where(i => edited.Record[i] != r[i]).ToList();
        Assert.All(diff, i => Assert.True(i is >= 0xAE and <= 0xB1 or 0x30 or 0x31, $"0x{i:X} changed"));
        Assert.Equal([1, 2, 3, 4], edited.Record[0xAE..0xB2]);
        Assert.Equal([5, 6], edited.Record[0x30..0x32]);
    }

    [Fact]
    public void Names_are_stored_as_the_Amiga_Save_stores_them()
    {
        Assert.Equal([.. "BROTHER"u8, 0xFF, .. "SEAN"u8], PorAmigaLayout.AmigaNameBytes("Brother Sean"));
        Assert.Equal("AB"u8.ToArray(), PorAmigaLayout.AmigaNameBytes("a.*,?/:;|b"));
        Assert.Equal(15, PorAmigaLayout.AmigaNameBytes("abcdefghijklmnopq").Length);
        var n = RandomAmiga(9);
        var doc = Amiga.Decode(n) with { Name = "Sir Anvil" };
        var r = Amiga.Encode(doc).Record;
        Assert.Equal([.. "SIR"u8, 0xFF, .. "ANVIL"u8, 0, 0, 0, 0, 0, 0, 0], r[..16]);
        Assert.Equal("SIR ANVIL", Amiga.Decode(new NativeCharacter(r, n.Items, n.Effects)).Name);
    }

    [Fact]
    public void Dos_records_move_to_the_Amiga_and_back()
    {
        var rng = new Random(5);
        for (int k = 0; k < 100; k++)
        {
            var d = new byte[PorCharacterCodec.RecordSize];
            rng.NextBytes(d);
            d[0] = 8;
            "THRENDER"u8.CopyTo(d.AsSpan(1));
            d.AsSpan(9, 7).Clear();
            // EGA 5 and 13 have no pen of their own (decided s28: 6 and 7), so they do not come back
            for (int i = 0xC1; i < 0xC7; i++)
                d[i] = (byte)(Fix(d[i] >> 4) << 4 | Fix(d[i] & 15));
            var a = PorAmigaLayout.FromDos(d, Pairs);
            Assert.Equal(d[0x86..0x88], a[0x87..0x89]); // the reserved bytes byte for byte
            var back = PorAmigaLayout.ToDos(a, Pairs);
            foreach (var (p, len) in new[] { (0x7F, 4), (0xC8, 4), (0xCC, 52), (0x104, 4), (0x108, 4) })
                d.AsSpan(p, len).Clear(); // the pointers come back cleared
            Assert.Equal(d, back);
            Assert.Equal(0, a[0x7F]);
            Assert.Equal(0, a[0x89]);
            Assert.Equal(0, a[0x11F]);
        }

        static int Fix(int ega) => ega is 5 ? 4 : ega is 13 ? 12 : ega;
    }

    [Fact]
    public void Dos_default_colours_become_the_Amiga_defaults()
    {
        Assert.Equal(Pairs, PorAmigaLayout.AmigaColoursOf([0x91, 0xA2, 0xB3, 0xC4, 0xE6, 0xF7], Pairs));
        Assert.Equal([0x91, 0xA2, 0xB3, 0xC4, 0xE6, 0xF7], PorAmigaLayout.DosColoursOf(Pairs, Pairs));
        Assert.Equal(Pairs, new PorAmigaCharacterCodec(Pairs).Template()[0xC3..0xC9]);
        Assert.Throws<FormatException>(() => new PorAmigaCharacterCodec().Template());
    }

    [FixtureFact]
    public void Disk_A_party_decodes_and_round_trips()
    {
        var dir = Path.Combine(Fixtures!, "disk-a");
        var party = PorAmigaCharacterFiles.ReadSaveGameParty(Path.Combine(dir, "savgamA.dat"));
        Assert.Equal(6, party.Count);
        var docs = party.Select(n => Amiga.Decode(n)).ToList();
        Assert.Equal(["GARWAN", "STONEBEARD", "GOLDLEAF", "LAURANN", "CONLY", "MELCAR"], docs.Select(d => d.Name));
        Assert.Equal(["human", "dwarf", "elf", "human", "half-elf", "human"], docs.Select(d => d.Race));
        Assert.Equal(["fighter", "magic-user", "thief"], docs[2].Classes.Select(c => c.Class));
        Assert.All(docs, d => Assert.All(d.Classes, c => Assert.Equal(1, c.Level)));
        Assert.Equal([17, 17, 5, 17, 8, 17], docs.Select(d => d.Experience));
        Assert.Equal(14, docs[0].HitPoints.Max);
        Assert.Equal(18, docs[0].Abilities.Str);
        Assert.Equal(100, docs[0].Abilities.StrExc);
        Assert.Equal(8, docs[0].Money["platinum"]);
        Assert.Equal(10, docs[0].ArmorClassBase);
        Assert.Equal(20, docs[0].Thac0Base);
        Assert.Equal("female", docs[3].Gender);
        for (int i = 0; i < 6; i++)
        {
            Same(party[i], Amiga.Encode(docs[i]));
            Assert.Equal(party[i].Items.Count, party[i].Record[0xC9]);
        }
        // the import reads the same files
        Assert.Equal(6, CharacterImport.Read(Path.Combine(dir, "savgamA.dat")).Count);
        Assert.Equal("por-amiga", CharacterImport.Read(Path.Combine(dir, "CHRDATA3.sav")).Single().Native!.Format);
    }

    /// <summary>Bytes the Amiga game rewrites on its own at a Save: the stale pointers (its heap addresses) and, in
    /// an item, the name cache the naming routine rebuilds (0..0x28).</summary>
    private static void SameButPointers(NativeCharacter want, NativeCharacter got)
    {
        int[] ptr = [.. Enumerable.Range(0x80, 4), .. Enumerable.Range(0xCA, 0x38), .. Enumerable.Range(0x106, 8)];
        Assert.Equal(want.Record.Length, got.Record.Length);
        var diff = Enumerable.Range(0, want.Record.Length).Where(i => want.Record[i] != got.Record[i]).ToList();
        Assert.All(diff, i => Assert.Contains(i, ptr));
        Assert.Equal(want.Items.Count, got.Items.Count);
        for (int k = 0; k < want.Items.Count; k++)
            Assert.Equal(want.Items[k][0x29..0x2A].Concat(want.Items[k][0x2E..]), got.Items[k][0x29..0x2A].Concat(got.Items[k][0x2E..]));
        Assert.Equal(want.Effects.Count, got.Effects.Count);
        for (int k = 0; k < want.Effects.Count; k++)
            Assert.Equal(want.Effects[k][..6], got.Effects[k][..6]);
    }

    /// <summary>FS-UAE s80 run 1: DOS save J's members 1 and 2 moved to the Amiga (save B on a disk A copy), loaded,
    /// their View pages as DOS's, then saved by the Amiga game as save C.</summary>
    [FixtureFact]
    public void Dos_characters_moved_over_are_what_the_Amiga_saves_back()
    {
        var dir = Path.Combine(Fixtures!, "dos-to-amiga");
        var context = new TransferContext { AmigaIconPairs = Pairs };
        foreach (var (dos, exported, saved) in new[] { ("CHRDATJ1", "CHRDATB1", "CHRDATC1"), ("CHRDATJ2", "CHRDATB2", "CHRDATC2") })
        {
            var doc = new PorCharacterCodec().Decode(PorCharacterFiles.Read(Path.Combine(dir, "dos", dos + ".SAV")));
            var moved = Transfers.Apply(doc, PorAmigaCharacterCodec.FormatId, context).Character;
            var ours = new PorAmigaCharacterCodec(Pairs).Encode(moved);
            Same(PorAmigaCharacterFiles.Read(Path.Combine(dir, exported + ".sav")), ours);
            var amiga = PorAmigaCharacterFiles.Read(Path.Combine(dir, saved + ".sav"));
            SameButPointers(ours, amiga);
            Same(amiga, Amiga.Encode(Amiga.Decode(amiga)));
        }
    }

    /// <summary>FS-UAE s80 run 2: the moved THRENDER GRONE as a roster file (charlist.txt line, 0xFF in the file
    /// name), added by the party menu and removed again (the Amiga's roster save); PIP TOK created there.</summary>
    [FixtureFact]
    public void Roster_files_and_an_Amiga_made_character()
    {
        var dir = Path.Combine(Fixtures!, "roster");
        SameButPointers(PorAmigaCharacterFiles.Read(Path.Combine(dir, "THRENDER-export.cha")),
            PorAmigaCharacterFiles.Read(Path.Combine(dir, "THRENDER-amiga.cha")));
        Assert.Equal("PIP\xFFTOK\nTHRENDER\xFFGRONE\n", File.ReadAllText(Path.Combine(dir, "charlist.txt"), System.Text.Encoding.Latin1));
        Assert.Equal("THRENDER\xFFGRONE",
            PorAmigaCharacterFiles.RosterStem(PorAmigaCharacterFiles.Read(Path.Combine(dir, "THRENDER-export.cha"))));

        var pip = PorAmigaCharacterFiles.Read(Path.Combine(dir, "PIPTOK-amiga.cha"));
        var doc = Amiga.Decode(pip);
        Same(pip, Amiga.Encode(doc));
        Assert.Equal("PIP TOK", doc.Name); // typed "pip tok": the space stored as 0xFF, upper-cased by the Save
        Assert.Equal(("female", "gnome", "neutral-good", 80), (doc.Gender, doc.Race, doc.Alignment, doc.Age));
        Assert.Equal(["fighter", "thief"], doc.Classes.Select(c => c.Class));
        Assert.Equal([14, 13, 14, 14, 13, 15], new[] { doc.Abilities.Str, doc.Abilities.Int, doc.Abilities.Wis, doc.Abilities.Dex, doc.Abilities.Con, doc.Abilities.Cha });
        Assert.Equal(85, doc.Money["gold"]);
        Assert.Equal((5, 5), (doc.HitPoints.Max, doc.HitPoints.Current));
        Assert.Equal((20, 10, 12), (doc.Thac0Base, doc.ArmorClassBase, doc.MovementBase));
        Assert.Equal([97, 18, 47, 48], doc.Effects.Select(e => e.Id));
        Assert.Equal(0, pip.Record[0x86]); // Create leaves the treasure share 0 (Modify sets 1, hunk 10 +0x24CA)
        Assert.Equal(Pairs, pip.Record[0xC3..0xC9]); // Create's colours: the pair bytes

        // and to DOS: the files goldbox-chars wrote
        var dos = new PorCharacterCodec(Pairs).Encode(Transfers.Apply(doc, PorCharacterCodec.FormatId,
            new TransferContext { AmigaIconPairs = Pairs }).Character);
        Same(PorCharacterFiles.Read(Path.Combine(dir, "PIPTOK.SAV")), dos);
        Assert.Equal([0x91, 0xA2, 0xB3, 0xC4, 0xE6, 0xF7], dos.Record[0xC1..0xC7]);
    }

    /// <summary>The export target writes what the FS-UAE run read: the roster file under the stored name, the list line
    /// with the Amiga's LF end; the save members of an Amiga save are listed by their stems.</summary>
    [FixtureFact]
    public void Export_writes_the_Amiga_roster_files_and_lists_save_members()
    {
        var src = Path.Combine(Fixtures!, "roster");
        var doc = Amiga.Decode(PorAmigaCharacterFiles.Read(Path.Combine(src, "THRENDER-export.cha")));
        var dir = GoldBox.Core.Tests.Support.TestTemp.Track(Path.Combine(Path.GetTempPath(), "goldbox-tests", $"amiga-export-{Guid.NewGuid()}"));
        Directory.CreateDirectory(dir);
        try { ExportIntoAndCheck(doc, src, dir); }
        finally { Directory.Delete(dir, recursive: true); }
        var members = CharacterExport.SaveMembers(PorAmigaCharacterCodec.FormatId, Path.Combine(Fixtures!, "disk-a"));
        Assert.Equal(["CHRDATA1", "CHRDATA2", "CHRDATA3", "CHRDATA4", "CHRDATA5", "CHRDATA6"], members.Select(m => m.Stem));
        Assert.All(members, m => Assert.NotNull(m.Name));
    }

    private static void ExportIntoAndCheck(CharacterDocument doc, string src, string dir)
    {
        var plan = CharacterExport.Plan(doc, PorAmigaCharacterCodec.FormatId, ExportKind.Roster, dir);
        var written = CharacterExport.Write(plan, overwrite: false);
        Assert.Equal(["THRENDER\xFFGRONE.cha", "THRENDER\xFFGRONE.itm", "THRENDER\xFFGRONE.spc", "charlist.txt"], written);
        foreach (var e in new[] { "cha", "itm", "spc" })
            Assert.Equal(File.ReadAllBytes(Path.Combine(src, $"THRENDER-export.{e}")),
                File.ReadAllBytes(Path.Combine(dir, $"THRENDER\xFFGRONE.{e}")));
        Assert.Equal([.. "THRENDER"u8, 0xFF, .. "GRONE\n"u8], File.ReadAllBytes(Path.Combine(dir, "charlist.txt")));
        // listed already: a second export adds no line
        Assert.Null(CharacterExport.Plan(doc, PorAmigaCharacterCodec.FormatId, ExportKind.Roster, dir).ListName);
    }

    [BothFact]
    public void Shipped_dos_characters_transfer_to_the_Amiga_and_back()
    {
        var pairs = PorAmigaArt.IconPairs(File.ReadAllBytes(PorAmigaArt.Locate(PorAmigaData.Dir!).Program))!;
        Assert.Equal(Pairs, pairs);
        var context = new TransferContext { AmigaIconPairs = pairs };
        int n = 0;
        foreach (var sav in Directory.EnumerateFiles(PorData.ReleaseDir, "CHRDAT*.SAV"))
        {
            var native = PorCharacterFiles.Read(sav);
            var doc = new PorCharacterCodec().Decode(native);
            var amiga = Transfers.Apply(doc, PorAmigaCharacterCodec.FormatId, context).Character;
            Assert.Equal(PorAmigaCharacterCodec.FormatId, amiga.Native!.Format);
            Assert.Equal(doc.Name, amiga.Name);
            Assert.Equal(doc.Experience, amiga.Experience);
            Assert.Equal(doc.Money, amiga.Money);
            Assert.Equal(doc.Items.Count, amiga.Items.Count);
            Assert.All(amiga.Items, it => Assert.Equal(PorAmigaLayout.ItemSize, it.Raw!.Length));
            Assert.All(amiga.Effects, e => Assert.Equal(PorAmigaLayout.EffectSize, e.Raw!.Length));
            var back = Transfers.Apply(amiga, PorCharacterCodec.FormatId, context).Character;
            var dos = new PorCharacterCodec().Encode(back);
            var want = (byte[])native.Record.Clone();
            foreach (var (p, len) in new[] { (0x7F, 4), (0xC8, 4), (0xCC, 52), (0x104, 4), (0x108, 4) })
                want.AsSpan(p, len).Clear();
            Assert.Equal(want, dos.Record);
            for (int i = 0; i < native.Items.Count; i++)
            {
                var wi = (byte[])native.Items[i].Clone();
                wi.AsSpan(0x2A, 4).Clear();
                if (wi[0] < 40)
                    wi[1 + wi[0]] = 0; // the C string's NUL takes the first left-over byte of the name cache
                Assert.Equal(wi, dos.Items[i]);
            }
            for (int i = 0; i < native.Effects.Count; i++)
            {
                var we = (byte[])native.Effects[i].Clone();
                we.AsSpan(5, 4).Clear();
                Assert.Equal(we, dos.Effects[i]);
            }
            n++;
        }
        Assert.Equal(12, n);
    }
}

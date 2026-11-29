using GoldBox.Characters;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// Curse's Hillsfar import (docs/re/hillsfar-import.md), matched against what Curse v1.3 wrote in DOSBox-X
/// (tests/fixtures-private/hillsfar, s80 lane H): twenty-five characters over the three paths (merged into a Curse .GUY,
/// into a PoR .CHA, new).
/// </summary>
public class HillsfarImportTests
{
    private static string Fix => HillsfarData.Fixtures ?? throw new InvalidOperationException("no tests/fixtures-private/hillsfar");

    private static bool Stale(int i) =>
        i is >= 0xF2 and < 0xF6 or >= 0x14D and < 0x185 or >= 0x189 and < 0x191;

    /// <summary>(run, .HIL path, party slot) in the Add list's order (the folder's: file names sorted).</summary>
    private static IEnumerable<(string Run, string Hil, int Slot)> Members() =>
        from run in new[] { "run1", "run2", "run4", "run5", "run6" }
        let ind = Path.Combine(Fix, run, "in")
        from x in Directory.EnumerateFiles(ind, "*.HIL").Order(StringComparer.OrdinalIgnoreCase).Select((f, k) => (f, k))
        select (run, x.f, x.k);

    private static NativeCharacter Want(string run, int slot) =>
        CotabCharacterFiles.Read(Path.Combine(Fix, run, "out", $"CHRDATH{slot + 1}.SAV"));

    [CotabFact]
    public void FaithfulImportMatchesTheProgram()
    {
        var prog = CotabProgram.Open(CotabData.Dir!);
        var paths = new List<CotabHillsfarImport.ImportPath>();
        foreach (var (run, hil, slot) in Members())
        {
            var want = Want(run, slot);
            var got = CotabHillsfarImport.FromFolder(hil, prog,
                CotabHillsfarImport.Options.Faithful with { IconOrder = slot, RandomId = want.Record[0x126] });
            paths.Add(got.Path);
            var r = got.Character.Record;
            for (int i = 0; i < CotabHillsfarImport.Size; i++)
                if (!Stale(i))
                    Assert.True(want.Record[i] == r[i], $"{run} {Path.GetFileName(hil)} byte 0x{i:X3}: program {want.Record[i]}, ours {r[i]}");
            Assert.Equal(want.Items.Count, got.Character.Items.Count);
            for (int i = 0; i < want.Items.Count; i++)
            {
                Assert.Equal(want.Items[i][..0x2A], got.Character.Items[i][..0x2A]);
                Assert.Equal(want.Items[i][0x2E..], got.Character.Items[i][0x2E..]);
            }
            Assert.Equal(want.Effects.Count, got.Character.Effects.Count);
            for (int i = 0; i < want.Effects.Count; i++)
                Assert.Equal(want.Effects[i][..5], got.Character.Effects[i][..5]);
        }
        Assert.Equal(25, paths.Count);
        Assert.Equal(7, paths.Count(p => p == CotabHillsfarImport.ImportPath.Guy));
        Assert.Equal(4, paths.Count(p => p == CotabHillsfarImport.ImportPath.Cha));
        Assert.Equal(14, paths.Count(p => p == CotabHillsfarImport.ImportPath.New));
    }

    /// <summary>The manager's defaults fix the program's slips: a .GUY merge that made Hillsfar items keeps the
    /// character's own items, a .CHA merge keeps its racial effects and its race-clamped Str, no +7 on thief skills.</summary>
    [CotabFact]
    public void DefaultsFixTheBugs()
    {
        var prog = CotabProgram.Open(CotabData.Dir!);
        var dark = CotabHillsfarImport.FromFolder(Path.Combine(Fix, "run2", "in", "DARKSTAR.HIL"), prog);
        Assert.Equal(6, dark.Character.Items.Count);   // the 4 Hillsfar items, then the .SWG's 2
        Assert.Equal(1600, BitConverter.ToUInt16(dark.Character.Record, 0x103));   // 20000 gold / 5, capped by the load
        var rhi = CotabHillsfarImport.FromFolder(Path.Combine(Fix, "run1", "in", "RHIANNON.HIL"), prog);
        Assert.Equal(CotabHillsfarImport.ImportPath.Cha, rhi.Path);
        Assert.Contains(rhi.Character.Effects, e => e[0] == 107);   // elf resistance
        var thr = CotabHillsfarImport.FromFolder(Path.Combine(Fix, "run1", "in", "THRENDER.HIL"), prog);
        Assert.Equal(17, thr.Character.Record[0x10]);   // not the slip's 99
        var faithful = CotabHillsfarImport.FromFolder(Path.Combine(Fix, "run1", "in", "THIEF.HIL"), prog,
            CotabHillsfarImport.Options.Faithful with { RandomId = 0 });
        var fixedT = CotabHillsfarImport.FromFolder(Path.Combine(Fix, "run1", "in", "THIEF.HIL"), prog,
            new CotabHillsfarImport.Options { RandomId = 0 });
        Assert.Equal(7, faithful.Character.Record[0xEA] - fixedT.Character.Record[0xEA]);
    }

    /// <summary>The merge given the characters directly equals the folder lookup.</summary>
    [CotabFact]
    public void ImportWithTheCharacterGivenEqualsTheFolderLookup()
    {
        var prog = CotabProgram.Open(CotabData.Dir!);
        var o = CotabHillsfarImport.Options.Faithful with { IconOrder = 5 };
        var ind = Path.Combine(Fix, "run2", "in");
        var a = CotabHillsfarImport.FromFolder(Path.Combine(ind, "PHINEAS.HIL"), prog, o);
        var b = CotabHillsfarImport.Import(File.ReadAllBytes(Path.Combine(ind, "PHINEAS.HIL")), prog,
            cotab: CotabCharacterFiles.Read(Path.Combine(ind, "PHINEAS.GUY")), options: o);
        Assert.Equal(a.Character.Record, b.Character.Record);
        Assert.Equal(a.Character.Items.Count, b.Character.Items.Count);
        var ind1 = Path.Combine(Fix, "run1", "in");
        var c = CotabHillsfarImport.FromFolder(Path.Combine(ind1, "BAKSHI.HIL"), prog, o);
        var d = CotabHillsfarImport.Import(File.ReadAllBytes(Path.Combine(ind1, "BAKSHI.HIL")), prog,
            por: PorCharacterFiles.Read(Path.Combine(ind1, "BAKSHI.CHA")), options: o);
        Assert.Equal(c.Character.Record, d.Character.Record);
    }

    /// <summary>A character that is not okay: Curse's training never finishes (DOSBox-X: its refusal message stays and
    /// no key gets out); the manager refuses it.</summary>
    [CotabFact]
    public void NotOkayIsRefused()
    {
        var prog = CotabProgram.Open(CotabData.Dir!);
        var ind = Path.Combine(Fix, "run2", "in");
        var guy = CotabCharacterFiles.Read(Path.Combine(ind, "PHINEAS.GUY"));
        var dead = guy.Record.ToArray();
        dead[0x195] = 6;
        Assert.Throws<ArgumentException>(() => CotabHillsfarImport.Import(File.ReadAllBytes(Path.Combine(ind, "PHINEAS.HIL")),
            prog, cotab: guy with { Record = dead }));
    }

    /// <summary>Hillsfar's own pre-rolled characters are .HIL records: a saved one equals its .PRE, and each class
    /// nibble maps to its Curse class.</summary>
    [HillsfarFact]
    public void PreRolledCharactersAreHilRecords()
    {
        var pre = File.ReadAllBytes(Path.Combine(HillsfarData.Dir!, "THIEF.PRE"));
        if (HillsfarData.Fixtures is { } fx)
            Assert.Equal(File.ReadAllBytes(Path.Combine(fx, "written", "THIEF.HIL")), pre);
        foreach (var (file, name, flag) in new[] { ("CLERIC.PRE", "Cleric", 0xB7), ("MAGICUSE.PRE", "Magic User", 0xB8),
                     ("FIGHTER.PRE", "Fighter", 0xB9), ("THIEF.PRE", "Thief", 0xBA) })
        {
            var h = File.ReadAllBytes(Path.Combine(HillsfarData.Dir!, file));
            Assert.Equal(CotabHillsfarImport.HilSize, h.Length);
            Assert.Equal(name, CotabHillsfarImport.Name(h));
            Assert.NotEqual(0, h[flag]);
            if (CotabData.Dir is not null)
                Assert.Equal(flag switch { 0xB7 => 0, 0xB8 => 5, 0xB9 => 2, _ => 6 },
                    CotabHillsfarImport.CotabClass(h, CotabProgram.Open(CotabData.Dir)));
        }
    }
}

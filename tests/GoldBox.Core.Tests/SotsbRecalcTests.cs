using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module.Sotsb;
using GoldBox.Data.Sotsb;

namespace GoldBox.Core.Tests;

/// <summary>
/// SotSB's LoadChar recalculations (<see cref="SotsbRecalc"/>: <c>tpov_0151:2141</c> and <c>tpov_0164:0366</c>,
/// docs/re/sotsb-save.md "The recalculations") against the program run under emulation
/// (<c>tools/scripts/sotsb_recalc_oracle.py</c>, private fixture <c>sotsb/program-v1.30/recalc.json</c>): random
/// records with items, item-table entries and effects, each routine alone and both in LoadChar's order.
/// </summary>
public class SotsbRecalcTests
{
    private const int Rec = 0x1B7;
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "sotsb", "program-v1.30", "recalc.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture sotsb/program-v1.30/recalc.json";
        }
    }

    [OracleFact]
    public void Recalculations_match_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllBytes(File_!));
        var root = doc.RootElement;
        var dump = Convert.FromHexString(root.GetProperty("ds").GetString()!);
        int dsBase = root.GetProperty("ds_base").GetInt32();
        var failures = new List<string>();
        var counts = new Dictionary<string, int>();
        int n = 0;
        foreach (var k in root.GetProperty("cases").EnumerateArray())
        {
            n++;
            var ds = new byte[0x10000];
            dump.CopyTo(ds, dsBase);
            foreach (var t in k.GetProperty("table").EnumerateObject())
                Convert.FromHexString(t.Value.GetString()!).CopyTo(ds, SotsbRecalc.ItemTable + 16 * int.Parse(t.Name));
            var recalc = new SotsbRecalc(ds);
            var before = Convert.FromHexString(k.GetProperty("record").GetString()!);
            var c = new EclCharacter(before, Rec);
            foreach (var it in k.GetProperty("items").EnumerateArray())
                c.Items.Add(Convert.FromHexString(it.GetString()!));
            foreach (var e in k.GetProperty("effects").EnumerateArray())
                c.Effects.Add([(byte)e.GetInt32(), 0, 0, 0, 0, 0, 0, 0, 0]);
            string mode = k.GetProperty("mode").GetString()!;
            counts[mode] = counts.GetValueOrDefault(mode) + 1;
            if (mode is "stat" or "load")
                recalc.Stat(c, (ushort)k.GetProperty("party_move").GetInt32());
            if (mode is "class" or "load")
                recalc.Class(c);

            var want = before.ToArray();
            foreach (var p in k.GetProperty("record_changed").EnumerateObject())
                want[Convert.ToInt32(p.Name, 16)] = (byte)p.Value.GetInt32();
            var diffs = Enumerable.Range(0, Rec)
                .Where(i => i is not (>= 0x161 and < 0x199) and not (>= 0xFB and < 0xFF) && c.Record[i] != want[i])
                .Select(i => $"{i:X}: {c.Record[i]:X2} want {want[i]:X2}").ToList();
            var eq = recalc.Equipment(c);
            var wantEq = new int?[13];
            foreach (var p in k.GetProperty("equipment").EnumerateObject())
                wantEq[int.Parse(p.Name)] = p.Value.GetInt32();
            for (int s = 0; s < 13; s++)
            {
                int? got = eq[s] is { } item ? c.Items.IndexOf(item) : null;
                if (mode != "class" && got != wantEq[s])
                    diffs.Add($"slot {s}: {got} want {wantEq[s]}");
            }
            int idx = 0;
            foreach (var ra in k.GetProperty("readied_after").EnumerateArray())
            {
                if (c.Items[idx][0x34] != ra.GetInt32())
                    diffs.Add($"item {idx} readied {c.Items[idx][0x34]} want {ra.GetInt32()}");
                idx++;
            }
            if (mode != "class" && recalc.ReadiedWeight != k.GetProperty("ds64da").GetInt32())
                diffs.Add($"DS:64DA {recalc.ReadiedWeight} want {k.GetProperty("ds64da").GetInt32()}");
            if (diffs.Count > 0)
                failures.Add($"case {n} ({mode}): {string.Join("; ", diffs.Take(8))}");
        }
        Assert.True(counts.GetValueOrDefault("stat") >= 100 && counts.GetValueOrDefault("class") >= 100
                    && counts.GetValueOrDefault("load") >= 100, "too few cases");
        Assert.True(failures.Count == 0, $"{failures.Count} of {n} cases differ:\n" + string.Join("\n", failures.Take(15)));
    }

    private static byte[]? ReadDir(string name) =>
        Directory.EnumerateFiles(SotsbData.Dir!).FirstOrDefault(f => string.Equals(Path.GetFileName(f), name,
            StringComparison.OrdinalIgnoreCase)) is { } p ? File.ReadAllBytes(p) : null;

    [SotsbFact]
    public void The_program_folder_gives_the_recalculations()
    {
        var recalc = SotsbProgram.RecalcFor(new SotsbContent(SotsbData.Dir!));
        Assert.NotNull(recalc);
        Assert.Null(SotsbProgram.RecalcFor(SotsbData.Open())); // a PoR-profiled folder is not SotSB's
    }

    /// <summary>The shipped save's members as the game wrote them are what its own recalculations give: LoadChar's
    /// two routines change no record byte (the list and equipment pointers aside, and 0x6D, the loader's own flag).</summary>
    [SotsbFact]
    public void The_loader_recalculations_keep_the_shipped_records()
    {
        var recalc = SotsbProgram.RecalcFor(new SotsbContent(SotsbData.Dir!))!;
        var vm = new EclVm(new EclMemory(profile: EclProfiles.Sotsb13), new ScriptedEclHost { StopWhenInputMissing = true });
        recalc.Attach(vm);
        var sg = SotsbSaveGame.Open(Path.Combine(SotsbData.Dir!, "SAVGAMA.DAT"));
        sg.ApplyTo(vm, ReadDir);
        Assert.DoesNotContain(vm.Diagnostics, d => d.Contains("2141") || d.Contains("0366"));
        var party = vm.Memory.Party!;
        Assert.Equal(6, party.Members.Count);
        var diffs = new List<string>();
        foreach (var (c, stem) in party.Members.Zip(sg.PartyFileStems))
        {
            var file = ReadDir(stem + SotsbSaveGame.RecordExtension)!;
            for (int i = 0; i < Rec; i++)
                if (i is not (0x6D or (>= 0xFB and < 0xFF) or (>= 0x161 and < 0x199) or (>= 0x19D and < 0x1A5))
                    && c.Record[i] != file[i])
                    diffs.Add($"{stem} {i:X}: {c.Record[i]:X2} file {file[i]:X2}");
        }
        Assert.True(diffs.Count == 0, string.Join("\n", diffs.Take(30)));
    }

    /// <summary>
    /// The original bug "Stats of an unreadied item" (docs/re/original-bugs.md), as in Curse: LoadChar's class pass
    /// unreadies a weapon the fighter cannot use after the stat pass counted it. Faithful: the record keeps the weapon's
    /// hands and damage; fixed: both run again and a second load changes nothing.
    /// </summary>
    [Fact]
    public void A_load_that_unreadies_an_item_recounts_the_stats_when_fixed()
    {
        var ds = new byte[0x10000];
        ds[SotsbRecalc.ClassItemBits + 2] = 8;                  // fighter's usability bit
        int t = 5, e = SotsbRecalc.ItemTable + 16 * t;
        ds[e + 0] = 0;                                         // slot 0: weapon
        ds[e + 1] = 1;                                         // one hand
        ds[e + 11] = 6;                                        // damage bonus
        ds[e + 13] = 1;                                        // magic-user only
        EclCharacter Make()
        {
            var c = new EclCharacter(new byte[Rec], Rec);
            c[0x113] = 5;                                      // fighter level 5
            c[0x6B] = 1;
            var it = new byte[0x43];
            it[0x2E] = (byte)t;
            it[0x34] = 1;
            c.Items.Add(it);
            return c;
        }
        var recalc = new SotsbRecalc(ds);
        var faithful = Make();
        recalc.Load(faithful, 0, fixStatsAfterUnready: false);
        Assert.Equal(0, faithful.Items[0][0x34]);
        Assert.Equal(1, faithful[0x199]);                      // the unreadied weapon's hand still counted
        Assert.Equal(6, faithful[0x1B3]);

        var fixedC = Make();
        recalc.Load(fixedC, 0, fixStatsAfterUnready: true);
        Assert.Equal(0, fixedC.Items[0][0x34]);
        Assert.Equal(0, fixedC[0x199]);
        var again = fixedC.Record.ToArray();
        recalc.Load(fixedC, 0, fixStatsAfterUnready: true);
        Assert.Equal(again, fixedC.Record);
    }
}

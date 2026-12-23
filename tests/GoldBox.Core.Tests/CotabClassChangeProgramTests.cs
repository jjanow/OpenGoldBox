using System.Text.Json;
using GoldBox.Characters;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// Curse's class change (start-menu entry H, <c>tpov_00fe:0eed</c>, OVR 0x3BB4D) against the program itself: the
/// private fixture <c>cotab/classchange-oracle.json</c> (<c>tools/scripts/cotab_classchange_oracle.py</c>) holds, per
/// case, the record and item list before, the classes the list offered, the one picked (-1 Escape, null: no list),
/// the bottom-line messages (call site and colours) and the record and readied bytes after.
/// <see cref="CotabClassChange"/> must offer the same classes and leave the same bytes.
/// </summary>
public class CotabClassChangeProgramTests
{
    private static readonly string? File_ = CotabData.Fixtures is { } d ? Path.Combine(d, "classchange-oracle.json") : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (!CotabData.Present)
                Skip = CotabData.SkipReason;
            else if (File_ is null || !File.Exists(File_))
                Skip = "needs the private fixture cotab/classchange-oracle.json";
        }
    }

    /// <summary>The emulator's heap addresses: the effect list 0xF2, the item list 0x14D and the readied pointers.</summary>
    private static bool Pointer(int i) => i is >= 0xF2 and <= 0xF5 or >= 0x14D and <= 0x184;

    [OracleFact]
    public void Matches_tpov_00fe_0eed_under_emulation()
    {
        var ds = CotabProgram.Open(CotabData.Dir!).AsProgram(); // the mistyped thief entries kept (oracle)
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var fails = new List<string>();
        int n = 0, changed = 0, refused = 0;
        var sites = new HashSet<int>();
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var r = Convert.FromHexString(k.GetProperty("before").GetString()!);
            var items = k.GetProperty("items").EnumerateArray().Select(x => Convert.FromHexString(x.GetString()!)).ToList();
            var offered = k.GetProperty("offered").EnumerateArray().Select(x => x.GetInt32()).ToList();
            var messages = k.GetProperty("messages").EnumerateArray().Select(m => m[0].GetInt32()).ToList();
            foreach (int m in messages)
                sites.Add(m);
            var choices = CotabClassChange.Choices(r, ds);
            if (!choices.SequenceEqual(offered))
                fails.Add($"case {n}: offers [{string.Join(",", choices)}], the program [{string.Join(",", offered)}]");
            var picked = k.GetProperty("picked");
            if (picked.ValueKind == JsonValueKind.Null)
            {
                refused++;
                if (offered.Count != 0 || messages.Count != 1)
                    fails.Add($"case {n}: no list but {offered.Count} classes, {messages.Count} messages");
            }
            else if (picked.GetInt32() >= 0)
            {
                changed++;
                if (messages.Count != 1)
                    fails.Add($"case {n}: {messages.Count} messages after a change");
                CotabClassChange.Change(r, items, ds, picked.GetInt32(), CotabTraining.Fixes.Faithful.ClassThiefResidue);
            }
            else if (messages.Count != 0)
                fails.Add($"case {n}: a message after Escape");
            var after = Convert.FromHexString(k.GetProperty("after").GetString()!);
            var diff = Enumerable.Range(0, r.Length).Where(i => !Pointer(i) && r[i] != after[i]).ToList();
            if (diff.Count > 0)
                fails.Add($"case {n} (pick {picked}): " + string.Join(" ", diff.Take(12).Select(i => $"{i:X3}:{r[i]:X2}/{after[i]:X2}")));
            var readied = k.GetProperty("readied").EnumerateArray().Select(x => x.GetInt32()).ToList();
            if (!items.Select(it => (int)it[0x34]).SequenceEqual(readied))
                fails.Add($"case {n}: readied {string.Join("", items.Select(it => it[0x34]))} vs {string.Join("", readied)}");
        }
        Assert.True(n >= 900 && changed > 300 && refused > 100 && sites.Count == 2);
        Assert.True(fails.Count == 0, $"{fails.Count} differences in {n} cases:\n" + string.Join("\n", fails.Take(15)));
    }

    [CotabFact]
    public void A_fighter_with_the_abilities_becomes_a_first_level_mage_and_keeps_the_old_level()
    {
        var ds = CotabProgram.Open(CotabData.Dir!).AsProgram(); // the mistyped thief entries kept (oracle)
        var r = new byte[0x1A6];
        r[0x74] = 7;
        r[0x75] = 2;
        r[0x10B] = 5;
        r[0xE5] = 5;
        r[0x11B] = ds.At(CotabProgram.AlignmentsByClass + 5 * 10 + 1);
        for (int a = 0; a < 6; a++)
            r[0x10 + 2 * a] = r[0x11 + 2 * a] = 14;
        Assert.DoesNotContain(5, CotabClassChange.Choices(r, ds)); // Strength below 15, Intelligence below 17
        r[0x10] = 15;
        r[0x12] = 17;
        Assert.Contains(5, CotabClassChange.Choices(r, ds));
        Assert.DoesNotContain(2, CotabClassChange.Choices(r, ds)); // never the class held
        CotabClassChange.Change(r, [], ds, 5, 0);
        Assert.Equal(5, r[0x75]);
        Assert.Equal(0, r[0x10B]);
        Assert.Equal(5, r[0x113]);
        Assert.Equal(1, r[0x10E]);
        Assert.Equal(5, r[0xE6]);
        Assert.Equal(1, r[0xE5]);
        Assert.Equal(1, r[0x137]);
        Assert.Equal(0, CotabPorImport.EarlierClassActive(r));
    }
}

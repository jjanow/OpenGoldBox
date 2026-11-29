using System.Text.Json;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// The Amiga item-naming routine (hunk 13 +0x3812, the copy of DOS START 0x0FE2) against <see cref="ItemNames.Compose"/>:
/// <c>tools/scripts/por_amiga_itemname_oracle.py</c> runs the routine under unicorn's m68k on random 65-byte records
/// (private fixture <c>amiga-v1.0/item_names.json</c>). The Client composes every name as DOS does under every art
/// setting; the Amiga differs only by two original bugs, fixed (docs/re/original-bugs.md, item-format.md "Amiga item
/// record"): its plural test (the visible-word mask built one bit higher than DOS's with DOS's constants kept, and the
/// second word's test compiled as <c>(vis == 0) % 2</c>, never true) and its length cut (a word cut at 40 characters, then a
/// space appended up to 41, a later word cutting back to 39). This test pins that nothing else differs.
/// </summary>
public class AmigaItemNameProgramTests
{
    private static readonly string? FixturePath = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "por", "amiga-v1.0", "item_names.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (FixturePath is null)
                Skip = "needs the private fixture tests/fixtures-private/por/amiga-v1.0/item_names.json";
            else if (!PorData.Present)
                Skip = PorData.SkipReason;
        }
    }

    [OracleFact]
    public void The_Amiga_names_items_as_DOS_but_for_its_plural_and_length_bugs()
    {
        var root = JsonDocument.Parse(File.ReadAllText(FixturePath!)).RootElement;
        var program = PorData.Open().Program()!;
        int equal = 0, plural = 0, cut = 0;
        var fails = new List<string>();
        foreach (var c in root.GetProperty("names").EnumerateArray())
        {
            var a = c.GetProperty("record").EnumerateArray().Select(e => (byte)e.GetInt32()).ToArray(); // Amiga +0x29..+0x40
            byte At(int amiga) => a[amiga - 0x29];
            // The DOS layout Compose reads: type .. cursed at 0x2E-0x36 as on the Amiga, the count at 0x39 (Amiga 0x3A).
            var dos = new byte[0x3F];
            for (int o = 0x2E; o <= 0x36; o++)
                dos[o] = At(o);
            dos[0x39] = At(0x3A);
            bool ready = c.GetProperty("ready").GetInt32() != 0, detect = c.GetProperty("detect").GetInt32() != 0;
            string amigaName = c.GetProperty("name").GetString()!;
            string prefix = ready ? (At(0x34) != 0 ? " Yes  " : " No   ") : "";
            string ours = prefix + ItemNames.Compose(dos, program.ItemWord, detect);
            if (ours.Length > 40)
                ours = ours[..40];

            int vis = 0;
            for (int k = 1; k <= 3; k++)
                if (dos[0x2E + k] != 0 && (dos[0x35] >> (3 - k) & 1) == 0)
                    vis |= 1 << (k - 1);
            byte type = dos[0x2E];
            bool ammo = type is 0x49 or 0x1C && dos[0x31] != 0xB1;
            // The plural cases the Amiga gets wrong: two visible words 0x30 + 0x31 (DOS: 's' on 0x30; Amiga: none) and
            // 0x2F + 0x30 (DOS: none; Amiga: 's' on 0x2F), count of two or more, not ammunition (its own rule holds).
            bool pluralBug = dos[0x39] >= 2 && !ammo && type != 0x56 && vis is 6 or 3;
            bool long_ = amigaName.Length >= 40 || ours.Length >= 40;
            if (amigaName == ours)
            {
                equal++;
                if (pluralBug && !long_)
                    fails.Add($"expected a plural difference: '{amigaName}'");
            }
            else if (pluralBug && !long_ && OneLetterS(amigaName, ours))
                plural++;
            else if (long_ && amigaName.TrimEnd().Length >= 39 && ours.StartsWith(amigaName.TrimEnd()[..38], StringComparison.Ordinal)
                     || long_ && pluralBug)
                cut++;
            else
                fails.Add($"amiga '{amigaName}' ours '{ours}'");
        }
        Assert.True(fails.Count == 0, string.Join("\n", fails.Take(10)));
        Assert.True(equal > 2500 && plural > 50, $"equal {equal}, plural {plural}, cut {cut}");
    }

    /// <summary>The two names differ by one 's' added to one of them (the plural letter).</summary>
    private static bool OneLetterS(string a, string b)
    {
        if (Math.Abs(a.Length - b.Length) != 1)
            return false;
        var (longer, shorter) = a.Length > b.Length ? (a, b) : (b, a);
        int i = 0;
        while (i < shorter.Length && longer[i] == shorter[i])
            i++;
        return longer[i] == 's' && longer.Remove(i, 1) == shorter;
    }
}

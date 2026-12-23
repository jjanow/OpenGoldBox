using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's Create (<c>tpov_00a4:06dd</c>) as <see cref="CokCharacterCreation"/> ports it, against the program run under
/// emulation (<c>tools/scripts/cok_chargen_oracle.py</c>, private fixture <c>cok/program-v1.2/create.json</c>): random
/// seeds and list picks, rerolls, kept or discarded. The record, effect list and items of a kept character match
/// (heap pointers masked: record 0xE3..0xE6 and 0x143..0x146, item 0x2A..0x2D), and every case leaves the generator
/// where the program does.
/// </summary>
public class CokCharacterCreationProgramTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cok", "program-v1.2", "create.json");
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
                Skip = "needs the private fixture cok/program-v1.2/create.json";
        }
    }

    private static (byte[] Ds, JsonDocument Doc) Load()
    {
        var doc = JsonDocument.Parse(File.ReadAllBytes(File_!));
        var root = doc.RootElement;
        var ds = new byte[0x10000];
        Convert.FromHexString(root.GetProperty("ds").GetString()!).CopyTo(ds, root.GetProperty("ds_base").GetInt32());
        Convert.FromHexString(root.GetProperty("dice").GetString()!).CopyTo(ds, root.GetProperty("dice_base").GetInt32());
        return (ds, doc);
    }

    /// <summary>Plays one case: the picks (race + 1, gender, class, deity when asked, alignment; list positions from
    /// 1), the rolls, the name "ORACLE", and on a keep the colours and the save's knight gear.</summary>
    public static (CokCharacterCreation Create, TurboPascalRandom Random) Play(byte[] ds, JsonElement k)
    {
        var rng = new TurboPascalRandom((uint)k.GetProperty("seed").GetInt64());
        var recalc = new CokRecalc(ds) { ThiefResidue = 7, FaithfulSpecialBonus = true, FaithfulThiefRaceRows = true, ThiefDexAsProgram = true };
        var training = new CokTraining(ds, recalc) { Faithful = true };
        var c = new CokCharacterCreation(ds, n => rng.Next((ushort)n), recalc, training);
        var picks = k.GetProperty("picks").EnumerateArray().Select(p => p.GetInt32()).ToList();
        int i = 0;
        c.PickRace(picks[i++] - 1);
        c.PickGender(picks[i++] - 1);
        c.PickClass(c.ClassChoices()[picks[i++] - 1]);
        if (c.AsksDeity)
            c.PickDeity(c.DeityChoices()[picks[i++] - 1]);
        c.PickAlignment(c.AlignmentChoices()[picks[i++] - 1]);
        for (int r = 0; r <= k.GetProperty("rerolls").GetInt32(); r++)
            c.Roll();
        if (k.GetProperty("keep").GetBoolean())
        {
            c.SetName("ORACLE");
            c.Keep();
            c.Save();
        }
        return (c, rng);
    }

    private static string Diff(string what, byte[] got, byte[] want, params (int From, int To)[] masks)
    {
        if (got.Length != want.Length)
            return $"{what} length {got.Length} want {want.Length}";
        var d = Enumerable.Range(0, want.Length).Where(i => !masks.Any(m => i >= m.From && i <= m.To) && got[i] != want[i])
            .Select(i => $"{i:X}: {got[i]} want {want[i]}").Take(6).ToList();
        return d.Count == 0 ? "" : $"{what} " + string.Join(", ", d);
    }

    [OracleFact]
    public void Create_matches_the_program()
    {
        var (ds, doc) = Load();
        using var _ = doc;
        var failures = new List<string>();
        int n = 0, kept = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var (c, rng) = Play(ds, k);
            var errs = new List<string>();
            if (rng.Seed != (uint)k.GetProperty("seedAfter").GetInt64())
                errs.Add("seed");
            if (k.GetProperty("keep").GetBoolean())
            {
                kept++;
                errs.Add(Diff("record", c.Record, Convert.FromHexString(k.GetProperty("record").GetString()!),
                    (0xE3, 0xE6), (0x143, 0x146)));
                var eff = k.GetProperty("effects").EnumerateArray().Select(e => e.GetString()!).ToList();
                var got = c.Character.Effects.Select(e => Convert.ToHexString(e, 0, 5).ToLowerInvariant()).ToList();
                if (!eff.SequenceEqual(got))
                    errs.Add($"effects {string.Join(",", got)} want {string.Join(",", eff)}");
                var items = k.GetProperty("items").EnumerateArray().Select(e => Convert.FromHexString(e.GetString()!)).ToList();
                if (items.Count != c.Character.Items.Count)
                    errs.Add($"items {c.Character.Items.Count} want {items.Count}");
                else
                    for (int j = 0; j < items.Count; j++)
                        errs.Add(Diff($"item{j}", c.Character.Items[j], items[j], (0x2A, 0x2D)));
            }
            errs.RemoveAll(string.IsNullOrEmpty);
            if (errs.Count > 0)
                failures.Add($"seed {k.GetProperty("seed")} picks [{string.Join(",", k.GetProperty("picks").EnumerateArray())}]: {string.Join("; ", errs)}");
        }
        Assert.True(n > 300 && kept > 300, $"{n} cases, {kept} kept");
        Assert.True(failures.Count == 0, $"{failures.Count}/{n} differ:\n" + string.Join("\n", failures.Take(12)));
    }
}

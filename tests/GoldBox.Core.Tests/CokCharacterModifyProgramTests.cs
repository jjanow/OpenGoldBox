using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's Modify (<c>tpov_00a4:28fa</c>) as <see cref="CokCharacterModify"/> ports it, against the program run under
/// emulation (<c>tools/scripts/cok_chargen_oracle.py … modify</c>, private fixture <c>cok/program-v1.2/modify.json</c>):
/// records Create made (some with the experience changed so Modify refuses), random key runs over the abilities, HP and
/// name, ending in Keep, Exit or Escape. The record after matches (heap pointers 0xE3..0xE6, 0x143..0x146 masked).
/// </summary>
public class CokCharacterModifyProgramTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cok", "program-v1.2", "modify.json");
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
                Skip = "needs the private fixture cok/program-v1.2/modify.json";
        }
    }

    [OracleFact]
    public void Modify_matches_the_program()
    {
        var doc = JsonDocument.Parse(File.ReadAllBytes(File_!));
        using var _ = doc;
        var root = doc.RootElement;
        var ds = new byte[0x10000];
        Convert.FromHexString(root.GetProperty("ds").GetString()!).CopyTo(ds, root.GetProperty("ds_base").GetInt32());
        Convert.FromHexString(root.GetProperty("dice").GetString()!).CopyTo(ds, root.GetProperty("dice_base").GetInt32());
        var recalc = new CokRecalc(ds) { ThiefResidue = 7, FaithfulSpecialBonus = true, FaithfulThiefRaceRows = true, ThiefDexAsProgram = true };
        var training = new CokTraining(ds, recalc) { Faithful = true };
        var failures = new List<string>();
        int n = 0, refused = 0, kept = 0;
        foreach (var k in root.GetProperty("cases").EnumerateArray())
        {
            n++;
            var c = new EclCharacter(Convert.FromHexString(k.GetProperty("before").GetString()!), CokCharacterCreation.RecordSize, CreatureLayout.Cok);
            foreach (var e in k.GetProperty("effects").EnumerateArray())
            {
                var node = new byte[EclCharacter.EffectRecordSize];
                Convert.FromHexString(e.GetString()!).CopyTo(node, 0);
                c.Effects.Add(node);
            }
            foreach (var it in k.GetProperty("items").EnumerateArray())
                c.Items.Add(Convert.FromHexString(it.GetString()!));
            var keys = k.GetProperty("keys").EnumerateArray().Select(x => x.GetInt32()).ToList();
            if (!CokCharacterModify.Allowed(c.Record))
                refused++;
            else
            {
                var m = new CokCharacterModify(c, ds, recalc, training) { FaithfulConClasses = true };
                int i = 0;
                while (!m.Done)
                {
                    int key = i < keys.Count ? keys[i++] : (m.Field == CokCharacterModify.NameField ? 0x1B : 0);
                    if (m.Field == CokCharacterModify.NameField)
                    {
                        var (nk, ext) = key >= 0x100 ? (key & 0xFF, true) : m.NameKey(key);
                        m.Key(nk, ext);
                    }
                    else
                        m.Key(key & 0xFF, key >= 0x100);
                }
                if (m.Kept)
                    kept++;
            }
            var want = Convert.FromHexString(k.GetProperty("record").GetString()!);
            var d = Enumerable.Range(0, want.Length).Where(i => i is not (>= 0xE3 and <= 0xE6) and not (>= 0x143 and <= 0x146)
                && c.Record[i] != want[i]).Select(i => $"{i:X}: {c.Record[i]} want {want[i]}").Take(6).ToList();
            if (d.Count > 0)
                failures.Add($"seed {k.GetProperty("seed")} keys [{string.Join(",", keys)}]: {string.Join(", ", d)}");
        }
        Assert.True(n > 300 && refused > 10 && kept > 150, $"{n} cases, {refused} refused, {kept} kept");
        Assert.True(failures.Count == 0, $"{failures.Count}/{n} differ:\n" + string.Join("\n", failures.Take(12)));
    }
}

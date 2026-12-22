using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK v1.2's record routines that write a record or walk its effect list, run by the program
/// (<c>tools/scripts/cok_record_writes_oracle.py</c> → private fixture <c>cok/program-v1.2/record_writes.json</c>, 600
/// made-up records) against the shared ports the CoK fight and script VM call: <see cref="FightSpells.RemoveSpell(EclCharacter, int, bool)"/>
/// (<c>tpov_00e6:161b</c>, 58 slots), <see cref="EffectHandlers.FindEffect"/> / <see cref="EclCharacter.HasEffect"/>
/// (<c>:2447</c>), <see cref="FightRules.InflictDamage"/> (<c>:24d7</c>) and <see cref="FightRules.EndActions"/>
/// (<c>:2964</c>), and ECL DAMAGE's notice <c>tpov_004e:20a6</c> against <see cref="EclPartyRules.Apply"/> and its
/// <see cref="EclPartyRules.Damaged"/> report.
/// </summary>
public class CokRecordWritesProgramTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cok", "program-v1.2", "record_writes.json");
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
                Skip = "needs the private fixture cok/program-v1.2/record_writes.json";
        }
    }

    private static EclCharacter Cok(byte[] r) => new(r, r.Length, CreatureLayout.Cok);

    [OracleFact]
    public void Record_writes_match_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllBytes(File_!));
        var fails = new List<string>();
        int n = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            var rec = Convert.FromHexString(k.GetProperty("record").GetString()!);
            var node = Convert.FromHexString(k.GetProperty("node").GetString()!);
            int spell = k.GetProperty("spell").GetInt32();
            var ids = k.GetProperty("ids").EnumerateArray().Select(v => (byte)v.GetInt32()).ToList();
            byte id = (byte)k.GetProperty("id").GetInt32();
            int damage = k.GetProperty("damage").GetInt32();
            int mode = k.GetProperty("mode").GetInt32();
            var teams = k.GetProperty("teams").EnumerateArray().Select(v => (byte)v.GetInt32()).ToArray();
            void Check(string name, string got, string want)
            {
                if (got != want)
                    fails.Add($"case {n} {name}: {got} want {want}");
            }

            // :161b, the program's own rule: the slot cleared (no pending bit kept)
            var c = Cok((byte[])rec.Clone());
            FightSpells.RemoveSpell(c, spell, false);
            Check("remove", Convert.ToHexString(c.Record, 0x1E, 58).ToLowerInvariant(), k.GetProperty("removeSlots").GetString()!);

            // :2447: the first node with byte 0 = id
            c = Cok((byte[])rec.Clone());
            foreach (var i in ids)
                c.Effects.Add([i, 0, 0, 0, 0, 0, 0, 0, 0]);
            var found = EffectHandlers.FindEffect(c, id);
            Check("found", (found is null ? 0 : 1).ToString(), k.GetProperty("found").GetInt32().ToString());
            Check("foundIndex", (found is null ? -1 : c.Effects.IndexOf(found)).ToString(),
                k.GetProperty("foundIndex").GetInt32().ToString());
            Check("has", (c.HasEffect(id) ? 1 : 0).ToString(), k.GetProperty("found").GetInt32().ToString());

            // :24d7: in game mode 5 (a fight) the combat record and the team counts, else the record alone
            c = Cok((byte[])rec.Clone());
            var f = new FightState();
            node.CopyTo(f.Record(c).Bytes, 0);
            f.TeamCount[0] = teams[0];
            f.TeamCount[1] = teams[1];
            FightRules.InflictDamage(c, damage, mode == 5 ? f : null);
            var hit = k.GetProperty("hit");
            Check("hit status", c[CreatureField.Status].ToString(), hit.GetProperty("status").GetInt32().ToString());
            Check("hit inPlay", c[CreatureField.InPlay].ToString(), hit.GetProperty("inPlay").GetInt32().ToString());
            Check("hit hp", c.Hp.ToString(), hit.GetProperty("hp").GetInt32().ToString());
            Check("hit node", Convert.ToHexString(f.Record(c).Bytes).ToLowerInvariant(), hit.GetProperty("node").GetString()!);
            Check("hit teams", $"{f.TeamCount[0]},{f.TeamCount[1]}",
                string.Join(",", hit.GetProperty("teams").EnumerateArray().Select(v => v.GetInt32())));
            for (int b = 0; b < rec.Length; b++)
                if (b is not (0x188 or 0x189 or 0x197) && c.Record[b] != rec[b])
                    fails.Add($"case {n} hit wrote record byte {b:X}");

            // :2964
            var r = new CombatRecord();
            node.CopyTo(r.Bytes, 0);
            FightRules.EndActions(r);
            var end = k.GetProperty("end");
            Check("end node", Convert.ToHexString(r.Bytes).ToLowerInvariant(), end.GetProperty("node").GetString()!);
            Check("end al", "1", end.GetProperty("al").GetInt32().ToString());

            // tpov_004e:20a6, ECL DAMAGE's notice: no line for status 6; "dies" when HP + 10 is below the damage word,
            // else "is hit FOR" the whole word; then the hit on its low byte
            var t = k.GetProperty("notice");
            var nrec = (byte[])rec.Clone();
            string name = t.GetProperty("name").GetString()!;
            nrec[0] = (byte)name.Length;
            System.Text.Encoding.ASCII.GetBytes(name).CopyTo(nrec, 1);
            c = Cok(nrec);
            int word = t.GetProperty("damage").GetInt32();
            var rules = new EclPartyRules(new EclMemory(), _ => 0) { DamageLineAsProgram = true };
            EclDamageReport? report = null;
            rules.Damaged += x => report = x;
            rules.Apply(c, word);
            string? text = t.GetProperty("text").GetString();
            string? said = report is null ? null
                : "  " + report.Value.Target.Name + (report.Value.Dies ? " dies. " : " is hit FOR " + report.Value.Damage + " points of Damage.");
            Check("notice text", said ?? "(none)", text ?? "(none)");
            Check("notice status", c[CreatureField.Status].ToString(), t.GetProperty("status").GetInt32().ToString());
            Check("notice inPlay", c[CreatureField.InPlay].ToString(), t.GetProperty("inPlay").GetInt32().ToString());
            Check("notice hp", c.Hp.ToString(), t.GetProperty("hp").GetInt32().ToString());
            n++;
        }
        Assert.True(n >= 600, $"{n} cases");
        Assert.True(fails.Count == 0, $"{fails.Count} differ:\n" + string.Join("\n", fails.Take(30)));
    }
}

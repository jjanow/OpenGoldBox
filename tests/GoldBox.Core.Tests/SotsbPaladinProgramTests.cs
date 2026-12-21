using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// SotSB's View Heal <c>tpov_0100:3dc0</c> and Cure <c>tpov_0100:3eea</c> (<see cref="SotsbPaladin"/>) against the
/// program (<c>tools/scripts/sotsb_paladin_oracle.py</c>, private fixture <c>sotsb/program-v1.30/paladin.json</c>):
/// the pick answered on both sides, the heal <c>tpov_0145:21bf</c> run (<see cref="EffectHandlers.SotsbRestoreHitPoints"/>),
/// the effect searches answered from each member's set. Compared: the removals (id, member, the lock), the effects
/// added (flag, param, minutes, id, member), the "is not diseased" line and the question, the row-24 line's text, and
/// both records after (hit points, cures left).
/// </summary>
public class SotsbPaladinProgramTests
{
    private const int Rec = 0x1B7;

    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "sotsb", "program-v1.30", "paladin.json");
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
                Skip = "needs the private fixture sotsb/program-v1.30/paladin.json";
        }
    }

    [OracleFact]
    public void Heal_and_cure_match_tpov_0100_3dc0_and_3eea()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var fails = new List<string>();
        int n = 0, healed = 0, unaffected = 0, cured = 0, healthy = 0, declined = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var all = k.GetProperty("records").EnumerateArray()
                .Select(r => new EclCharacter(Convert.FromHexString(r.GetString()!), Rec, CreatureLayout.Sotsb)).ToList();
            var sets = k.GetProperty("effects").EnumerateArray().ToList();
            for (int i = 0; i < all.Count; i++)
                foreach (var id in sets[i].EnumerateArray())
                    all[i].Effects.Add([(byte)id.GetInt32(), 0, 0, 0, 0, 0, 0, 0, 0]);
            var paladin = all[k.GetProperty("paladin").GetInt32()];
            EclCharacter? target = k.GetProperty("target").ValueKind == JsonValueKind.Null ? null : all[k.GetProperty("target").GetInt32()];
            bool answer = k.GetProperty("answer").GetInt32() != 0;
            var log = new List<string>();
            var fx = new EffectHandlers(_ => 0) { Sotsb = true, HealWrapsAsProgram = true };
            void Add(EclCharacter c, byte id, ushort minutes, byte param, bool onRemove)
            {
                log.Add($"add {(onRemove ? 1 : 0)} {param} {minutes} {id} {all.IndexOf(c)}");
                EffectHandlers.AddEffect(c, id, minutes, param, onRemove);
            }
            SotsbAbilityResult r;
            if (k.GetProperty("entry").GetString() == "heal")
            {
                r = SotsbPaladin.Heal(paladin, target, (who, amount) => fx.SotsbRestoreHitPoints(who, amount, false), Add);
                if (target is not null)
                    log.Insert(0, $"line {target.Name}{(r == SotsbAbilityResult.Healed ? " feels better" : " is unaffected")}");
            }
            else
            {
                r = SotsbPaladin.Cure(paladin, target,
                    who =>
                    {
                        log.Add($"member 0 0 is not diseased {all.IndexOf(who)}");
                        log.Add("ask cure anyway: ");
                        return answer;
                    },
                    (who, id) =>
                    {
                        log.Add($"remove {id} {all.IndexOf(who)} 1");
                        who.Effects.RemoveAll(e => e[0] == id);
                    }, Add);
                if (r == SotsbAbilityResult.Cured)
                    log.Add($"line {target!.Name} is cured");
                else if (r == SotsbAbilityResult.CuredHealthy)
                    log.Add($"line {paladin.Name} cures the healthy");
            }
            var want = k.GetProperty("log").EnumerateArray()
                .Where(e => e[0].GetString() is "remove" or "add" or "line" or "member" or "ask")
                .Select(e => string.Join(" ", e.EnumerateArray().Select(v => v.ValueKind == JsonValueKind.String ? v.GetString() : v.GetInt32().ToString())))
                .ToList();
            if (!want.SequenceEqual(log))
                fails.Add($"case {n}: [{string.Join(", ", log)}] != [{string.Join(", ", want)}]");
            var after = k.GetProperty("after").EnumerateArray().Select(v => Convert.FromHexString(v.GetString()!)).ToList();
            for (int i = 0; i < all.Count; i++)
                foreach (int off in new[] { 0x1B5, 0x6D, 0x70 })
                    if (all[i].Record[off] != after[i][off])
                        fails.Add($"case {n}: member {i} +0x{off:X} {all[i].Record[off]} != {after[i][off]}");
            healed += r == SotsbAbilityResult.Healed ? 1 : 0;
            unaffected += r == SotsbAbilityResult.Unaffected ? 1 : 0;
            cured += r == SotsbAbilityResult.Cured ? 1 : 0;
            healthy += r == SotsbAbilityResult.CuredHealthy ? 1 : 0;
            declined += r == SotsbAbilityResult.Declined ? 1 : 0;
        }
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(25)));
        Assert.True(n >= 800 && healed > 50 && unaffected > 20 && cured > 50 && healthy > 50 && declined > 50,
            $"{n} cases: {healed} healed, {unaffected} unaffected, {cured} cured, {healthy} healthy cured, {declined} declined");
    }
}

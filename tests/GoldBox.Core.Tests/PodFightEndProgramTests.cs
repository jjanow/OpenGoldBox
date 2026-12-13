using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's fight clean-up <c>tpov_005f:0000</c> (<see cref="Fight.EndPod"/>, docs/re/pod-combat.md section 5) against the
/// program run under emulation (<c>tools/scripts/pod_cleanup_oracle.py</c>, private fixture
/// <c>pod/program-v1.10/cleanup.json</c>): the statuses (effect 0x0B, the other side's count) and the dropped-effects
/// removal (PoD tpov_00e2:15a0) per creature in order; PoD's dropped-effect list DS:0C6E.
/// </summary>
public class PodFightEndProgramTests
{
    private const int Rec = 0x1FE;
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "cleanup.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class EndFactAttribute : FactAttribute
    {
        public EndFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture pod/program-v1.10/cleanup.json";
        }
    }

    [EndFact]
    public void The_clean_up_matches_PoD_tpov_005f_0000()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var fails = new List<string>();
        int n = 0, fled = 0, kept = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var memory = new EclMemory(profile: EclProfiles.Pod110) { Party = new EclParty { CurrentIndex = 0 } };
            var all = new List<EclCharacter>();
            foreach (var r in k.GetProperty("records").EnumerateArray())
            {
                var b = new byte[Rec];
                b[0x1ED] = (byte)r.GetProperty("status").GetInt32();
                var c = new EclCharacter(b, Rec, CreatureLayout.Pod) { Name = $"C{all.Count}" };
                foreach (var e in r.GetProperty("effects").EnumerateArray())
                    c.Effects.Add([(byte)e.GetInt32(), 0, 0, 0, 0, 0, 0, 0, 0]);
                all.Add(c);
                memory.Party.Members.Add(c);
            }
            var log = new List<string>();
            var fight = new Fight(memory, new EncounterState(), new BaseItemTable(new byte[16 * 128]), _ => 0,
                new FightKit.AllQuickController(new MonsterAi(new byte[40])), new GridGeometry())
            { Sotsb = true, Pod = true, Program = FightProgram.Cotab, PodDropSeam = c => log.Add($"drop {all.IndexOf(c)}") };
            fight.State.TeamCount[1] = (byte)k.GetProperty("enemies").GetInt32();
            fight.EndPod();
            var want = k.GetProperty("log").EnumerateArray().Where(e => e[0].GetString() == "drop")
                .Select(e => $"drop {e[1].GetInt32()}").ToList();
            if (!want.SequenceEqual(log))
                fails.Add($"case {n}: [{string.Join(", ", log)}] != [{string.Join(", ", want)}]");
            var status = k.GetProperty("status_after").EnumerateArray().Select(v => v.GetInt32()).ToList();
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].Record[0x1ED] != status[i])
                    fails.Add($"case {n}: creature {i} status {all[i].Record[0x1ED]} != {status[i]}");
                bool fear = all[i].HasEffect(Fight.PodFledEffect) && k.GetProperty("records")[i].GetProperty("status").GetInt32() == 0;
                fled += fear && status[i] == 3 ? 1 : 0;
                kept += fear && status[i] == 0 ? 1 : 0;
            }
        }
        Assert.True(fails.Count == 0, $"{fails.Count} differences in {n} cases:\n" + string.Join("\n", fails.Take(20)));
        Assert.True(n >= 600 && fled > 50 && kept > 30, $"{n} cases, {fled} fled, {kept} kept");
    }

    [Fact]
    public void PoD_drops_its_own_effect_list_tpov_00e2_15a0()
    {
        var fx = new EffectHandlers(_ => 0) { PodRolls = true };
        var c = new EclCharacter(new byte[Rec], Rec, CreatureLayout.Pod);
        foreach (byte id in new byte[] { 0x06, 0x33, 0x4D, 0x5B, 0x76, 0x4D })
            c.Effects.Add([id, 0, 0, 0, 0, 0, 0, 0, 0]);
        c[CreatureField.Npc] = Fight.CotabDropSideNpc;
        c[FightRules.Hostile] = 1;
        fx.RemoveEffectsHp0(c);
        // 6, 0x76 and the first 0x4D leave; 0x33 and 0x5B (SotSB's) stay; the second 0x4D sends it to the party side
        Assert.Equal(new byte[] { 0x33, 0x5B, 0x4D }, c.Effects.Select(e => e[0]).ToArray());
        Assert.Equal(0, c[FightRules.Hostile]);
    }
}

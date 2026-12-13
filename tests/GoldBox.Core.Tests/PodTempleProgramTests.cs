using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's temple (unit <c>tpov_004c</c>, docs/re/pod-town.md section 7, <see cref="PodTemple"/>) against the program under
/// unicorn (tools/scripts/pod_temple_oracle.py; private fixture tests/fixtures-private/pod/program-v1.10/pod_temple.json,
/// 800 cases): the heal PoD <c>tpov_00e2:212c</c> (200 cases, as the program: the byte wrap kept), each heal-list entry PoD <c>tpov_004c:0053</c>, <c>:00c4</c>, <c>:0199</c>, <c>:03de</c>, <c>:02fd</c>,
/// <c>:04b0</c>, <c>:054e</c>, <c>:05a9</c> and Repair PoD <c>tpov_004c:0921</c>: the calls out, their order and arguments,
/// the record bytes changed and the effects left.
/// </summary>
public class PodTempleProgramTests
{
    private static readonly string? FixturePath = PodFixture.Find("program-v1.10", "pod_temple.json");

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (FixturePath is null)
                Skip = "needs the private fixture tests/fixtures-private/pod/program-v1.10/pod_temple.json";
        }
    }

    /// <summary>The question texts by their DS offset (the poison entry's is copied to the stack first).</summary>
    private static PodTemple.Text TextAt(int off) => off switch
    {
        0x25F2 => PodTemple.Text.NotBlind,
        0x2644 => PodTemple.Text.CannotBeRaised,
        0x266D => PodTemple.Text.Gone,
        0x2696 => PodTemple.Text.NotDead,
        0x26E8 => PodTemple.Text.NotCursed,
        0x2711 => PodTemple.Text.NotStone,
        0x273A => PodTemple.Text.NotDrained,
        _ => PodTemple.Text.NotPoisoned,
    };

    private static readonly HashSet<int> Links = [0x1A7, 0x1A8, 0x1A9, 0x1AA, 0x1E3, 0x1E4, 0x1E5, 0x1E6];

    /// <summary>PoD <c>tpov_004c</c>: every case's calls, record changes and effects equal the program's.</summary>
    [OracleFact]
    public void Pod_temple_entries_match_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(FixturePath!));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            var members = c.GetProperty("members").EnumerateArray().Select(m =>
            {
                var rec = Convert.FromHexString(m.GetProperty("record").GetString()!);
                var ch = new EclCharacter((byte[])rec.Clone(), rec.Length, CreatureLayout.Pod);
                foreach (var it in m.GetProperty("items").EnumerateArray())
                    ch.Items.Add(Convert.FromHexString(it.GetString()!));
                foreach (var e in m.GetProperty("effects").EnumerateArray())
                    ch.Effects.Add([(byte)e.GetInt32()]);
                return (rec, ch);
            }).ToList();
            var party = members.Select(m => m.ch).ToList();
            var rolls = new Queue<int>(c.GetProperty("rolls").EnumerateArray().Select(r => r.GetInt32()));
            bool answer = c.GetProperty("answer").GetBoolean();
            var calls = new List<string>();
            int M(EclCharacter x) => party.IndexOf(x);
            var t = new PodTemple
            {
                RemoveEffect = (x, id, flag) =>
                {
                    calls.Add($"remove,{M(x)},{id},{(flag ? 1 : 0)}");
                    int i = x.Effects.FindIndex(e => e[0] == id);
                    if (i >= 0)
                        x.Effects.RemoveAt(i);
                },
                Recalc = (x, k) => calls.Add($"recalc,{M(x)},{k}"),
                HealHp = (x, a) => calls.Add($"heal,{M(x)},{a},0"),
                Dice = (s, k) =>
                {
                    int r = rolls.Count > 0 ? rolls.Dequeue() : k;
                    calls.Add($"dice,{s},{k},{r}");
                    return r;
                },
                Say = (x, _) => calls.Add($"say,{M(x)}"),
                Ask = (x, text) =>
                {
                    calls.Add($"ask,{text}");
                    return answer;
                },
                RemoveCurseRoutine = x => calls.Add($"curse,{M(x)}"),
                CastSpell = (x, id) =>
                {
                    calls.Add($"spell,{M(x)},{id}");
                    if (id == PodCampFix.Restoration)
                        Array.Copy(x.Record, 0x15F, x.Record, 0x151, 7);
                },
            };
            if (c.GetProperty("kind").GetString() == "heal")
            {
                bool healed = PodTemple.HealRoutine(party[0], c.GetProperty("flag").GetInt32(), c.GetProperty("amount").GetInt32(),
                    c.GetProperty("screen").GetInt32(), asProgram: true);
                Assert.Equal(c.GetProperty("ret").GetInt32(), healed ? 1 : 0);
            }
            else if (c.GetProperty("kind").GetString() == "repair")
                t.Repair(party);
            else
                t.Run((PodTemple.Cure)c.GetProperty("row").GetInt32(), party[0]);

            var want = c.GetProperty("calls").EnumerateArray().Select(x =>
                x[0].GetString() == "ask"
                    ? $"ask,{TextAt(x[1].GetInt32())}"
                    : string.Join(",", x.EnumerateArray().Select(v => v.ToString()))).ToList();
            Assert.True(want.SequenceEqual(calls), $"case {n}: calls\n want {string.Join(" | ", want)}\n got  {string.Join(" | ", calls)}");
            var changed = c.GetProperty("changed").EnumerateArray().ToList();
            var effectsAfter = c.GetProperty("effects_after").EnumerateArray().ToList();
            for (int m = 0; m < members.Count; m++)
            {
                var (old, ch) = members[m];
                var got = Enumerable.Range(0, old.Length)
                    .Where(k => ch.Record[k] != old[k] && !Links.Contains(k)).Select(k => $"{k}:{ch.Record[k]}");
                var exp = changed[m].EnumerateArray().Select(p => $"{p[0].GetInt32()}:{p[1].GetInt32()}");
                Assert.Equal(string.Join(" ", exp), string.Join(" ", got));
                Assert.Equal(effectsAfter[m].EnumerateArray().Select(e => e.GetInt32()).Order(),
                    ch.Effects.Select(e => (int)e[0]).Order());
            }
            n++;
        }
        Assert.Equal(800, n);
    }
}

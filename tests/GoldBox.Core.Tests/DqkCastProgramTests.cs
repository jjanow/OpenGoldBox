using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dqk;
using GoldBox.Data.Games;

namespace GoldBox.Core.Tests;

/// <summary>
/// The Dark Queen's cast outside a fight and the computer's choice of spell against the program's own routines: the private fixture
/// <c>dqk/program-v1.1/cast.json</c> of <c>tools/scripts/dqk_cast_oracle.py</c>.
/// </summary>
public sealed class DqkCastProgramTests
{
    private static string? Fixture()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
            if (Path.Combine(d.FullName, "tests", "fixtures-private", "dqk", "program-v1.1", "cast.json") is var p && File.Exists(p))
                return p;
        return null;
    }

    private sealed class ProgramFactAttribute : FactAttribute
    {
        public ProgramFactAttribute() => Skip = Fixture() is null ? "needs the private fixture tests/fixtures-private/dqk/program-v1.1/cast.json"
            : DqkData.Dir is null ? "needs GOLDBOX_DQK_DIR" : null;
    }

    private static readonly Lazy<JsonDocument> Doc = new(() => JsonDocument.Parse(File.ReadAllBytes(Fixture()!)));
    private static readonly Lazy<FightKit> Kit = new(() => DqkFight.Kit(new DqkGameDirectory(DqkData.Dir!))!);

    private static List<JsonElement> Cases(string kind) =>
        [.. Doc.Value.RootElement.GetProperty("cases").EnumerateArray().Where(k => k.GetProperty("kind").GetString() == kind)];

    private static List<EclCharacter> Creatures(JsonElement k) => [.. k.GetProperty("creatures").EnumerateArray().Select(c =>
    {
        var x = new EclCharacter(Convert.FromHexString(c.GetProperty("record").GetString()!), DqkRecord.Size, CreatureLayout.Dqk);
        foreach (var e in c.GetProperty("effects").EnumerateArray())
        {
            var node = new byte[EclCharacter.EffectRecordSize];
            Convert.FromHexString(e.GetString()!).CopyTo(node, 0);
            x.Effects.Add(node);
        }
        return x;
    })];

    private static List<string> Log(JsonElement k) => [.. k.GetProperty("result").GetProperty("log").EnumerateArray().Select(l => l.GetString()!)];

    /// <summary>0x5B73B and 0x5B63E with the member pick, the yes/no and the routine answered on both sides.</summary>
    [ProgramFact]
    public void Casting_outside_a_fight_matches_the_program()
    {
        var fails = new List<string>();
        var cases = Cases("cast");
        foreach (var k in cases)
        {
            var all = Creatures(k);
            int spell = k.GetProperty("spell").GetInt32(), at = k.GetProperty("current").GetInt32();
            var log = new List<string>();
            var party = new EclParty { CurrentIndex = at };
            party.Members.AddRange(all);
            var fx = new EffectHandlers(_ => 0)
            {
                Cotab = true, Sotsb = true, PodRolls = true, Dqk = true, Session = new EclMemory(profile: EclProfiles.Dqk11) { Party = party },
                HandlersObservedOnly = true,
            };
            fx.UsePodEngine();
            fx.HandlerObserver = (id, c, _, removed) => log.Add($"handler {id} {all.IndexOf(c)} {(removed ? 1 : 0)}");
            var spells = new FightSpells(Kit.Value.Spells, fx, _ => 0) { Pod = true, Dqk = true, Cotab = true };
            var cast = new CampCast(spells, party);
            spells.UsingItem = k.GetProperty("item").GetInt32() != 0;
            int was = k.GetProperty("remembered").GetInt32();
            cast.Remembered = was < 0 ? null : all[was];
            var picks = new Queue<int>(k.GetProperty("picks").EnumerateArray().Select(p => p.GetInt32()));
            var answers = new Queue<int>(k.GetProperty("answers").EnumerateArray().Select(p => p.GetInt32()));
            bool done = false;
            cast.Run(spell, k.GetProperty("announce").GetInt32() != 0, new CampCast.Hooks
            {
                CombatOnly = (_, item) =>
                {
                    log.Add(item ? "ask Use it?" : "ask Lose it?");
                    return answers.Dequeue() != 0;
                },
                Announce = (_, s) => log.Add($"announce {s}"),
                PickMember = from =>
                {
                    int who = picks.Dequeue();
                    log.Add($"pick {(from is null ? -1 : all.IndexOf(from))} {who}");
                    return who < 0 ? null : all[who];
                },
                Routine = s => log.Add($"routine {s} on {string.Join(' ', spells.Targets.Select(t => all.IndexOf(t!)))}"),
            }, ref done);
            var r = k.GetProperty("result");
            var diffs = new List<string>();
            if (!log.SequenceEqual(Log(k)))
                diffs.Add($"{string.Join(", ", log)} | {string.Join(", ", Log(k))}");
            if ((done ? 1 : 0) != r.GetProperty("done").GetInt32())
                diffs.Add($"done {done}");
            if ((cast.Remembered is { } m ? all.IndexOf(m) : -1) != r.GetProperty("remembered").GetInt32())
                diffs.Add($"remembered {cast.Remembered?.Name}");
            for (int i = 0; i < all.Count; i++)
            {
                var want = Convert.FromHexString(k.GetProperty("creatures")[i].GetProperty("record").GetString()!);
                foreach (var ch in r.GetProperty("creatures")[i].GetProperty("changed").EnumerateArray())
                    want[ch[0].GetInt32()] = ch[1].GetByte();
                if (Enumerable.Range(0x44, DqkRecord.Size - 0x44).FirstOrDefault(j => want[j] != all[i].Record[j]) is > 0 and var bad)
                    diffs.Add($"creature {i} 0x{bad:X}: {all[i].Record[bad]:X2} | {want[bad]:X2}");
                string ours = string.Join(' ', all[i].Effects.Select(e => Convert.ToHexStringLower(e, 0, 5)));
                string theirs = string.Join(' ', r.GetProperty("creatures")[i].GetProperty("effects").EnumerateArray().Select(e => e.GetString()));
                if (ours != theirs)
                    diffs.Add($"creature {i} effects {ours} | {theirs}");
            }
            if (diffs.Count > 0)
                fails.Add($"spell {spell}, item {spells.UsingItem}: " + string.Join("; ", diffs));
        }
        Assert.True(fails.Count == 0, $"{fails.Count} of {cases.Count} differ\n" + string.Join('\n', fails.Take(12)));
        Assert.Equal(3 * 136, cases.Count);
        foreach (string what in (string[])["ask Lose it?", "ask Use it?", "pick", "announce", "routine"])
            Assert.True(cases.Count(k => Log(k).Any(l => l.StartsWith(what, StringComparison.Ordinal))) > 10, what);
    }

    private sealed class Worths(Fight fight, Dictionary<byte, sbyte> worth, List<string> log) : PodAiCalls(fight)
    {
        public override sbyte AreaWorth(EclCharacter c, byte spell)
        {
            log.Add($"worth {spell}");
            return worth.GetValueOrDefault(spell);
        }
    }

    /// <summary>0x2F92E with 0x2F817 and 0x2F7C0: the memorised spells a fight takes by priority, the first with a worth above 0.</summary>
    [ProgramFact]
    public void The_computers_choice_of_spell_matches_the_program()
    {
        var fails = new List<string>();
        var cases = Cases("choice");
        int chosen = 0;
        foreach (var k in cases)
        {
            var c = Creatures(k)[0];
            var log = new List<string>();
            var fight = new Fight(new EclMemory(profile: EclProfiles.Dqk11), new EncounterState(), new BaseItemTable(new byte[16 * 256]), _ => 0,
                new EndActionsController(), new CombatMap(Kit.Value.Tables) { Sotsb = true, Pod = true }, null)
                { Program = FightProgram.Cotab, Sotsb = true, Pod = true };
            var worth = k.GetProperty("worth").EnumerateObject().ToDictionary(p => byte.Parse(p.Name), p => p.Value.GetSByte());
            byte have = new PodAi(fight, new Worths(fight, worth, log), new byte[64], Kit.Value.Spells).ChooseSpell(c);
            int want = k.GetProperty("result").GetProperty("spell").GetInt32();
            if (want != 0)
                chosen++;
            if (have != want || !log.SequenceEqual(Log(k)))
                fails.Add($"{have} | {want}: {string.Join(' ', log)} | {string.Join(' ', Log(k))}");
        }
        Assert.True(fails.Count == 0, $"{fails.Count} of {cases.Count} differ\n" + string.Join('\n', fails.Take(8)));
        Assert.True(cases.Count == 150 && chosen is > 40 and < 150, $"{chosen} chosen");
    }
}

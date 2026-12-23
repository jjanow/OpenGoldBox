using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using F = GoldBox.Core.Ecl.CreatureField;

namespace GoldBox.Core.Tests;

/// <summary>
/// Death Knights' hall routines (Train <c>tpov_0061:43b6</c>, the orders <c>:4ea4</c> / <c>:4da1</c>, the hit points
/// <c>tpov_0092:3193</c>, Create <c>:05c7</c>, Modify <c>:25d4</c>) against the program run under emulation
/// (<c>tools/scripts/dkk_party_oracle.py</c>).
/// </summary>
public class DkkPartyProgramTests
{
    private static void Check(List<string> failures, int n, int least)
    {
        Assert.True(n >= least, $"{n} cases");
        Assert.True(failures.Count == 0, $"{failures.Count} of {n} differ:\n" + string.Join("\n", failures.Take(20)));
    }

    /// <summary>A druid level has no experience row (the program reads an unset byte; no record of the game has one): every
    /// rule that asks for the row skips the class and nothing throws.</summary>
    [DkkProgramFact("train.json")]
    public void A_druid_level_has_no_experience_row_and_breaks_nothing()
    {
        using var fx = new DkkProgramFixture("train.json");
        var t = new CokTraining(fx.Ds, DkkProgramFixture.Recalc(fx.Ds));
        int n = 0;
        foreach (var k in fx.Cases.Take(50))
        {
            n++;
            var c = DkkProgramFixture.Character(k);
            for (int i = 0; i < 8; i++)
                c[F.Levels + i] = (byte)(i == 1 ? 5 : 0);
            Assert.Null(CokTraining.ExperienceRow(c.Record, 1));
            Assert.Null(t.NextNeed(c.Record, 1, 5));
            Assert.False(t.CanTrain(c.Record));
            Assert.Equal(0, CokPartyTools.Trainable(c, t));
            Assert.False(t.Begin(c, 0xFF, false).Trains);
        }
        Assert.Equal(50, n);
    }

    [DkkProgramFact("train.json")]
    public void Train_orders_and_hit_points_match_the_program()
    {
        using var fx = new DkkProgramFixture("train.json");
        var recalc = DkkProgramFixture.Recalc(fx.Ds);
        var t = new CokTraining(fx.Ds, recalc) { Faithful = true, CutBeforeQuestion = true }; // the program's order; ours cuts on Yes
        var failures = new List<string>();
        int n = 0;
        foreach (var k in fx.Cases)
        {
            n++;
            var c = DkkProgramFixture.Character(k);
            string mode = k.GetProperty("mode").GetString()!, extra = "";
            var log = k.GetProperty("log").EnumerateArray().ToList();
            bool Logged(string what) => log.Any(x => x[0].GetString() == what);
            var rolls = k.TryGetProperty("rolls", out var ro) ? new Queue<int>(ro.EnumerateArray().Select(x => x.GetInt32())) : new();
            int Roll(int sides, int count) => rolls.Dequeue();
            switch (mode)
            {
                case "train":
                {
                    bool creating = k.GetProperty("creating").GetInt32() != 0;
                    var plan = t.Begin(c, (byte)k.GetProperty("hall").GetInt32(), creating);
                    string want = log.FirstOrDefault(x => x[0].GetString() == "refuse") is { ValueKind: JsonValueKind.Array } line
                        ? line[1].GetString()! : "";
                    string got = plan.Refusal switch
                    {
                        CokTraining.Refusal.Status => "status",
                        CokTraining.Refusal.WrongHall => "hall",
                        CokTraining.Refusal.NotEnoughXp => "xp",
                        _ => "",
                    };
                    if (want != got)
                        extra += $" refusal {got} want {want}";
                    if (plan.NothingToTrain != (k.GetProperty("nothing").GetInt32() != 0))
                        extra += " nothing";
                    if (plan.Trains && (creating || k.GetProperty("answers")[0].GetString() == "Y"))
                    {
                        bool learns = t.LevelUp(c, plan.Trained, creating, Roll);
                        if (learns != Logged("pick"))
                            extra += $" learns {learns}";
                        if (learns)
                            CokTraining.Learn(c, k.GetProperty("picks").EnumerateArray().Last()[0].GetInt32());
                    }
                    break;
                }
                case "knight":
                {
                    var state = t.Knight(c.Record);
                    // the program offers "Change" to every knight of a lower order, whatever its page says (the original
                    // bug we fix by asking Knight first, docs/re/original-bugs.md)
                    bool offers = state != CokTraining.Knighthood.None;
                    if (offers != Logged("menu"))
                        extra += $" {state}";
                    if (offers && k.GetProperty("keys")[0].GetInt32() == 0)
                        t.Advance(c);
                    break;
                }
                case "advance":
                    t.Advance(c);
                    break;
                case "hp":
                {
                    int classes = k.GetProperty("classes").GetInt32();
                    byte mask = (byte)k.GetProperty("mask").GetInt32();
                    if (k.GetProperty("gain").GetInt32() != 0)
                        t.GainHp(c, classes, mask, Roll);
                    else
                        t.LoseHp(c, classes, mask, Roll);
                    break;
                }
                default:
                {
                    int most = t.DkkMostHp(c.Record);
                    if ((most & 0xFFFF) != k.GetProperty("most").GetInt32())
                        extra += $" most {most} want {k.GetProperty("most")}";
                    int least = new CokCharacterModify(c, fx.Ds, recalc, t).MinHp(c.Record);
                    if (least != k.GetProperty("least").GetInt32())
                        extra += $" least {least} want {k.GetProperty("least")}";
                    if (t.AbleToTrain(c.Record) != (k.GetProperty("able").GetInt32() != 0))
                        extra += " able";
                    break;
                }
            }
            string diff = DkkProgramFixture.Diff(k, c.Record) + extra;
            if (diff != "")
                failures.Add($"case {n} ({mode}): {diff}");
        }
        Check(failures, n, 1600);
    }

    private static List<string> Compare(JsonElement k, EclCharacter c)
    {
        var got = new List<string>();
        string diff = DkkProgramFixture.Diff(Convert.FromHexString(k.GetProperty("record").GetString()!), c.Record);
        if (diff != "")
            got.Add(diff);
        var want = DkkProgramFixture.Character(k);
        string Hex(IEnumerable<byte[]> list, int size) => string.Join(" ", list.Select(b => Convert.ToHexString(b, 0, size)));
        if (Hex(want.Effects, 5) != Hex(c.Effects, 5))
            got.Add($"effects {Hex(c.Effects, 5)} want {Hex(want.Effects, 5)}");
        string Items(EclCharacter x) => string.Join(" ", x.Items.Select(it => Convert.ToHexString(it, 0x2E, 17)));
        if (Items(want) != Items(c))
            got.Add($"items {Items(c)} want {Items(want)}");
        return got;
    }

    [DkkProgramFact("create.json")]
    public void Create_builds_the_program_s_character()
    {
        using var fx = new DkkProgramFixture("create.json");
        var templates = Convert.FromHexString(fx.Root.GetProperty("templates").GetString()!).Chunk(17).ToArray();
        var recalc = DkkProgramFixture.Recalc(fx.Ds);
        var t = new CokTraining(fx.Ds, recalc) { Faithful = true };
        var failures = new List<string>();
        int n = 0;
        foreach (var k in fx.Cases)
        {
            n++;
            uint seed = k.GetProperty("seed").GetUInt32();
            int Random(int range)
            {
                seed = seed * 0x08088405 + 1;
                return (int)((seed >> 16) % (uint)range);
            }
            var make = new CokCharacterCreation(fx.Ds, Random, recalc, t)
            {
                ItemTemplate = id => id >= 1 && id <= templates.Length ? templates[id - 1] : null,
            };
            var picks = new Queue<int>(k.GetProperty("picks").EnumerateArray().Select(x => x.GetInt32()));
            make.PickRace(picks.Dequeue() - 1);
            make.PickGender(picks.Dequeue() - 1);
            make.PickClass(make.ClassChoices()[picks.Dequeue() - 1]);
            if (make.AsksDeity)
                make.PickDeity(make.DeityChoices()[picks.Dequeue() - 1]);
            make.PickAlignment(make.AlignmentChoices()[picks.Dequeue() - 1]);
            for (int i = 0; i <= k.GetProperty("rerolls").GetInt32(); i++)
                make.Roll();
            var got = new List<string>();
            if (seed != k.GetProperty("seedAfter").GetUInt32())
                got.Add("seed");
            if (k.GetProperty("keep").GetBoolean())
            {
                make.SetName(DkkProgramFixture.Character(k).Name);
                make.Keep();
                make.Save();
                got.AddRange(Compare(k, make.Character));
            }
            if (got.Count > 0)
                failures.Add($"case {n} (class {make.Record[0x21]}, race {make.Record[0x20]}): {string.Join("; ", got)}");
        }
        Check(failures, n, 400);
    }

    [DkkProgramFact("modify.json")]
    public void Modify_changes_what_the_program_changes()
    {
        using var fx = new DkkProgramFixture("modify.json");
        var recalc = DkkProgramFixture.Recalc(fx.Ds);
        var t = new CokTraining(fx.Ds, recalc) { Faithful = true };
        var failures = new List<string>();
        int n = 0;
        foreach (var k in fx.Cases)
        {
            n++;
            var c = DkkProgramFixture.Character(k, "before");
            int left = k.GetProperty("keys").GetArrayLength();
            if (CokCharacterModify.Allowed(c.Record))
            {
                var m = new CokCharacterModify(c, fx.Ds, recalc, t);
                foreach (var key in k.GetProperty("keys").EnumerateArray().Select(x => x.GetInt32()))
                {
                    left--;
                    if (key >= 0x100)
                        m.Key(key & 0xFF, true);
                    else if (m.Field == CokCharacterModify.NameField)
                    {
                        var (code, extended) = m.NameKey(key);
                        m.Key(code, extended);
                    }
                    else
                        m.Key(key switch { 0 => 'A', 1 => 'S', 2 => 'K', 3 => 'E', _ => 0 }, false);
                    if (m.Done)
                        break;
                }
            }
            var got = Compare(k, c);
            if (left != k.GetProperty("left").GetInt32())
                got.Add($"left {left}");
            if (got.Count > 0)
                failures.Add($"case {n}: {string.Join("; ", got)}");
        }
        Check(failures, n, 400);
    }

    [DkkProgramFact("ability.json")]
    public void An_ability_is_recounted_as_the_program_does()
    {
        using var fx = new DkkProgramFixture("ability.json");
        var levels = CokAbilities.ClassLevels(fx.Ds, KrynnTables.Dkk);
        var failures = new List<string>();
        int n = 0;
        foreach (var k in fx.Cases)
        {
            n++;
            var c = DkkProgramFixture.Character(k);
            var engine = new EffectHandlers(_ => 0) { Cotab = true, Cok = true, Dkk = true };
            CokAbilities.Recalculate(k.GetProperty("ability").GetInt32(), c, levels, engine, asProgram: true);
            string diff = DkkProgramFixture.Diff(k, c.Record);
            string ids = string.Join(" ", c.Effects.Select(e => Convert.ToHexString(e, 0, 5))).ToLowerInvariant();
            string want = string.Join(" ", k.GetProperty("effectsAfter").EnumerateArray().Select(x => x.GetString()));
            if (ids != want)
                diff += $" effects {ids} want {want}";
            if (diff != "")
                failures.Add($"case {n} (ability {k.GetProperty("ability")}): {diff}");
        }
        Check(failures, n, 600);
    }
}

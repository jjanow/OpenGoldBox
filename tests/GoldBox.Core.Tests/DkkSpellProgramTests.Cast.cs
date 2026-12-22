using System.IO.Compression;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dkk;

namespace GoldBox.Core.Tests;

/// <summary>
/// DKoK's cast <c>tpov_00a3:1298</c> whole, with the program's own target picks, and the spell lists <c>:0a4e</c>, against the
/// program under emulation (private fixture <c>dkk/program-v1.10/cast.json.gz</c>, <c>tools/scripts/dkk_cast_oracle.py</c>): every
/// spell id cast in the camp, by the computer in a fight and by the player in a fight (the aim screen's answers scripted).
/// </summary>
public partial class DkkSpellProgramTests
{
    private static readonly string? CastFile = Find("cast.json.gz");

    public sealed class CastFactAttribute : FactAttribute
    {
        public CastFactAttribute()
        {
            if (CastFile is null)
                Skip = "needs the private fixture dkk/program-v1.10/cast.json.gz";
            else if (!DkkData.Present)
                Skip = DkkData.SkipReason;
        }
    }

    private static readonly Lazy<JsonElement> CastRoot = new(() =>
    {
        using var zip = new GZipStream(File.OpenRead(CastFile!), CompressionMode.Decompress);
        return JsonDocument.Parse(zip).RootElement;
    });

    private sealed class Tally
    {
        private readonly SortedDictionary<int, (int Bad, int All, string? First)> _by = [];
        private int _number;

        public void Add(int key, List<string> diff)
        {
            var e = _by.GetValueOrDefault(key);
            _by[key] = (e.Bad + (diff.Count > 0 ? 1 : 0), e.All + 1, e.First ?? (diff.Count > 0 ? $"#{_number}: " + string.Join("; ", diff.Take(6)) : null));
            _number++;
        }

        public void Check(int keys, int cases)
        {
            var wrong = _by.Where(b => b.Value.Bad > 0).Select(b => $"{b.Key}: {b.Value.Bad}/{b.Value.All} {b.Value.First}").ToList();
            Assert.True(wrong.Count == 0, string.Join("\n", wrong));
            Assert.True(_by.Count >= keys && _number >= cases, $"{_by.Count} keys, {_number} cases");
        }
    }

    private static int Int(JsonElement t, string name) => t.GetProperty(name).GetInt32();

    private static List<EclCharacter> Party(JsonElement t)
    {
        var chains = t.GetProperty("chains").EnumerateArray().ToList();
        return t.GetProperty("recs").EnumerateArray().Select((r, i) => Character(r, chains[i])).ToList();
    }

    [CastFact]
    public void Camp_casts_leave_what_the_program_leaves()
    {
        var tally = new Tally();
        foreach (var t in CastRoot.Value.GetProperty("camp").EnumerateArray())
        {
            int spell = Int(t, "spell");
            Assert.False(t.TryGetProperty("error", out var err), $"{spell}: {err}");
            var list = Party(t);
            var (spells, random, _) = Spells(list, t.GetProperty("seed").GetUInt32(), false);
            spells.CotabMenu = (_, _) => Int(t, "menu") == 0 ? 'H' : 'C';
            var party = new EclParty { CurrentIndex = 0 };
            party.Members.AddRange(list);
            var camp = new CampCast(spells, party);
            spells.UsingItem = Int(t, "item") != 0;
            int k = Int(t, "remembered"), member = Int(t, "member");
            camp.Remembered = k < 0 ? null : list[k];
            var log = new List<string>();
            bool done = false;
            camp.Run(spell, Int(t, "announce") != 0, new CampCast.Hooks
            {
                CombatOnly = (_, _) => { log.Add("asked"); return t.GetProperty("yes").GetBoolean(); },
                Announce = (_, _) => log.Add("said"),
                PickMember = c => { log.Add("remembered " + (c is null ? -1 : list.IndexOf(c))); return member < 0 ? null : list[member]; },
            }, ref done);
            var diff = Differences(t, list, random);
            if (done != (Int(t, "done") != 0))
                diff.Add($"done {done}");
            int left = camp.Remembered is { } r ? list.IndexOf(r) : -1;
            if (left != Int(t, "left"))
                diff.Add($"remembered {left} program {Int(t, "left")}");
            string want = string.Join(", ", t.GetProperty("log").EnumerateArray().Select(x => x.GetString()));
            if (string.Join(", ", log) != want)
                diff.Add($"asks '{string.Join(", ", log)}' program '{want}'");
            tally.Add(spell, diff);
        }
        tally.Check(114, 900);
    }

    private static (List<EclCharacter> List, FightSpells Spells, TurboPascalRandom Random, Fight Fight, CombatMap Map) FightOf(JsonElement t)
    {
        var list = Party(t);
        var (spells, random, fight) = Spells(list, t.GetProperty("seed").GetUInt32(), true, t);
        var map = (CombatMap)fight!.Geometry!;
        fight.State.RoundCounter = (byte)Int(t, "round");
        spells.UsingItem = Int(t, "item") != 0;
        spells.CotabMenu = (_, _) => Int(t, "menu") == 0 ? 'H' : 'C';
        foreach (var b in t.GetProperty("bodies").EnumerateArray())
            map.Bodies.Add(new CombatMap.Body(list[b[0].GetInt32()], b[1].GetInt32(), b[2].GetInt32(), (byte)b[3].GetInt32()));
        Kit.Value.WireDkkAim(fight, map, spells);
        return (list, spells, random, fight, map);
    }

    private static List<string> FightDifferences(JsonElement t, List<EclCharacter> list, TurboPascalRandom random, Fight fight, CombatMap map, FightSpells spells)
    {
        var diff = Differences(t, list, random);
        var arena = Convert.FromHexString(t.GetProperty("arena").GetString()!);
        foreach (var g in t.GetProperty("ground").EnumerateArray())
            arena[g[0].GetInt32()] = (byte)g[1].GetInt32();
        for (int i = 0; i < arena.Length; i++)
            if (map.Arena[i % 50, i / 50] != arena[i])
                diff.Add($"ground {i % 50},{i / 50} {map.Arena[i % 50, i / 50]:X2} program {arena[i]:X2}");
        for (int i = 0; i < list.Count; i++)
        {
            var (x, y) = map.SlotPosition(i + 1);
            var want = t.GetProperty("ends")[i];
            var program = ((int)(sbyte)want[0].GetInt32(), (int)(sbyte)want[1].GetInt32(), want[2].GetInt32());
            if ((x, y, map.SlotSize(i + 1)) != program)
                diff.Add($"slot {i} {(x, y, map.SlotSize(i + 1))} program {program}");
        }
        var aim = (t.GetProperty("aim")[0].GetInt32(), t.GetProperty("aim")[1].GetInt32());
        if (((byte)spells.Aim.X, (byte)spells.Aim.Y) != aim)
            diff.Add($"aim {spells.Aim} program {aim}");
        if (t.GetProperty("bodies").GetArrayLength() > 0) // bodies the fight itself made are the map unit's own tests
        {
            string Body(int who, int x, int y, int under) => $"{who} at {x},{y} on {under:X2}";
            string got = string.Join("; ", map.Bodies.Where(b => b is not null).Select(b => Body(list.IndexOf(b!.Creature), b.X, b.Y, b.Terrain)));
            string want = string.Join("; ", t.GetProperty("left").EnumerateArray().Where(b => b[0].GetInt32() >= 0)
                .Select(b => Body(b[0].GetInt32(), b[1].GetInt32(), b[2].GetInt32(), b[3].GetInt32())));
            if (got != want)
                diff.Add($"bodies {got} program {want}");
        }
        int facing = fight.State.Record(list[0])[CombatRecord.Facing];
        if (facing != Int(t, "facing"))
            diff.Add($"facing {facing} program {Int(t, "facing")}");
        return diff;
    }

    [CastFact]
    public void The_computers_casts_leave_what_the_program_leaves()
    {
        var tally = new Tally();
        foreach (var t in CastRoot.Value.GetProperty("fight").EnumerateArray().Where(t => Int(t, "ai") == 1))
        {
            int spell = Int(t, "spell");
            Assert.False(t.TryGetProperty("error", out var err), $"{spell}: {err}");
            var (list, spells, random, fight, map) = FightOf(t);
            bool done = spells.CastNow(fight, list[0], spell, () => spells.PickAuto(fight, list[0], spell));
            var diff = FightDifferences(t, list, random, fight, map, spells);
            if (done != (Int(t, "done") != 0))
                diff.Add($"done {done}");
            tally.Add(spell, diff);
        }
        tally.Check(114, 1800);
    }

    /// <summary>The thrown fireball, the charming gaze and the four breaths through the effect dispatch, the pick the program's own.</summary>
    [CastFact]
    public void Monster_specials_with_their_own_pick_leave_what_the_program_leaves()
    {
        var tally = new Tally();
        foreach (var t in CastRoot.Value.GetProperty("special").EnumerateArray())
        {
            int id = Int(t, "special");
            Assert.False(t.TryGetProperty("error", out var err), $"{id}: {err}");
            var (list, spells, random, fight, map) = FightOf(t);
            spells.Effects.CallHandler((byte)id, list[0], EffectHandlers.FindEffect(list[0], (byte)id), false);
            tally.Add(id, FightDifferences(t, list, random, fight, map, spells));
        }
        tally.Check(6, 360);
    }

    private sealed class NoChooser : IFightMenuChooser
    {
        public int Asked;
        public FightCommand Choose(FightMenu menu, IReadOnlyList<FightCommand> entries) => throw new InvalidOperationException();
        public MoveInput ChooseMove(FightMenu menu, int movementLeft) => throw new InvalidOperationException();
        public AimKey ChooseAim(FightMenu menu, AimView view) => throw new InvalidOperationException();
        public bool ConfirmFlee(FightMenu menu) => throw new InvalidOperationException();
        public bool ConfirmAttackAlly(FightMenu menu, EclCharacter ally) => throw new InvalidOperationException();
        public int? ChooseSpell(FightMenu menu, IReadOnlyList<int> castable) => throw new InvalidOperationException();
        public bool ConfirmAbortSpell(FightMenu menu) { Asked++; return true; }
    }

    [CastFact]
    public void The_players_casts_leave_what_the_program_leaves() =>
        PlayerCasts(CastRoot.Value.GetProperty("fight").EnumerateArray().Where(t => Int(t, "ai") == 0), 114, 900);

    /// <summary>A stoned creature stands up where its body lay, or not when somebody stands there.</summary>
    [CastFact]
    public void Stone_to_flesh_in_a_fight_leaves_what_the_program_leaves() =>
        PlayerCasts(CastRoot.Value.GetProperty("stone").EnumerateArray(), 1, 80);

    /// <summary>A cone aimed at the caster's own square has no line: nobody is hit (the program follows unset stack bytes).</summary>
    [CastFact]
    public void A_cone_at_the_own_square_hits_nobody()
    {
        foreach (int spell in new[] { 84, 92 })
        {
            var list = Play(232, 30, false).List;
            var (spells, _, fight) = Spells(list, 232, true);
            spells.CotabAsProgram = false;
            var here = fight!.Map!.Position(list[0]);
            Assert.True(spells.Pick(fight, list[0], spell, [], here));
            spells.Effects.Cells.Spell = (byte)spell;
            spells.Routine(spell, list[0]);
            Assert.Equal([30, 30, 30], list.Select(c => c.Hp));
            Assert.All(list, c => Assert.Empty(c.Effects));
        }
    }

    private static void PlayerCasts(IEnumerable<JsonElement> cases, int keys, int least)
    {
        var tally = new Tally();
        foreach (var t in cases)
        {
            int spell = Int(t, "spell");
            Assert.False(t.TryGetProperty("error", out var err), $"{spell}: {err}");
            var (list, spells, random, fight, map) = FightOf(t);
            var chooser = new NoChooser();
            var log = new List<string>();
            var aims = new Queue<JsonElement>(t.GetProperty("aims").EnumerateArray());
            var menu = new FightMenu(fight, list[0], chooser)
            {
                AimSeam = (range, area, creature) =>
                {
                    log.Add($"aim {(byte)range} {(area ? 1 : 0)} {(creature ? 1 : 0)}");
                    if (!aims.TryDequeue(out var a))
                        return null;
                    int k = a[0].GetInt32();
                    return (k < 0 ? null : list[k], (a[1].GetInt32(), a[2].GetInt32()));
                },
            };
            menu.CastNow(spell, true); // :1298 itself: no casting time asked
            var diff = FightDifferences(t, list, random, fight, map, spells);
            var want = t.GetProperty("log").EnumerateArray().Select(x => x.GetString()!).ToList();
            if (!log.SequenceEqual(want.Where(x => x.StartsWith("aim", StringComparison.Ordinal))))
                diff.Add($"aims '{string.Join(", ", log)}' program '{string.Join(", ", want)}'");
            if (chooser.Asked != want.Count(x => x == "asked"))
                diff.Add($"asked {chooser.Asked}");
            tally.Add(spell, diff);
        }
        tally.Check(keys, least);
    }

    private static string Rows(List<CampSpellRow> rows) => string.Join(" ", rows.SelectMany(r =>
        (r.HeadingLevel is not null ? ["H"] : Array.Empty<string>()).Append((r.Pending ? "*" : "") + r.Spell + "x" + r.Count)));

    [CastFact]
    public void Spell_lists_are_the_programs()
    {
        var tally = new Tally();
        foreach (var t in CastRoot.Value.GetProperty("list").EnumerateArray())
        {
            int mode = Int(t, "mode");
            var c = Character(t.GetProperty("rec"), t.GetProperty("chain"));
            if (t.GetProperty("rec").EnumerateArray().All(b => b[0].GetInt32() < 0xD8))
                DkkRecord.SetCaster(c.Record, true); // the oracle's record has its part, all zero
            var items = t.GetProperty("items").EnumerateArray().Select(x => Convert.FromHexString(x.GetString()!)).ToList();
            c.Items.AddRange(items);
            var classes = t.GetProperty("classes").EnumerateArray().ToDictionary(p => p[0].GetInt32(), p => p[1].GetInt32());
            var ids = t.GetProperty("ids").EnumerateArray().Select(x => x.GetInt32()).ToList();
            var nodes = t.GetProperty("nodes").EnumerateArray().Select(x => x.GetString()!).ToList();
            var diff = new List<string>();
            int row = 0;
            string want = string.Join(" ", nodes.Select(n => n == "H" ? "H" : (n[0] == '*' ? "*" : "") + ids[row++] + n[n.IndexOf('x')..]));
            if (mode == 4)
            {
                var learn = Kit.Value.CokTraining!.Learnable(c.Record);
                string got4 = string.Join(" ", learn), want4 = string.Join(" ", ids.Take(row));
                if (got4 != want4)
                    diff.Add($"{got4} | program {want4}");
                tally.Add(mode, diff);
                continue;
            }
            var rows = mode is 0 or 1 or 5
                ? CokSpellLists.Build(mode, c, Kit.Value.Spells, Int(t, "fight") == CokSpellLists.FightMode)
                : CokSpellLists.Scrolls(mode, c, Kit.Value.Spells, items.FirstOrDefault(), it => classes.GetValueOrDefault(it[CokSpellLists.ItemType]));
            if (Rows(rows) != want)
                diff.Add($"{Rows(rows)} | program {want}");
            if ((rows.Count > 0 ? 1 : 0) != Int(t, "ok"))
                diff.Add($"ok {rows.Count > 0}");
            if (mode is 3 or 6)
            {
                string gi = string.Join(",", rows.Select(r => items.IndexOf(r.Scroll!)));
                string wi = string.Join(",", t.GetProperty("rowitems").EnumerateArray().Select(x => x.GetInt32()));
                if (gi != wi)
                    diff.Add($"items {gi} | program {wi}");
            }
            string gh = string.Join(",", items.Select(it => it[CokSpellLists.Hidden]));
            string wh = string.Join(",", t.GetProperty("hidden").EnumerateArray().Select(x => x.GetInt32()));
            if (gh != wh)
                diff.Add($"+0x35 {gh} | program {wh}");
            tally.Add(mode, diff);
        }
        tally.Check(7, 560);
    }

    [CastFact]
    public void A_scroll_loses_its_spell_as_in_the_program()
    {
        var tally = new Tally();
        foreach (var t in CastRoot.Value.GetProperty("scroll").EnumerateArray())
        {
            var c = Character(JsonDocument.Parse("[]").RootElement);
            var item = Convert.FromHexString(t.GetProperty("item").GetString()!);
            c.Items.Add(item);
            FightSpells.RemoveScrollSpell(c, item, Int(t, "spell"));
            var diff = new List<string>();
            if (c.Items.Contains(item) == t.GetProperty("leaves").GetBoolean())
                diff.Add($"leaves {!c.Items.Contains(item)}");
            var after = Convert.FromHexString(t.GetProperty("after").GetString()!);
            for (int i = 0; i < after.Length; i++)
                if (after[i] != item[i])
                    diff.Add($"+{i:X2} {item[i]} program {after[i]}");
            tally.Add(0, diff);
        }
        tally.Check(1, 150);
    }

    /// <summary>Play spares only a last target that went over the budget (the program spares every last target): the computer's own
    /// pick has to say which it was.</summary>
    [CastFact]
    public void The_computers_budget_pick_says_when_it_went_over()
    {
        int over = 0, within = 0;
        foreach (var t in CastRoot.Value.GetProperty("fight").EnumerateArray().Where(t => Int(t, "ai") == 1 && (Int(t, "spell") is 0x4F or 0x51)))
        {
            var (list, spells, _, fight, _) = FightOf(t);
            spells.CotabAsProgram = false;
            spells.CastNow(fight, list[0], Int(t, "spell"), () =>
            {
                bool found = spells.PickAuto(fight, list[0], Int(t, "spell"));
                int total = spells.Targets.Sum(c => PodAim.BudgetCost(Int(t, "spell"), c!));
                if (spells.CotabPickOverBudget)
                {
                    over++;
                    Assert.True(spells.Targets.Count > 1 && total > 2);
                }
                else
                    within++;
                return found;
            });
            Assert.False(spells.CotabPickOverBudget); // the hold loop used it
        }
        Assert.True(over > 0 && within > 0, $"{over} over, {within} within");
    }
}

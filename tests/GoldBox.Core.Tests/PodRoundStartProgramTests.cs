using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's round start <c>tpov_00a1:0000</c> with the attacks left <c>tpov_00a1:0e67</c>, <c>:0f85</c> and the movement
/// <c>tpov_00ec:12e6</c> (docs/re/pod-combat.md section 5) against the program run under emulation
/// (<c>tools/scripts/pod_roundstart_oracle.py</c>, private fixture <c>pod/program-v1.10/roundstart.json</c>): the
/// combat record, the attacks left, the movement, the cells and the draws of <see cref="PodRoundStart.BeginRound"/>;
/// a third of the cases run the attacks left (PoD tpov_00a1:0e67) alone, with the creature having attacked.
/// </summary>
public class PodRoundStartProgramTests
{
    private const int Rec = 0x1FE;
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "roundstart.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class RoundStartFactAttribute : FactAttribute
    {
        public RoundStartFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture pod/program-v1.10/roundstart.json";
        }
    }

    private static int I(JsonElement e, string name) => e.GetProperty(name).GetInt32();

    /// <summary>The trigger-0x12 effects as the oracle's trap: each call adds the case's delta to DS:A7D3.</summary>
    private sealed class RateEffects(byte delta) : IFightEffects
    {
        public List<int> Classes { get; } = [];
        public void Trigger(int trigger, EclCharacter c, FightState fight)
        {
            Classes.Add(trigger);
            if (trigger == FightRules.TriggerRate)
                fight.RateX2 = (byte)(fight.RateX2 + delta);
        }
        public void Removed(EclCharacter c, byte[] effect) { }
    }

    [RoundStartFact]
    public void The_round_start_matches_PoD_tpov_00a1_0000()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var fails = new List<string>();
        int n = 0, cast = 0, blocked = 0, surprised = 0, floor = 0, ranged = 0, kept = 0, lowered = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var table = new byte[BaseItemTable.EntrySize * BaseItemTable.Count];
            foreach (var t in k.GetProperty("table").EnumerateObject())
            {
                int ty = int.Parse(t.Name);
                int f = 0;
                foreach (var v in t.Value.EnumerateArray())
                    table[ty * BaseItemTable.EntrySize + f++] = (byte)v.GetInt32();
            }
            var items = new BaseItemTable(table).WithSotsbTypes();
            var b = new byte[Rec];
            Convert.FromHexString(k.GetProperty("spells").GetString()!).CopyTo(b, PodRoundStart.SpellsFirst);
            b[0x11] = (byte)I(k, "str");
            b[0x1C] = (byte)I(k, "strx");
            b[0x17] = (byte)I(k, "dex");
            b[0x168] = (byte)I(k, "base1");
            b[0x169] = (byte)I(k, "base2");
            b[0x1F4] = (byte)I(k, "left");
            b[0x137] = (byte)I(k, "movebase");
            b[0x1E1] = (byte)I(k, "carried");
            b[0x1E2] = (byte)(I(k, "carried") >> 8);
            b[0x1EE] = (byte)I(k, "inplay");
            b[0x1EF] = (byte)I(k, "side");
            var c = new EclCharacter(b, Rec, CreatureLayout.Pod) { Name = "C" };
            foreach (var it in k.GetProperty("items").EnumerateArray())
            {
                var r = new byte[EclCharacter.ItemRecordSize];
                r[0x2E] = (byte)I(it, "type");
                r[0x32] = (byte)I(it, "plus");
                r[0x34] = (byte)I(it, "ready");
                r[0x37] = (byte)I(it, "weight");
                r[0x38] = (byte)(I(it, "weight") >> 8);
                r[0x39] = (byte)I(it, "count");
                c.Items.Add(r);
            }
            foreach (var e in k.GetProperty("effects").EnumerateArray())
                c.Effects.Add([(byte)e.GetInt32(), 0, 0, 0, 0, 0, 0, 0, 0]);
            var raw = k.GetProperty("combat").EnumerateArray().Select(v => (byte)v.GetInt32()).ToArray();
            raw[7] = (byte)I(k, "made");
            var rec = new CombatRecord();
            PodCombatRecord.Load(rec, raw);
            var fight = new FightState { RoundCounter = (byte)I(k, "round") };
            var effects = new RateEffects((byte)I(k, "delta"));
            var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
            byte g1b = (byte)I(k, "g1b"), g2d = (byte)I(k, "g2d");
            bool direct = I(k, "direct") != 0;
            if (direct)
                FightRules.RecalcAttacksLeft(c, rec, items, fight, effects, cotab: true); // PoD tpov_00a1:0e67 alone
            else
                PodRoundStart.BeginRound(c, rec, fight, items, rng.Next, effects, I(k, "special"), g2d, g1b);

            var o = k.GetProperty("out");
            var want = o.GetProperty("combat").EnumerateArray().Select(v => (byte)v.GetInt32()).ToArray();
            var got = PodCombatRecord.Raw(rec);
            string diff = "";
            if (!want.SequenceEqual(got))
                diff += $" combat {Convert.ToHexString(got)} program {Convert.ToHexString(want)};";
            foreach (var (name, off) in new[] { ("left", 0x1F4), ("left2", 0x1F5), ("move", 0x1FD) })
                if (c.Record[off] != I(o, name))
                    diff += $" {name} {c.Record[off]} program {I(o, name)};";
            if (o.GetProperty("seed").GetUInt32() != rng.Seed)
                diff += $" seed {rng.Seed} program {o.GetProperty("seed").GetUInt32()};";
            if (fight.RateX2 != I(o, "rate"))
                diff += $" DS:A7D3 {fight.RateX2} program {I(o, "rate")};";
            if (effects.Classes.Count != o.GetProperty("classes").GetArrayLength())
                diff += $" classes {effects.Classes.Count} program {o.GetProperty("classes").GetArrayLength()};";
            if (diff.Length > 0)
                fails.Add($"case {n}:{diff}");
            if (direct)
            {
                kept += raw[7] != 0 && c.Record[0x1F4] == I(k, "left") ? 1 : 0;
                lowered += raw[7] != 0 && c.Record[0x1F4] < I(k, "left") ? 1 : 0;
                continue;
            }
            cast += want[1];
            blocked += I(k, "special") != 0 ? 1 : 0;
            surprised += I(k, "inplay") != 0 && (((sbyte)(byte)I(k, "side") + 1) & g2d & 0xFF) != 0 ? 1 : 0;
            floor += I(k, "side") == 0 && c.Record[0x1FD] + (sbyte)g1b < 1 ? 1 : 0;
            ranged += FightRules.HasRangedWeapon(c, items) ? 1 : 0;
            if (fails.Count > 25)
                break;
        }
        Assert.True(fails.Count == 0, $"{fails.Count} differences in {n} cases:\n" + string.Join("\n", fails));
        Assert.True(n >= 1200 && cast > 100 && blocked > 150 && surprised > 50 && floor > 20 && ranged > 50 && kept > 50 && lowered > 50,
            $"coverage: {n} cases, {cast} may cast, {blocked} on a special square, {surprised} surprised, {floor} movement floor, " +
            $"{ranged} ranged, attacked: {kept} kept, {lowered} lowered");
    }
}

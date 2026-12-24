using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>The computer's part of the same fixture: its searches, aims and steps, the turn order, flight, ageing, and whole turns
/// of the computer without spells (0x2DE10 with everything it calls).</summary>
public sealed partial class DqkFightProgramTests
{
    /// <summary>The scattered squares, the lure, the creature attacked last.</summary>
    private static void Dress(Scene s)
    {
        s.Quiet();
        s.Fight.Memory.Position.Facing = (byte)s.Int("facing");
        s.Fight.State.HostileHpPercent = (byte)s.Int("hp");
        foreach (var c in s.Case.GetProperty("cells").EnumerateArray())
            s.Map.Arena[c[0].GetInt32() % 50, c[0].GetInt32() / 50] = c[1].GetByte();
        if (s.Case.TryGetProperty("lure", out var lure))
            s.Fight.State.SotsbLure = lure.GetInt32() < 0 ? null : s.All[lure.GetInt32()];
        if (s.Case.TryGetProperty("other", out var other))
            s.Fight.Record(s.Me).Other = other.GetInt32() < 0 ? null : s.All[other.GetInt32()];
    }

    private static int Index(Scene s, EclCharacter? c) => c is null ? -1 : s.All.IndexOf(c);

    [OracleFact]
    public void Search_for_an_enemy_28AFE() => Each("pick", s =>
    {
        Dress(s);
        var a = s.Ints("args");
        bool found = s.Fight.PodAim!.Search(s.Me, a[0], own: a[3] != 0, forceNew: a[2] != 0, relaxed: a[1] != 0);
        return J(found ? 1 : 0, Index(s, s.Fight.Record(s.Me).Other));
    });

    [OracleFact]
    public void Aim_of_an_area_2960A() => Each("area", s =>
    {
        Dress(s);
        bool found = s.Fight.PodAim!.AimArea(s.Int("spell"), out var at);
        return J(found ? 1 : 0, found ? at.X : 0, found ? at.Y : 0);
    });

    [OracleFact]
    public void Whom_a_spell_hits_26CD8() => Each("hits", s =>
    {
        Dress(s);
        var aim = EffectHandlers.PodPickAim(s.Fight, (FightSpells)s.Fight.Spells!);
        aim.AreaShape = s.Fight.PodAim!.AreaShape;
        aim.GlobalByte21 = s.Fight.PodAim.GlobalByte21;
        bool ok = aim.Pick(s.Int("spell"), ai: true);
        return $"[{(ok ? 1 : 0)},{J(ok ? [.. aim.Targets.Select(t => Index(s, t))] : [])},{(ok ? aim.MultiTarget : 0)}]";
    }, k => k.GetProperty("out").GetRawText());

    [OracleFact]
    public void Turn_order_22847() => Each("order", s =>
        J([.. FightRules.TurnOrderSotsb(s.All, c => s.Fight.Record(c).InitiativeValue, s.Next).Select(c => Index(s, c))]));

    [OracleFact]
    public void Flight_25B86() => Each("flee", s =>
    {
        s.Quiet();
        s.Fight.DqkTerrain = s.Int("sides");
        s.Fight.OwnMoves!.FleePod(s.Fight, s.Me);
        var r = s.Fight.Record(s.Me);
        return J(s.Me[FightRules.Status], s.Me[FightRules.InPlay], r[0], r[1], r[CombatRecord.Initiative]);
    });

    [OracleFact]
    public void Ageing_2252F() => Each("age", s =>
    {
        var ages = s.Case.GetProperty("ages").EnumerateArray().ToList();
        for (int i = 0; i < s.All.Count; i++)
        {
            s.All[i][CreatureField.Race] = ages[i][0].GetByte();
            (s.All[i].Record[0x52], s.All[i].Record[0x53]) = ((byte)ages[i][1].GetInt32(), (byte)(ages[i][1].GetInt32() >> 8));
        }
        return J([.. s.All.Select(c => PodAging.Test(c, s.Fight.Record(c)) == SotsbAging.Verdict.Dies ? 8 : (int)c[FightRules.Status])]);
    });

    [OracleFact]
    public void Step_of_the_computer_2E248() => Each("step", s =>
    {
        Dress(s);
        var a = s.Ints("args");
        var r = s.Fight.Record(s.Me);
        r[0x15] = (byte)s.Int("row");
        r[CombatRecord.Turned] = (byte)s.Int("forced");
        bool ok = Ai(s).Calls.StepTest(s.Me, a[0], a[1], Kit.Value.AiSteps, out bool edge);
        return J(ok ? 1 : 0, edge ? 1 : 0);
    });

    [OracleFact]
    public void Whole_turns_of_the_computer_2DE10() => Each("act", s =>
    {
        Dress(s);
        foreach (var c in s.All)
            c.Record.AsSpan(0xCE, 0x89).Clear();
        s.Me[CreatureField.AutoCombat] = 1;
        s.Fight.Record(s.Me)[0x15] = 1;
        Ai(s).Turn(s.Me);
        return J(s.All.Select(c => J(c[FightRules.Status], c[FightRules.InPlay], c.Hp, c[CreatureField.Attacks], c[CreatureField.Attacks + 1]))) + " " +
            J(s.All.Select(c => s.Fight.Record(c)).Select(r => J(r[0], r[3], r[6], r[7], r[8], r[9], r[0xF], r[0x12], r[0x14]))) + " " +
            J(Enumerable.Range(1, s.All.Count).Select(k => J(s.Map.SlotPosition(k).X, s.Map.SlotPosition(k).Y, s.Map.SlotSize(k)))) +
            $" {Index(s, s.Fight.Record(s.Me).Other)}";
    }, k => string.Join(" ", new[] { "out", "combs2", "squares", "aim" }.Select(n => k.GetProperty(n).GetRawText())));
}

using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dkk;

namespace GoldBox.Core.Tests;

/// <summary>The routines the whole of DKoK shares (<c>tpov_00cf</c>) and the line, cone and area search (<c>tpov_00fd</c>)
/// against the program: the oracle's second half (s232 lane D).</summary>
public sealed partial class DkkCommonProgramTests
{
    private static string Combat(CombatRecord rec) =>
        string.Concat(Enumerable.Range(0, CombatRecord.Size).Where(k => k is < 0x0A or > 0x0D).Select(k => rec[k].ToString("x2")));

    private static string Combat(string hex) => hex[..20] + hex[28..(2 * CombatRecord.Size)];

    /// <summary>The enemy's side <c>:2897</c>, the team counts <c>:28bb</c>, Bandage <c>:3326</c>, then the end of the actions
    /// <c>:2bac</c> or Guard <c>:2bf2</c>.</summary>
    [OracleFact]
    public void Sides_bandage_and_guard_match_the_program() => Each("side", 300, t =>
    {
        var recs = List(t, "recs").Select(r => Creature(r)).ToList();
        var memory = new EclMemory(profile: EclProfiles.Dkk110) { Party = new EclParty { CurrentIndex = 0 } };
        foreach (var c in recs)
            memory.Party.Members.Add(c);
        int lines = 0;
        var fight = new Fight(memory, new EncounterState(), Kit.Value.Items, _ => throw new InvalidOperationException("a draw"),
            new EndActionsController(), new GridGeometry()) { Cok = true, Dkk = true, Program = FightProgram.Cotab, Guarded = _ => lines++ };
        var combats = List(t, "combats").Select(Hex).ToList();
        for (int i = 0; i < recs.Count; i++)
            for (int k = 0; k < CombatRecord.Size; k++)
                if (k is < 0x0A or > 0x0D)
                    fight.Record(recs[i])[k] = combats[i][k];
        var who = recs[Int(t, "who")];
        if (FightSearch.EnemySide(who) != Int(t, "enemy") || MonsterAi.EnemySide(who) != Int(t, "enemy"))
            return $"enemy side {FightSearch.EnemySide(who)}";
        FightRules.CountTeams(recs, fight.State);
        if (!fight.State.TeamCount.Select(v => (int)v).SequenceEqual(Ints(t.GetProperty("teams"))))
            return "teams " + string.Join(",", fight.State.TeamCount);
        if (FightMenu.Bandage(fight, false) is null != (Int(t, "find") == 0))
            return "somebody to bandage";
        int[] said = FightMenu.Bandage(fight, true) is { } b ? [recs.IndexOf(b)] : [];
        if (!said.SequenceEqual(Ints(t.GetProperty("said"))))
            return "bandaged " + string.Join(",", said);
        var after = t.GetProperty("bandaged");
        for (int i = 0; i < recs.Count; i++)
            if (Record(recs[i], List(t, "recs")[i], after[0][i]) is { } bad)
                return $"{i} {bad}";
            else if (Combat(fight.Record(recs[i])) != Combat(after[1][i].GetString()!))
                return $"{i} combat {Combat(fight.Record(recs[i]))} want {Combat(after[1][i].GetString()!)}";
        if (Int(t, "guard") != 0)
            fight.Guard(who);
        else
            fight.EndActions(who);
        return lines != Int(t, "line") ? $"{lines} lines"
            : Combat(fight.Record(who)) is var got && got != Combat(t.GetProperty("ended").GetString()!) ? $"ended {got}" : null;
    });

    /// <summary><c>:2c33</c>, through the spell unit a Death Knights fight and camp run.</summary>
    [OracleFact]
    public void Casting_levels_match_the_program() => Each("caster", 1500, t =>
    {
        var memory = new EclMemory(profile: EclProfiles.Dkk110) { Party = new EclParty() };
        int[] phases = Ints(t.GetProperty("phases"));
        for (int i = 0; i < phases.Length; i++)
            memory.Write((ushort)(DkkEclRules.MoonPhaseBase + i), (ushort)phases[i]);
        int got = FightSpells.DkkCasterLevel(One(t), Int(t, "spell"), (byte)Int(t, "cls"), Int(t, "item") != 0, memory);
        return got != Int(t, "level") ? $"{got} want {Int(t, "level")}" : null;
    });

    /// <summary><c>:2813</c> says "fully" at the most hit points.</summary>
    [OracleFact]
    public void The_healed_line_matches_the_program() => Each("healed", 60, t =>
        One(t).FullyHealed != (Ints(t.GetProperty("fully")).Single() == 1) ? "the other line" : null);

    /// <summary><c>:047f</c>; the words are the oracle's own ("&lt;n&gt;"). The pages draw the readied column themselves: here it is
    /// taken off the program's name.</summary>
    [OracleFact]
    public void Item_names_match_the_program() => Each("name", 1000, t =>
    {
        byte[] item = Hex(t.GetProperty("item"));
        string want = t.GetProperty("name").GetString()!;
        string got = ItemNames.Compose(item, w => $"<{w}>", Int(t, "detect") != 0, cotab: true, cok: true);
        if (Int(t, "column") != 0)
            got = (item[0x34] == 0 ? " No  " : " Yes ") + got;
        if (got.Length > 40)
            (got, want) = (got[..40], want.Length > 40 ? want[..40] : want);
        return got != want ? $"[{got}] want [{want}]" : null;
    });

    /// <summary>The cone <c>tpov_00fd:0545</c>.</summary>
    [OracleFact]
    public void The_cone_matches_the_program() => Each("cone", 20, t => List(t, "calls").Select(Ints)
        .Where(c => CombatMap.IsDirToward(c[0], c[1], c[2], c[3], c[4]) != (c[5] == 1)).Select(c => string.Join(",", c)).FirstOrDefault());

    /// <summary>The line walk <c>tpov_00fd:03ec</c> with its start <c>:01a0</c> and step <c>:0247</c>: how far it goes, and where it stops.</summary>
    [OracleFact]
    public void The_line_walk_matches_the_program() => Each("sight", 40, t =>
    {
        var map = Field(t);
        foreach (var w in List(t, "walks").Select(Ints))
        {
            map.Arena.LineMode = (byte)w[5];
            int x = w[2], y = w[3], far = w[4], px = w[2], py = w[3], pfar = w[4];
            bool open = map.WalkLine(w[0], w[1], ref x, ref y, ref far);
            if ((open, far, x, y) != (w[6] == 1, w[7], w[8], w[9]))
                return $"{string.Join(",", w)}: {open} {far} {x},{y}";
            if (map.PodSightWalk(w[0], w[1], ref px, ref py, ref pfar) != open || (px, py, pfar) != (x, y, far)) // the cones' line (CotabLine)
                return $"{string.Join(",", w)}: the two lines differ";
        }
        return null;
    });

    /// <summary>The area search <c>tpov_00fd:08d6</c>: the creatures listed, their distances, directions and order.</summary>
    [OracleFact]
    public void The_area_search_matches_the_program() => Each("list", 80, t =>
    {
        var map = Field(t);
        var slots = List(t, "slots").Select(Ints).ToList();
        for (int i = 0; i < slots.Count; i++)
        {
            map.SetSlotPosition(i + 1, slots[i][0], slots[i][1]);
            map.SetSlotSize(i + 1, slots[i][2]);
        }
        map.SlotCount = slots.Count;
        foreach (var s in List(t, "searches"))
        {
            int A(int i) => s[i].GetInt32();
            map.Arena.LineMode = (byte)A(5);
            map.BuildTargetList(A(0), A(1), A(2), A(3), A(4));
            string got = string.Join(" ", map.Targets.Select(x => $"{x.Slot},{x.Dist},{x.Dir}"));
            string want = string.Join(" ", s[6].EnumerateArray().Select(x => string.Join(",", Ints(x))));
            if (got != want)
                return $"from {A(0)},{A(1)} range {A(2)} cone {A(3)}: {got} want {want}";
        }
        return null;
    });

    private static CombatMap Field(JsonElement t)
    {
        var map = new CombatMap(Kit.Value.Tables) { Cok = true, Dkk = true };
        Hex(t.GetProperty("ground")).CopyTo(map.Arena.Bytes, CombatArena.HeaderSize);
        return map;
    }
}

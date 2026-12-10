using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Secret of the Silver Blades v1.3's target pick in a fight, DS:8A8E = <c>tpov_00c9:1fa1</c>(spell, ai, var found), and
/// its aim <c>tpov_00c9:1d7c</c> (docs/re/sotsb-party.md §4b "The target pick"). The targets go to <see cref="Targets"/>
/// (DS:8C67 + 4k, count DS:8C66), the aimed square to <see cref="Aim"/> (DS:8D8B / 8D8C), the several-targets cell
/// DS:87DD to <see cref="EffectHandlers.Cells"/>.MultiTarget. Checked: <c>sotsb_round_oracle.py --pick</c>.
/// </summary>
public sealed partial class FightSpells
{
    /// <summary>DS:1B3B..1B3E: the effects the AI's aim does not put on a helpless target (<c>tpov_00c9:1d7c</c>).</summary>
    public static readonly byte[] SotsbHelplessRefused = [0x33, 0x34, 0x35, 0x1F];

    /// <summary>The spells whose picks refuse the caster (<c>tpov_00c9:1fa1</c>, pick modes other than 0, 5, 8–0x0F).</summary>
    public static readonly byte[] SotsbNotOnSelf = [0x17, 0x31, 0x5E];

    /// <summary>[Test seam] The AI's target search <c>tpov_00c9:3bf1</c>(creature, range, 0, 1) in the aim: true when
    /// it found one (it is then the creature's +0x0A). Null: <see cref="MonsterAi.AcquireTarget"/> (range
    /// <see cref="Range"/>, not relaxed, a new target): the search under <c>sotsb_round_oracle.py --acquire</c>, the range
    /// logged by <c>--pick</c> and matched by the spell oracle (s156).</summary>
    internal Func<EclCharacter, int, bool>? SotsbAcquireSeam { get; set; }

    /// <summary>The player's Aim for the pick (<c>tpov_00c9:37db</c>(creature, range, 0, area, takes a creature, var done,
    /// var result)): (spell, area, takes a creature) → the creature and square chosen, or null (not done).</summary>
    public Func<int, bool, bool, (EclCharacter? Target, (int X, int Y) Square)?>? SotsbPlayerAim { get; set; }

    /// <summary>The line of a pick that aimed at a creature already listed, the player's only (<c>tpov_0151:16e3</c>):
    /// true when it is the caster itself (CS:1F8A), else another (CS:1F74).</summary>
    public Action<EclCharacter, bool>? SotsbPickRepeated { get; set; }

    /// <summary>
    /// <c>tpov_00c9:1fa1</c>(spell, ai, var found) for <paramref name="current"/> (DS:7D38): found = 1, the list and
    /// DS:87DD cleared, the aimed square the current creature's. By the spell's pick mode (table byte 6 AND 0x0F):
    /// <list type="bullet">
    /// <item>0: the current creature.</item>
    /// <item>5: the budget pick: the casting level for 0x4F (<c>tpov_0151:2e86</c>), else 2d4 (<c>tpov_0145:11c6</c>);
    /// until an aim fails, the total goes over the budget with two or more listed, or the budget is 0: an aim; a
    /// creature not listed <b>and not the current one</b> is added, its square aimed, its cost on the total (0x4F by
    /// size +0xE7: 1 → 1, 2 or 3 → 2, 4 → 4, else 0; others by level +0xEE: 0 or 1 → 1, 2 → 2, 3 → 4, else 8); else the
    /// player's line, or for the AI the budget − 1. Found stays 1.</item>
    /// <item>8–0x0E: an aim (area); failed → not found; else every creature the area search <c>tpov_0186:08d1</c> lists
    /// around the aimed square within mode AND 7, DS:87DD = 1.</item>
    /// <item>0x0F: an aim; failed → not found; else the current creature's +0x0A, or when it is nil the area search
    /// with radius 0, DS:87DD = 1.</item>
    /// <item>others: (mode AND 3) + 1 picks; an aim that fails ends them; a creature not listed (for spells 0x17, 0x31,
    /// 0x5E not the current one either) is added and uses a pick; else the player's line, or for the AI a pick used.
    /// None listed → not found; the aimed square the last listed's (with none the program reads entry 0, the bytes
    /// before the list: a machine artifact, the square is left as it is here).</item>
    /// </list>
    /// </summary>
    public bool SotsbPick(Fight fight, EclCharacter current, int spell, bool ai)
    {
        Bind(fight);
        bool found = true;
        Targets.Clear();
        Effects.Cells.MultiTarget = 0;
        Aim = SquareOf(fight, current);
        int area = Table[spell].Area, mode = area & 0x0F;
        if (mode == 0)
        {
            Targets.Add(current);
            return true;
        }
        if (mode == CotabBudgetMode)
        {
            byte budget = spell == 0x4F ? CasterLevel(0x4F) : Dice(2, 4);
            byte total = 0;
            CotabPickOverBudget = false;
            bool stop = false;
            do
            {
                if (SotsbAimFor(fight, current, spell, ai, false) is not { } t)
                {
                    stop = true;
                    continue;
                }
                if (!Targets.Contains(t) && !ReferenceEquals(t, current))
                {
                    Targets.Add(t);
                    Aim = SquareOf(fight, t);
                    total = (byte)(total + SotsbBudgetCost(spell, t));
                    if (Targets.Count > 1 && budget < total)
                        stop = CotabPickOverBudget = true; // the hold loop drops this last target (79, 81)
                }
                else if (!ai)
                    SotsbPickRepeated?.Invoke(t, ReferenceEquals(t, current));
                else
                    budget--;
            }
            while (!stop && budget != 0);
            return true;
        }
        if (mode >= 8 && mode <= 0x0E)
        {
            if (SotsbAimFor(fight, current, spell, ai, true) is null)
                return false;
            Targets.AddRange(Around(fight, Aim, area & 7));
            Effects.Cells.MultiTarget = 1;
            return true;
        }
        if (mode == 0x0F)
        {
            if (SotsbAimFor(fight, current, spell, ai, false) is null)
                return false;
            if (fight.Record(current).Other is { } other)
                Targets.Add(other);
            else
            {
                Targets.AddRange(Around(fight, Aim, 0));
                Effects.Cells.MultiTarget = 1;
            }
            return true;
        }
        int picks = (area & 3) + 1;
        while (picks != 0)
        {
            if (SotsbAimFor(fight, current, spell, ai, false) is not { } t)
                break;
            bool repeat = Targets.Contains(t) || (SotsbNotOnSelf.Contains((byte)spell) && ReferenceEquals(t, current));
            if (!repeat)
            {
                Targets.Add(t);
                picks--;
                Aim = SquareOf(fight, t);
            }
            else if (!ai)
                SotsbPickRepeated?.Invoke(t, ReferenceEquals(t, current));
            else
                picks--;
        }
        if (Targets.Count == 0)
            found = false;
        else if (Targets[^1] is { } last)
            Aim = SquareOf(fight, last);
        return found;
    }

    /// <summary>A target's cost in <see cref="SotsbPick"/>'s budget mode: Curse's (<see cref="CotabBudgetCost"/>) on SotSB's
    /// offsets, size +0xE7 for 0x4F, else the level byte +0xEE.</summary>
    public static int SotsbBudgetCost(int spell, EclCharacter t)
    {
        if (spell == 0x4F)
            return t.Record[0xE7] switch { 1 => 1, 2 or 3 => 2, 4 => 4, _ => 0 };
        return t.Record[0xEE] switch { 0 or 1 => 1, 2 => 2, 3 => 4, _ => 8 };
    }

    /// <summary>
    /// <c>tpov_00c9:1d7c</c>(spell, ai, area, var result): the creature aimed at, or null. The player: Aim
    /// (<see cref="SotsbPlayerAim"/>, the creature-target flag set unless the spell is 0x53), the current creature's
    /// +0x0A := the result's creature (nil when not done). The AI: a spell whose table byte 14 is 0 aims at the current
    /// creature (spell 3: the cure target <c>:1b5d</c>, which may find none); else one search <c>:3bf1</c> and its +0x0A,
    /// refused when that creature is helpless (<c>tpov_0151:0e75</c>) and the spell's effect (byte 10) is one of
    /// <see cref="SotsbHelplessRefused"/>. Found: the aimed square := the result's square.
    /// </summary>
    private EclCharacter? SotsbAimFor(Fight fight, EclCharacter current, int spell, bool ai, bool area)
    {
        var rec = fight.Record(current);
        if (!ai)
        {
            var r = SotsbPlayerAim?.Invoke(spell, area, spell != 0x53);
            rec.Other = r?.Target;
            if (r is not { } got)
                return null;
            Aim = got.Square;
            return got.Target;
        }
        var info = Table[spell];
        EclCharacter? t = null;
        if (info.Offensive == 0)
            t = spell == 3 ? CureTarget(fight, current) : current;
        else if (SotsbAcquireSeam?.Invoke(current, Range(fight, current, spell))
                 ?? MonsterAi.AcquireTarget(fight, current, Range(fight, current, spell), false, true))
        {
            t = rec.Other;
            if (t is not null && FightRules.IsHelpless(t) && SotsbHelplessRefused.Contains(info.Effect))
                t = null;
        }
        if (t is not null)
            Aim = SquareOf(fight, t);
        return t;
    }
}

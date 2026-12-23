using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// PoD's target pick in a fight, PoD <c>tpov_00a1:1f46</c>(var found, ai, spell), with its aim PoD <c>tpov_00a1:1e3e</c>
/// and the AI's aim at a creature PoD <c>tpov_00a1:1cf8</c> (docs/re/pod-combat-ai.md section 3). SotSB's pick
/// (<see cref="FightSpells.SotsbPick"/>) with PoD's changes: the AI aims an area spell whose byte 6 is not 8 at the
/// best square (<see cref="AimArea"/>, new), the AI's creature aim needs the target's <see cref="Worth"/> above 0, the
/// budget pick lists the caster too, only 0x17 and 0x31 refuse the caster, mode 0x0F searches with the radius in byte
/// 6's high four bits, and the view is centred on each aimed creature (PoD <c>tpov_0135:0429</c>).
/// </summary>
public sealed partial class PodAim
{
    /// <summary>The pick's targets, DS:AD3B + 4k (count DS:AD3A).</summary>
    public List<EclCharacter?> Targets { get; } = [];
    /// <summary>DS:A7DC: the pick listed an area's creatures.</summary>
    public byte MultiTarget { get; set; }
    /// <summary>The last <see cref="Pick"/> ended because the total went over the budget (mode 5), as
    /// <see cref="FightSpells.CotabPickOverBudget"/>.</summary>
    public bool OverBudget { get; private set; }
    /// <summary>DS:AE5B / AE5C: the aimed square.</summary>
    public (int X, int Y) AimSquare { get; set; }

    /// <summary>PoD <c>tpov_00a1:1f46</c>: the spells whose picks refuse the caster (SotSB also 0x5E).</summary>
    public static readonly byte[] NotOnSelf = [0x17, 0x31];

    /// <summary>The player's Aim, PoD <c>tpov_00a1:3713</c>(current, range, 0, area, takes a creature, var done, var
    /// result): (spell, area, takes a creature, range) → the creature and square chosen, or null (not done).</summary>
    public Func<int, bool, bool, byte, (EclCharacter? Target, (int X, int Y) Square)?>? PlayerAim { get; set; }

    /// <summary>[Seam] The AI's target search, PoD <c>tpov_00a1:3b4f</c>(creature, range, 0, 1, own side): true when it
    /// found one (then the creature's target, <see cref="CombatRecord.Other"/>). Null = <see cref="Search"/> (a new
    /// target, not relaxed).</summary>
    public Func<EclCharacter, int, bool, bool>? SearchSeam { get; set; }

    /// <summary>The view centred on a square, PoD <c>tpov_0135:0429</c>(x, y) (display only).</summary>
    public Action<int, int>? CentreView { get; set; }

    /// <summary>The player's line for a creature aimed at twice, PoD <c>tpov_00ec:1aac</c>: true for the text at CS:1F2F
    /// (the caster itself), false for CS:1F19 (another).</summary>
    public Action<bool>? PickRepeated { get; set; }

    /// <summary>[Seam] PoD <c>tpov_00ec:2d90</c>(0, spell), the casting level (the budget of 0x4F); fights wire
    /// <see cref="FightSpells.CasterLevel"/> (<see cref="EffectHandlers.PodPickAim"/>). Null = 0.</summary>
    public Func<int, byte>? CastLevelSeam { get; set; }

    /// <summary>PoD <c>tpov_00e2:1374</c>(sides, n): n dice of the sides, Random(sides) + 1 each.</summary>
    private byte Dice(int sides, int n)
    {
        byte s = 0;
        for (int i = 0; i < n; i++)
            s = (byte)(s + Fight.Random((ushort)sides) + 1);
        return s;
    }

    /// <summary>
    /// PoD <c>tpov_00a1:1f46</c>(var found, ai, spell): found = 1, the list and DS:A7DC cleared, the aimed square the
    /// current creature's. By the spell's mode (table byte 6 AND 0x0F):
    /// <list type="bullet">
    /// <item>0: the current creature.</item>
    /// <item>5: the budget: the casting level for 0x4F, else 2d4. Until an aim fails, the total goes over the budget with
    /// two or more listed, or the budget is 0: an aim; a creature not listed (the caster included) is added, its square
    /// aimed, its cost on the total (0x4F by size +0x131: 1 → 1, 2 or 3 → 2, 4 → 4, else 0; others by level +0x138:
    /// 0 or 1 → 1, 2 → 2, 3 → 4, else 8); a repeat gives the player's line, or for the AI the budget − 1; then the view
    /// is centred on the aimed creature. Found stays 1.</item>
    /// <item>8–0x0E: an area aim; failed → not found; else every creature the area search lists round the aimed square
    /// within mode AND 7 (size 1), DS:A7DC = 1.</item>
    /// <item>0x0F: an aim; failed → not found; else the current creature's target, or with none the area search with
    /// radius byte 6 / 16, DS:A7DC = 1.</item>
    /// <item>others: (mode AND 3) + 1 picks; an aim that fails ends them; a creature not listed (for 0x17 and 0x31 not
    /// the caster either) is added, uses a pick and is aimed at; else the player's line (the caster's or another's, no
    /// pick used) or for the AI a pick used; the view centred on it either way. None listed → not found; else the aimed square the
    /// last listed's.</item>
    /// </list>
    /// </summary>
    public bool Pick(int spell, bool ai)
    {
        var cur = Current;
        bool found = true;
        Targets.Clear();
        MultiTarget = 0;
        OverBudget = false;
        AimSquare = Square(cur);
        byte area = Spells[spell].Area;
        int mode = area & 0x0F;
        if (mode == 0)
        {
            Targets.Add(cur);
            return true;
        }
        if (mode == 5)
        {
            byte total = 0;
            byte budget = spell == 0x4F ? (CastLevelSeam?.Invoke(0x4F) ?? 0) : Dice(4, 2);
            bool stop = false;
            do
            {
                if (AimFor(spell, ai, false) is not { } r)
                {
                    stop = true;
                    continue;
                }
                var t = r.Target;
                if (!Targets.Contains(t))
                {
                    Targets.Add(t);
                    AimSquare = Square(t!);
                    total = (byte)(total + (Fight.Dqk ? BudgetCostDqk(spell, t!) : BudgetCost(spell, t!)));
                    if (Targets.Count > 1 && budget < total)
                        stop = OverBudget = true;
                }
                else if (ai)
                    budget--;
                else
                    PickRepeated?.Invoke(false);
                var (vx, vy) = Square(t!);
                CentreView?.Invoke(vx, vy);
            }
            while (!stop && budget != 0);
            return found;
        }
        if (mode >= 8 && mode <= 0x0E)
        {
            if (AimFor(spell, ai, true) is null)
                return false;
            Targets.AddRange(AreaList(AimSquare.X, AimSquare.Y, Fight.Dqk ? DqkAreaRadius(spell, tight: true) : area & 7, 1));
            MultiTarget = 1;
            return true;
        }
        if (mode == 0x0F)
        {
            if (AimFor(spell, ai, false) is null)
                return false;
            if (Fight.Record(cur).Other is { } other)
                Targets.Add(other);
            else
            {
                Targets.AddRange(AreaList(AimSquare.X, AimSquare.Y, area >> 4, 1));
                MultiTarget = 1;
            }
            return true;
        }
        int picks = (area & 3) + 1;
        while (picks != 0)
        {
            if (AimFor(spell, ai, false) is not { } r)
                break;
            var t = r.Target;
            bool self = ReferenceEquals(t, cur);
            if (!Targets.Contains(t) && !(NotOnSelf.Contains((byte)spell) && self))
            {
                Targets.Add(t);
                picks--;
                AimSquare = Square(t!);
            }
            else if (!ai)
                PickRepeated?.Invoke(self);
            else
                picks--;
            var (vx, vy) = Square(t!);
            CentreView?.Invoke(vx, vy);
        }
        if (Targets.Count == 0)
            found = false;
        else
            AimSquare = Square(Targets[^1]!);
        return found;
    }

    /// <summary>A target's cost in <see cref="Pick"/>'s budget: 0x4F by size +0x131, others by level +0x138.</summary>
    public static int BudgetCost(int spell, EclCharacter t)
    {
        if (spell == 0x4F)
            return t[CreatureField.Size] switch { 1 => 1, 2 or 3 => 2, 4 => 4, _ => 0 };
        return t[CreatureField.LevelHighest] switch { 0 or 1 => 1, 2 => 2, 3 => 4, _ => 8 };
    }

    /// <summary>
    /// PoD <c>tpov_00a1:1e3e</c>(var result, area, ai, spell): the creature and square aimed at, or null (the result
    /// zeroed). The player: Aim (<see cref="PlayerAim"/>, range <see cref="SpellRange"/>, the creature flag set unless
    /// the spell is 0x53), the current creature's target := the result's creature. The AI: for no area, or an area
    /// whose byte 6 is 8, PoD <c>tpov_00a1:1cf8</c>: the search (<see cref="SearchSeam"/>, the range, own side when
    /// byte 14 is 0) and its target, taken when its <see cref="Worth"/> (side <see cref="TargetSide"/>) is above 0;
    /// otherwise <see cref="AimArea"/> (no creature). Found: DS:AE5B / AE5C := the result's square.
    /// </summary>
    private (EclCharacter? Target, (int X, int Y) Square)? AimFor(int spell, bool ai, bool area)
    {
        var cur = Current;
        (EclCharacter? Target, (int X, int Y) Square)? res;
        if (!ai)
        {
            byte range = SpellRange(spell);
            res = PlayerAim?.Invoke(spell, area, spell != 0x53, range);
            Fight.Record(cur).Other = res?.Target;
        }
        else if (!area || Spells[spell].Area == 8)
            res = AimCreature(spell);
        else
            res = AimArea(spell, out var sq) ? (null, sq) : null;
        if (res is { } got)
            AimSquare = got.Square;
        return res;
    }

    /// <summary>PoD <c>tpov_00a1:1cf8</c>, nested in <c>:1e3e</c>: the AI's aim at a creature (see <see cref="AimFor"/>).</summary>
    private (EclCharacter? Target, (int X, int Y) Square)? AimCreature(int spell)
    {
        var cur = Current;
        bool own = Spells[spell].Offensive == 0;
        byte range = SpellRange(spell);
        if (!(SearchSeam?.Invoke(cur, range, own) ?? Search(cur, range, own, forceNew: true, relaxed: false)))
            return null;
        var t = Fight.Record(cur).Other;
        if (t is null)
            return null; // machine artifact (s193): the program reads a nil record's side here (a found search always sets the target)
        byte side = TargetSide(cur, spell);
        if (Worth(t, spell, side) <= 0)
            return null;
        return (t, Square(t));
    }
}

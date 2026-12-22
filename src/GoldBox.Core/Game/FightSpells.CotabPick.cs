using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// Curse of the Azure Bonds v1.3: the fight's target pick tpov_008d:2231 for pick mode 5 (spell table byte DS:37E2 AND
// 0x0F; Faerie Fire 79 and Charm Monsters 81), which PoR does not have (docs/re/cotab-spells.md §15, "The budget
// pick"). Confirmed under emulation (cotab_spell_oracle.py, kind "pick"; CotabMapSpellTests).
public sealed partial class FightSpells
{
    /// <summary>Curse's pick mode 5 (<c>tpov_008d:2231</c>): targets taken one by one against a budget.</summary>
    public const int CotabBudgetMode = 5;

    /// <summary>
    /// <c>tpov_008d:2231</c>'s mode 5 for Curse (the caller has set picked = 1, DS:744E = 0, DS:6FB7 = 0 and the aim to
    /// the caster's square). The budget is the casting level for 0x4F (Faerie Fire), else 2d4 (<c>tpov_00e3:1381</c>),
    /// drawn first; then, until the pick ends: an aim (<paramref name="aim"/>, <c>tpov_008d:201c</c>(spell, ai, 0, var
    /// target); null = none, which ends the pick). A creature not yet listed is added and its square becomes the aim
    /// (DS:7573 / 7574), and its cost goes on the total (a byte): for 0x4F by icon size +0xDE (1 → 1, 2 or 3 → 2, 4 →
    /// 4, others 0), else by the level byte +0xE5 (0 or 1 → 1, 2 → 2, 3 → 4, others 8); with two or more listed and
    /// the total above the budget the pick ends, the last one added still in the list (<c>:1b24</c> then counts it as
    /// saved; <see cref="CotabPickOverBudget"/> set). A creature already listed: for the player the message (<paramref name="repeat"/>; true ends the pick
    /// here, the engine's guard against a chooser that keeps repeating), for the AI the budget goes down by 1. The
    /// pick also ends when the budget is 0 after a round (checked after the first aim). Picked stays 1, even with no
    /// target.
    /// </summary>
    public List<EclCharacter> CotabBudgetPick(int spell, bool ai, Func<EclCharacter?> aim,
        Func<EclCharacter, bool>? repeat = null)
    {
        CotabPickOverBudget = false;
        byte budget = spell == 0x4F ? CasterLevel(0x4F) : Dice(2, 4);
        byte total = 0;
        var list = new List<EclCharacter>();
        bool stop = false;
        do
        {
            if (aim() is not { } t)
            {
                stop = true;
                continue;
            }
            if (!list.Contains(t))
            {
                list.Add(t);
                total = (byte)(total + (Cok ? CokBudgetCost(spell, t) : CotabBudgetCost(spell, t)));
                if (list.Count > 1 && budget < total)
                    stop = CotabPickOverBudget = true;
            }
            else if (!ai)
                stop = repeat?.Invoke(t) ?? false;
            else
                budget--;
        }
        while (!stop && budget != 0);
        return list;
    }

    /// <summary>Whether the last <see cref="CotabBudgetPick"/> ended by going over the budget (its last target then
    /// over it). <c>:1b24</c> (<see cref="CotabHoldTargets"/>) counts the last target as saved only then (decided s108).
    /// </summary>
    public bool CotabPickOverBudget { get; set; }

    /// <summary>A target's cost in <see cref="CotabBudgetPick"/>: by icon size +0xDE for 0x4F, else by the level byte
    /// +0xE5 (signed).</summary>
    public static int CotabBudgetCost(int spell, EclCharacter t)
    {
        if (spell == 0x4F)
            return t.Record[0xDE] switch { 1 => 1, 2 or 3 => 2, 4 => 4, _ => 0 };
        return (sbyte)t.Record[0xE5] switch { 0 or 1 => 1, 2 => 2, 3 => 4, _ => 8 };
    }
}

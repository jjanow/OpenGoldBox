using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Data.Pod;

/// <summary>
/// The temple's calls into the spell routines (s176 lane W3, docs/re/pod-explore.md section 6a): the program sets
/// DS:AD3B := the member and runs the routine itself, with no cast path (no caster, no slot, no saving throw).
/// PoD <c>tpov_004c:02fd</c> Raise Dead (DS:A7D5 = 0x4B, [DS:AC6A] = PoD <c>tpov_00bb:41d1</c>), the Resurrection row
/// (DS:A7D5 = 0x69, [DS:ACE2] = PoD <c>tpov_00bb:51d1</c>), PoD <c>tpov_004c:04b0</c> Remove Curse (PoD
/// <c>tpov_00bb:3336</c> called directly), all on lane E2's ports in <see cref="FightSpells"/> with
/// <see cref="FightSpells.Targets"/> = [member]; the recalculation PoD <c>tpov_00e2:186e</c> is
/// <see cref="PodRecalc.Abilities(EclCharacter, byte)"/>.
/// </summary>
public static partial class PodHostScreens
{
    /// <summary>Remove Curse's spell id (the routine PoD <c>tpov_00bb:3336</c> is spell 43's; the temple calls the routine
    /// without setting DS:A7D5, so the id only picks the message).</summary>
    public const int RemoveCurseSpell = 43;

    /// <summary>A spell's routine on <paramref name="who"/> as the temple runs it; false when the game has no spell table.</summary>
    public static bool TempleRoutine(PodGame g, EclCharacter who, int spell)
    {
        if (g.Kit is not { } kit)
            return false;
        var spells = new FightSpells(kit.Spells, g.Effects, r => r == 0 ? (ushort)0 : g.Rng.Next(r))
        {
            Pod = true,
            Dqk = g.IsDqk,
            Cotab = true,
            PodMemory = g.Memory,
        };
        if (g.Recalc is { } recalc)
            spells.PodRecalc = (flag, c) => recalc.Abilities(c, (byte)flag);
        spells.Event += (c, _, ev) => TempleLine(g, c, ev, spells.PodLineText);
        spells.Targets.Add(who);
        g.Effects.Cells.Spell = (byte)spell; // DS:A7D5
        spells.Routine(spell, who);
        return true;
    }

    /// <summary>A routine's line: the member's name and the message of its event.</summary>
    private static void TempleLine(PodGame g, EclCharacter c, EffectEvent ev, string? podLine = null)
    {
        // a routine's own line (FightSpells.PodLineText, its pieces joined; s188 lane T), else the event's key
        string text = podLine is { } key
            ? string.Concat(key.Split('+').Select(k => Text(g, k, "")))
            : ev == EffectEvent.Healed
                ? Text(g, HealedKey(c), "is healed")
                : Text(g, $"CombatMsg.{ev}", ev.ToString());
        g.Player.Print(c.NameInText + " " + text, true);
        g.Player.WaitKey();
    }

    /// <summary>PoD <c>tpov_00ec:296e</c>(creature), the heals' message (spell routines 3 <c>tpov_00bb:1dd6</c>, 58, 71, 62,
    /// 99, …): "is fully healed" (CS:294A) when HP 0x1FC equals the maximum 0xB2, else "is partially healed" (CS:295A),
    /// through <c>:1b08</c>(10, 1). The camp cast showed the event's name ("Healed") until s215.</summary>
    public static string HealedKey(EclCharacter c) =>
        c.FullyHealed ? "CombatMsg.FullyHealed" : "CombatMsg.PartiallyHealed";

    /// <summary>PoD <c>tpov_00e2:0104</c>(nil, effect, member) with the lock DS:A7DB as the temple sets it.</summary>
    private static void TempleRemoveEffect(PodGame g, EclCharacter c, byte id, bool locked)
    {
        byte before = g.Effects.Cells.Lock;
        if (locked)
            g.Effects.Cells.Lock = 1;
        try
        {
            if (c.Effects.FirstOrDefault(e => e[0] == id) is { } e)
                g.Effects.RemoveEffect(c, id, e);
        }
        finally
        {
            g.Effects.Cells.Lock = before;
        }
    }
}

using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// DKoK v1.10's monster AI (unit <c>tpov_004e</c>, docs/re/dkk-combat.md section 5): CoK's turn, step and weapon choice, with
/// PoD's spell choice (<see cref="PodAi.CastChoice"/>) in place of CoK's random picks.
/// </summary>
public sealed partial class MonsterAi
{
    /// <summary>The memorised spells the choice reads: bytes 1..0x49 of the caster part (byte 0 is not read).</summary>
    public const int DkkSpellSlots = 0x49;

    /// <summary>The script cell that forbids spells and items in a fight (DS:8C2D + 0xE5).</summary>
    public const ushort DkkNoMagicCell = 0x4BE5;

    /// <summary>
    /// <c>tpov_0089:10ab</c>(own side, target, attacker), PoD's <see cref="PodAim.CanTarget"/>: none for nil, any for itself;
    /// else the target's trigger 1 with the attacker as the current creature; not refused, a target of the attacker's own
    /// side is refused unless <paramref name="own"/>, and another runs the attacker's trigger 0 with its target set for the call.
    /// </summary>
    public static bool CanTargetDkk(Fight f, EclCharacter attacker, EclCharacter? target, bool own = false)
    {
        if (target is null)
            return false;
        if (ReferenceEquals(attacker, target))
            return true;
        var st = f.State;
        st.TargetBlocked = 0;
        var current = st.Current;
        st.Current = attacker;
        f.Effects.Trigger(TriggerTargetDefender, target, st);
        st.Current = current;
        if (st.TargetBlocked != 0)
            return false;
        if (target[FightRules.Hostile] == attacker[FightRules.Hostile] && !own)
        {
            st.TargetBlocked = 1;
            return false;
        }
        var rec = f.Record(attacker);
        var saved = rec.Other;
        rec.Other = target;
        f.Effects.Trigger(TriggerTargetAttacker, attacker, st);
        rec.Other = saved;
        return st.TargetBlocked == 0;
    }

    /// <summary><c>tpov_00cf:2913</c>(own side, range, c): the list of <see cref="EnemiesWithin"/>, or with
    /// <paramref name="own"/> the creatures of its own side (itself included).</summary>
    private static List<EclCharacter?> TargetsWithin(Fight f, EclCharacter c, int range, bool own) =>
        own ? [.. FightSearch.OwnSideNear(f, c, range)] : EnemiesWithin(f, c, range);

    /// <summary><c>tpov_004e:0251</c>: tries below the undead loaded (DS:DB7D), <see cref="DkkTurnUndead.Turns"/> and a
    /// target from row 13 down; then the turning.</summary>
    private static bool TryTurnUndeadDkk(Fight f, EclCharacter c)
    {
        sbyte limit = CokTurnUndead.RowLimit;
        if (f.Record(c)[NoTurning] >= f.CokUndeadLoaded || !DkkTurnUndead.Turns(c)
            || !CokTurnUndead.Target(f, f.CokTurn.Enemies(c), ref limit, out _))
            return false;
        DkkTurnUndead.Run(f, c, f.CokTurn);
        return true;
    }

    /// <summary>
    /// <c>tpov_004e:03ee</c>: the memorised spells (not 0, below 0x80, table byte 11 not 0) by the AI's priority (table byte
    /// 13), high to low; a spell goes before the first one of no higher priority (PoD <see cref="PodAi.SpellOrder"/>).
    /// Original bug, mended: the program begins at the second memorised byte (<paramref name="asProgram"/>), so the computer
    /// never casts the spell in the first.
    /// </summary>
    public static List<byte> SpellOrderDkk(EclCharacter c, SpellTable table, bool asProgram = false)
    {
        var list = new List<byte>();
        for (int k = asProgram ? 1 : 0; k <= DkkSpellSlots; k++)
        {
            byte s = c[CreatureField.SpellsMemorised + k];
            if (s == 0 || s >= 0x80 || table[s].WhenCast == 0)
                continue;
            int i = list.FindIndex(o => table[o].AiPriority <= table[s].AiPriority);
            list.Insert(i < 0 ? list.Count : i, s);
        }
        return list;
    }

    /// <summary><c>tpov_004e:056c</c>: the first of <see cref="SpellOrderDkk"/> (an entry equal to the one before it skipped)
    /// whose worth <see cref="PodAim.AreaWorth"/> is above 0; 0 for none.</summary>
    public static byte ChooseSpellDkk(EclCharacter c, PodAim aim, bool asProgram = false)
    {
        byte last = 0;
        foreach (byte s in SpellOrderDkk(c, aim.Spells, asProgram))
        {
            if (s == last)
                continue;
            last = s;
            if (aim.AreaWorth(c, s) > 0)
                return s;
        }
        return 0;
    }

    /// <summary>
    /// <c>tpov_004e:05d7</c>: $4BE5 = 0, a caster part, cast allowed (+1) and an NPC (byte 0x3E above 0x7E) or quick magic.
    /// With a spell chosen: 1d100 above 4 x (ranger + paladin + knight + fighter level) (a byte) and then 1d5 at most the
    /// spell's priority cast it (<c>tpov_0089:258e</c>); the answer is the cast's done byte.
    /// </summary>
    private bool CastChoiceDkk(Fight f, EclCharacter c)
    {
        if (f.DkkAim is not { } aim || f.Memory.Read(DkkNoMagicCell) != 0 || !DkkRecord.HasCaster(c.Record)
            || f.Record(c)[CombatRecord.CastAllowed] == 0 || (c[CombatRules.Npc] <= 0x7E && !f.State.QuickMagic))
            return false;
        byte spell = ChooseSpellDkk(c, aim, SpellListAsProgram);
        byte skip = (byte)((c[CreatureField.Levels + 4] + c[CreatureField.Levels + 3] + c[CreatureField.Levels + 7]
                            + c[CreatureField.Levels + 2]) * 4);
        return spell != 0 && D(f, 100) > skip && D(f, 5) <= aim.Spells[spell].AiPriority && f.Spells.CastAuto(f, c, spell);
    }
}

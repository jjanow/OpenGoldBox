using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// Pools of Darkness v1.10: lane R's recalculations and Restoration wired into the spell unit tpov_00bb and the effect
// engine's host calls (docs/re/pod-spells.md section 8; s176 lane E3).
public sealed partial class FightSpells
{
    /// <summary>PoD <c>tpov_00bb:4eb8</c> (spell 102, Restoration) on its target: lane R's <see cref="PodRestoration"/>.
    /// The PoD host wires it (<see cref="PodWire"/>); null: the routine is reported and skipped.</summary>
    public Func<EclCharacter, bool>? PodRestore { get; set; }

    /// <summary>PoD <c>tpov_00ec:2a6f</c>(creature, range, 0): the creature's enemies (the other side by 0x1EF) the area
    /// search lists around its square (<see cref="PodAim.NearList"/>, oracle-confirmed). Without the combat map: 0
    /// (reported).</summary>
    private int PodEnemiesNear(EclCharacter c, int range)
    {
        if (_fight is { Geometry: CombatMap } f)
            return new PodAim(f, Table).NearList(c, range, false).Count;
        Diag("PoD tpov_00ec:2a6f without the combat map: 0");
        return 0;
    }

    /// <summary>Binds the spells to a fight without a cast: a monster special's path (<c>EffectHandlers.CotabSpecialFight</c>) and the fight oracle's routine cases.</summary>
    internal void BindFight(Fight fight) => Bind(fight);

    /// <summary>PoD: the routines this file runs (<see cref="PodLateRoutine"/>).</summary>
    public static readonly HashSet<ushort> PodLate = [0x4EB8, 0x34AD];

    /// <summary>
    /// PoD <c>tpov_00bb:4eb8</c>, 102 Restoration: the first target DS:AD3B (no count test: an empty list reads a stale
    /// pointer, rule (b), skipped here) gets lane R's port (<see cref="PodRestoration.Restore(EclCharacter, PodTraining,
    /// PodRecalc)"/>, 300 oracle cases in <c>PodRecalcTests</c>).
    /// </summary>
    private bool PodLateRoutine(ushort r, int spell, EclCharacter caster)
    {
        if (r == 0x34AD) // PoD tpov_00bb:34ad 47, 64, 115 (FightSpells.PodFight.cs)
        {
            PodFireball(spell, caster);
            return true;
        }
        if (r != 0x4EB8) // PoD tpov_00bb:4eb8
            return false;
        if (Targets.Count == 0 || Targets[0] is not { } t)
            Diag("PoD tpov_00bb:4eb8 with no target (the program reads a stale DS:AD3B); skipped");
        else if (PodRestore is { } restore)
            restore(t);
        else
            Diag("(b) a host without that part: PoD Restoration tpov_00bb:4eb8 not wired; skipped");
        return true;
    }

    /// <summary>
    /// Wires PoD's spell unit and its effect engine to lane R's ports on one data segment:
    /// <list type="bullet">
    /// <item>the recalculation PoD <c>tpov_00e2:186e</c>(creature, mode) the routines call (<see cref="PodRecalc"/>) =
    /// <see cref="GoldBox.Core.Game.PodRecalc.Abilities(EclCharacter, byte)"/> (not the stat pass <c>tpov_00ec:0ebf</c>);</item>
    /// <item>the heal PoD <c>tpov_00e2:212c</c>(creature, amount, flag) of the routines (<see cref="PodHeal"/>) and of
    /// the handlers (<see cref="PodEffectSeams.Heal"/>) = <see cref="GoldBox.Core.Game.PodRecalc.Heal"/> (in a fight
    /// when DS:880C = 5, <see cref="InCombat"/>);</item>
    /// <item>Restoration <c>tpov_00bb:4eb8</c> (<see cref="PodRestore"/>), the experience of a level PoD
    /// <c>tpov_0102:12d1</c>(creature, level, class) (<see cref="PodTraining.ExperienceFor"/>) and the class pass PoD
    /// <c>tpov_0102:02f5</c> for the handlers' level drain;</item>
    /// <item>the item add PoD <c>tpov_00ec:19de</c>(creature, item): a copy of the 63 bytes appended to the list (the
    /// summoned hammer, id 28's handler 0x17). The ready <c>tpov_00aa:1845</c> is the handlers' host's own
    /// (<see cref="PodReady.ReadyInFight"/> on the current character).</item>
    /// </list>
    /// Seams already set are kept.
    /// </summary>
    public void PodWire(GoldBox.Core.Game.PodRecalc recalc)
    {
        var training = recalc.Training();
        PodRecalc ??= (mode, c) => recalc.Abilities(c, (byte)mode);
        PodHeal ??= (c, amount, flag) => GoldBox.Core.Game.PodRecalc.Heal(c.Record, amount, flag != 0, InCombat);
        PodRestore ??= c => PodRestoration.Restore(c, training, recalc);
        PodWireEffects(Effects, recalc, training);
    }

    /// <summary>The effect engine's part of <see cref="PodWire"/> (also for an engine without a spell unit: the
    /// explore host's).</summary>
    public static void PodWireEffects(EffectHandlers fx, GoldBox.Core.Game.PodRecalc recalc, PodTraining? training = null)
    {
        training ??= recalc.Training();
        var s = fx.PodSeams;
        fx.PodRecalculate ??= (mode, c) => recalc.Abilities(c, (byte)mode);
        s.Heal ??= (c, amount, flag) => GoldBox.Core.Game.PodRecalc.Heal(c.Record, amount, flag != 0, fx.InCombat);
        s.ClassRecalc ??= recalc.Class;
        s.LevelXp ??= (c, level, cls) => training.ExperienceFor(cls, level);
        s.AddItem ??= (c, item) => c.Items.Add((byte[])item.Clone());
        fx.PodWireLevelDrain(recalc.Segment(), training);
    }
}

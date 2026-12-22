using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// Lane s231-E2: the effect handlers that live in Death Knights' spell unit (tpov_00a3:5622 fills them into the handler table
// DS:BE7E + 4·id): 78 the thrown fireball, 85 the lightning breath, 90 / 100 / 104 the cone breaths (81 the charming gaze:
// EffectHandlers.Dkk.cs).
public sealed partial class EffectHandlers
{
    /// <summary>Runs the handler of <paramref name="id"/> when it is one of the spell unit's; false for every other id.</summary>
    internal bool DkkSpellUnitHandler(byte id, EclCharacter c, byte[]? node, bool removed)
    {
        _ = removed; // none of them reads it
        switch (id)
        {
            case 78:
                DkkThrownFireball(c);
                return true;
            case 85: // tpov_00a3:508c: CoK's tpov_00ba:50cf, the bolt its own (FightSpells.DkkBolt)
                CokLightningBreath(c, node);
                return true;
            case 90 or 100 or 104:
                DkkConeBreath(id, c, node);
                return true;
            default:
                return false;
        }
    }

    /// <summary>A status with its line, for the spell routines (<c>tpov_00c5:00c8</c>).</summary>
    internal void DkkDies(EclCharacter c, byte status, string text) => CotabDies(c, status, text);

    /// <summary>The breather or gazer turns to the first target, in both Krynn games: DKoK's slopes <c>tpov_0102:187e</c>, then <c>:0c6f</c>(0, 1,
    /// direction, creature); CoK's <c>tpov_00e6:34e9</c>, then <c>tpov_0116:0ad8</c>(0, 1, direction, creature), which stores the direction in the
    /// combat record's +9 (called by <c>tpov_00ba:4eea</c>, <c>:50cf</c>, <c>:5227</c>, <c>:546e</c>). The facing decides later attacks from behind.</summary>
    private void KrynnFaceTarget(Fight? f, FightSpells s, EclCharacter c)
    {
        if (f is null || s.Targets.Count == 0 || s.Targets[0] is not { } to || Map is not { } map || !map.OnMap(c) || !map.OnMap(to))
            return;
        f.Record(c)[CombatRecord.Facing] = (byte)map.DirectionTowardCotab(c, to);
        F.Posed?.Invoke(c);
    }

    /// <summary><c>tpov_00a3:4f97</c> (78): the whole cast <c>:1298</c> of Fireball by the computer (at casting level 15 while
    /// the creature has this effect, <see cref="FightSpells.DkkCasterLevel"/>); cast, the effect goes.</summary>
    private void DkkThrownFireball(EclCharacter c)
    {
        if (!InCombat) // Fireball is a combat-only spell (target kind 0)
            return;
        if (CotabSpecialFight(78) is not var (f, s) || f is null)
            return;
        if (s.CastNow(f, c, 0x2F, () => BreathPick(f, s, 0x2F)))
            RemoveEffect(c, 0x4E);
    }

    /// <summary>
    /// <c>tpov_00a3:51cc</c>: 90 acid (flags 0x30, 6 squares, 1 wide), 100 death (0x60, 8, 1), 104 fire (0x21, 9, 3). Three a fight
    /// (node +3 := 3 in the first round); the pick with spell 0x24, the cone; nothing when it holds a creature that is not
    /// an enemy; damage the breather's maximum hit points, half on a save of type 3; the turn ends.
    /// </summary>
    private void DkkConeBreath(byte id, EclCharacter c, byte[]? node)
    {
        if (node is not { Length: > 3 })
        {
            Diag($"(b) degenerate: Death Knights' breath {id} with no effect record; nothing done");
            return;
        }
        if (F.RoundCounter == 0)
            node[3] = 3;
        if (node[3] == 0)
            return;
        (byte flags, int length, int width, string text) = id switch
        {
            90 => ((byte)0x30, 6, 1, DkkSpellTexts.BreathesAcid),
            100 => ((byte)0x60, 8, 1, DkkSpellTexts.BreathesDeath),
            _ => ((byte)0x21, 9, 3, CokEffectTexts.BreathesFire),
        };
        F.DamageFlags = flags;
        if (CotabSpecialFight(id) is not var (f, s))
            return;
        var map = Geometry as CombatMap;
        var origin = map is not null && map.OnMap(c) ? map.Position(c) : ((int X, int Y)?)null;
        if (!BreathPick(f, s, 0x24))
            return;
        if (origin is not { } square)
        {
            Diag("(b) a host without that part (play wires it): Death Knights' breath needs the combat map; skipped");
            return;
        }
        s.CokCone(length, width, square);
        byte side = FightSearch.EnemySide(c);
        if (s.Targets.Count == 0 || s.Targets.Any(t => t is null || t[Hostile] != side))
            return;
        D4Line(c, text, true);
        KrynnFaceTarget(f, s, c);
        CotabFly(c, s.Targets[0], (fx, fy, tx, ty) => FlightAnimation.Ray(FlightAnimation.SpellBlock, fx, fy, tx, ty));
        byte damage = (byte)Math.Min(c.HpMax, 255); // a byte cell: docs/re/wide-hp.md section 3 point 2
        foreach (var t in s.Targets.ToList())
            if (t is not null)
                BreathDamage(t, damage, D4Save(t, 3, 0));
        node[3]--;
        D4End(c);
    }
}

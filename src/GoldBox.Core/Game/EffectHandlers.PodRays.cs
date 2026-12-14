using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// Pools of Darkness v1.10: the eye rays, effect id 0x75 (PoD's handler table DS:A7E6 + 4·0x75 = tpov_00a1:4c33, the
// combat unit; class 14, the monster's turn). Carried by the Beholder, the Elder Orb and the Death Tyrant (MON1SPC.DAX
// blocks 31, 94, 95). The routine is PodRays.Rays (500 oracle cases); this is its host on the fight's own pieces.
public sealed partial class EffectHandlers
{
    /// <summary>
    /// PoD <c>tpov_00a1:4c33</c>(…, var creature), id 0x75: <see cref="PodRays.Rays"/> in the attached fight. It runs on
    /// the engine's cells (the caller wraps it in <see cref="PodNested(Action)"/>), since the saves, the damage and the
    /// casts it makes run handlers of their own. Outside a fight the routine reads the creature's combat record (+0x1E7),
    /// which only a fight has: skipped with a diagnostic (class 14 runs only in a fight).
    /// </summary>
    private void PodEyeRays(EclCharacter c)
    {
        if (!InCombat || _attached is not { Spells: FightSpells s } f)
        {
            Diag("(b) a host without that part (play wires it): PoD's eye rays (id 0x75) need the fight; skipped");
            return;
        }
        if (Geometry is not CombatMap map || f.PodAim is not { } aim)
        {
            Diag("(b) a host without that part (play wires it): PoD's eye rays (id 0x75) need the combat map and the aim; skipped");
            return;
        }
        PodRays.Rays(new PodRayHost(this, f, s, map, aim, c), f, map, c);
    }

    /// <summary>The rays' calls out on this engine: the kit's aim (<see cref="PodAim.Search"/>), the map's distance, the
    /// handler line, the fight's flight, the saving throw, the status, the dice, the non-weapon damage and the AI's cast.</summary>
    private sealed class PodRayHost(EffectHandlers fx, Fight f, FightSpells s, CombatMap map, PodAim aim, EclCharacter creature)
        : IPodRayHost
    {
        private byte _picture = 0x11;

        // PoD tpov_00a1:3b4f(creature, 0xFF, relaxed 0, new target, own side 0)
        public bool Search(EclCharacter c, bool newTarget) => aim.Search(c, 0xFF, own: false, forceNew: newTarget, relaxed: false);

        // PoD tpov_00ec:2c22(creature, target); with no target the program reads through a nil pointer, the result unused
        public int Distance(EclCharacter c, EclCharacter? target) => target is null ? 0xFF : map.DistancePod(c, target);

        // PoD tpov_00ec:1b08(creature, text, 10, 1): CS:4BB2, 4BDC, 4C01, 4C1D (PodTextCatalog's ray block)
        public void Message(EclCharacter c, int ray) => fx.CotabLine(c, ray switch
        {
            1 => EffectTexts.CotabDisintegrateRay,
            2 => EffectTexts.CotabStoneRay,
            3 => EffectTexts.CotabDeathRay,
            _ => EffectTexts.CotabWoundsYou,
        }, 10, true);

        // PoD tpov_00ec:1e6d(0x11): the picture set 0x11's four frames; the flight shows frame 0 (1 frame)
        public void Picture(byte n) => _picture = n;

        // PoD tpov_00ec:1f07(from, to, 1, 0x1E): set n is COMSPR block n − 0x0D (0x0D the arrows' block 0, 0x10 the
        // spun missiles' block 3, as Curse's cells); the Client clamps PoD's ends (PodFlightEnds)
        public void Fly(int fromX, int fromY, int toX, int toY, byte frames, byte delay)
        {
            if (fx.F.Flight is { } fly)
                fly(FlightAnimation.Ray(_picture - 0x0D, fromX, fromY, toX, toY));
        }

        // PoD tpov_00e2:12c9(target, type, modifier)
        public bool Save(EclCharacter target, byte type, byte modifier) => fx.SavingThrow(target, type, (sbyte)modifier);

        // PoD tpov_00e2:0000(target, status, text): CS:4BCB, 4BF7, 4C13
        public void Afflict(EclCharacter target, byte status, int ray) =>
            fx.PodInflictStatus(target, status, PodStatusEvent(status), ray switch
            {
                1 => EffectTexts.CotabDisintegrated,
                2 => EffectTexts.CotabRayStoned,
                _ => EffectTexts.CotabRayKilled,
            });

        // PoD tpov_00e2:13bf(n, sides): DS:A7D6 = n, then the dice
        public int Dice(byte n, byte sides)
        {
            fx.PodSetDiceCount(n);
            return FightRules.Dice(fx._random, n, sides);
        }

        // PoD tpov_00e2:1d19(target, damage, 0, 0)
        public void Damage(EclCharacter target, int damage) => fx.PodNonWeaponDamage(target, (ushort)damage, 0, false);

        // PoD tpov_00bb:121c(var done, 1, 1, spell) for the current creature (the ray's owner on its turn), with the
        // AI's pick tpov_00a1:1f46 (as a spell begun earlier, PodKitAiCalls.CastBegun); the done byte is not read after
        public void Cast(int spell, ref byte done)
        {
            var caster = fx.Current ?? creature;
            s.PodCastNowAi(f, caster, spell);
        }

        public void Element(byte mask) => fx.F.DamageFlags = mask; // DS:A7D2
        public void Spell(byte spell) => fx.Cells.Spell = spell; // DS:A7D5
    }
}

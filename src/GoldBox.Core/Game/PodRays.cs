using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>What PoD's eye rays (<see cref="PodRays.Rays"/>) ask of the host: the rules of other units, the messages
/// and the drawing. docs/re/pod-combat-ai.md section 11.</summary>
public interface IPodRayHost
{
    /// <summary>PoD <c>tpov_00a1:3b4f</c>(creature, 0xFF, 0, new target, 0): the target search (found: the creature's
    /// target +9 set).</summary>
    bool Search(EclCharacter c, bool newTarget);
    /// <summary>PoD <c>tpov_00ec:2c22</c>(creature, target): the distance (asked with no target too).</summary>
    int Distance(EclCharacter c, EclCharacter? target);
    /// <summary>PoD <c>tpov_00ec:1b08</c>(creature, text, 0x0A, 1): ray <paramref name="ray"/>'s message (1..4: the texts
    /// at CS:4BB2, 4BDC, 4C01, 4C1D).</summary>
    void Message(EclCharacter c, int ray);
    /// <summary>PoD <c>tpov_00ec:1e6d</c>(0x11) then <c>:1f07</c>(from x, from y, to x, to y, 1, 0x1E) (PoD
    /// <c>tpov_00a1:4a85</c>): the ray's picture flown from the creature to the target.</summary>
    void Picture(byte n);
    void Fly(int fromX, int fromY, int toX, int toY, byte frames, byte delay);
    /// <summary>PoD <c>tpov_00e2:12c9</c>(target, type, modifier): the saving throw made (type 3 / 1 / 0, modifier 0).</summary>
    bool Save(EclCharacter target, byte type, byte modifier);
    /// <summary>PoD <c>tpov_00e2:0000</c>(target, status, text): the target's status set, with ray
    /// <paramref name="ray"/>'s second text (CS:4BCB, 4BF7, 4C13).</summary>
    void Afflict(EclCharacter target, byte status, int ray);
    /// <summary>PoD <c>tpov_00e2:13bf</c>(n, sides): the dice.</summary>
    int Dice(byte n, byte sides);
    /// <summary>PoD <c>tpov_00e2:1d19</c>(target, damage, 0, 0): the damage.</summary>
    void Damage(EclCharacter target, int damage);
    /// <summary>PoD <c>tpov_00bb:121c</c>(var done, 1, 1, spell): the creature casts the spell.</summary>
    void Cast(int spell, ref byte done);
    /// <summary>DS:A7D2, the element mask, written as the rays go (8 each round, 0x48 for the third ray): the saves and
    /// the damage read it (the magic-resistance and immunity tests).</summary>
    void Element(byte mask);
    /// <summary>DS:A7D5, the spell cell, written as the rays go (0x42 before the fourth ray's damage, the spell before
    /// its cast).</summary>
    void Spell(byte spell);
}

/// <summary>
/// PoD's eye rays, unit <c>tpov_00a1</c> (docs/re/pod-combat-ai.md section 11): the monster special PoD
/// <c>tpov_00a1:4c33</c> with its nested target search PoD <c>tpov_00a1:4aee</c> and ray flight PoD
/// <c>tpov_00a1:4a85</c> (Curse <c>tpov_008d:42f2</c> / <c>:4159</c>).
/// </summary>
public static class PodRays
{
    /// <summary>The spells cast after the four rays, in order (each once).</summary>
    public static readonly byte[] Spells = [0x54, 0x37, 0x15];


    /// <summary>
    /// PoD <c>tpov_00a1:4c33</c>(…, var creature): up to four rounds. The creature's target (+9) cleared and searched
    /// anew (<c>:4aee</c>: <see cref="IPodRayHost.Search"/>; found, the sight walk PoD <c>tpov_0130:03ec</c> from the
    /// creature's square to the target's with the range word d clears the not-in-sight flag, else it is 1). Each round:
    /// DS:A7D2 := 8; d := the distance to the target; with no target the rays end. The first ray not yet used whose reach
    /// holds d: d ≤ 2 ray 1 (save save type 3, status 8), d ≤ 3 ray 2 (type 1, status 7), d ≤ 4 ray 3 (DS:A7D2 := 0x48;
    /// type 0, status 6): the message, the ray flown, the target saves (type 0) or takes the status; d ≤ 5 ray 4: the
    /// message, the ray, DS:A7D5 := 0x42, damage 2d8 + 1; after each a new search (not a new target). When no ray is
    /// left in reach, the next of the spells 0x54, 0x37, 0x15 not yet cast is cast (DS:A7D5 := it) with the flag. The
    /// rounds go on while some are left and the creature has a target. `[?]` The first search's walk range is the
    /// frame's uninitialised word: the walk's limit 2 · word + 1 wraps at 16 bits (0x8000 gives 1), so it is unknown;
    /// the port takes 0xFFFF (a limit past any line).
    /// </summary>
    /// <returns>DS:A7D2 and DS:A7D5 as the rays leave them (8, or 0x48 after the third ray; the last spell or 0x42; null
    /// = untouched).</returns>
    public static (byte A7D2, byte? A7D5) Rays(IPodRayHost host, Fight fight, CombatMap map, EclCharacter creature)
    {
        byte used = 0, tries = 4, notInSight = 0;
        int d = 0xFFFF;
        byte a7d2 = 0;
        byte? a7d5 = null;
        var rec = fight.Record(creature);
        rec.Other = null;
        Search(host, map, creature, rec, true, ref d, ref notInSight);
        do
        {
            a7d2 = 8;
            host.Element(8);
            var target = rec.Other;
            d = (byte)host.Distance(creature, target);
            tries--;
            if (target is null)
                break;
            int ray = 0;
            if (d <= 2 && (used & 1) == 0)
                ray = 1;
            else if (d <= 3 && (used & 2) == 0)
                ray = 2;
            else if (d <= 4 && (used & 4) == 0)
                ray = 3;
            else if (d <= 5 && (used & 8) == 0)
                ray = 4;
            if (ray > 0)
            {
                if (ray == 3)
                {
                    a7d2 = 0x48;
                    host.Element(0x48);
                }
                used |= (byte)(1 << (ray - 1));
                host.Message(creature, ray);
                Flight(host, map, creature, target);
                if (ray < 4)
                {
                    byte type = ray switch { 1 => 3, 2 => 1, _ => 0 };
                    if (!host.Save(target, type, 0))
                        host.Afflict(target, (byte)(9 - ray), ray);
                }
                else
                {
                    a7d5 = 0x42;
                    host.Spell(0x42);
                    host.Damage(target, host.Dice(2, 8) + 1);
                }
                Search(host, map, creature, rec, false, ref d, ref notInSight);
            }
            else
            {
                for (int i = 0; i < Spells.Length; i++)
                    if ((used & (0x10 << i)) == 0)
                    {
                        a7d5 = Spells[i];
                        host.Spell(Spells[i]);
                        host.Cast(Spells[i], ref notInSight);
                        used |= (byte)(0x10 << i);
                        break;
                    }
            }
        } while (tries > 0 && rec.Other is not null);
        return (a7d2, a7d5);
    }

    /// <summary>PoD <c>tpov_00a1:4aee</c>(new target): the flag := 1; found, the walk from the creature's square to the
    /// target's within d (written back to d) clears it.</summary>
    private static void Search(IPodRayHost host, CombatMap map, EclCharacter creature, CombatRecord rec, bool newTarget,
        ref int d, ref byte notInSight)
    {
        notInSight = 1;
        if (!host.Search(creature, newTarget) || rec.Other is not { } t)
            return;
        var (tx, ty) = map.Position(t);
        var (x, y) = map.Position(creature);
        if (map.PodSightWalk(x, y, ref tx, ref ty, ref d))
            notInSight = 0;
    }

    /// <summary>PoD <c>tpov_00a1:4a85</c>(0x11): the picture 0x11 flown from the creature's square to the target's.</summary>
    private static void Flight(IPodRayHost host, CombatMap map, EclCharacter creature, EclCharacter target)
    {
        host.Picture(0x11);
        var (x, y) = map.Position(creature);
        var (tx, ty) = map.Position(target);
        host.Fly(x, y, tx, ty, 1, 0x1E);
    }
}

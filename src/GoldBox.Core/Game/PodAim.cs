using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Pools of Darkness v1.10's fight aiming for the AI (unit <c>tpov_00a1</c>, docs/re/pod-combat-ai.md): the worth of a
/// creature as a spell's target (PoD <c>tpov_00a1:3e58</c>), the same around a target for a spell with an area (PoD
/// <c>tpov_00a1:41ef</c>), PoD's new aim at the best square for an area spell (PoD <c>tpov_00a1:4334</c>) and the target
/// pick (PoD <c>tpov_00a1:1f46</c> with its aim <c>:1e3e</c> / <c>:1cf8</c>). It reads PoD's 510-byte records
/// (<see cref="CreatureLayout.Pod"/>) by their offsets (<see cref="PodFightRecord"/>), the slots of the fight's
/// <see cref="CombatMap"/>, the combat record's target (PoD +9, <see cref="CombatRecord.Other"/>) and the spell table
/// (DS:651A + 16·id). Checked: <c>tools/scripts/pod_combat_ai_oracle.py</c> (PodCombatAiProgramTests).
/// </summary>
public sealed partial class PodAim(Fight fight, SpellTable spells)
{
    public Fight Fight { get; } = fight;
    public SpellTable Spells { get; } = spells;

    /// <summary>[Seam] PoD <c>tpov_00bb:0d5b</c>(spell), the spell's range (another unit); null = <see cref="SpellRange"/>.</summary>
    public Func<int, byte>? RangeSeam { get; set; }

    /// <summary>[Seam] PoD <c>tpov_00ec:2a6f</c>(creature, range, own side): the count of the creature's enemies (own side:
    /// its side's creatures) within range; null = <see cref="NearList"/>'s count.</summary>
    public Func<EclCharacter, int, bool, int>? EnemiesNearSeam { get; set; }

    /// <summary>[Seam] PoD <c>tpov_0130:08d7</c>(x, y, radius, 0xFF, size), the area search around a square (DS:A6E2 + 3k,
    /// count DS:A6E4); null = the map's own search (<see cref="CombatMap.PodAreaSearch"/>, filter 0xFF).</summary>
    public Func<int, int, int, int, IReadOnlyList<EclCharacter>>? AreaSeam { get; set; }

    /// <summary>PoD <c>tpov_0130:08d7</c>(x, y, radius, 0xFF, size): <see cref="AreaSeam"/>, else the map's search
    /// (<see cref="CombatMap.PodAreaSearch"/>) and its listed creatures in order.</summary>
    public IReadOnlyList<EclCharacter> AreaList(int x, int y, int radius, int size)
    {
        if (AreaSeam is { } seam)
            return seam(x, y, radius, size);
        Map.PodAreaSearch(x, y, radius, 0xFF, size);
        return Map.TargetCreatures();
    }

    /// <summary>PoD <c>tpov_0130:03ec</c>(x, y, var tx, var ty, var range) as PoD <c>tpov_00a1:4334</c> calls it: the walk
    /// from the aimed square (x, y) toward the current creature's (tx, ty); <see cref="SightSeam"/>, else the map's
    /// walk (<see cref="CombatMap.PodSightWalk"/>; the vars are copies, thrown away).</summary>
    public bool Sight(int x, int y, int tx, int ty, int range) =>
        SightSeam is { } seam ? seam(x, y, tx, ty, range) : Map.PodSightWalk(x, y, ref tx, ref ty, ref range);

    /// <summary>The spell's range, PoD <c>tpov_00bb:0d5b</c> (seam).</summary>
    public byte SpellRange(int spell) => RangeSeam?.Invoke(spell) ?? 1;

    private CombatMap Map => (CombatMap)Fight.Geometry;
    private EclCharacter Current => Fight.State.Current ?? throw new InvalidOperationException("no current creature");

    /// <summary>The creature's square and icon size from its slot (PoD <c>tpov_0135:0ca2</c> / PoD <c>tpov_0135:0cca</c> / PoD <c>tpov_0135:0cf2</c>, the slot by PoD <c>tpov_0135:0d1a</c>).</summary>
    public (int X, int Y) Square(EclCharacter c) => Map.SlotPosition(Map.Slot(c));
    public int Size(EclCharacter c) => Map.SlotSize(Map.Slot(c));

    /// <summary>PoD <c>tpov_00ec:29f3</c>: the side opposite the creature's (1 when its side byte +0x1EF is 0, else 0).</summary>
    public static byte OtherSide(EclCharacter c) => (byte)(c[FightRules.Hostile] == 0 ? 1 : 0);

    /// <summary>The side a spell's AI targets: the caster's own (+0x1EF) for a spell whose table byte 14 is 0, else the
    /// other side (PoD <c>tpov_00a1:41ef</c>, <c>:1cf8</c>, <c>:4334</c>).</summary>
    public byte TargetSide(EclCharacter caster, int spell) =>
        Spells[spell].Offensive == 0 ? caster[FightRules.Hostile] : OtherSide(caster);

    /// <summary>
    /// PoD <c>tpov_00a1:3e58</c>(target, spell, side): the AI's worth of <paramref name="t"/> as the target of
    /// <paramref name="spell"/>. −10 when its side (+0x1EF) is not <paramref name="side"/>. Else 1 or 0 by the spell
    /// (effects searched on the target unless said): 1 when neither the effect 1 nor an enemy within range 1
    /// (<see cref="EnemiesNearSeam"/>, the target's enemies); 0x2A the <b>current creature</b> without 0x31; 3, 0x3A, 0x47,
    /// 0x24 HP (+0x1FC) below the maximum (+0xB2); 0x60 race (+0xAD, signed) under 6 or +0x1A4 bit 2; 10 never; 0x41, 0x0F
    /// without 0x11; 0x15 level (+0x138) under 5 and without 0x35; 0x17, 0x31 race under 6, +0x1A5 bit 2 and without
    /// 0x34; 0x25 with 0x21; 0x2B with 0x24; 0x2F, 0x40, 0x4A, 0x73 without 0x5D; 0x33 without 6; 0x4C, 0x6E +0x1A5 bit 8
    /// clear; 0x3D, 0x52 always; 0x44 +0x1A5 bit 0x10 clear; 0x5E, 0x78, 0x51 +0x1A5 bit 2; 0x54 without 0x5C; 0x5B level
    /// under 6; any other: the spell's effect (table byte 10) 0, or the target without it. Then a worth of 1 drops to 0
    /// when the spell's level (byte 1) is under 5 and the target has 0x39, under 4 and it has 0x3F, or +0x1EB is above 0x32.
    /// </summary>
    public sbyte Worth(EclCharacter t, int spell, byte side)
    {
        if (Fight.Dqk)
            return WorthDqk(t, spell, side); // 0x2902C (PodAim.Dqk.cs)
        if (Fight.Dkk)
            return WorthDkk(t, spell, side); // DKoK tpov_0089:3fd5 (PodAim.Dkk.cs)
        PodRecordView r = t.Record;
        if (r[PodFightRecord.Side] != side)
            return -10;
        var info = Spells[spell];
        bool w = spell switch
        {
            1 => !t.HasEffect(1) && (EnemiesNearSeam?.Invoke(t, 1, false) ?? NearList(t, 1, false).Count) == 0,
            0x2A => !Current.HasEffect(0x31),
            3 or 0x3A or 0x47 or 0x24 => t.Hp < t.HpMax,
            0x60 => !r.IsCreatureOrAbove || (r[0x1A4] & 2) != 0,
            10 => false,
            0x41 or 0x0F => !t.HasEffect(0x11),
            0x15 => r[0x138] < 5 && !t.HasEffect(0x35),
            0x17 or 0x31 => !r.IsCreatureOrAbove && (r[0x1A5] & 2) != 0 && !t.HasEffect(0x34),
            0x25 => t.HasEffect(0x21),
            0x2B => t.HasEffect(0x24),
            0x2F or 0x40 or 0x4A or 0x73 => !t.HasEffect(0x5D),
            0x33 => !t.HasEffect(6),
            0x4C or 0x6E => (r[0x1A5] & 8) == 0,
            0x3D => true,
            0x44 => (r[0x1A5] & 0x10) == 0,
            0x5E or 0x78 or 0x51 => (r[0x1A5] & 2) != 0,
            0x52 => true,
            0x54 => !t.HasEffect(0x5C),
            0x5B => r[0x138] < 6,
            _ => info.Effect == 0 || !t.HasEffect(info.Effect),
        };
        if (w)
        {
            if (info.Level < 5 && t.HasEffect(0x39))
                w = false;
            if (info.Level < 4 && t.HasEffect(0x3F))
                w = false;
            if (r[0x1EB] > 0x32)
                w = false;
        }
        return (sbyte)(w ? 1 : 0);
    }

    /// <summary>
    /// PoD <c>tpov_00a1:41ef</c>(target, spell), from the AI's cast choice (PoD <c>tpov_0062:0471</c>): the worth
    /// (<see cref="Worth"/>, side <see cref="TargetSide"/> of <paramref name="t"/>) of the target itself for a spell with
    /// no area (table byte 6 = 0); else of each creature the area search lists around the target's square (radius the
    /// spell's range, the target's icon size), in order, until one is worth it (above 0): the last worth, 0 for none.
    /// Fixed (original-bugs.md): for spell 1 the program's list is rebuilt under the walk by the worth's own search.
    /// </summary>
    public sbyte AreaWorth(EclCharacter t, int spell)
    {
        byte side = TargetSide(t, spell);
        if (Spells[spell].Area == 0)
            return Worth(t, spell, side);
        byte range = SpellRange(spell);
        var (x, y) = Square(t);
        var list = AreaList(x, y, range, Size(t));
        // The program walks DS:A6E2 live; the worth of spell 1 rebuilds that list (tpov_00ec:2a6f) under the walk, so
        // the next entries read are the target's enemies near it: an original bug, fixed (the walk keeps its list).
        sbyte w = 0;
        for (int i = 0; i < list.Count && w < 1; i++)
            w = Worth(list[i], spell, side);
        return w;
    }
}

public sealed partial class PodAim
{
    /// <summary>The first DS offset of <see cref="AreaShape"/>: DS:0A92, so that DS:0A9E + 3j + r (r 0..3, j −r..r) lands
    /// in its 25 bytes. The game's area spells have r 1..3 (byte 6 = 9..0x0B); r 4..6 would read past the table (text)
    /// (machine artifact, s193), here a half-width of 0.</summary>
    public const int AreaShapeDs = 0xA92, AreaShapeCentre = 0xA9E - AreaShapeDs, AreaShapeLength = 25;

    /// <summary>The spells PoD <c>tpov_00a1:4334</c> boxes by the area's own radius (the set at CS:42F4).</summary>
    public static readonly byte[] BoxedByRadius = [0x22, 0x65];
    /// <summary>The spells PoD <c>tpov_00a1:4334</c> spreads one way only, rows 0..r and columns x..x + half-width
    /// (the set at CS:4314).</summary>
    public static readonly byte[] OneWay = [0x22, 0x5B];

    /// <summary>The area shape table DS:0A92..0AAA (signed half-widths at DS:0A9E + 3·row + radius); program data the
    /// kit must carry (rule (b)); null = every half-width 0 (a test fallback).</summary>
    public byte[]? AreaShape { get; set; }

    /// <summary>[Seam] PoD <c>tpov_0130:03ec</c>(x, y, var tx, var ty, var range): the line from the square (x, y) to
    /// (tx, ty) within range is open; null = the map's walk (<see cref="Sight"/>). Arguments: x, y (the walk's start),
    /// tx, ty (its end), range.</summary>
    public Func<int, int, int, int, int, bool>? SightSeam { get; set; }

    /// <summary>[Seam] Byte 0x21 of the 1,024-byte global area ([DS:87F8] + 0x21; with it 0, spells 0x2F and 0x73 aim
    /// one square tighter). Null = 0.</summary>
    public Func<byte>? GlobalByte21 { get; set; }

    private sbyte Shape(int index)
    {
        int k = AreaShapeCentre + index;
        return AreaShape is { } s && k >= 0 && k < s.Length ? (sbyte)s[k] : (sbyte)0;
    }

    /// <summary>
    /// PoD <c>tpov_00a1:4334</c>(var result, spell), new in PoD: the AI's aim of an area spell (table byte 6 = 8 + r) at
    /// the square that catches the most worth. r = byte 6 − 8, one less for 0x2F / 0x73 when <see cref="GlobalByte21"/>
    /// is 0; R = r + the range (<see cref="SpellRange"/>), capped at 0x12, and when capped the grid is centred on the
    /// current creature's target (+9) instead of itself (nil: itself); a = R − r, the reach of the aimed square. A
    /// 37 × 37 signed grid round the centre sums, for every creature in play (+0x1EE) in the list order whose square lies
    /// within ±R of the centre (±a for <see cref="BoxedByRadius"/>), its <see cref="Worth"/> (side
    /// <see cref="TargetSide"/> of the current creature) over the squares that would catch it: rows j = −r..r (0..r for
    /// <see cref="OneWay"/>) and in each the columns x ± the shape's half-width (x..x + half-width one way), clipped to ±a
    /// of the centre. Then the squares ±a, x outer and y inner, are read: a sum above the best (or equal and above 0 with a
    /// 25 % chance, <c>tpov_00ec:0000</c>) that lies on the map (x 0..0x31, y 0..0x17) and is in sight
    /// (<see cref="SightSeam"/>, from the current creature's square within the range, the range asked again each time)
    /// becomes the best. Found when the best is above 0: the result's square; the result's creature is always nil.
    /// </summary>
    public bool AimArea(int spell, out (int X, int Y) square)
    {
        var cur = Current;
        var info = Spells[spell];
        byte side = TargetSide(cur, spell);
        byte r = Fight.Dqk ? DqkAreaRadius(spell, tight: false) : (byte)(info.Area - 8);
        if ((spell == 0x2F || spell == (Fight.Dkk ? DkkTightSpell : 0x73)) && (GlobalByte21?.Invoke() ?? 0) == 0)
            r--;
        EclCharacter? centre = null;
        byte big = (byte)(r + SpellRange(spell));
        byte reach = Fight.Dkk ? DkkReach : (byte)0x12; // DKoK tpov_0089:44f8 has a grid of 19 x 19
        if (big > reach)
        {
            big = reach;
            centre = Fight.Record(cur).Other;
        }
        byte a = (byte)(big - r);
        centre ??= cur;
        var (cxi, cyi) = Square(centre);
        sbyte cx = (sbyte)cxi, cy = (sbyte)cyi;
        bool boxed = !Fight.Dkk && BoxedByRadius.Contains((byte)spell),
            oneWay = Fight.Dqk ? boxed : !Fight.Dkk && OneWay.Contains((byte)spell);
        sbyte loX = (sbyte)(cx - (boxed ? a : big)), loY = (sbyte)(cy - (boxed ? a : big));
        sbyte inLoX = (sbyte)(cx - a), inLoY = (sbyte)(cy - a);
        sbyte hiX = (sbyte)(cx + big), hiY = (sbyte)(cy + big);
        sbyte inHiX = (sbyte)(cx + a), inHiY = (sbyte)(cy + a);
        var grid = new int[0x559]; // bytes in Pools and Death Knights, words in Dark Queen
        foreach (var p in Fight.List)
        {
            var (pxi, pyi) = Square(p);
            sbyte px = (sbyte)pxi, py = (sbyte)pyi;
            if (p[FightRules.InPlay] == 0 || px < loX || px > hiX || py < loY || py > hiY)
                continue;
            sbyte w = Worth(p, spell, side);
            sbyte j0 = oneWay ? (sbyte)0 : (sbyte)-r, j1 = (sbyte)r;
            if (j0 + py < inLoY)
                j0 = (sbyte)(inLoY - py);
            if (j1 + py > inHiY)
                j1 = (sbyte)(inHiY - py);
            for (int j = j0; j <= j1; j++)
            {
                sbyte half = Shape(3 * j + r);
                sbyte i0 = oneWay ? px : (sbyte)(px - half);
                sbyte i1 = (sbyte)(px + half);
                if (i0 < inLoX)
                    i0 = inLoX;
                if (i1 > inHiX)
                    i1 = inHiX;
                for (int i = i0; i <= i1; i++)
                {
                    int k = (i - cx) * 0x25 + (py + j - cy) + 0x2AC;
                    if ((uint)k < (uint)grid.Length) // always, with the game's rows (r 0..6); a byte 6 of 8 for 0x2F / 0x73 would read past it
                        grid[k] = Fight.Dqk ? grid[k] + w : (sbyte)(grid[k] + w);
                }
            }
        }
        var (ox, oy) = Square(cur);
        int best = 0;
        int bx = 0, by = 0;
        for (int di = -a; di <= a; di++)
            for (int dj = -a; dj <= a; dj++)
            {
                int at = di * 0x25 + dj + 0x2AC;
                int v = (uint)at < (uint)grid.Length ? grid[at] : 0;
                if (!(v > best || (v == best && v > 0 && Fight.Random(100) < 25)))
                    continue;
                byte range = SpellRange(spell);
                int x = cx + di, y = cy + dj;
                if (x < 0 || x > 0x31 || y < 0 || y >= 0x18)
                    continue;
                if (!Sight(x, y, ox, oy, range))
                    continue;
                bx = di;
                by = dj;
                best = v;
            }
        square = best > 0 ? ((sbyte)(cx + bx), (sbyte)(cy + by)) : default;
        return best > 0;
    }
}

/// <summary>PoD's 510-byte record offsets the fight's aiming reads (docs/re/pod-records.md; the combat record pointer
/// +0x1E7 holds the target at +9, here <see cref="CombatRecord.Other"/>).</summary>
public static class PodFightRecord
{
    public const int Effects = 0x143, Next = 0x1E3, Combat = 0x1E7, InPlay = 0x1EE, Side = 0x1EF;
}

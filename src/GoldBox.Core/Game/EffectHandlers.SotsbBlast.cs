using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// SotSB's handler of effect 0x64, Delayed Blast Fireball going off (tpov_00a4:30b1; docs/re/sotsb-spells.md section 11).
// Matched under emulation: sotsb_cast_oracle.py kind "blast", SotsbSpellProgramTests.
public sealed partial class EffectHandlers
{
    /// <summary>The area the bead's blast lists around its square (<c>tpov_0186:08d1</c>(x, y, 3, 0xFF, size 1)).</summary>
    public const int SotsbBlastRadius = 3;

    /// <summary>[Test seam] DS:67E7 not 5 though a fight is attached (the dispel oracle runs Dispel Magic in mode 0, where
    /// the blast handler does nothing).</summary>
    internal bool SotsbNotFightMode { get; set; }

    /// <summary>
    /// <c>tpov_00a4:30b1</c>(removed, record, var creature): only for the removal and in a fight (DS:67E7 = 5). The bead:
    /// the first node of the third list DS:8D8D whose caster is <paramref name="c"/> and whose number (+0x1C) is the
    /// record's param ÷ 16; none → nothing. Found: DS:87DD = 1; the level = magic-user level +0x116 + old magic-user level
    /// +0x11D × <c>tpov_0164:0d6b</c> (signed bytes, a byte; not the casting level the cast stored); the aim DS:8D8B /
    /// 8D8C = the bead's square; the targets DS:8C66 = every creature the area search <c>tpov_0186:08d1</c> lists within
    /// <see cref="SotsbBlastRadius"/> of it (both sides, the caster too); the redraw and a four-frame picture with the
    /// line "goes off" (display; the cue DS:19CC, tune 2, at <c>:325a</c> before the frames); the bead's square, when it was clouded (+0x11), gets back the body type (a body entry
    /// on it: <see cref="SotsbCloudBody"/>) or its kept terrain (+8); the node leaves the list; every list drawn again
    /// (<c>tpov_00a4:00dd</c>); DS:87D5 = 9; the damage level + level d6 (<c>tpov_0145:1211</c>, a byte), rolled once;
    /// each listed creature saves (<c>tpov_0145:1137</c>, type 4, modifier 0) and takes it through
    /// <c>tpov_0145:1d84</c>(saved, 2: half, damage); DS:87D5 = 0.
    /// </summary>
    private void SotsbBlastGoesOff(EclCharacter c, byte[]? node, bool removed)
    {
        if (!removed || !InCombat || SotsbNotFightMode)
            return;
        int n = (node is { Length: > 3 } ? node[3] : 0) >> 4;
        var bead = SotsbClouds3.FirstOrDefault(k => ReferenceEquals(k.Caster, c) && k.Index == n);
        if (bead is null)
            return;
        var calls = SotsbCalls;
        Cells.MultiTarget = 1;
        byte level = (byte)((sbyte)c[0x116] + (sbyte)c[0x11D] * (sbyte)EclMemory.SotsbSecondClassActive(c));
        var (x, y) = bead.Cell(SotsbCloud3Cells, 1);
        IReadOnlyList<EclCharacter> targets;
        if (Geometry is IFightTargetList tl)
            targets = [.. tl.Around(x, y, SotsbBlastRadius)];
        else
        {
            Diag("(b) a host without that part (play wires it): Delayed Blast Fireball's blast needs the combat map's target list; skipped");
            targets = [];
        }
        F.Sound.Cue(Sound.SoundCue.Damage); // :325a, cue DS:19CC (tune 2) after the redraw, before the four frames
        calls.Line(c, SotsbEffectTexts.BlastGoesOff64, 24, false);
        var map = Map;
        if (bead.Used[1] && map is not null)
        {
            var body = map.Bodies.LastOrDefault(b => b is not null && b.X == x && b.Y == y);
            SetCell(map, x, y, body is not null ? SotsbCloudBody(body, c) : bead.Under[1]);
        }
        SotsbClouds3.Remove(bead);
        if (map is not null)
            SotsbRedrawClouds(map);
        F.DamageFlags = 9;
        F.DamageDice = level; // tpov_0145:1211(6, level) sets DS:87D9
        byte damage = (byte)(level + calls.Roll(level, 6));
        foreach (var t in targets)
        {
            bool saved = calls.Save(t, 4, 0);
            calls.Damage(t, damage, 2, saved);
        }
        F.DamageFlags = 0;
    }
}

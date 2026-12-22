using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// SotSB's effect handlers 0x53 / 0x68, the monsters' breath (tpov_0113:61ae, set into DS:87E6 by the spell-table builder
// tpov_0113:67a1; docs/re/sotsb-spells.md section 12). Matched under emulation: sotsb_cast_oracle.py kind "breath".
public sealed partial class EffectHandlers
{
    /// <summary>The breaths' spell for the target pick DS:8A8E(var DS:90AA, ai 1, 0x3D).</summary>
    public const byte SotsbBreathPickSpell = 0x3D;

    /// <summary>
    /// <c>tpov_0113:61ae</c>(removed (not read), record, var creature), the breath of the carrier <paramref name="c"/>:
    /// the record's param (+3) becomes 3 when the round counter DS:8DC7 is 0 or the param is above 3; param 0 → nothing.
    /// Id 'S' (0x53): element DS:87D5 = 0x22, cone length 7, width 3, the word "cold"; id 'h' (0x68): element 0x21,
    /// length 9, width 3, "Fire". The target pick DS:8A8E(var DS:90AA, 1, 0x3D); none → nothing. The cone
    /// <c>tpov_0113:1910</c> from the carrier's square towards the aim; any target whose side +0x1A8 is not the
    /// carrier's foes' (<c>tpov_0151:2af8</c>: 1 for a carrier of side 0, else 0) → DS:90AA = 0 and nothing more; none
    /// listed → nothing. Else the line "breathes " + the word (<c>tpov_0151:173f</c>, row 10, the pause), the facing
    /// towards the first target (<c>tpov_0151:38c8</c>, <c>:0c8f</c>, <c>tpov_018b:0ab9</c>: display only), the delay
    /// and the missile (picture 0x1E); each target (not nil) saves (<c>tpov_0145:1137</c>, type 3, modifier 0) and takes
    /// the carrier's +0x70 through <c>tpov_0145:1d84</c>(saved, 2: half); the param − 1; the carrier's combat record
    /// cleared (<c>tpov_0151:2dec</c>). DS:87D5 is left as set.
    /// </summary>
    private void SotsbBreath(byte id, EclCharacter c, byte[]? node)
    {
        if (node is not { Length: > 3 })
        {
            Diag($"(b) degenerate: SotSB breath 0x{id:X2} without its record; nothing done");
            return;
        }
        if (F.RoundCounter == 0 || node[3] > 3)
            node[3] = 3;
        if (node[3] == 0)
            return;
        var calls = SotsbCalls;
        int length;
        string word;
        if (node[0] == 0x53)
        {
            F.DamageFlags = 0x22;
            length = 7;
            word = SotsbEffectTexts.Cold53;
        }
        else
        {
            F.DamageFlags = 0x21;
            length = 9;
            word = SotsbEffectTexts.Fire68;
        }
        if (!calls.Pick(c, SotsbBreathPickSpell, out _))
            return;
        var targets = calls.Cone(c, length, 3);
        byte foes = (byte)(c[0x1A8] == 0 ? 1 : 0);
        if (targets.Count == 0 || targets.Any(t => t[0x1A8] != foes))
            return;
        calls.Line(c, SotsbEffectTexts.Breathes + SotsbEffectTexts.Join + word, 10, true);
        calls.Redisplay(c);
        calls.Face(c, calls.Direction(c, targets[0]));
        calls.Missile(c, targets[0], 0x1E);
        foreach (var t in targets)
        {
            bool saved = calls.Save(t, 3, 0);
            calls.Damage(t, c.HpMax, 2, saved);
        }
        node[3]--;
        SotsbClearCombat(c);
    }
}

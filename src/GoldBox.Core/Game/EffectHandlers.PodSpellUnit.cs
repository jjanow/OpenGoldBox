using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// Pools of Darkness v1.10: the effect handlers that live in the spell unit tpov_00bb (docs/re/pod-spells.md section 6),
// put into the handler table DS:A7E6 by the spell-table builder tpov_00bb:6dfb (read off the program under emulation,
// s176 lane E2): 0x53, 0x54, 0x55, 0x60 → :6874 (the cone breaths), 0x5A → :652d (the poison breath), 0x5B → :6728 (the
// thrown lightning), 0x7C → :6b64. They are monster attacks in a fight (the in-fight pick DS:AB3E entry 0, the cone
// :1736, the bolt :3783 on the combat map), read and ported on Curse's helpers; compared in a fight against the program
// (tools/scripts/pod_spell_fight_oracle.py kind "handler", PodSpellFightTests, s185 lane G). The carrier comes by
// reference (var c: the callers pass the address of a record pointer). PodEffects (lane F) calls them through
// PodEffects.SpellUnit.
public sealed partial class EffectHandlers
{
    /// <summary>The PoD effect ids whose handler is in tpov_00bb (the spell-table builder's table entries).</summary>
    public static readonly IReadOnlyDictionary<int, string> PodSpellUnitHandlers = new Dictionary<int, string>
    {
        [0x53] = "tpov_00bb:6874", [0x54] = "tpov_00bb:6874", [0x55] = "tpov_00bb:6874", [0x60] = "tpov_00bb:6874",
        [0x5A] = "tpov_00bb:652d", [0x5B] = "tpov_00bb:6728", [0x7C] = "tpov_00bb:6b64",
    };

    /// <summary>The handlers of <see cref="PodSpellUnitHandlers"/>; false for another id.</summary>
    internal bool PodSpellUnitHandler(byte id, EclCharacter c, byte[] node, bool removed)
    {
        switch (id)
        {
            case 0x53 or 0x54 or 0x55 or 0x60: // PoD tpov_00bb:6874
                PodConeBreath(c, node);
                return true;
            case 0x5A: // PoD tpov_00bb:652d
                PodPoisonBreath(c, node);
                return true;
            case 0x5B: // PoD tpov_00bb:6728
                PodThrownLightning(c, node);
                return true;
            case 0x7C: // PoD tpov_00bb:6b64
                PodNested(() => Pod7C(c)); // its cells are the engine's, kept after it
                return true;
            case 0x75: // PoD tpov_00a1:4c33, the eye rays (the combat unit; EffectHandlers.PodRays.cs), on the engine's cells
                PodNested(() => PodEyeRays(c));
                return true;
        }
        return false;
    }

    /// <summary>The in-fight pick (DS:AB3E entry 0) for a PoD special; false without the fight.</summary>
    private (FightSpells S, bool Done)? PodSpecialPick(byte id, int spell)
    {
        if (CotabSpecialFight(id) is not var (f, s))
            return null;
        if (InCombat && f is not null && PodRolls)
            return (s, PodFightPick(f, s, spell)); // PoD tpov_00a1:1f46 (EffectHandlers.PodSpellPick.cs)
        return (s, CotabSpecialPick(f, s, spell));
    }

    /// <summary>The breather's square for the cone, or null with a diagnostic (no combat map).</summary>
    private (int X, int Y)? PodSquare(EclCharacter c, byte id)
    {
        if (Geometry is CombatMap map && map.OnMap(c))
            return map.Position(c);
        Diag($"(b) a host without that part (play wires it): PoD's handler 0x{id:X2} needs the combat map; skipped");
        return null;
    }

    /// <summary>
    /// PoD tpov_00bb:6874 (0x53, 0x54, 0x55, 0x60), the cone breaths: DS:A7DC = 1; in the first round (DS:AE8D = 0, the
    /// fight's round counter) or with a count (node +3) above 3 the count := 3; 0 → nothing. The damage is the breather's maximum
    /// hit points 0xB2; by the id: 0x53 / 0x54 element 0x21, width 3, length 9 (0x53's damage 24d10 + 12,
    /// <c>tpov_00e2:13bf</c>); 0x55 0x22, 3, 7; 0x60 0x20, 1, 6. The pick (spell 0x17); picked → the cone
    /// <c>:1736</c>; a listed target not of the breather's enemy side (<c>tpov_00ec:29f3</c>) cancels; with targets: the
    /// line, the flight, each target saves (type 3) and takes the damage (<c>tpov_00e2:1d19</c>, halved when saved);
    /// the count − 1; the actions end (<c>tpov_00ec:2cf6</c>). DS:A7DC = 0.
    /// </summary>
    private void PodConeBreath(EclCharacter c, byte[] node)
    {
        Cells.MultiTarget = 1;
        if (F.RoundCounter == 0 || node[3] > 3)
            node[3] = 3;
        if (node[3] == 0)
            return;
        ushort damage = (ushort)Math.Min(c.HpMax, 0x7FFF); // the signed damage word
        byte width = 1, length = 6;
        switch (node[0])
        {
            case 0x53 or 0x54:
                F.DamageFlags = 0x21;
                (width, length) = (3, 9);
                if (node[0] == 0x53)
                {
                    F.DamageDice = 0x18;
                    damage = (ushort)(FightRules.Dice(_random, 0x18, 10) + 12);
                }
                break;
            case 0x55:
                F.DamageFlags = 0x22;
                (width, length) = (3, 7);
                break;
            case 0x60:
                F.DamageFlags = 0x20;
                break;
        }
        var origin = PodSquare(c, node[0]);
        if (PodSpecialPick(node[0], 0x17) is not var (s, done) || !done || origin is null)
            return;
        s.PodCone(length, width, origin); // PoD tpov_00bb:1736
        byte enemy = c.Pools[0x1EF] == 0 ? (byte)1 : (byte)0;
        if (s.Targets.Any(t => t is not null && t.Pools[0x1EF] != enemy) || s.Targets.Count == 0)
            return;
        // the line tpov_00bb:6a2c: CS:686A + the element's word (:68d1 / :6911 / :6937), row 10, pause 1
        PodBreathHits(c, s, damage, node[0] switch
        {
            0x55 => "tpov_00bb:686a+tpov_00bb:6860",
            0x60 => "tpov_00bb:686a+tpov_00bb:6865",
            _ => "tpov_00bb:686a+tpov_00bb:685b",
        });
        node[3]--;
        FightRules.EndActions(F.Record(c));
        Cells.MultiTarget = 0;
    }

    /// <summary>
    /// PoD tpov_00bb:652d (0x5A), the poison breath (its line CS:651D is "breathes poison"; damage flags 0x20 as the
    /// acid cone 0x60's, read s189): DS:A7DC = 1; in the first round (DS:AE8D = 0) the count (node +3) := 3;
    /// 0 → nothing. The pick (spell 0x3D); picked → the cone <c>:1736</c> with length 3 and width 0xFF (as read); no
    /// target → nothing; DS:A7D2 = 0x20, the line, the flight, each target saves (type 3) and takes the breather's maximum
    /// hit points (halved when saved); the count − 1; the actions end. DS:A7DC = 0.
    /// </summary>
    private void PodPoisonBreath(EclCharacter c, byte[] node)
    {
        Cells.MultiTarget = 1;
        if (F.RoundCounter == 0)
            node[3] = 3;
        if (node[3] == 0)
            return;
        var origin = PodSquare(c, 0x5A);
        if (PodSpecialPick(0x5A, 0x3D) is not var (s, done) || !done || origin is null)
            return;
        s.PodCone(3, 0xFF, origin); // PoD tpov_00bb:1736
        if (s.Targets.Count == 0)
            return;
        F.DamageFlags = 0x20;
        PodBreathHits(c, s, (ushort)Math.Min(c.HpMax, 0x7FFF), "tpov_00bb:651d"); // its line :65d8, row 10, pause 1
        node[3]--;
        FightRules.EndActions(F.Record(c));
        Cells.MultiTarget = 0;
    }

    /// <summary>The breather turned to its first target after the line: PoD <c>tpov_0135:17f9</c>, then <c>:0baf</c>(0, 1, direction,
    /// creature), which stores it in the combat record's +8 (<c>tpov_00bb:661a</c>, <c>:67f7</c>, <c>:6a6e</c>; read s232 from the bytes, the
    /// decompiled text stops at the line). The facing decides later attacks from behind.</summary>
    private void PodFaceTarget(EclCharacter c, FightSpells s)
    {
        if (s.Targets.Count == 0 || s.Targets[0] is not { } to || Geometry is not CombatMap map || !map.OnMap(c) || !map.OnMap(to))
            return;
        int facing = map.DirectionTowardSotsb(c, to);
        F.Record(c)[CombatRecord.Facing] = Dqk && _attached is { } f ? f.DqkFacing(c, facing) : (byte)facing; // hers: a rooted one (0xD5) keeps to 2 (0x2ACCB); PoD's :17f9 is the same (PodCombatSquares.Direction)
        F.Posed?.Invoke(c);
    }

    private void PodBreathHits(EclCharacter c, FightSpells s, ushort damage, string line)
    {
        PodLine(c, new PodText(line).CatalogueKey); // tpov_00ec:1b08(breather, its text, 10, 1) (s188 lane T)
        PodFaceTarget(c, s);
        foreach (var t in s.Targets.ToList())
        {
            if (t is null)
                continue;
            bool saved = SavingThrow(t, 3, 0);
            PodNonWeaponDamage(t, damage, 2, saved);
        }
    }

    /// <summary>
    /// PoD tpov_00bb:6728 (0x5B), the thrown lightning: in the first round (DS:AE8D = 0) or with a count (node +3)
    /// above 3 the count := 3; 0 → nothing. DS:A7D2 = 0x24; the pick (spell 0x33); picked → the line, the flight, the bolt <c>:3783</c>(length 9,
    /// damage the thrower's maximum hit points, no bonus); the count − 1; the actions end.
    /// </summary>
    private void PodThrownLightning(EclCharacter c, byte[] node)
    {
        if (F.RoundCounter == 0 || node[3] > 3)
            node[3] = 3;
        if (node[3] == 0)
            return;
        F.DamageFlags = 0x24;
        if (PodSpecialPick(0x5B, 0x33) is not var (s, done) || !done)
            return;
        PodLine(c, new PodText("tpov_00bb:6715").CatalogueKey); // :67b5, row 10, pause 1 (s188 lane T)
        PodFaceTarget(c, s);
        F.Sound.AmigaWord(9); // PoD Amiga h0:34a5e: word 9 before the flight; DOS :6728 plays nothing (sound.md section 12)
        s.PodBoltFor(9, Math.Min(c.HpMax, 0x7FFF), false); // PoD tpov_00bb:3783
        node[3]--;
        FightRules.EndActions(F.Record(c));
    }

    /// <summary>
    /// PoD tpov_00bb:6b64 (0x7C): the pick (spell 0x0A); picked → DS:A7DC = 1, DS:A7D2 = 0x10, the line, the flight, then
    /// DS:A7D5 = 0x0A and spell 10's routine (DS:AB66, <c>tpov_00bb:1f4f</c>); DS:A7DC = 0.
    /// </summary>
    private void Pod7C(EclCharacter c)
    {
        if (PodSpecialPick(0x7C, 0x0A) is not var (s, done) || !done)
            return;
        Cells.MultiTarget = 1;
        F.DamageFlags = 0x10;
        PodLine(c, new PodText("tpov_00bb:6b5e").CatalogueKey); // :6bab, row 10, pause 1 (hers 0x549C3)
        PodFaceTarget(c, s); // :6bc2, :6bde
        Cells.Spell = 0x0A;
        s.Routine(0x0A, c);
        Cells.MultiTarget = 0;
        if (!MirrorAsProgram)
            Cells.Spell = 0; // the program leaves it, and weapon blows pass for a spell (original-bugs.md)
    }
}

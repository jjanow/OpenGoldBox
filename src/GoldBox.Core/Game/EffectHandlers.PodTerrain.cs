using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// The calls out of PoD's terrain check <c>tpov_00e2:0caf</c> (<see cref="EffectHandlers.TerrainPod"/>), each its own
/// routine; <see cref="EffectHandlers"/> implements them (the oracle test gives the program's answers).
/// </summary>
public interface IPodTerrainCalls
{
    /// <summary>PoD <c>tpov_0135:0d94</c>(creature, 8): the special square type under the creature (0 none).</summary>
    byte Scan(EclCharacter c);
    /// <summary>PoD <c>tpov_00e2:12c9</c>(creature, type, modifier): the saving throw, true when saved.</summary>
    bool Save(EclCharacter c, int type, int modifier);
    /// <summary>PoD <c>tpov_00e2:2039</c>(creature, id, minutes, param, on-remove, save negates, saved, text).</summary>
    void AddWithMessage(EclCharacter c, byte id, ushort minutes, byte param, bool saved, EffectEvent message, string text);
    /// <summary>PoD <c>tpov_00e2:00bd</c>: the handler of <paramref name="id"/> with the record (null = nil).</summary>
    void Handler(byte id, EclCharacter c, byte[]? node);
    /// <summary>The line "lost a spell" (<c>tpov_00ec:1b08</c>, row 12), the spell leaves (<c>tpov_00ec:186d</c>) and the
    /// actions end (<c>tpov_00ec:2cf6</c>).</summary>
    void SpellLost(EclCharacter c);
    /// <summary>The line "is Poisoned" (<c>tpov_00ec:1b08</c>, row 10) and the pause <c>root:047F:0D1A</c>.</summary>
    void Poisoned(EclCharacter c);
    /// <summary>PoD <c>tpov_00e2:13e5</c>(creature, id, minutes, param, on-remove): the effect added, no message.</summary>
    void AddEffect(EclCharacter c, byte id, ushort minutes, byte param, bool onRemove);
    /// <summary>PoD <c>tpov_00e2:0000</c>(creature, status, "is killed").</summary>
    void Dies(EclCharacter c, byte status);
    /// <summary>PoD <c>tpov_00e2:04dd</c>(var creature, class).</summary>
    void Class(EclCharacter c, int cls);
    /// <summary>The line "is cut by knives" (row 10) and the pause.</summary>
    void Cut(EclCharacter c);
    /// <summary>PoD <c>tpov_00e2:1d19</c>(creature, damage, 0, 0), non-weapon damage
    /// (<see cref="EffectHandlers.PodNonWeaponDamage"/>).</summary>
    void Damage(EclCharacter c, ushort damage);
}

public sealed partial class EffectHandlers : IPodTerrainCalls
{
    /// <summary>The calls out of <see cref="TerrainPod"/>; null = this engine's own.</summary>
    public IPodTerrainCalls? PodTerrainCalls { get; set; }

    /// <summary>PoD DS:A7DC: set while the terrain check runs (<c>tpov_00e2:0caf</c>: 1 at <c>:0cc3</c>, 0 at
    /// <c>:1121</c>). It is the multi-target cell (<see cref="EffectCells.MultiTarget"/>, set by the spells' area
    /// routines), and its one reader is Mirror Image's handler <c>tpov_007c:0903</c> (<c>:093a</c>; a scan of every
    /// overlay unit finds no other): with it set, an image takes the terrain's damage only when the cloud's spell
    /// (DS:A7D5: 34, 91, 101) has table byte DS:6528 + 16·spell = 0. The check also leaves the cell 0, clearing a cast's
    /// flag, as the program does.</summary>
    public bool PodInTerrain
    {
        get => Cells.MultiTarget != 0;
        private set => Cells.MultiTarget = (byte)(value ? 1 : 0);
    }

    /// <summary>PoD's record bytes the terrain check reads: +0x13A (Stinking Cloud passes a creature with it set) and the
    /// kind byte +0x1A5 (bits 0x18: no Stinking Cloud; bit 0x10: no Cloudkill).</summary>
    public const int PodTerrainSkip = 0x13A, PodKindByte = 0x1A5;

    /// <summary>
    /// PoD's terrain check <c>tpov_00e2:0caf</c>(end of round, save, creature) (Curse's <c>tpov_00e3:0e47</c> with PoD's
    /// squares; docs/re/pod-combat.md section 5). Only for a creature in play: DS:A7DC = 1; the special square under it
    /// (<c>tpov_0135:0d94</c>, direction 8); nothing on none, or on Stinking Cloud when <paramref name="endOfRound"/>
    /// (the end of round passes 1; the menu's Move and the AI's step 0); the view redrawn on it unless in view (display).
    /// <list type="bullet">
    /// <item>0x1D Stinking Cloud: DS:A7D5 = 34; unless +0x13A is set, effect 0x1F is on it or the kind byte has 0x18: a
    /// save (type 0, modifier 0); made: coughing 0x1E for 1d4 + 1 with "starts to cough", then, when 0x1E is on it, its
    /// handler with a nil record (the program passes its earlier 0x1F search, not found) and, with a spell being cast
    /// (combat +0), the spell lost (line, the spell leaves, actions end); failed: nausea 0x1F for 1d4 + 1 with "chokes
    /// and gags", then its handler with the record found. (SotSB gives coughing 1 minute and makes the cloud's caster
    /// current; PoD does neither: it saves and puts back DS:9CEE unchanged.)</item>
    /// <item>0x1C Cloudkill: DS:A7D5 = 91; in play and the kind byte without 0x10: by the highest level +0x138
    /// (unsigned) 0..4 dies; 5 unless a save at −4; 6 unless a save; above: DS:A7D2 = 0x88 and 1d10 non-weapon damage
    /// (<c>tpov_00e2:1d19</c>). To die: "is Poisoned" and the pause, effect 0x37 (0 minutes, 0xFF), status 6 "is
    /// killed".</item>
    /// <item>0x1B Blade Barrier: DS:A7D5 = 101, DS:A7D2 = 8, DS:A7D8 = 0xFF; class 9 on it; still in play with DS:A7D8 not
    /// 0 and, with <paramref name="save"/>, a failed save (type 4, modifier 0): "is cut by knives" and the pause, 8d8
    /// non-weapon damage.</item>
    /// </list>
    /// DS:A7DC = 0.
    /// </summary>
    public void TerrainPod(EclCharacter c, FightState fight, bool endOfRound, bool save)
    {
        _fight = fight;
        TerrainPod(c, endOfRound, save);
    }

    /// <summary><see cref="TerrainPod(EclCharacter, FightState, bool, bool)"/> on the fight state bound last.</summary>
    public void TerrainPod(EclCharacter c, bool endOfRound, bool save)
    {
        if (c[InPlay] == 0)
            return;
        var calls = PodTerrainCalls ?? this;
        PodInTerrain = true;
        byte kind = calls.Scan(c);
        if (kind != 0 && (kind != CombatMap.PodStinkingCloud || !endOfRound))
        {
            if (kind == CombatMap.PodStinkingCloud)
            {
                Cells.Spell = 0x22;
                if (c.PoolsRecord[PodTerrainSkip] == 0 && FindEffect(c, 0x1F) is null && !(Dqk && FindEffect(c, 143) is not null) && (c.PoolsRecord[PodKindByte] & 0x18) == 0)
                {
                    bool saved = calls.Save(c, 0, 0);
                    if (saved)
                    {
                        ushort minutes = (ushort)(Dice(1, 4) + 1);
                        calls.AddWithMessage(c, 0x1E, minutes, 0xFF, saved, EffectEvent.Coughing, EffectTexts.Coughs);
                        if (FindEffect(c, 0x1E) is not null)
                        {
                            calls.Handler(0x1E, c, null);
                            if (F is { } f && f.Record(c)[CombatRecord.SpellCast] > 0)
                                calls.SpellLost(c);
                        }
                    }
                    else
                    {
                        ushort minutes = (ushort)(Dice(1, 4) + 1);
                        calls.AddWithMessage(c, 0x1F, minutes, 0xFF, saved, EffectEvent.EffectGained, EffectTexts.Nausea);
                        if (FindEffect(c, 0x1F) is { } node)
                            calls.Handler(0x1F, c, node);
                    }
                }
            }
            else if (kind == CombatMap.PodCloudkill)
            {
                Cells.Spell = 0x5B;
                if (c[InPlay] != 0 && (c.PoolsRecord[PodKindByte] & 0x10) == 0)
                {
                    byte level = c[CreatureField.LevelHighest];
                    if (level <= 4 || (level == 5 && !calls.Save(c, 0, -4)) || (level == 6 && !calls.Save(c, 0, 0)))
                    {
                        calls.Poisoned(c);
                        calls.AddEffect(c, 0x37, 0, 0xFF, false);
                        calls.Dies(c, 6);
                    }
                    else if (level > 6)
                    {
                        F.DamageFlags = 0x88;
                        calls.Damage(c, Dice(1, 10));
                    }
                }
            }
            else if (kind == CombatMap.PodBladeBarrier)
            {
                Cells.Spell = 0x65;
                F.DamageFlags = 8;
                F.PendingDamage = 0xFF;
                calls.Class(c, 9);
                if (c[InPlay] != 0 && F.PendingDamage != 0 && (!save || !calls.Save(c, 4, 0)))
                {
                    calls.Cut(c);
                    calls.Damage(c, Dice(8, 8));
                }
            }
        }
        PodInTerrain = false;
        if (Dqk && DqkOnAcid(c)) // 0x08399 asks nothing else: also of one the cloud has just felled
        {
            F.DamageFlags = 0; // 0x083A0: BEBD = 0x100, a bit above the low byte that nothing asks for
            calls.Damage(c, Dice(1, 6));
        }
    }

    // ---- IPodTerrainCalls on this engine ------------------------------------------------------------------------------

    byte IPodTerrainCalls.Scan(EclCharacter c) => Map is { } map ? (byte)map.ProbePod(c, CombatTables.Center).Special : (byte)0;

    bool IPodTerrainCalls.Save(EclCharacter c, int type, int modifier) => SavingThrow(c, type, modifier);

    void IPodTerrainCalls.AddWithMessage(EclCharacter c, byte id, ushort minutes, byte param, bool saved,
        EffectEvent message, string text) =>
        AddEffectWithMessage(c, id, minutes, param, false, 0, saved, message, text);

    void IPodTerrainCalls.Handler(byte id, EclCharacter c, byte[]? node) => CallHandler(id, c, node, false);

    void IPodTerrainCalls.SpellLost(EclCharacter c)
    {
        var rec = F.Record(c);
        FightSpells.RemoveSpell(c, rec[CombatRecord.SpellCast], KeepCastSpells);
        FightRules.EndActions(rec);
    }

    void IPodTerrainCalls.Poisoned(EclCharacter c) => Emit(c, EffectEvent.Poisoned);

    void IPodTerrainCalls.AddEffect(EclCharacter c, byte id, ushort minutes, byte param, bool onRemove) =>
        AddEffect(c, id, minutes, param, onRemove);

    void IPodTerrainCalls.Dies(EclCharacter c, byte status) => InflictStatus(c, status, EffectEvent.PoisonKilled);

    void IPodTerrainCalls.Class(EclCharacter c, int cls) => Trigger(cls, c, F);

    void IPodTerrainCalls.Cut(EclCharacter c) { }

    void IPodTerrainCalls.Damage(EclCharacter c, ushort damage) => PodNonWeaponDamage(c, damage, 0, false);
}

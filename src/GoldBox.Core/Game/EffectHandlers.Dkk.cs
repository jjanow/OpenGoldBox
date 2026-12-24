using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>Text keys of DKoK's own effect handlers: Pascal strings of its data segment (<c>DkkTextCatalog</c>).</summary>
public static class DkkEffectTexts
{
    public const string Dispelled = "EffectMsg.DkkDispelled", // DS:1E29 (handler 34)
        ResistsDispel = "EffectMsg.DkkResistsDispel", // DS:1E3E (handler 34)
        Drained = "EffectMsg.DkkDrained", // DS:1EBD (handlers 67, 68)
        DrainDies = "EffectMsg.DkkDrainDies", // DS:1ED2
        DrainCollapses = "EffectMsg.DkkDrainCollapses", // DS:1EE7
        Smoke = "EffectMsg.DkkSmoke", // DS:1F50 (handler 106)
        Gazes = "EffectMsg.DkkGazes", // DS:22CD (handler 81)
        WordAcid = "EffectMsg.DkkWordAcid", // DS:22E3 (handler 90)
        WordDeath = "EffectMsg.DkkWordDeath", // DS:22EE (handler 100)
        BreathesAcid = CokEffectTexts.Breathes + "+" + WordAcid, // two strings, joined as CokEffectTexts.BreathesFire
        BreathesDeath = CokEffectTexts.Breathes + "+" + WordDeath;

    /// <summary>Every single key.</summary>
    public static readonly IReadOnlyList<string> All =
        [Dispelled, ResistsDispel, Drained, DrainDies, DrainCollapses, Smoke, Gazes, WordAcid, WordDeath];
}

// Death Knights of Krynn v1.10's own effect handlers (tpov_0068; 81 in tpov_00a3; 78, 85, 90, 100, 104: EffectHandlers.DkkE2.cs), read from the dkok110
// project (docs/re/dkk-effects.md). Arguments (var creature, node, removed). Calls out: tpov_00c5:10f8 SavingThrow, :1257
// AddEffect, :1f86 AddEffectWithMessage, :01c6 RemoveEffect, :1c52 NonWeaponDamage, :00c8 CotabDies, :11e8 Dice, :1233
// DamageDiceRoll; tpov_00cf:1a21 the line, :2bac EndActions, :17c4 the spell lost. Oracle:
// tools/scripts/dkk_effects_oracle.py (DkkEffectsTests).
public sealed partial class EffectHandlers
{
    /// <summary>The program's byte arithmetic (hit points wrapping at 256 in 76, 84, 87, 101 and the level drain). Oracle
    /// tests only: play adds on the int hit points (docs/re/original-bugs.md).</summary>
    internal bool DkkFaithfulBytes { get; init; }

    private void DkkHandler(byte id, EclCharacter c, byte[]? node, bool removed)
    {
        switch (id)
        {
            case 2: // :0124
                if (InCombat && !removed && DkkOther(c, id) is { } o2 && !D4Save(o2, 1, 0))
                    DkkAdd(o2, 6, 3, 0, false, 0, false, CokEffectTexts.Stunned);
                return;
            case 4: // :0219
                if (!removed && Current is { } a4 && (a4[CreatureField.CreatureTypeFlags] & 1) != 0)
                    F.AttackRoll -= 7;
                return;
            case 13: // :04a5
                DkkAc(c, -2);
                return;
            case 21: // :05bf: CoK's silence, then the spell being cast is lost
                if (!InCombat)
                    return;
                DkkNoCasting(c, EffectEvent.Silenced);
                DkkSpellLost(c);
                return;
            case 30: // :09d5: no floor under the armour class (CoK 0x32)
                if (!InCombat)
                    return;
                DkkNoCasting(c, EffectEvent.Coughing);
                RecalculateStats(c);
                DkkAc(c, -2);
                if (ReferenceEquals(c, Current))
                    Emit(c, EffectEvent.PanelRedrawn);
                return;
            case 32: // :0a7e
                if (!removed && (c[CreatureField.CreatureTypeFlags] & 0x40) != 0 && FindEffect(c, 0x18) is null)
                {
                    F.TargetBlocked = 1;
                    F.AttackRoll -= 4;
                }
                return;
            case 34: // :0aee
                DkkDispelEvil(c, removed);
                return;
            case 37: // :0d5e
                if (InCombat && F.Record(c)[CombatRecord.Initiative] == 0)
                {
                    F.TargetBlocked = 1;
                    F.AttackRoll = -1;
                }
                return;
            case 48: // :0f4f: DS:6A89 + 16 x spell, the save type byte
                DkkAc(c, 1);
                if (Cells.Spell == 0 || SpellTable is { } t48 && t48[Cells.Spell].SaveType != 4)
                    Cells.SaveRoll++;
                return;
            case 57: // :1044
                DkkAc(c, -4);
                return;
            case 58: // :1063
                foreach (byte e in (ReadOnlySpan<byte>)[0x0B, 0x23, 0x34, 0x3D, 0x6F])
                    Nullify(e);
                return;
            case 59: // :108d
                if (Cells.Spell != 0 && CotabSpellLevel(Cells.Spell) < 5)
                    Nullify(0);
                return;
            case 60: // :10b4
                DkkAc(c, 4);
                return;
            case 65: // :1228
                if ((F.DamageFlags & 4) != 0)
                    F.PendingDamage = 0;
                return;
            case 66: // :123d
                if (Current is { } a66 && !((sbyte)(MissileOf(a66) is { } w66 ? w66[0x32] : (byte)0) >= 3) && !DkkStrongBlow(a66))
                    F.PendingDamage = 0;
                return;
            case 67: // :1815
            case 68: // :1836
                if (DkkOther(c, id) is { } o67)
                    DkkDrain(o67, id - 66);
                return;
            case 70: // :186e
                if (CokAroundOf(c, id) is not { } fire)
                    return;
                foreach (var t in fire.Skip(1).ToList())
                {
                    F.DamageFlags = 1;
                    D4Damage(t, DamageDiceRoll(1, 6), false);
                }
                return;
            case 74: // :1bff
                if (InCombat && F.Record(c).Other is { } o74)
                {
                    F.DamageFlags = 0;
                    byte d74 = DamageDiceRoll(2, 6);
                    BreathDamage(o74, d74, D4Save(o74, 4, 0));
                }
                return;
            case 75: // :1c64
                if ((F.DamageFlags & 2) != 0)
                    F.PendingDamage = F.DamageCell(F.PendingDamage << 1);
                return;
            case 76: // :1c7e
                if ((F.DamageFlags & 1) == 0)
                    return;
                if ((F.DamageFlags & 8) != 0)
                    DkkHeals(c, F.PendingDamage);
                Nullify(0);
                return;
            case 80: // :1f6b
                Nullify(0x23);
                return;
            case 81: // tpov_00a3:4fd3
                DkkCharmGaze(c);
                return;
            case 83: // :1f79
                if ((F.DamageFlags & 6) != 0)
                    F.PendingDamage >>= 1;
                return;
            case 84: // :1f9c
                if (c.Hp < c.HpMax)
                    DkkGain(c, 3);
                return;
            case 87: // :2005
                if ((F.DamageFlags & 9) == 9)
                    DkkHeals(c, F.PendingDamage);
                else if ((F.DamageFlags & 4) != 0)
                    DkkSlows(c, 3);
                Nullify(0);
                return;
            case 92: // :2162
                Nullify(0x6F);
                return;
            case 93: // :2170: DS:9AAD + 16 x type, the item type's byte 7
                if (Current is { } a93 && MissileOf(a93) is { } w93 && Items is { } types && types[w93[0x2E], 7] < 2)
                    F.PendingDamage >>= 1;
                return;
            case 101: // :22bc
                if ((F.DamageFlags & 0xC) == 0xC)
                    DkkHeals(c, F.DamageDice);
                else if ((F.DamageFlags & 3) != 0 && (F.DamageFlags & 8) != 0)
                    DkkSlows(c, Dice(2, 6));
                Nullify(0);
                return;
            case 106: // :2448
                DkkSmoke(c);
                return;
            case 107: // :25bb: everything but "added in a fight" is the removal
                CotabBerserk(c, node, removed || !InCombat);
                return;
            case 108: // :26e0
                F.PendingDamage = F.DamageCell(F.PendingDamage - 2);
                F.AttackRoll -= 2;
                return;
            case 110: // :26f8: the paladin's level
                if (removed)
                    c[CreatureField.CureDiseaseUses] = (byte)((sbyte)c[CreatureField.Levels + 3] / 5 + 1);
                return;
            case 117: // :286b
                if (!InCombat || removed || DkkOther(c, id) is not { } o117)
                    return;
                if ((o117[CreatureField.CreatureTypeFlags] & 2) != 0)
                    F.PendingDamage = F.DamageCell(F.PendingDamage << 1);
                else if (o117[CreatureField.UndeadTurnIndex] != 0)
                    CotabDies(o117, 8, CokDisrupted);
                return;
        }
    }

    /// <summary>The carrier's target (combat record +0x0A). None: the program goes on with 0000:0000; nothing done here.</summary>
    private EclCharacter? DkkOther(EclCharacter c, byte id)
    {
        var o = F.Record(c).Other;
        Cells.Other = o;
        if (o is null)
            Diag($"(b) degenerate: DKoK handler {id} with no other creature reads 0000:xxxx; nothing done");
        return o;
    }

    private static void DkkAc(EclCharacter c, int by)
    {
        c[CreatureField.Ac] = (byte)(c[CreatureField.Ac] + by);
        c[CreatureField.AcRear] = (byte)(c[CreatureField.AcRear] + by);
    }

    /// <summary>A blow that hurts without a magic weapon (66): race 7 (monster) up with highest level 4 up.</summary>
    private static bool DkkStrongBlow(EclCharacter a) => (sbyte)a[CreatureField.Race] >= 7 && (sbyte)a[CreatureField.LevelHighest] >= 4;

    private void DkkNoCasting(EclCharacter c, EffectEvent message)
    {
        var rec = F.Record(c);
        if (rec[CombatRecord.ItemUseAllowed] != 0)
            Emit(c, message);
        rec[CombatRecord.ItemUseAllowed] = 0;
        rec[CombatRecord.CastAllowed] = 0;
    }

    /// <summary>A spell being cast (combat record +0) is lost ("lost a spell", row 12) and the actions end (21, the
    /// stinking cloud).</summary>
    private void DkkSpellLost(EclCharacter c)
    {
        var rec = F.Record(c);
        if (rec[CombatRecord.SpellCast] == 0)
            return;
        CokD4Trace?.Invoke("line", c, [EffectTexts.CotabLostSpell, 12, true]);
        CotabLine(c, EffectTexts.CotabLostSpell, 12, true);
        FightSpells.RemoveSpell(c, rec[CombatRecord.SpellCast], KeepCastSpells);
        D4End(c);
    }

    private void DkkAdd(EclCharacter t, byte id, ushort minutes, byte param, bool onRemove, byte negates, bool saved, string text)
    {
        CokD4Trace?.Invoke("add", t, [(int)id, (int)minutes, (int)param, onRemove, (int)negates, saved, text]);
        AddEffectWithMessage(t, id, minutes, param, onRemove, negates, saved, null, text);
    }

    private void DkkDispelEvil(EclCharacter c, bool removed)
    {
        if (removed || !InCombat || DkkOther(c, 34) is not { } o)
            return;
        if ((o[CreatureField.CreatureTypeFlags] & 1) == 0 || D4Save(o, 4, 0))
        {
            D4Line(o, DkkEffectTexts.ResistsDispel, true);
            return;
        }
        CokD4Trace?.Invoke("status", o, [8, DkkEffectTexts.Dispelled]);
        CotabDies(o, 8, DkkEffectTexts.Dispelled);
        RemoveEffect(c, 4);
        RemoveEffect(c, 0x22);
    }

    /// <summary>"is healed" (row 10, pause) and the hit points, at most the maximum (76, 87, 101).</summary>
    private void DkkHeals(EclCharacter c, int hp)
    {
        D4Line(c, EffectTexts.HealedBy62, true);
        DkkGain(c, hp);
    }

    private void DkkGain(EclCharacter c, int hp)
    {
        if (!DkkFaithfulBytes)
        {
            c.Hp = Math.Min(c.Hp + hp, c.HpMax);
            return;
        }
        byte b = (byte)(c[CreatureField.Hp] + hp);
        c[CreatureField.Hp] = Math.Min(b, c[CreatureField.HpMax]);
    }

    /// <summary>Slow 0x2A (param 255, no removal call) and "is Slowed" (87, 101).</summary>
    private void DkkSlows(EclCharacter c, ushort minutes)
    {
        AddEffect(c, 0x2A, minutes, 0xFF, false);
        D4Line(c, EffectTexts.Slowed, true);
    }

    /// <summary>
    /// <c>:2448</c> (106): of the enemies within 1 square without 0x6C, the first with the highest THAC0 byte + attacks x
    /// (6 x dice + damage bonus), above 0, saves (type 3) or is "blinded by smoke" (0x6C, permanent, removal call).
    /// </summary>
    private void DkkSmoke(EclCharacter c)
    {
        if (CokAroundOf(c, 106) is not { } around)
            return;
        EclCharacter? best = null;
        int most = 0;
        foreach (var t in around.Skip(1))
        {
            if (t[Hostile] == c[Hostile] || FindEffect(t, 0x6C) is not null)
                continue;
            int worth = (short)(t[CreatureField.Thac0] + t[CreatureField.Attacks]
                * (t[CreatureField.Dice] * 6 + (sbyte)t[CreatureField.DamageBonus]));
            if (worth > most)
                (best, most) = (t, worth);
        }
        if (best is not null)
            DkkAdd(best, 0x6C, 0, 0, true, 1, D4Save(best, 3, 0), DkkEffectTexts.Smoke);
    }

    /// <summary><c>tpov_00a3:4fd3</c> (81): the pick (spell 10), "gazes!" (row 10, pause), the flight to the aim (4 frames),
    /// DS:BE70 = 10 and Charm Person's routine on the targets picked. The program leaves the cell at 10 until the next cast, so a
    /// weapon hit passes for a first-level spell: a globe (59) stops it. Cleared here (docs/re/original-bugs.md;
    /// <see cref="MirrorAsProgram"/> keeps it).</summary>
    private void DkkCharmGaze(EclCharacter c)
    {
        if (CotabSpecialFight(81) is not var (f, s) || !BreathPick(f, s, 10))
            return;
        D4Line(c, DkkEffectTexts.Gazes, true);
        KrynnFaceTarget(f, s, c);
        if (Map is { } map && map.OnMap(c))
        {
            var (x, y) = map.Position(c);
            F.Flight?.Invoke(FlightAnimation.Gaze(x, y, (sbyte)(byte)s.Aim.X, (sbyte)(byte)s.Aim.Y));
        }
        Cells.Spell = 10;
        if (Current is { } cur)
            s.Routine(10, cur);
        if (!MirrorAsProgram)
            Cells.Spell = 0;
    }

    /// <summary>
    /// DKoK's terrain <c>tpov_00c5:0c65</c>(moved, c) for a creature in play, on what its probe <c>tpov_0102:0e33</c> flagged:
    /// a stinking cloud square and a deadly one. Stinking, after a step, not undead, without 0x1F and 0x63: a save (type 0);
    /// failed: nausea 0x1F for 1d4 + 1 minutes and its handler; saved: coughing 0x1E for as long, its handler, and a spell
    /// being cast is lost. Deadly, moved or not: highest level 0..4 dies, 5 saves at -4, 6 at 0, higher nothing.
    /// </summary>
    internal void TerrainDkk(EclCharacter c, bool moved, bool stinking, bool deadly)
    {
        var calls = CotabTerrainCalls ?? this;
        if (stinking && moved && c[CreatureField.UndeadTurnIndex] == 0 && FindEffect(c, 0x1F) is null && FindEffect(c, 0x63) is null)
        {
            bool saved = calls.Save(c, 0, 0);
            ushort minutes = (ushort)(Dice(1, 4) + 1);
            if (saved)
            {
                calls.AddWithMessage(c, 0x1E, minutes, 0xFF, false, 0, true, EffectEvent.Coughing, EffectTexts.Coughs);
                if (FindEffect(c, 0x1E) is not null)
                {
                    calls.Handler(0x1E, c, null);
                    DkkSpellLost(c);
                }
            }
            else
            {
                calls.AddWithMessage(c, 0x1F, minutes, 0xFF, false, 0, false, EffectEvent.EffectGained, EffectTexts.Nausea);
                if (FindEffect(c, 0x1F) is { } node)
                    calls.Handler(0x1F, c, node);
            }
        }
        if (!deadly || c[InPlay] == 0)
            return;
        bool dies = (sbyte)c[CreatureField.LevelHighest] switch
        {
            >= 0 and <= 4 => true,
            5 => !calls.Save(c, 0, -4),
            6 => !calls.Save(c, 0, 0),
            _ => false,
        };
        if (!dies)
            return;
        calls.Poisoned(c);
        calls.AddEffect(c, 0x37, 0, 0xFF, false);
        calls.Dies(c, 6);
    }
}

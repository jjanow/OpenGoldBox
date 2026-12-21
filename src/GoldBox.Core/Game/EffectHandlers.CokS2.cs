using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// CoK v1.2's effect handlers of lane S2 (s222): the tpov_0065 variants that still fell back to Curse's ports with a
// "[?] a CoK variant not ported" note (ids 15, 23, 34, 35, 44, 62, 63), each read from CoK's routine (cok12) beside
// Curse's partner (cotab13). Oracle: tools/scripts/cok_effects_e3_oracle.py (CokEffectsE3Tests). Cells as group D2's.
public sealed partial class EffectHandlers
{
    /// <summary>CoK's effects removed when a creature drops (<c>tpov_00db:1440</c>: <c>tpov_00db:01e9</c> on the 16 ids
    /// at DS:0DB4..0DC3, read from the v1.2 program, then a creature with 0x4D whose NPC byte +0xE7 is 0xB3 goes to the
    /// party side, +0x18A = 0; <see cref="RemoveEffectsHp0"/>). Curse's list (<see cref="Fight.CotabDroppedEffects"/>)
    /// had 19 ids, several of them ids CoK's table gives other effects.</summary>
    public static readonly byte[] CokDroppedEffects =
        [0x03, 0x0B, 0x15, 0x17, 0x1B, 0x1E, 0x1F, 0x33, 0x34, 0x35, 0x5B, 0x6A, 0x6B, 0x6F, 0x76, 0x77];

    /// <summary>[Test seam] The heal <c>tpov_00db:21ea</c> (answers healed) and the add with message
    /// <c>tpov_00db:20f7</c> of this file's handlers are only traced (<see cref="CokD4Trace"/> "heal", "addmsg"), as the
    /// E3 oracle traps them; the damage <c>tpov_00db:1db7</c> follows <see cref="CokD4DamageTraced"/>.</summary>
    internal bool CokS2Traced { get; set; }

    /// <summary>
    /// The program's way for Spiritual Hammer (id 23, <c>tpov_0065:07b5</c>): the new hammer is never readied (see
    /// <see cref="CokSpiritualHammer"/>). False: the fix. Oracle tests only.
    /// </summary>
    internal bool CokHammerAsProgram { get; set; }

    /// <summary>Lane S2's hook in <see cref="CokDispatch"/>: true when <paramref name="routine"/> is one of this file's
    /// (then it ran).</summary>
    private bool CokS2(uint routine, EclCharacter c, byte[]? node, bool removed)
    {
        byte param = node is { Length: > 3 } ? node[3] : (byte)0;
        switch (routine)
        {
            case 0x006505C3: // tpov_0065:05c3 (id 15; Curse tpov_0064:03bc)
                CokSlowDrain(c, 0x0F, param);
                return true;
            case 0x006507B5: // tpov_0065:07b5 (id 23), Spiritual Hammer (Curse tpov_0064:0583)
                CokSpiritualHammer(c, removed);
                return true;
            case 0x00650D19: // tpov_0065:0d19 (id 34), disease: CoK handlers 43 and 44 (tpov_00db:01a8) with the same
                             // arguments (Curse tpov_0064:0a87 calls its 0x2B and 0x2C; the ids are the same)
                CallHandler(0x2B, c, node, removed);
                CallHandler(0x2C, c, node, removed);
                return true;
            case 0x00650D7C: // tpov_0065:0d7c (id 35), Confusion (Curse tpov_0064:09d9)
                CokConfusion(c);
                return true;
            case 0x00651504: // tpov_0065:1504 (id 44; Curse tpov_0064:10c2)
                if (AddEffectIfNoLock(c, 0x2C, param, 10))
                {
                    if (c[Hp] < 2)
                    {
                        if (FindEffect(c, 0x1F) is null) // tpov_00e6:2447
                            AddEffect(c, 0x1F, 0, 0xFF, false); // tpov_00db:1285(0, 0xFF, 0, 0x1F)
                    }
                    else
                        CokOnePoint(c);
                }
                return true;
            case 0x00651ACD: // tpov_0065:1acd (id 62; Curse tpov_0064:1386): re-added for 60 minutes, then a 1-point
                             // heal tpov_00db:21ea(1, 1) and its message tpov_00e6:25f9
                if (AddEffectIfNoLock(c, 0x3E, param, 0x3C) && S2Heal(c, 1))
                    Emit(c, EffectEvent.Healed);
                return true;
            case 0x00651B18: // tpov_0065:1b18 (id 63), Minor Globe (Curse tpov_0064:13ca): a spell DS:6B33 whose level
                             // byte DS:31B4 + 16 × spell is below 4 does nothing (tpov_0065:009b(0))
                if (Cells.Spell != 0 && CotabSpellLevel(Cells.Spell) < 4)
                    Nullify(0);
                return true;
            default:
                return false;
        }
    }

    /// <summary><c>tpov_0065:05c3</c>: re-added (lock permitting, <c>tpov_0065:00ba</c>) for 10 minutes; HP +0x197
    /// above 1 → one point (<see cref="CokOnePoint"/>).</summary>
    private void CokSlowDrain(EclCharacter c, byte id, byte param)
    {
        if (AddEffectIfNoLock(c, id, param, 10) && c[Hp] > 1)
            CokOnePoint(c);
    }

    /// <summary>DS:6B31 = 0, <c>tpov_00db:1db7</c>(0, 0, 1) and, outside a fight (DS:4B49 ≠ 5), the party list
    /// <c>tpov_00e6:07ba</c>(current).</summary>
    private void CokOnePoint(EclCharacter c)
    {
        F.DamageFlags = 0;
        CokD4Trace?.Invoke("damage", c, [1, 0, false]);
        if (!CokD4DamageTraced)
            NonWeaponDamage(c, 1, 0, false);
        if (!InCombat)
            Emit(c, EffectEvent.HandlerDamageListed);
    }

    private bool S2Heal(EclCharacter c, int hp)
    {
        CokD4Trace?.Invoke("heal", c, [hp, true]);
        return CokS2Traced || RestoreHitPoints(c, hp, true);
    }

    private void S2AddMessage(EclCharacter c, byte id, ushort minutes, byte param, string text)
    {
        CokD4Trace?.Invoke("addmsg", c, [(int)id, (int)minutes, (int)param]);
        if (!CokS2Traced)
            AddEffectWithMessage(c, id, minutes, param, true, 1, false, EffectEvent.EffectGained, text);
    }

    /// <summary>
    /// <c>tpov_0065:0d7c</c>, Confusion: Curse's <see cref="CotabConfusion"/> with CoK's ids. 1d100 (<c>tpov_00db:1216</c>).
    /// 1–10: the first 0x23 leaves; combat record +0x10 = 1, AI +0x18B = 1, an NPC byte +0xE7 below 0x80 → 0xB3, the
    /// other creature +0x0A = nil; 0x6F for 10 minutes (param 0, removal call, a save negates) with its text (CS:0D4E).
    /// 11–60: its text (CS:0D58, <c>tpov_00e6:228c</c>) and the actions end (<c>tpov_0065:00f7</c>, id 27's routine).
    /// 61–80: 0x4D for 1 minute with the hostile byte +0x18A as param (CS:0D64), then CoK handler 77 (berserk,
    /// <see cref="CokBerserk"/>) with a nil record. 81–100: its text (CS:0D71). Last a saving throw
    /// <c>tpov_00db:113a</c>(type 4, − 2): saved, the first 0x23 leaves. (Curse used 0x8E and 0x89, ids CoK's table
    /// does not have.) The texts are Curse's keys (presentation).
    /// </summary>
    private void CokConfusion(EclCharacter c)
    {
        byte r = Dice(1, 100);
        if (r is >= 1 and <= 10)
        {
            RemoveEffect(c, 0x23);
            var rec = F.Record(c);
            rec[CombatRecord.Turned] = 1;
            c[CreatureField.AutoCombat] = 1;
            if (c[Npc] < 0x80)
                c[Npc] = 0xB3;
            rec.Other = null;
            S2AddMessage(c, 0x6F, 10, 0, EffectTexts.CotabRunsAway);
        }
        else if (r is >= 11 and <= 60)
        {
            CotabEffectMessage(c, EffectTexts.CotabConfused);
            FightRules.EndActions(F.Record(c));
        }
        else if (r is >= 61 and <= 80)
        {
            S2AddMessage(c, 0x4D, 1, c[Hostile], EffectTexts.CotabBerserk);
            CallHandler(0x4D, c, null, false);
        }
        else if (r is >= 81 and <= 100)
            CotabEffectMessage(c, EffectTexts.CotabEnraged);
        if (SavingThrow(c, 4, -2))
            RemoveEffect(c, 0x23);
    }

    /// <summary>
    /// <c>tpov_0065:07b5</c>, CoK's Spiritual Hammer: the first item of type 6 with 0x31 = 0x79 is looked for; removed →
    /// it leaves the list (<c>tpov_00e6:1697</c>). Not removed, none there and fewer than 16 items (+0x142): a new
    /// item (type 6, 0x30 = 6, 0x31 = 0x79, 0x32 = 1, power 0x17, kind 0x80) is appended (<c>tpov_00e6:178b</c>, a copy;
    /// the original is freed), then the program means to ready it (<c>tpov_00a8:1ea7</c>, <see cref="CokItems.Ready"/>,
    /// on the holder as the current character DS:6096, item +0x34 = 1) when no weapon is readied (+0x147 nil), and
    /// shows its line (CS:07A7, row 10). Last the holder's stats are recalculated (<c>tpov_00e6:0d20</c>).
    /// <b>Original bug, fixed:</b> the second search for the new hammer steps past it before testing, so it ends on
    /// the item after the hammer (nil: the hammer is the last) and Ready never runs; the hammer stays in the pack.
    /// Here it is readied when the holder has no weapon readied (<see cref="CokHammerAsProgram"/> keeps the program's
    /// way for the oracle tests; docs/re/original-bugs.md). Curse readied a freed copy instead (<see
    /// cref="CotabSpiritualHammer"/>).
    /// </summary>
    private void CokSpiritualHammer(EclCharacter c, bool removed)
    {
        var item = c.Items.FirstOrDefault(i => i[0x2E] == 6 && i[0x31] == 0x79);
        if (removed && item is not null)
        {
            CokD4Trace?.Invoke("drop", c, [item]);
            c.Items.Remove(item);
        }
        if (!removed && item is null && c[CreatureField.ItemCount] < 0x10)
        {
            var it = new byte[EclCharacter.ItemRecordSize];
            it[0x2E] = 6;
            it[0x30] = 6;
            it[0x31] = 0x79;
            it[0x32] = 1;
            it[0x3D] = 0x17;
            it[0x3E] = 0x80;
            CokD4Trace?.Invoke("drop2", c, [it]);
            c.Items.Add(it);
            if (!CokHammerAsProgram && Items is { } types && CokItems.Equipment(c, types)[0] is null)
                CokItems.Ready(c, it, CokItems.Equipment(c, types), (ty, b) => types[ty, b],
                    InCombat ? CokItems.FightMode : (byte)0,
                    (readied, x) => CokItems.Handler(c, readied, x, new CokItemCalls(this)));
            Emit(c, EffectEvent.GainsItem);
        }
        RecalculateStats(c);
    }
}

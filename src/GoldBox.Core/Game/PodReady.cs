using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>The calls out of PoD's item handler <see cref="PodReady.Handler"/> (PoD <c>tpov_00aa:1675</c>).</summary>
public interface IPodItemHandlerCalls
{
    /// <summary>PoD <c>tpov_00e2:00bd</c>(removed, item, record, id = item +0x3D) after DS:AE80 := 1: the item's effect
    /// handler (the effect table DS:A7E6, the host's), on ready (removed 0) and unready (removed 1) alike.</summary>
    void ItemEffect(byte[] record, byte[] item, bool removed);
    /// <summary>PoD <c>tpov_00e2:186e</c>(record, 0): the Strength recalculation (<see cref="PodRecalc.Abilities(byte[], List{byte[]}, List{byte[]}, byte)"/>).</summary>
    void Strength(EclCharacter c);
    /// <summary>PoD <c>tpov_00e2:0104</c>(nil, 0x17, record): effect 0x17 removed (<see cref="PodRecalc.RemoveEffect"/>).</summary>
    void RemoveEffect(EclCharacter c, byte id);
}

/// <summary>
/// Pools of Darkness v1.10's Ready / unready PoD <c>tpov_00aa:1845</c>(item) and its item handler PoD
/// <c>tpov_00aa:1675</c>(readied, item), on the current character DS:9CEE (docs/re/pod-town.md section 12). SotSB's
/// <c>tpov_0100:1c0f</c> / <c>:1a23</c> on PoD's record: hands 0x1DF, the 13 equipment pointers 0x1AB + 4k (the second
/// ring 0x1D3, arrows 0x1D7, bolts 0x1DB), the class mask 0x17B, computer-controlled 0x1F0; arrows are type 0x1E,
/// bolts 0x0C or 0x4A (two types, as PoD's stat recalculation <c>tpov_00ec:0ebf</c>). Confirmed under emulation:
/// <c>tools/scripts/pod_ready_oracle.py</c> (PodReadyProgramTests).
/// </summary>
public static class PodReady
{
    /// <summary>Record bytes: hands in use, class mask, computer-controlled, the fifth-level magic-user slots.</summary>
    public const int Hands = 0x1DF, ClassMask = 0x17B, Auto = 0x1F0, MageFifth = 0x193;
    /// <summary>DS:77BA: the fifth-level column of the magic-user gains (PodRecalc.MageGain + 5), level × 9.</summary>
    public const int MageFifthGains = 0x77BA;
    /// <summary>DS:880C's value in a fight.</summary>
    public const byte FightMode = 5;

    /// <summary>The refusal message PoD <c>tpov_00aa:1845</c> prints (PoD <c>tpov_00ec:1aac</c>, stub 00EC:007F), from the CS strings
    /// at <c>:1808</c> / <c>:1815</c> / <c>:1821</c> + the name / <c>:1830</c>.</summary>
    public enum Message { None, Cursed, WrongClass, AlreadyUsing, HandsFull, WrongOrder, KenderOnly, ThiefLevel }

    /// <summary>What Ready did: the refusal, the message shown and for <see cref="Message.AlreadyUsing"/> the item named.</summary>
    public readonly record struct Result(ReadyRefusal Refusal, Message Message, byte[]? InTheWay);

    /// <summary>
    /// PoD <c>tpov_00aa:1845</c>(item) on <paramref name="c"/> (the current character):
    /// <list type="bullet">
    /// <item>Readied (+0x34): cursed (+0x36) → "It's Cursed!"; else +0x34 := 0 and, for kind +0x3E above 0x7F, the
    /// handler with readied 0.</item>
    /// <item>Not readied, the code (the last test that fails wins): 3 when hands 0x1DF + the type's hands (ITEMS byte 1)
    /// are above 2; 2 when the type's slot (byte 0) 0..8 is taken, or slot 9 with the second ring slot 10 taken (the
    /// message names slot 9); type 0x1E with slot 11 taken → 2 naming slot 11; type 0x0C or 0x4A with slot 12 taken →
    /// 2 naming slot 12; the class bits (byte 13 AND 0x17B) none → 1. 0: +0x34 := 1 and the handler with readied 1.
    /// Messages: 1 "Wrong Class", 2 "already using " + the name of the item in the named slot (PoD
    /// <c>tpov_00ec:0484</c>), 3 "Your hands are full!" except in a fight (DS:880C = 5) for a computer-controlled
    /// character (0x1F0 ≠ 0).</item>
    /// </list>
    /// <paramref name="equipment"/>: the 13 slots as the last stat pass left them (<see cref="PodRecalc.Equipment"/>);
    /// <paramref name="table"/> reads the ITEMS table (type, byte).
    /// </summary>
    public static Result Ready(EclCharacter c, byte[] item, byte[]?[] equipment, Func<int, int, byte> table, byte mode,
        Action<bool, byte[]>? handler)
    {
        bool magic = item[0x3E] > 0x7F;
        PodRecordView r = c.Record;
        if (item[0x34] != 0)
        {
            if (item[0x36] != 0)
                return new(ReadyRefusal.Cursed, Message.Cursed, null);
            item[0x34] = 0;
            if (magic)
                handler?.Invoke(false, item);
            return new(ReadyRefusal.None, Message.None, null);
        }
        int t = item[0x2E];
        byte code = 0;
        if (r[Hands] + table(t, 1) > 2)
            code = 3;
        byte slot = table(t, 0);
        if (slot <= 8)
        {
            if (equipment[slot] is not null)
                code = 2;
        }
        else if (slot == 9 && equipment[10] is not null)
            code = 2;
        var own = r.IsDqk ? DqkItems.Refusal(c, item) : ReadyRefusal.None;
        if (own != ReadyRefusal.None)
            code = 4;
        if (t == 0x1E && equipment[11] is not null)
        {
            code = 2;
            slot = 11;
        }
        if (t is 0x0C or 0x4A && equipment[12] is not null)
        {
            code = 2;
            slot = 12;
        }
        if ((table(t, 13) & r[ClassMask]) == 0 && !(r.IsDqk && DqkItems.AnyClass(c, item)))
            code = 1;
        switch (code)
        {
            case 0:
                item[0x34] = 1;
                if (magic)
                    handler?.Invoke(true, item);
                return new(ReadyRefusal.None, Message.None, null);
            case 1:
                return new(ReadyRefusal.WrongClass, Message.WrongClass, null);
            case 2:
                // The program reads the far pointer at 0x1AB + 4 × (signed) slot: slots above 12 read past the 13
                // pointers (the table has none).
                return new(ReadyRefusal.SlotTaken, Message.AlreadyUsing, slot < equipment.Length ? equipment[slot] : null);
            case 4: // Dark Queen 0x5E515 (DqkItems.Refusal)
                return new(own, own switch
                {
                    ReadyRefusal.KenderOnly => Message.KenderOnly,
                    ReadyRefusal.ThiefLevel => Message.ThiefLevel,
                    _ => Message.WrongOrder,
                }, null);
            default:
                bool quiet = mode == FightMode && r[Auto] != 0;
                return new(ReadyRefusal.HandsFull, quiet ? Message.None : Message.HandsFull, null);
        }
    }

    /// <summary>
    /// PoD <c>tpov_00aa:1845</c>(item) in a fight (DS:880C = 5) on <paramref name="c"/>: <see cref="Ready"/> on the
    /// equipment slots of the last stat pass (<see cref="PodRecalc.Equipment"/>, the ITEMS table on lane R's data segment),
    /// the item handler <see cref="Handler"/> running the item's effect through the fight's handler unit (DS:AE80 := 1,
    /// PoD <c>tpov_00e2:00bd</c>). The AI's readying (PoD <c>tpov_0062:14e5</c>) and the handlers' host (the summoned
    /// hammer) call it; the caller shows the refusal.
    /// </summary>
    public static Result ReadyInFight(EclCharacter c, byte[] item, PodRecalc recalc, EffectHandlers fx) =>
        Ready(c, item, recalc.Equipment(c.Record), (t, b) => recalc.D(PodRecalc.ItemTable + t * 16 + b), FightMode,
            (readied, it) => Handler(c, readied, it, recalc.D, new FightHandlerCalls(fx, recalc, c)));

    /// <summary>The item handler's calls in a fight: the effect through the fight's handler unit, lane R's Strength pass
    /// and effect removal.</summary>
    private sealed class FightHandlerCalls(EffectHandlers fx, PodRecalc recalc, EclCharacter who) : IPodItemHandlerCalls
    {
        public void ItemEffect(byte[] record, byte[] item, bool removed)
        {
            fx.ItemFlag = 1; // DS:AE80
            fx.PodRun(item[0x3D], who, item, removed); // PoD tpov_00e2:00bd
        }
        public void Strength(EclCharacter c) => recalc.Abilities(c, 0); // PoD tpov_00e2:186e(0)
        public void RemoveEffect(EclCharacter c, byte id) => recalc.RemoveEffect(c, id);
    }

    /// <summary>
    /// PoD <c>tpov_00aa:1675</c>(readied, item) on <paramref name="c"/> (DS:9CEE), by the item's kind +0x3E AND 0x7F:
    /// <list type="bullet">
    /// <item>0: DS:AE80 := 1 and the item's effect <c>tpov_00e2:00bd</c> (removed = not readied).</item>
    /// <item>1, readied: the fifth-level magic-user slots 0x193 doubled (a byte). Unreadied: 0x193 rebuilt from the
    /// magic-user level (PoD <c>tpov_0102:1276</c>(5), capped to 2..29) as DS:77BA + level × 9, then the memorised spells
    /// 0x1E..0xAA (0..0x8C) of the magic-user's class (spell table DS:651A byte 0 = 2) and level 5 (byte 1) counted
    /// from 0, each past 0x193 forgotten (set 0). Dark Queen (0x5E2A7) takes the count from her own table by robe.</item>
    /// <item>3 and 5: the Strength recalculation <c>tpov_00e2:186e</c>(0).</item>
    /// <item>9, unreadied: effect 0x17 removed (<c>tpov_00e2:0104</c>). Other kinds: nothing.</item>
    /// </list>
    /// <paramref name="ds"/> reads the data segment (DS:77BA, DS:651A).
    /// </summary>
    public static void Handler(EclCharacter c, bool readied, byte[] item, Func<int, byte> ds, IPodItemHandlerCalls calls)
    {
        PodRecordView r = c.Record;
        switch (item[0x3E] & 0x7F)
        {
            case 0:
                calls.ItemEffect(r.Bytes, item, !readied);
                break;
            case 1 when r.IsDqk:
                DqkItems.Wizardry(c, readied, ds);
                break;
            case 1:
                if (readied)
                {
                    r[MageFifth] = (byte)(r[MageFifth] << 1);
                    break;
                }
                byte level = PodRecalc.Level(r, 5);
                r[MageFifth] = 0;
                if (level > 0x1D)
                    level = 0x1D;
                else if (level < 2)
                    level = 2;
                r[MageFifth] = (byte)(r[MageFifth] + (r.IsDqk ? PodRecalc.DqkMageFifth(r, ds) : ds(MageFifthGains + level * 9)));
                byte count = 0;
                for (int k = 0; k < (r.IsDqk ? DqkRecord.MemorisedCount : 0x8D); k++)
                {
                    byte s = r[0x1E + k];
                    if (s == 0 || ds(PodRecalc.Spells + s * 16) != 2 || ds(PodRecalc.Spells + s * 16 + 1) != 5)
                        continue;
                    count++;
                    if (count > r[MageFifth])
                        r[0x1E + k] = 0;
                }
                break;
            case 3:
            case 5:
                calls.Strength(c);
                break;
            case 9:
                if (!readied)
                    calls.RemoveEffect(c, 0x17);
                break;
        }
    }
}

using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>The calls out of CoK's item handler <see cref="CokItems.Handler"/> (CoK <c>tpov_00a8:1d96</c>).</summary>
public interface ICokItemsCalls
{
    /// <summary>CoK <c>tpov_00db:01a8</c>(id = the kind byte +0x3E, var record, item, removed) after DS:713C := 1 (Curse's
    /// DS:759C: the item's power): the item's effect, on ready (removed false) and unready (removed true).</summary>
    void ItemEffect(EclCharacter c, byte[] item, byte id, bool removed);
    /// <summary>CoK <c>tpov_00db:1743</c>(0, record): the Strength recalculation (Curse's <c>tpov_00e3:18d9</c>(0)).</summary>
    void Strength(EclCharacter c);
    /// <summary>CoK <c>tpov_00db:01e9</c>(nil, 0x17, record): effect 0x17 removed.</summary>
    void RemoveEffect(EclCharacter c, byte id);
}

/// <summary>
/// Champions of Krynn v1.2's Ready / unready CoK <c>tpov_00a8:1ea7</c>(item) and its item handler CoK
/// <c>tpov_00a8:1d96</c>(readied, item), on the current character DS:6096 (docs/re/cok-items.md section 1). The shape
/// is SotSB's (<see cref="PodReady"/>) on CoK's record (hands 0x17B, the 13 equipment pointers 0x147 + 4k, the usability
/// mask 0x11A, computer-controlled 0x18B) with two Krynn refusals: "Wrong Magical Order" (item type 0x27 and the robe
/// 0x5E) and "Usable Only By Kender" (type 0x43 and the race 0x5A); bolts are type 0x0C only. The handler is SotSB's
/// without the magic-user slot cases. Confirmed under emulation: <c>tools/scripts/cok_ready_oracle.py</c>
/// (CokItemsProgramTests).
/// </summary>
public static class CokItems
{
    /// <summary>Record bytes: race, robe (1 White, 2 Red, 3 Black), usability mask, hands in use, computer-controlled.</summary>
    public static readonly CreatureField Race = CreatureField.Race, Robe = CreatureField.Robe,
        ClassMask = CreatureField.ItemUsability, Hands = CreatureField.HandsUsed, Auto = CreatureField.AutoCombat;
    /// <summary>DS:5886: the ITEMS table (16 bytes a type: 0 slot, 1 hands, 13 class bits); the file past its two-byte
    /// header.</summary>
    public const int ItemTableDs = 0x5886;
    /// <summary>Item types with a rule of their own in Ready: 0x27 (magic-users' robes, by order), 0x43 (kender
    /// only), arrows 0x1E, bolts 0x0C.</summary>
    public const byte OrderType = 0x27, KenderType = 0x43, ArrowType = 0x1E, BoltType = 0x0C;
    /// <summary>Race 5: kender.</summary>
    public const byte Kender = 5;
    /// <summary>DS:4B49's value in a fight.</summary>
    public const byte FightMode = 5;

    /// <summary>The message Ready prints (CoK <c>tpov_00e6:1827</c>; the CS strings at <c>tpov_00a8:1e41</c>.. in this
    /// order).</summary>
    public enum Message { None, Cursed, WrongClass, AlreadyUsing, HandsFull, WrongOrder, KenderOnly, ThiefLevel }

    /// <summary>What Ready did: the program's code (0 readied, 1 class, 2 slot, 3 hands, 4 order, 5 kender; -1 for a
    /// readied item: unreadied or cursed), the message and for <see cref="Message.AlreadyUsing"/> the item named.</summary>
    public readonly record struct Result(int Code, Message Message, byte[]? InTheWay)
    {
        /// <summary>The shell's refusal.</summary>
        public ReadyRefusal Refusal => Message switch
        {
            Message.Cursed => ReadyRefusal.Cursed,
            Message.WrongClass => ReadyRefusal.WrongClass,
            Message.WrongOrder => ReadyRefusal.WrongOrder,
            Message.KenderOnly => ReadyRefusal.KenderOnly,
            Message.ThiefLevel => ReadyRefusal.ThiefLevel,
            Message.AlreadyUsing => ReadyRefusal.SlotTaken,
            _ => Code == 3 ? ReadyRefusal.HandsFull : ReadyRefusal.None,
        };
    }

    /// <summary>
    /// CoK <c>tpov_00a8:1ea7</c>(item) on <paramref name="c"/> (the current character):
    /// <list type="bullet">
    /// <item>Readied (+0x34): cursed (+0x36) → "It's Cursed"; else +0x34 := 0 and, for kind +0x3E above 0x7F, the
    /// handler with readied 0.</item>
    /// <item>Not readied, a code where the last test that fails wins: 3 when hands 0x17B + the type's hands (ITEMS byte 1)
    /// are above 2; 2 when the type's slot (byte 0) 0..8 is taken, or slot 9 with the second ring slot 10 taken (the
    /// message names slot 9); type 0x27: 4 unless robe 1 with item +0x35 bit 0x20 or robe 2 with bit 0x10; type 0x43:
    /// 5 unless race 5; type 0x1E with slot 11 taken → 2 naming slot 11; type 0x0C with slot 12 taken → 2 naming slot
    /// 12; the class bits (byte 13 AND 0x11A) none → 1. 0: +0x34 := 1 and the handler with readied 1.</item>
    /// <item>Messages: 1 "Wrong Class", 2 "already using " + the name of the item in the named slot (CoK
    /// <c>tpov_00e6:0488</c>), 3 "Your hands are full!" except in a fight (DS:4B49 = 5) for a computer-controlled
    /// character (0x18B ≠ 0), 4 "Wrong Magical Order", 5 "Usable Only By Kender".</item>
    /// </list>
    /// <paramref name="equipment"/>: the 13 slots (the record's pointers 0x147 + 4k as the last stat pass left them);
    /// <paramref name="table"/> reads the ITEMS table (type, byte).
    /// </summary>
    public static Result Ready(EclCharacter c, byte[] item, byte[]?[] equipment, Func<int, int, byte> table, byte mode,
        Action<bool, byte[]>? handler)
    {
        bool magic = item[0x3E] > 0x7F;
        KrynnRecord r = c.Record;
        if (item[0x34] != 0)
        {
            if (item[0x36] != 0)
                return new(-1, Message.Cursed, null);
            item[0x34] = 0;
            if (magic)
                handler?.Invoke(false, item);
            return new(-1, Message.None, null);
        }
        int t = item[0x2E];
        int code = 0;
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
        // Death Knights (tpov_0092:1717): a thief of level 10 readies either order's items, one below it gets code 6.
        int thief = r.Layout == CreatureLayout.Dkk ? (sbyte)r[CreatureField.Levels + 6] : 0;
        if (t == OrderType && !(r[Robe] == 1 && (item[0x35] & 0x20) != 0) && !(r[Robe] == 2 && (item[0x35] & 0x10) != 0)
            && thief < 10)
            code = thief > 0 ? 6 : 4;
        if (t == KenderType && r[Race] != Kender)
            code = 5;
        if (t == ArrowType && equipment[11] is not null)
        {
            code = 2;
            slot = 11;
        }
        if (t == BoltType && equipment[12] is not null)
        {
            code = 2;
            slot = 12;
        }
        if ((table(t, 13) & r[ClassMask]) == 0)
            code = 1;
        switch (code)
        {
            case 0:
                item[0x34] = 1;
                if (magic)
                    handler?.Invoke(true, item);
                return new(0, Message.None, null);
            case 1:
                return new(1, Message.WrongClass, null);
            case 2:
                // The program reads the far pointer at 0x147 + 4 × (signed) slot: a slot byte above 12 other than 9
                // never gets here (only slots 0..9, 11, 12 set code 2).
                return new(2, Message.AlreadyUsing, equipment[slot]);
            case 3:
                bool quiet = mode == FightMode && r[Auto] != 0;
                return new(3, quiet ? Message.None : Message.HandsFull, null);
            case 4:
                return new(4, Message.WrongOrder, null);
            case 6:
                return new(6, Message.ThiefLevel, null);
            default:
                return new(5, Message.KenderOnly, null);
        }
    }

    /// <summary>
    /// <c>tpov_00a8:1ea7</c> on an item known to be readied (ROB and DESTROY ITEMS, tpov_003e, call it for +0x34 ≠ 0
    /// before the unlink): <see cref="Ready"/>'s readied branch, which reads neither the equipment slots nor the ITEMS
    /// table: cursed → "It's Cursed" and nothing changes; else +0x34 := 0 and, for kind +0x3E above 0x7F, the handler
    /// with readied false. An item not readied is left alone (the callers never pass one).
    /// </summary>
    public static Result Unready(EclCharacter c, byte[] item, Action<bool, byte[]>? handler) =>
        item[0x34] == 0 ? new(-1, Message.None, null)
            : Ready(c, item, new byte[]?[13], static (_, _) => 0, 0, handler);

    /// <summary>
    /// CoK's Ready in a fight (DS:4B49 = 5) for every caller there: the AI's readying <c>tpov_005b:1608</c>, the Items
    /// page and the WEAPON SETS swaps. <paramref name="handler"/> is the fight's item handler (creature, item, removed).
    /// </summary>
    public static ReadyResult ReadyInFight(EclCharacter c, byte[] item, BaseItemTable items,
        Action<EclCharacter, byte[], bool>? handler)
    {
        var r = Ready(c, item, Equipment(c, items), (t, b) => items[t, b], FightMode,
            handler is null ? null : (readied, it) => handler(c, it, !readied));
        return new(r.Refusal, r.InTheWay, r.Message != Message.None);
    }

    /// <summary>
    /// CoK <c>tpov_00a8:1d96</c>(readied, item) on <paramref name="c"/> (DS:6096), by the item's kind +0x3E AND 0x7F:
    /// 0 and 2: DS:713C := 1 and the item's effect <c>tpov_00db:01a8</c> with the whole kind byte as its id (removed = not
    /// readied); 3 and 5: the Strength recalculation <c>tpov_00db:1743</c>(0); 9, unreadied: effect 0x17 removed
    /// (<c>tpov_00db:01e9</c>). Kinds 1, 8 and the rest: nothing (Curse's and SotSB's magic-user slot cases are gone).
    /// </summary>
    public static void Handler(EclCharacter c, bool readied, byte[] item, ICokItemsCalls calls)
    {
        switch (item[0x3E] & 0x7F)
        {
            case 0:
            case 2:
                calls.ItemEffect(c, item, item[0x3E], !readied);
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

    /// <summary>The 13 equipment slots of <paramref name="c"/> as the stat pass places readied items
    /// (<see cref="FightRules.Equipment(EclCharacter, BaseItemTable, byte, byte)"/> with CoK's arrow and bolt types;
    /// CoK's stat pass <c>tpov_00e6:0d20</c> places them so, CokRecalcTests).</summary>
    public static byte[]?[] Equipment(EclCharacter c, BaseItemTable items) =>
        FightRules.Equipment(c, items, ArrowType, BoltType);
}

/// <summary>
/// <see cref="ICokItemsCalls"/> on a CoK effect engine (<see cref="EffectHandlers.Cok"/>; outside a fight: the Items
/// page's Ready, Trading's ItemHandler, the VM). The item effect <c>tpov_00db:01a8</c> runs with DS:713C set, which
/// sends it to the item power, handler 120 <c>tpov_0065:3888</c>, whatever the id (the kind byte; Curse's DS:759C and
/// 0x93, <see cref="CotabItemHandler.ItemPowerHandler"/>); the Strength recalculation is <c>tpov_00db:1743</c>(0)
/// (<see cref="CokAbilities.Recalculate"/> with the engine's class table); the effect removal <c>tpov_00db:01e9</c> is
/// <see cref="EffectHandlers.RemoveEffect"/>. <see cref="NotPorted"/>: kept for callers, nothing reports through it now.
/// </summary>
public sealed class CokItemCalls(EffectHandlers effects, Action<string>? notPorted = null) : ICokItemsCalls
{
    /// <summary>CoK's item power, handler 120 (<c>tpov_0065:3888</c>, DS:6B94 + 4 × 119).</summary>
    public const byte ItemPowerHandler = 120;

    public Action<string>? NotPorted { get; } = notPorted;

    public void ItemEffect(EclCharacter c, byte[] item, byte id, bool removed) =>
        effects.CallHandler(effects.ItemPowerId, c, item, removed);

    public void Strength(EclCharacter c) => CokAbilities.Recalculate(0, c, effects.CotabClassLevels, effects);

    public void RemoveEffect(EclCharacter c, byte id) => effects.RemoveEffect(c, id);
}

using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// PoD's effect handlers tpov_007c:068b (the hammer item) and the gazes :134e, :1a05, :2c72 (docs/re/pod-effects.md
// section 2), matched under emulation like PodEffects.Handlers1.cs.
public sealed partial class PodEffects
{
    /// <summary>PoD DS:B16C: the gaze handlers' "a creature was found" flag (the var of <see cref="IPodEffectCalls.Pick"/>).</summary>
    public byte CellB16C { get; set; }

    /// <summary>PoD DS:AD3B: the creature the last <see cref="IPodEffectCalls.Pick"/> found.</summary>
    public EclCharacter? Picked { get; set; }

    /// <summary>A creature's item list (record +0x1A7, linked by item +0x2A), in order. The host's; the default is empty.</summary>
    public Func<EclCharacter, IReadOnlyList<byte[]>> ItemsOf { get; set; } = _ => [];

    private bool Run7(string routine, EclCharacter c, byte[] node, bool removed)
    {
        switch (routine)
        {
            case "068b": // PoD tpov_007c:068b (0x17)
                Hammer068B(c, removed);
                return true;
            case "134e": // PoD tpov_007c:134e (0x3A)
                if (!removed)
                    Gaze(c, 0x3D, "tpov_007c:1325", "tpov_007c:132e", false);
                return true;
            case "1a05": // PoD tpov_007c:1a05 (0x46)
                if (!removed)
                    Gaze1A05(c);
                return true;
            case "2c72": // PoD tpov_007c:2c72 (0x72)
                if (!removed)
                    Gaze(c, 0x0A, "tpov_007c:2c52", "tpov_007c:2c5b", true);
                return true;
        }
        return false;
    }

    private static bool IsHammer(byte[] item) => item[0x2E] == 6 && item[0x31] == 0x79;

    /// <summary>
    /// PoD tpov_007c:068b (0x17, the summoned hammer). The carrier's first hammer (item type 6, +0x31 0x79) is looked
    /// for. Removed: that hammer leaves its list (tpov_00ec:18ef), then the recalculation. Added with a hammer already
    /// there, or with 16 items or more (+0x1A6): the recalculation only. Else a new item (0x3F bytes, zero but type 6,
    /// +0x30 6, +0x31 0x79, bonus +0x32 1, effect +0x3D 0x17, +0x3E 0x80) is added (tpov_00ec:19de); without a
    /// readied weapon (+0x1AB) the carrier, as the current character for the call, readies the hammer (tpov_00aa:1845)
    /// and its +0x34 := 1; the message; the recalculation. <b>Original bug, fixed:</b> the program's second walk steps
    /// once past the hammer it finds, so it readies the item after it in the list (or nothing when the hammer is last);
    /// the port readies the hammer (docs/re/original-bugs.md).
    /// </summary>
    private void Hammer068B(EclCharacter c, bool removed)
    {
        var found = ItemsOf(c).FirstOrDefault(IsHammer);
        if (removed && found is not null)
            Calls.RemoveItem(c, found);
        if (removed || found is not null || c.Pools[0x1A6] > 0x0F)
        {
            Calls.Recalc(c);
            return;
        }
        var hammer = new byte[0x3F];
        hammer[0x2E] = 6;
        hammer[0x30] = 6;
        hammer[0x31] = 0x79;
        hammer[0x32] = 1;
        hammer[0x3D] = 0x17;
        hammer[0x3E] = 0x80;
        Calls.AddItem(c, hammer);
        var added = ItemsOf(c).FirstOrDefault(IsHammer);
        var saved = Current;
        Current = c;
        if (added is not null && WeaponOf(c) is null)
        {
            Calls.ReadyItem(added);
            added[0x34] = 1;
        }
        Current = saved;
        Calls.Message(c, T("tpov_007c:067d"), 10, 1);
        Calls.Recalc(c);
    }

    private void RayBetween(EclCharacter a, EclCharacter b)
    {
        ushort x1 = (ushort)(sbyte)Calls.MapX(a);
        ushort y1 = (ushort)(sbyte)Calls.MapY(a);
        ushort x2 = (ushort)(sbyte)Calls.MapX(b);
        ushort y2 = (ushort)(sbyte)Calls.MapY(b);
        Calls.Ray(x1, y1, x2, y2, 4, 0x2D);
    }

    /// <summary>
    /// PoD tpov_007c:134e (0x3A) and :2c72 (0x72), the gazes: DS:AB3E picks a creature (into DS:B16C, DS:AD3B); one
    /// on another side than the carrier's (tpov_00ec:29f3) clears the flag. Found: (0x72 only: element mask 0x10) it is
    /// DS:A7E2, the carrier's message, the icon flash and the ray; when the carrier has effect 0x3B and the target 0x48,
    /// the gaze is reflected (the target's message, the ray back) and the carrier is DS:A7E2. Then 0x3A: a failed
    /// saving throw (type 1) without effect 0x7E gives the combat line; 0x72: effect 0x34 for 10 (param 0x0C) with
    /// "saved" = a saving throw (type 1, +3) or effect 0x7E.
    /// </summary>
    private void Gaze(EclCharacter c, byte pick, string text, string reflected, bool stone)
    {
        var p = Calls.Pick(pick, 1, true);
        CellB16C = (byte)(p is null ? 0 : 1);
        if (p is not null)
            Picked = p;
        if (Picked is null || Calls.Side(c) != Picked.Pools[0x1EF]) // no creature picked yet: nothing (the program reads nil)
            CellB16C = 0;
        if (CellB16C == 0)
            return;
        if (stone)
            ElementMask = 0x10;
        Other = Picked;
        Calls.Message(c, T(text), 10, 0);
        Calls.IconFlash(0x12);
        RayBetween(c, Other);
        if (Calls.FindEffect(c, 0x3B) is not null && Calls.FindEffect(Other, 0x48) is not null)
        {
            Calls.Message(Other, T(reflected), 0x0C, 0);
            RayBetween(Other, c);
            Other = c;
        }
        if (!stone)
        {
            if (!Calls.Save(Other, 1, 0) && Calls.FindEffect(Other, 0x7E) is null)
                Calls.CombatLine(Other, 7, T("tpov_007c:133b"));
        }
        else
        {
            byte saved = (byte)(Calls.Save(Other, 1, 3) || Calls.FindEffect(Other, 0x7E) is not null ? 1 : 0);
            Calls.AddEffectText(Other, 0x34, 10, 0x0C, 0, 1, saved, T("tpov_007c:2c68"));
        }
    }

    /// <summary>PoD tpov_007c:1a05 (0x46): DS:AB3E picks a creature (a local flag), always put in DS:A7E2; found and
    /// within 1: element mask 0x10, the message, the icon flash, the ray; a failed saving throw (type 4) without effect
    /// 0x7E → effect 0x23 for 1d10 + 2 (param the carrier's side) with its message.</summary>
    private void Gaze1A05(EclCharacter c)
    {
        var p = Calls.Pick(0x44, 1, false);
        if (p is not null)
            Picked = p;
        Other = Picked;
        if (p is null || Other is null || Calls.Distance(c, Other) >= 2)
            return;
        ElementMask = 0x10;
        Calls.Message(c, T("tpov_007c:19ed"), 10, 0);
        Calls.IconFlash(0x12);
        RayBetween(c, Other!);
        if (!Calls.Save(Other!, 4, 0) && Calls.FindEffect(Other!, 0x7E) is null)
        {
            ushort dur = (ushort)(Calls.Dice(1, 10) + 2);
            Calls.AddEffectText(Other!, 0x23, dur, c.Pools[0x1EF], 1, 1, 0, T("tpov_007c:19f6"));
        }
    }
}

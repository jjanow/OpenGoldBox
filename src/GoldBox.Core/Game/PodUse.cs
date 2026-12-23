using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>The calls out of PoD's item use <see cref="PodUse.Use"/> (PoD <c>tpov_00aa:1e0a</c>), each its own routine.</summary>
public interface IPodUseCalls
{
    /// <summary>PoD <c>tpov_00bb:6c36</c>(item) (stub 00BB:003E): the item is a scroll.</summary>
    bool IsScroll(byte[] item);
    /// <summary>PoD <c>tpov_00aa:30f3</c>(2, 1, var, var) with DS:AB3A = the scroll: its spell list, the spell picked
    /// (0 = none).</summary>
    byte PickScrollSpell(byte[] item);
    /// <summary>PoD <c>tpov_00ec:324c</c> (stub 00EC:00E8) in a fight for a character not computer-controlled (before
    /// the message): the fight's screen again (<c>tpov_0135:00e5</c>, root <c>0142:017B</c>, the map view
    /// <c>tpov_0135:0a4d</c> on the arena's centre + 3, 0xFF, 8; read s186).</summary>
    void FightRedraw();
    /// <summary>The user's name and the "uses an item" words (PoD <c>tpov_00ec:1b08</c>, stub 00EC:0084, colours 10 / 0),
    /// then in a fight the "Item:" label at (10, 23) and the item's name drawn at (23, 5) (<see cref="PodItemNames"/>),
    /// outside at (22, 1); then root 047F:0D1A and PoD <c>tpov_00ec:1bef</c> (stub 00EC:0089).</summary>
    void ItemMessage(EclCharacter user, byte[] item, bool inFight);
    /// <summary>PoD <c>tpov_00bb:121c</c> (stub 00BB:0039)(spell, ai = 0x1F0, 0, var done) with DS:AE61 := 1
    /// (set before every cast, a scroll's too; cleared after it): the cast.</summary>
    bool Cast(byte spell, byte ai);
    /// <summary>PoD <c>tpov_00e2:1374</c> (stub 00E2:004D)(1, 100): a 1d100.</summary>
    byte D100();
    /// <summary>The user's name and the failed-read word (PoD <c>tpov_00ec:1b08</c> with DS:9D93 + 1, 1): a thief failed to read
    /// the scroll.</summary>
    void Oops(EclCharacter user);
    /// <summary>PoD <c>tpov_00ec:2cf6</c> (stub 00EC:00CA)(record) in a fight after a spell whose spell-table byte 11 is
    /// set: the combat record's bytes 0, 3, 5, 6 cleared (the turn ends); it answers 1, the new done.</summary>
    bool FightAfterCast(EclCharacter user);
    /// <summary>PoD <c>tpov_00bb:6c6b</c> (stub 00BB:0043)(record, item, spell): the scroll loses the spell.</summary>
    void SpendScroll(EclCharacter user, byte[] item, byte spell);
    /// <summary>PoD <c>tpov_00ec:18ef</c> (stub 00EC:0075)(record, item): the item leaves the list.</summary>
    void RemoveItem(EclCharacter user, byte[] item);
    /// <summary>Dark Queen 0x5ED25: the spell of an item's power (<see cref="DqkCamp.PowerSpell"/>), 0 where it does nothing.</summary>
    byte PowerSpell(byte power) => DqkCamp.PowerSpell(power);
}

/// <summary>
/// Pools of Darkness v1.10's item use PoD <c>tpov_00aa:1e0a</c>(item, var done) (docs/re/pod-town.md section 16): the
/// Items page's Use (after its readied test) on the current character DS:9CEE. SotSB's <c>tpov_0100:27b6</c>
/// (<see cref="CampCast.UseItemSotsb"/>) with PoD's steps: a scroll's spell from the list kind (2, 1) always; the read
/// test by the class levels (magic-user or cleric any level, a thief above 9 with a 1d100 of 75 or less); in a fight
/// the message's picture rows and the after-cast call. Confirmed under emulation: <c>tools/scripts/pod_use_oracle.py</c>
/// (PodUseProgramTests).
/// </summary>
public static class PodUse
{
    /// <summary>DS:880C in a fight.</summary>
    public const byte Fight = 5;

    /// <summary>
    /// PoD <c>tpov_00aa:1e0a</c>: DS:AE61 := 0. A scroll: its picked spell; else an item with power +0x3D above 0 and kind
    /// +0x3E below 0x80 casts +0x3D AND 0x7F (DS:AE61 := 1). No spell: done := 0, nothing else. Then (in a fight, the
    /// character not computer-controlled 0x1F0: <see cref="IPodUseCalls.FightRedraw"/>) an item that casts shows its
    /// message. A scroll is read when the magic-user level (<c>tpov_0102:1276</c>(5)) or the cleric level (:1276(0)) is
    /// above 0, or the thief level (:1276(6)) is above 9 and a 1d100 is at most 75; else the failed-read line and no cast (done
    /// stays as the caller set it). Any other item casts. In a fight, after a spell whose table byte 11 (DS:6525 + 16 ×
    /// spell) is set, done := <see cref="IPodUseCalls.FightAfterCast"/> (always 1: so in a fight a scroll a thief failed
    /// to read loses that spell all the same; kept as the program, a question in the lane notes). Done: a scroll loses
    /// the spell; an item with
    /// charges +0x3C loses one of a stack's count +0x39 (above 1) or a charge, leaving the list at 0.
    /// <paramref name="itemFlag"/>: DS:AE61 (the "an item casts" flag) as the routine leaves it: 0, except when an item
    /// of power 0x80 (spell 0) returned early with it set.
    /// </summary>
    public static bool Use(EclCharacter user, byte[] item, bool done, byte mode, Func<int, byte> ds, IPodUseCalls calls,
        out bool itemFlag)
    {
        itemFlag = false;
        byte spell = 0;
        bool casts = false;
        if (calls.IsScroll(item))
            spell = calls.PickScrollSpell(item);
        else if (item[0x3D] > 0 && item[0x3E] < 0x80)
        {
            casts = true;
            spell = (byte)(item[0x3D] & 0x7F);
            if (user.PoolsRecord.IsDqk)
                spell = calls.PowerSpell(item[0x3D]);
        }
        if (spell == 0)
        {
            itemFlag = casts;
            return false;
        }
        PodRecordView r = user.Record;
        if (mode == Fight && r[0x1F0] == 0)
            calls.FightRedraw();
        if (casts)
            calls.ItemMessage(user, item, mode == Fight);
        if (calls.IsScroll(item))
        {
            if (PodRecalc.Level(r, 5) > 0 || PodRecalc.Level(r, 0) > 0)
                done = calls.Cast(spell, r[0x1F0]);
            else if (PodRecalc.Level(r, 6) > 9 && calls.D100() <= 0x4B)
                done = calls.Cast(spell, r[0x1F0]);
            else
                calls.Oops(user);
        }
        else
            done = calls.Cast(spell, r[0x1F0]);
        if (mode == Fight && ds(PodRecalc.Spells + spell * 16 + 0x0B) != 0)
            done = calls.FightAfterCast(user);
        if (!done)
            return false;
        if (calls.IsScroll(item))
            calls.SpendScroll(user, item, spell);
        else if (item[0x3C] > 0)
        {
            if (item[0x39] > 1)
                item[0x39]--;
            else
            {
                item[0x3C]--;
                if (item[0x3C] == 0)
                    calls.RemoveItem(user, item);
            }
        }
        return true;
    }
}

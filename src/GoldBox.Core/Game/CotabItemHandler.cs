using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// The calls out of Curse's item handler <see cref="CotabItemHandler"/> (<c>tpov_00af:1b04</c>), each its own routine.
/// </summary>
public interface ICotabItemCalls
{
    /// <summary><c>tpov_00e3:00c7</c> (PoR's 0x2AEEA): the effect handler of <paramref name="kind"/> on the creature with the
    /// item as its record, <paramref name="removed"/> on unready.</summary>
    void CallHandler(byte kind, EclCharacter c, byte[] item, bool removed);
    /// <summary><c>tpov_00e3:18d9</c>(<paramref name="which"/>, c): the ability recalculation (<see cref="CotabAbilities"/>),
    /// which the spells Enlarge, Reduce, Friends and others run too.</summary>
    void Recalc18d9(int which, EclCharacter c);
    /// <summary><c>tpov_00fe:0aea</c>: the thief skills recalculated.</summary>
    void ThiefSkills(EclCharacter c);
    /// <summary><c>tpov_00e3:1fba</c>(0, 0, damage, c) with DS:6FAF = 8: damage to the creature.</summary>
    void Damage(EclCharacter c, byte damage);
    /// <summary><c>tpov_00e3:010a</c>(0, 0, id, c): the effect removed.</summary>
    void RemoveEffect(EclCharacter c, byte id);
}

/// <summary>
/// Curse's item handler <c>tpov_00af:1b04</c>(readied, item), NEW in Curse: Ready (<c>tpov_00af:1ed6</c>) runs it for an
/// item with kind byte 0x3E &gt; 0x7F after readying (readied) or unreadying it, on the current creature (DS:6520),
/// where PoR's Ready calls the effect handler 0x2AEEA. The low 7 bits of the kind pick the case (docs/re/cotab-items.md
/// "The item handler"). Confirmed under emulation: <c>tools/scripts/cotab_items_oracle.py</c> kind "handler".
/// </summary>
public static class CotabItemHandler
{
    /// <summary>DS:44AB, magic-user spell slots: row = level (× 5), column = spell level 1..5 (+ the column); rows 2..12
    /// are added to the slots for each level up to the magic-user level, so they are increments. The length covers
    /// every row a signed level reaches (2..127): past row 12 the program reads the bytes that follow, so the kit
    /// carries them as they are.</summary>
    public const int MageSlotRowsDs = 0x44AB, MageSlotRowsLength = 128 * 5 + 1;

    /// <summary>Curse's handler 0x93 <c>tpov_0064:26d3</c>, an item's power: the item's effect +0x3D added or removed
    /// (the fix for kind 0, see <see cref="Run"/>).</summary>
    public const byte ItemPowerHandler = 0x93;

    /// <summary>What the handler did beyond the record: DS:759C (set by kind 0), DS:6FB8 (the page's redraw flag, kind 4).</summary>
    public readonly record struct Flags(bool Ds759C, bool Redraw);

    /// <summary>
    /// <c>tpov_00af:1b04</c> on <paramref name="c"/> (the current creature) for <paramref name="item"/>:
    /// <list type="bullet">
    /// <item>0: DS:759C = 1 and the handler call <c>tpov_00e3:00c7</c> with the kind byte as its id (the kind byte is then
    /// 0x80). With DS:759C set that call goes to DS:720C, the item power 0x93 <c>tpov_0064:26d3</c>, whatever the id: the
    /// item's effect +0x3D added on ready, removed on unready (<see cref="ICotabItemCalls.CallHandler"/> with
    /// <see cref="ItemPowerHandler"/>). Read s125; s112 took the id argument for the handler run (the fire breath 0x80)
    /// and s113 "fixed" it to 0x93, which is what the program does. <paramref name="asProgram"/> passes the id argument
    /// as the program pushes it, for the oracle's log of the trapped call.</item>
    /// <item>1 (more first- to third-level magic-user slots): readied, the slots +0x137..+0x139 each doubled; unreadied, the
    /// slots rebuilt from the magic-user level L (+0x10E plus the old +0x116 when <c>tpov_00fe:13d1</c>, a signed byte):
    /// +0x137..+0x13B = 0, +0x137 = 1, then for each level 2..L the row DS:44AB + 5 × level added; then every memorised
    /// spell (+0x1E..+0x71) whose spell table class (byte 0) is 2 counts against its level (byte 1), and one past the slots
    /// is forgotten (byte 0).</item>
    /// <item>2: <c>18d9</c>(3) and the thief skills. 4: when the item's alignment (0x3D low 4 bits) is not the creature's
    /// (+0x11B): unreadied (0x34 = 0), damage 0x3D high 4 bits, the page redrawn. 5: <c>18d9</c>(0). 6: (4) and (5). 8:
    /// <c>18d9</c>(0x3D) for 0x3D = 0..5. 9: unreadied, effect 0x17 removed. 10: <c>18d9</c>(3). 11: the thief skills.
    /// 12: <c>18d9</c>(1). 13: (0) and (1). Other kinds: nothing.</item>
    /// </list>
    /// </summary>
    /// <param name="mageSlotRows">DS:44AB on, at least <see cref="MageSlotRowsLength"/> bytes (kind 1 unreadied).</param>
    /// <param name="asProgram">Kind 0 passes the call's id argument (the kind byte), as the oracle logs the trapped call;
    /// not what the program then runs (0x93).</param>
    public static Flags Run(EclCharacter c, byte[] item, bool readied, ICotabItemCalls calls, SpellTable spells,
        ReadOnlySpan<byte> mageSlotRows, bool asProgram = false)
    {
        bool f759C = false, redraw = false;
        byte kind = (byte)(item[0x3E] & 0x7F);
        switch (kind)
        {
            case 0:
                f759C = true;
                calls.CallHandler(asProgram ? item[0x3E] : ItemPowerHandler, c, item, !readied);
                break;
            case 1 when readied:
                for (int a = 0; a < 3; a++)
                    c[CreatureField.MageSlots + a] = (byte)(c[CreatureField.MageSlots + a] * 2);
                break;
            case 1:
                MageSlotsRebuilt(c, spells, mageSlotRows);
                break;
            case 2:
                calls.Recalc18d9(3, c);
                calls.ThiefSkills(c);
                break;
            case 4:
                if ((item[0x3D] & 0x0F) != c[CreatureField.Alignment])
                {
                    item[ItemCommands.Readied] = 0;
                    calls.Damage(c, (byte)(item[0x3D] >> 4));
                    redraw = true;
                }
                break;
            case 5:
                calls.Recalc18d9(0, c);
                break;
            case 6:
                calls.Recalc18d9(4, c);
                calls.Recalc18d9(5, c);
                break;
            case 8:
                if (item[0x3D] <= 5)
                    calls.Recalc18d9(item[0x3D], c);
                break;
            case 9:
                if (!readied)
                    calls.RemoveEffect(c, 0x17);
                break;
            case 10:
                calls.Recalc18d9(3, c);
                break;
            case 11:
                calls.ThiefSkills(c);
                break;
            case 12:
                calls.Recalc18d9(1, c);
                break;
            case 13:
                calls.Recalc18d9(0, c);
                calls.Recalc18d9(1, c);
                break;
        }
        return new Flags(f759C, redraw);
    }

    /// <summary>
    /// Ready's call of the handler (<c>tpov_00af:1ed6</c>, in a fight and outside one alike: the program tests no DS:4FD3
    /// there) on an effect engine: <see cref="Run"/> with <see cref="CotabItemCalls"/>, except kind 1 with no slot rows
    /// (a module imported before s117 carries none), which is reported in <see cref="EffectHandlers.Diagnostics"/> and not run in either
    /// direction (doubling on ready with no rebuild on unready would grow the slots each time). Null when not run.
    /// </summary>
    public static Flags? Ready(EffectHandlers effects, EclCharacter c, byte[] item, bool removed, SpellTable spells,
        byte[]? mageSlotRows, ICotabItemCalls? calls = null)
    {
        if ((item[0x3E] & 0x7F) == 1 && mageSlotRows is null)
        {
            effects.Diagnostics.Add("(b) a module without the table: Curse item handler kind 1: the magic-user slot rows DS:44AB are not carried; not run");
            return null;
        }
        return Run(c, item, !removed, calls ?? new CotabItemCalls(effects), spells, mageSlotRows ?? []);
    }

    /// <summary>Kind 1 unreadied (see <see cref="Run"/>).</summary>
    private static void MageSlotsRebuilt(EclCharacter c, SpellTable spells, ReadOnlySpan<byte> rows)
    {
        sbyte level = (sbyte)(c[CreatureField.Levels + 5] + c[CreatureField.LevelsOld + 5] * EclMemory.CotabSecondClassActive(c));
        for (int a = 0; a < 5; a++)
            c[CreatureField.MageSlots + a] = 0;
        c[CreatureField.MageSlots + 0] = 1;
        for (int lv = 2; lv <= level; lv++)
            for (int a = 1; a <= 5; a++)
                c[CreatureField.MageSlots + (a - 1)] = (byte)(c[CreatureField.MageSlots + (a - 1)] + rows[lv * 5 + a]);
        // The counts: six bytes on the stack, the first left holding the level (only levels 1..5 are counted).
        var count = new byte[256];
        count[0] = (byte)level;
        for (int d = 0; d < FightSpells.SlotCount(c); d++) // Curse 84; SotSB runs SotsbItemHandler instead
        {
            byte s = c[CreatureField.SpellsMemorised + d];
            // A pending spell (bit 7) reads past the 100-entry table (DS:37DC + 16 × id); the program counts the
            // two whose bytes there say class 2 (0x89 at level 20, writing into its stack frame, and 0xAA at
            // level 3). Fixed: pending spells are not counted, as the program does for all others
            // (docs/re/original-bugs.md).
            if (s == 0 || s > spells.Size || spells[s].CastClass != 2)
                continue;
            byte l = spells[s].Level;
            count[l]++;
            // The program compares the slot byte at +0x136 + level (a signed index, level 0 reads +0x136).
            if (c.Record[0x136 + (sbyte)l] < count[l])
                c[CreatureField.SpellsMemorised + d] = 0;
        }
    }
}

/// <summary>
/// <see cref="ICotabItemCalls"/> on the effect engine: the handler <c>00c7</c> is <see cref="EffectHandlers.CallHandler"/>,
/// the damage <c>1fba</c> <see cref="EffectHandlers.NonWeaponDamage"/> (no save), the removal <c>010a</c>
/// <see cref="EffectHandlers.RemoveEffect"/>, the recalculation <c>tpov_00e3:18d9</c>
/// <see cref="EffectHandlers.CotabRecalculate"/>. The thief skills <c>tpov_00fe:0aea</c> are GoldBox.Characters'
/// (<see cref="EffectHandlers.CotabThiefSkills"/>); without Curse's program they are reported in
/// <see cref="EffectHandlers.Diagnostics"/> and skipped (rule (b): play attaches the program).
/// </summary>
public sealed class CotabItemCalls(EffectHandlers effects) : ICotabItemCalls
{
    public void CallHandler(byte kind, EclCharacter c, byte[] item, bool removed) => effects.CallHandler(kind, c, item, removed);

    public void Recalc18d9(int which, EclCharacter c) => effects.CotabRecalculate(which, c);

    public void ThiefSkills(EclCharacter c)
    {
        if (effects.CotabThiefSkills is { } t)
            t(c);
        else
            effects.Diagnostics.Add("(b) a host without that part (play wires it): Curse item handler: the thief skills tpov_00fe:0aea need Curse's program (--cotab DIR); skipped");
    }

    public void Damage(EclCharacter c, byte damage) => effects.NonWeaponDamage(c, damage, 0, false);

    public void RemoveEffect(EclCharacter c, byte id) => effects.RemoveEffect(c, id);
}

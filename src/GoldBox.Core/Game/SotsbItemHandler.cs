using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// The calls out of SotSB's item handler <see cref="SotsbItemHandler"/> (<c>tpov_0100:1a23</c>), each its own routine.
/// </summary>
public interface ISotsbItemCalls
{
    /// <summary><c>tpov_0145:0423</c>(removed, item, creature, id) with DS:8DB8 = 1: the item-effect routine DS:89C6
    /// (<c>tpov_00a4:3908</c>), whatever the id (the item's 0x3D).</summary>
    void ItemEffect(EclCharacter c, byte[] item, bool removed);
    /// <summary><c>tpov_0145:16c0</c>(which, c): SotSB's ability recalculation (Curse's <c>tpov_00e3:18d9</c>).</summary>
    void AbilityRecalc(int which, EclCharacter c);
    /// <summary><c>tpov_0145:00a6</c>(nil, id, c): the effect removed.</summary>
    void RemoveEffect(EclCharacter c, byte id);
}

/// <summary>
/// Secret of the Silver Blades' item handler <c>tpov_0100:1a23</c>(readied, item) (Curse's <c>tpov_00af:1b04</c>,
/// <see cref="CotabItemHandler"/>): SotSB's Ready <c>tpov_0100:1c0f</c> runs it for an item with kind byte 0x3E &gt; 0x7F
/// after readying or unreadying it, on the current creature DS:7D38 (docs/re/sotsb-party.md section 8). The low 7 bits of the
/// kind pick the case; SotSB keeps five of Curse's thirteen. Matched under emulation:
/// <c>tools/scripts/sotsb_ai_oracle.py</c> kind "handler" (SotsbAiProgramTests).
/// </summary>
public static class SotsbItemHandler
{
    /// <summary>DS:5448: the magic-user slot gains, level × 7 + spell level (sotsb-program-tables.md "Slot gains"); kind 1
    /// reads the fifth-level column DS:544D + 7 × level for levels 9 and up.</summary>
    public const int MageGainsDs = 0x5448;
    /// <summary>The fifth-level magic-user slot byte (MageSlots + 4, record 0x14B).</summary>
    public static readonly CreatureRef FifthLevelSlots = CreatureField.MageSlots + 4;
    /// <summary>SotSB's spell table: cast class 3 is the magic-user's (sotsb-program-tables.md).</summary>
    public const byte MageClass = 3;

    /// <summary>
    /// <c>tpov_0100:1a23</c> on <paramref name="c"/> for <paramref name="item"/>:
    /// <list type="bullet">
    /// <item>0: DS:8DB8 = 1 and <c>tpov_0145:0423</c>, which with DS:8DB8 set runs the item-effect routine DS:89C6
    /// (<see cref="ISotsbItemCalls.ItemEffect"/>) on ready and unready alike.</item>
    /// <item>1 (more fifth-level magic-user spells): readied, the fifth-level slots (0x14B) doubled; unreadied, 0x14B
    /// rebuilt from the magic-user level L (0x116, plus the old 0x11D when the second class is active,
    /// <c>tpov_0164:0d6b</c>; a signed byte): 0, then for L above 8 the gains DS:544D + 7 × level of levels 9..L added;
    /// then every memorised spell (slots 0..0x4A) of the magic-user's class (spell table byte 0 = 3) and level 5 counts,
    /// and each past the slots is forgotten. The program's count starts from an uninitialised local (stack residue):
    /// an original bug, fixed (counts from 0; original-bugs.md).</item>
    /// <item>3 and 5: the ability recalculation <c>tpov_0145:16c0</c>(0) (which 0: Strength, 0x11 and 0x1C).</item>
    /// <item>9, unreadied: effect 0x17 removed (<c>tpov_0145:00a6</c>). Other kinds (and 9 readied): nothing.</item>
    /// </list>
    /// A pending spell (id + 0x80) reads past the spell table in the program; it is not counted here (as Curse's fix).
    /// </summary>
    /// <param name="mageGains">DS:5448 on (at least 7 × 128 bytes), for kind 1 unreadied.</param>
    public static bool Run(EclCharacter c, byte[] item, bool readied, ISotsbItemCalls calls, SpellTable spells,
        ReadOnlySpan<byte> mageGains)
    {
        bool ds8db8 = false;
        switch (item[0x3E] & 0x7F)
        {
            case 0:
                ds8db8 = true;
                calls.ItemEffect(c, item, !readied);
                break;
            case 1 when readied:
                c[FifthLevelSlots] = (byte)(c[FifthLevelSlots] << 1);
                break;
            case 1:
            {
                sbyte level = (sbyte)(c[CreatureField.Levels + 5] + c[CreatureField.LevelsOld + 5] * EclMemory.SotsbSecondClassActive(c));
                c[FifthLevelSlots] = 0;
                if (level > 8)
                    for (int k = 9; k <= level; k++)
                        c[FifthLevelSlots] = (byte)(c[FifthLevelSlots] + mageGains[k * 7 + 5]);
                int count = 0; // the program's starts from stack residue (original bug, fixed)
                int slots = c.Layout?.Count(CreatureField.SpellsMemorised) ?? MonsterAi.SotsbSpellsLast + 1;
                for (int d = 0; d < slots; d++)
                {
                    byte s = c[CreatureField.SpellsMemorised + d];
                    if (s == 0 || s > spells.Size || spells[s].CastClass != MageClass || spells[s].Level != 5)
                        continue;
                    if (c[FifthLevelSlots] < ++count)
                        c[CreatureField.SpellsMemorised + d] = 0;
                }
                break;
            }
            case 3:
            case 5:
                calls.AbilityRecalc(0, c);
                break;
            case 9 when !readied:
                calls.RemoveEffect(c, 0x17);
                break;
        }
        return ds8db8;
    }

    /// <summary>Ready's call of the handler (<c>tpov_0100:1c0f</c>) on an effect engine (<see cref="SotsbItemCalls"/>).
    /// Kind 1 with no gain rows is reported and not run.</summary>
    public static void Ready(EffectHandlers effects, EclCharacter c, byte[] item, bool removed, SpellTable spells,
        byte[]? mageGains, ISotsbItemCalls? calls = null)
    {
        if ((item[0x3E] & 0x7F) == 1 && mageGains is null)
        {
            effects.Diagnostics.Add("(b) a host without that part (play wires it): SotSB item handler kind 1 needs the magic-user slot gains DS:5448; skipped");
            return;
        }
        Run(c, item, !removed, calls ?? new SotsbItemCalls(effects), spells, mageGains ?? []);
    }

    /// <summary>
    /// SotSB's scroll test in the item use <c>tpov_0100:27b6</c> (Curse's <see cref="FightSpells.CanReadScrollCotab"/>
    /// with SotSB's class routines <c>tpov_0164:0c4d</c> / <c>:0ca3</c>: a human is race 6 and six classes are walked):
    /// when neither the first old class nor the first class is magic-user (5) or cleric (0) and the user has no
    /// magic-user (0x116) or cleric (0x111) level, only a thief of level 10 and up (0x117 &gt; 9) reads it, on
    /// 1d100 &lt; 76; anyone else reads it.
    /// </summary>
    public static bool CanReadScroll(Fight fight, EclCharacter user) => CanReadScroll(user, fight.Random);

    /// <inheritdoc cref="CanReadScroll(Fight, EclCharacter)"/>
    public static bool CanReadScroll(EclCharacter user, Func<ushort, ushort> random)
    {
        int old = FirstClass(user, CreatureField.LevelsOld), now = FirstClass(user, CreatureField.Levels);
        if (old == 5 || now == 5 || old == 0 || now == 0)
            return true;
        if ((sbyte)user[CreatureField.Levels + 5] >= 1 || (sbyte)user[CreatureField.Levels] >= 1)
            return true;
        return (sbyte)user[CreatureField.Levels + 6] > 9 && FightRules.Dice(random, 1, 100) < 0x4C;
    }

    /// <summary><c>tpov_0164:0ca3</c> (levels 0x111) / <c>:0c4d</c> (old levels 0x118): for a human (0x6B = 6) the index
    /// of the first non-zero level byte among 0..5 (6 when those are all 0), 0x11 when that byte is not above 0; 0x11
    /// for other races.</summary>
    public static int FirstClass(EclCharacter c, CreatureField levels)
    {
        if (c[CreatureField.Race] != 6)
            return 0x11;
        int k = 0;
        while (k < 6 && c[levels + k] == 0)
            k++;
        return (sbyte)c[levels + k] < 1 ? 0x11 : k;
    }

    /// <summary>The scroll's spell list the item use opens (<c>tpov_0100:3b5a</c>(…, 1, kind)): 7 for item type 0x49,
    /// 2 for the other scrolls (0x27, 0x28): <c>tpov_0113:0b3e</c> on a bundle's pieces or the scroll itself
    /// (<see cref="SotsbScrolls"/>), titled "in Bundle" (CS:3B1D) / "on Scroll" (CS:3B13).</summary>
    public static byte ScrollListKind(byte[] scroll) => scroll[0x2E] == 0x49 ? (byte)7 : (byte)2;
}

/// <summary>
/// <see cref="ISotsbItemCalls"/> on the effect engine: the item-effect routine <c>tpov_00a4:3908</c>, SotSB's ability
/// recalculation <c>tpov_0145:16c0</c> and the effect removal <see cref="EffectHandlers.RemoveEffect"/>.
/// </summary>
public sealed class SotsbItemCalls(EffectHandlers effects) : ISotsbItemCalls
{
    /// <summary><c>tpov_00a4:3908</c>(removed, item, creature): DS:8DB8 = 0; readied, the item's effect 0x3D is added
    /// (<c>tpov_0145:1235</c>(1, 0xFF, 0, id): no minutes, param 0xFF, removal runs the handler), unreadied the first
    /// with that id removed (<c>tpov_0145:00a6</c>). No handler call on adding (Curse's 0x93 also calls it outside a fight).</summary>
    public void ItemEffect(EclCharacter c, byte[] item, bool removed)
    {
        if (removed)
            effects.RemoveEffect(c, item[0x3D]);
        else
            EffectHandlers.AddEffect(c, item[0x3D], 0, 0xFF, true);
    }

    /// <summary><c>tpov_0145:16c0</c> (<see cref="SotsbAbilities.Recalculate"/>) with the engine's class table.</summary>
    public void AbilityRecalc(int which, EclCharacter c) =>
        SotsbAbilities.Recalculate(which, c, effects.SotsbClassLevels, effects);

    public void RemoveEffect(EclCharacter c, byte id) => effects.RemoveEffect(c, id);
}

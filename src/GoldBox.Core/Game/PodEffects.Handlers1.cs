using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// PoD's effect handlers tpov_007c:00f5..0e5b (docs/re/pod-effects.md section 2), each its routine read whole and matched
// under emulation (tools/scripts/pod_handler_oracle.py, PodEffectHandlerTests). Record offsets are PoD's 510-byte
// record (docs/re/pod-records.md): 0x147 the hostile / control byte, 0x167 alignment, 0x1A4 / 0x1A5 the creature-type
// flags, 0x1EF / 0x1F0 the side and autocombat bytes, 0x1F2 / 0x1F3 AC and rear AC (60 − x), 0x1F4 / 0x1F5 the
// regeneration pair (bytes read as the program's), 0x1FC HP.
public sealed partial class PodEffects
{
    /// <summary>PoD's spell table from DS:6518 (16 bytes a spell; lane E's spell unit owns its meaning): handler 0x1C
    /// reads DS:6528 + 16·spell, handlers 0x28 and 0x39 DS:651B + 16·spell (the same bytes the program reads). Null: read 0.</summary>
    public byte[]? SpellTable { get; set; }

    /// <summary>PoD DS:9CFE, an age changed: set by handler 0x27 (PoD tpov_007c:0eb6 in tpov_007c:0e5b); the fight end runs
    /// the ageing PoD tpov_005f:03e1 while it is set (<see cref="EffectHandlers.PodRun"/> carries it to the game's cell).</summary>
    public byte Cell9CFE { get; set; }

    /// <summary>PoD DS:94D5, the start menu's "game saved" flag, which handler 0x36 reads where its twin 0x32 reads
    /// the last saving throw DS:A7E7: it doubles cold damage only while it is 0. The live host feeds the save here (an
    /// original bug fixed, EffectHandlers.PodFeedSave, docs/re/original-bugs.md).</summary>
    public byte Cell94D5 { get; set; }

    /// <summary>A creature's readied weapon (record +0x1AB, an item; null = nil). The host's; the default has none.</summary>
    public Func<EclCharacter, byte[]?> WeaponOf { get => _weaponOf ?? (_ => null); set => _weaponOf = value; }

    private Func<EclCharacter, byte[]?>? _weaponOf;

    /// <summary>The host set <see cref="WeaponOf"/>.</summary>
    public bool HasWeaponOf => _weaponOf is not null;

    /// <summary>PoD DS:651B + 16·spell.</summary>
    private byte SpellByte2(int spell) => SpellTable is { } t && 3 + spell * 16 < t.Length ? t[3 + spell * 16] : (byte)0;

    /// <summary>PoD DS:6528 + 16·spell.</summary>
    private byte SpellByte(int spell) => SpellTable is { } t && 0x10 + spell * 16 < t.Length ? t[0x10 + spell * 16] : (byte)0;

    private bool IsCurrent(EclCharacter c) => ReferenceEquals(c, Current);

    /// <summary>The routines of this file and the next; false when <paramref name="routine"/> is none of them.</summary>
    private bool Run(string routine, EclCharacter c, byte[] node, bool removed)
    {
        if (EmptyRoutines.Contains(routine))
            return true;
        return Run1(routine, c, node, removed) || Run2(routine, c, node, removed) || Run3(routine, c, node, removed) ||
               Run4(routine, c, node, removed) || Run5(routine, c, node, removed) ||
               Run6(routine, c, node, removed) || Run7(routine, c, node, removed) || RunDrain(routine, c);
    }

    private bool Run1(string routine, EclCharacter c, byte[] node, bool removed)
    {
        switch (routine)
        {
            case "00f5": // PoD tpov_007c:00f5 (0x1B, 0x1F, 0x33..0x35): the carrier's actions end, removed or not
                Calls.EndActions(c);
                return true;
            case "0128": // PoD tpov_007c:0128 (1, Bless): morale + 5, attack + 1
                if (!removed)
                {
                    Morale += 5;
                    AttackRoll++;
                }
                return true;
            case "013e": // PoD tpov_007c:013e (2, Curse): morale − 5 (not below 0), attack − 1
                if (!removed)
                {
                    Morale = Morale < 5 ? (byte)0 : (byte)(Morale - 5);
                    AttackRoll--;
                }
                return true;
            case "017a": // PoD tpov_007c:017a (3)
                Handler017A(c, node);
                return true;
            case "020f": // PoD tpov_007c:020f (4): the current character's type flags (0x1A4) bit 0 → attack − 7
                if (!removed && Current is { } a && (a.Pools[0x1A4] & 1) != 0)
                    AttackRoll -= 7;
                return true;
            case "0230": // PoD tpov_007c:0230 (6): element bit 2 → nothing of it
                if (!removed)
                    NullifyElement(4);
                return true;
            case "0244": // PoD tpov_007c:0244 (7): the other creature's 0x1A5 bit 2 → attack + 1
                if (!removed && TakeOther(c) is { } o07 && (o07.Pools[0x1A5] & 4) != 0)
                    AttackRoll++;
                return true;
            case "027e": // PoD tpov_007c:027e (8, 0x2D): the current character's alignment (0x167) 2, 5 or 8 → save + 2, attack − 2
                if (!removed && Current is { } a8 && a8.Pools[0x167] is 2 or 5 or 8)
                {
                    SaveRoll += 2;
                    AttackRoll -= 2;
                }
                return true;
            case "02b9": // PoD tpov_007c:02b9 (9, 0x2E): alignment 0, 3 or 6 → save + 2, attack − 2
                if (!removed && Current is { } a9 && a9.Pools[0x167] is 0 or 3 or 6)
                {
                    SaveRoll += 2;
                    AttackRoll -= 2;
                }
                return true;
            case "02f4": // PoD tpov_007c:02f4 (0x0A): element bit 1 → damage halved (signed), save + 3
                if (!removed && (ElementMask & 2) != 0)
                {
                    Damage = (short)(Damage / 2);
                    SaveRoll += 3;
                }
                return true;
            case "031b": // PoD tpov_007c:031b (0x0B, Charm)
                Charm031B(c, node, removed);
                return true;
            case "0406": // PoD tpov_007c:0406 (0x0D): without element bit 3 save + 1; attack − 1
                if (!removed)
                {
                    if ((ElementMask & 8) == 0)
                        SaveRoll++;
                    AttackRoll--;
                }
                return true;
            case "042b": // PoD tpov_007c:042b (0x0F)
                if (!removed && AddUnlocked(10, node[3], 0x1A, c) && c.Pools[0x1FC] > 1)
                {
                    ElementMask = 0;
                    Calls.Damage(c, 1, 0, 0);
                    if (!InFight)
                        Calls.Status(c, (byte)(IsCurrent(c) ? 1 : 0));
                }
                return true;
            case "04ba": // PoD tpov_007c:04ba (0x11): AC (0x1F2) at least 0x39; save + 1; spell 0x0F → no damage
                if (!removed)
                {
                    if (c.Pools[0x1F2] < 0x39)
                        c.Pools[0x1F2] = 0x39;
                    SaveRoll++;
                    if (Spell == 0x0F)
                        Damage = 0;
                }
                return true;
            case "04f1": // PoD tpov_007c:04f1 (0x12): 1d100 below 31 → effects 0x0B and 0x35 do not take
                if (!removed && Calls.Dice(1, 100) < 0x1F)
                {
                    Nullify(0x0B);
                    Nullify(0x35);
                }
                return true;
            case "051b": // PoD tpov_007c:051b (0x14): element bit 0 → damage halved, save + 3
                if (!removed && (ElementMask & 1) != 0)
                {
                    Damage = (short)(Damage / 2);
                    SaveRoll += 3;
                }
                return true;
            case "0542": // PoD tpov_007c:0542 (0x15): the spell being cast (combat record +0) is lost
                if (!removed)
                {
                    var r = Combat(c);
                    if (r[2] != 0)
                        Calls.Message(c, T("ds:4025+ds:437f"), 10, 1);
                    if (r[0] > 0)
                        Calls.ForgetSpell(c, r[0]);
                    r[0] = 0;
                    r[2] = 0;
                    r[1] = 0;
                }
                return true;
            case "060d": // PoD tpov_007c:060d (0x16): with effect 0x37 a combat line; effect 0x0F leaves under the lock
                if (!removed)
                {
                    if (Calls.FindEffect(c, 0x37) is not null)
                        Calls.CombatLine(c, 4, T("tpov_007c:05f7"));
                    Lock = 1;
                    Calls.RemoveEffect(c, 0x0F, null);
                    Lock = 0;
                }
                return true;
            case "0886": // PoD tpov_007c:0886 (0x19): the current character without effect 0x18 → attack − 4
                if (!removed && Current is { } a19 && Calls.FindEffect(a19, 0x18) is null)
                    AttackRoll -= 4;
                return true;
            case "08b6": // PoD tpov_007c:08b6 (0x1A): the other creature's type flags bit 7 → attack + 1
                if (!removed && TakeOther(c) is { } o1a && (o1a.Pools[0x1A4] & 0x80) != 0)
                    AttackRoll++;
                return true;
            case "0903": // PoD tpov_007c:0903 (0x1C, Mirror Image)
                if (!removed)
                    MirrorImage0903(c, node);
                return true;
            case "09e5": // PoD tpov_007c:09e5 (0x1D): damage − damage div 4 (signed)
                if (!removed)
                    Damage = (short)(Damage - Damage / 4);
                return true;
            case "0a11": // PoD tpov_007c:0a11 (0x1E), in a fight, removed or not
                if (InFight)
                {
                    var r = Combat(c);
                    if (r[2] != 0)
                        Calls.Message(c, T("tpov_007c:0a05"), 10, 1);
                    r[2] = 0;
                    r[1] = 0;
                    Calls.Recalc(c);
                    c.Pools[0x1F2] -= 2;
                    c.Pools[0x1F3] -= 2;
                    if (IsCurrent(c))
                        Calls.Panel(c);
                }
                return true;
            case "0aea": // PoD tpov_007c:0aea (0x20, Dispel Evil)
                if (!removed && TakeOther(c) is { } o20)
                {
                    if ((o20.Pools[0x1A4] & 1) != 0 && !Calls.Save(o20, 4, 0))
                    {
                        Calls.CombatLine(o20, 8, T("tpov_007c:0ac9"));
                        Calls.RemoveEffect(c, 4, null);
                        Calls.RemoveEffect(c, 0x20, null);
                    }
                    else
                        Calls.Message(o20, T("tpov_007c:0ad6"), 10, 1);
                }
                return true;
            case "0bb2": // PoD tpov_007c:0bb2 (0x21): attack − 4, AC and rear AC − 4, save − 4
                if (!removed)
                {
                    AttackRoll -= 4;
                    c.Pools[0x1F2] -= 4;
                    c.Pools[0x1F3] -= 4;
                    SaveRoll -= 4;
                }
                return true;
            case "0be1": // PoD tpov_007c:0be1 (0x22): handlers 0x2B and 0x2C run on the same node
                if (!removed)
                {
                    Calls.CallHandler(0x2B, c, node, 0);
                    Calls.CallHandler(0x2C, c, node, 0);
                }
                return true;
            case "0c4a": // PoD tpov_007c:0c4a (0x23, Confusion)
                if (!removed)
                    Confusion0C4A(c, node);
                return true;
            case "0e16": // PoD tpov_007c:0e16 (0x24): attack − 4, save − 4
                if (!removed)
                {
                    AttackRoll -= 4;
                    SaveRoll -= 4;
                }
                return true;
            case "0e2d": // PoD tpov_007c:0e2d (0x25): initiative (combat record +3) 0 → target blocked, attack 0xFF
                if (!removed && Combat(c)[3] == 0)
                {
                    TargetBlocked = 1;
                    AttackRoll = 0xFF;
                }
                return true;
            case "0e5b": // PoD tpov_007c:0e5b (0x27)
                if (!removed)
                {
                    if ((node[3] & 0x20) == 0)
                    {
                        node[3] += 0x20;
                        Calls.Message(c, T("tpov_007c:0e56"), 10, 1);
                        c.Pools.SetWord(0xB0, (ushort)(c.Pools.Word(0xB0) + 1));
                        Cell9CFE = 1;
                    }
                    SetCell(0xA7D4, Cell(0xA7D4) << 1);
                    SetCell(0xA7D3, Cell(0xA7D3) << 1);
                }
                return true;
        }
        return false;
    }

    /// <summary>PoD tpov_007c:017a (3), removed or not: the node's param (+3) above the carrier's 0x1F4 + 0x1F5 (a byte
    /// sum) loses that much, else effect 3 leaves; then the effect message (flag 1, tpov_007c:0162) and the window
    /// cleared, and tpov_00ec:2cf6 on the carrier.</summary>
    private void Handler017A(EclCharacter c, byte[] node)
    {
        byte sum = (byte)(c.Pools[0x1F5] + c.Pools[0x1F4]);
        if (node[3] > sum)
            node[3] -= sum;
        else
            Calls.RemoveEffect(c, 3, null);
        Calls.EffectMessage(c, 1, T("tpov_007c:0162"));
        Calls.ClearMessages();
        Calls.EndActions(c);
    }

    /// <summary>PoD tpov_007c:031b (0x0B, Charm). Added (param bit 5 clear): param + 0x20 + 0x40·side (0x1EF), the side
    /// := the param's bit 7, autocombat (0x1F0) on, the control byte 0x147 below 0x80 → 0xB3, the combat target nil and
    /// the teams counted; morale 100 either way. Removed: the side := the param's bit 6; a control byte 0xB3 → 0 with
    /// autocombat off.</summary>
    private void Charm031B(EclCharacter c, byte[] node, bool removed)
    {
        if (!removed)
        {
            if ((node[3] & 0x20) == 0)
            {
                node[3] = (byte)(node[3] + 0x20 + c.Pools[0x1EF] * 0x40);
                c.Pools[0x1EF] = (byte)(node[3] >> 7);
                c.Pools[0x1F0] = 1;
                if (c.Pools[0x147] < 0x80)
                    c.Pools[0x147] = 0xB3;
                Combat(c).Target = null;
                Calls.CountTeams();
            }
            Morale = 100;
        }
        else
        {
            c.Pools[0x1EF] = (byte)((node[3] & 0x40) >> 6);
            if (c.Pools[0x147] == 0xB3)
            {
                c.Pools[0x147] = 0;
                c.Pools[0x1F0] = 0;
            }
        }
    }

    /// <summary>PoD tpov_007c:0903 (0x1C, Mirror Image): in a fight, 1d(images + 1) above 1 (images = param bits 5..7)
    /// and either a single-target attack or a spell whose table byte (DS:6528 + 16·spell) is 0: nothing of the attack
    /// (tpov_007c:0081(0)), the message, one image fewer (none left: effect 0x1C leaves).</summary>
    private void MirrorImage0903(EclCharacter c, byte[] node)
    {
        if (!InFight)
            return;
        if (Calls.Dice(1, (byte)((node[3] >> 5) + 1)) <= 1)
            return;
        if (MultiTarget != 0 && (Spell == 0 || SpellByte(Spell) != 0))
            return;
        Nullify(0);
        Calls.Message(c, T("tpov_007c:08f5"), 10, 1);
        int n = (node[3] >> 5) - 1;
        if ((byte)n == 0)
            Calls.RemoveEffect(c, 0x1C, null);
        else
            node[3] = (byte)((n << 5) | (node[3] & 0x1F));
    }

    /// <summary>PoD tpov_007c:0c4a (0x23, Confusion): 1d100 1..10 → effect 0x23 leaves, combat record +0x0F := 1,
    /// autocombat on, the control byte below 0x80 → 0xB3, the target nil, effect 0x6F for 10 with its message;
    /// 11..60 → the message and the actions end; 61..80 → effect 0x4D (param the side) with its message and its handler;
    /// 81..100 → the message. Then a saving throw (type 4, −2) ends it.</summary>
    private void Confusion0C4A(EclCharacter c, byte[] node)
    {
        byte r = Calls.Dice(1, 100);
        if (r is >= 1 and <= 10)
        {
            Calls.RemoveEffect(c, 0x23, null);
            var cr = Combat(c);
            cr[0x0F] = 1;
            c.Pools[0x1F0] = 1;
            if (c.Pools[0x147] <= 0x7F)
                c.Pools[0x147] = 0xB3;
            cr.Target = null;
            Calls.AddEffectText(c, 0x6F, 10, 0, 1, 1, 0, T("tpov_007c:0c1c"));
        }
        else if (r is >= 11 and <= 60)
        {
            Calls.EffectMessage(c, 1, T("tpov_007c:0c26"));
            Calls.ClearMessages();
            Calls.EndActions(c);
        }
        else if (r is >= 61 and <= 80)
        {
            Calls.AddEffectText(c, 0x4D, 1, c.Pools[0x1EF], 1, 1, 0, T("tpov_007c:0c32"));
            Calls.CallHandler(0x4D, c, null, 0);
        }
        else if (r is >= 81 and <= 100)
        {
            Calls.EffectMessage(c, 1, T("tpov_007c:0c3f"));
            Calls.ClearMessages();
        }
        if (Calls.Save(c, 4, 0xFE))
            Calls.RemoveEffect(c, 0x23, null);
    }
}

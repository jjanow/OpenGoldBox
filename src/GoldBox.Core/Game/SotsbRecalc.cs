using System.Runtime.CompilerServices;
using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Secret of the Silver Blades v1.30's two record recalculations, ported whole from GAME.OVR (docs/re/sotsb-save.md
/// "The recalculations"): the stat recalculation <c>tpov_0151:2141</c> (<see cref="Stat"/>, the VM's
/// <see cref="EclVm.SotsbStatRecalc"/>) and the class recalculation <c>tpov_0164:0366</c> (<see cref="Class"/>,
/// <see cref="EclVm.SotsbClassRecalc"/>). They are Curse's <c>tpov_00ed:0c20</c> / <c>tpov_00fe:03c6</c> on SotSB's
/// record with SotSB's own steps (seven classes, 19-level tables, the movement <c>tpov_0151:25ea</c>, slot gains per
/// spell level 1..7). Confirmed against the program under emulation (<c>tools/scripts/sotsb_recalc_oracle.py</c>,
/// SotsbRecalcTests). The tables are read from the program's data segment (<see cref="Segment"/>: START.EXE's DS with
/// the <c>ITEMS</c> table at DS:7524), so levels and abilities outside the tables read what the program reads.
/// </summary>
public sealed class SotsbRecalc
{
    /// <summary>DS offsets of the tables the routines read (docs/re/sotsb-program-tables.md section 4).</summary>
    public const int Thac0 = 0x4C0C, ClassItemBits = 0x4C92, ThiefBase = 0x4CAD, ThiefRace = 0x4D3D, ThiefDex = 0x4D48,
        ClericGain = 0x50A1, PaladinGain = 0x52D2, RangerGain = 0x538D, MageGain = 0x5448, Saves = 0x5592,
        SavesSecond = 0x57AE, Spells = 0x449D, SpellCount = 0x75, ItemTable = 0x7524, ItemTableSize = 0x800;

    /// <summary>
    /// The DS window <see cref="Class"/> can read with any record (the item table aside): from the spell table's id 1
    /// (DS:449D + 16) to the saves' last reach (DS:5592 + 6·0x5A + 127·5 + 4, and the second-class thief row DS:57AE +
    /// 127·5 + 4, the same cell). In between, the signed levels, races and the unsigned Dexterity reach past each table
    /// into its neighbours (THAC0 −128..+0xF1, thief base and race ±0x400, Dexterity up to +0x500, the slot gains up to
    /// level 127); an imported module carries the program's bytes there that no rules file owns (<c>rules/recalc.json</c>).
    /// </summary>
    public const int ReachStart = Spells + 16, ReachEnd = Saves + 6 * 0x5A + 127 * 5 + 4 + 1;

    /// <summary>SotSB's arrow and bolt types (the equipment slots 11 and 12, record 0x191 / 0x195), Curse's 0x49 / 0x1C.</summary>
    public const byte ArrowType = 0x1E, BoltType = 0x0C;

    /// <summary>SotSB's race code of a human (its name table: 1..5 are Curse's 2, 4, 1, 3, 5; 6 is Human).</summary>
    public const byte HumanRace = 6;

    /// <summary>True: <see cref="ThiefSkills"/> reads the race table's row 6 as the program does, Curse's Half-Orc row
    /// left in SotSB's human slot. False (the default): a human gets no race adjustment, as Curse's own Human row (all
    /// 0); original bug "SotSB human thieves get the Half-Orc's skills" (docs/re/original-bugs.md, user s160). The
    /// program oracle runs with true.</summary>
    public bool FaithfulHumanThiefRow { get; init; }

    /// <summary>The attack rate as the program sets it, class by class, each writing over the last: a former fighter's 3/2 over
    /// a ranger's 2/1. An original bug (original-bugs.md); the port keeps the best unless this is set, for the oracles.</summary>
    public bool FaithfulAttackRate { get; init; }

    /// <summary>[Test seam] True: the Dexterity table's two typing errors as the program has them (false, the default:
    /// mended, <see cref="LevelStatsTables.MendThiefDex"/>). The oracle tests run with true.</summary>
    public bool ThiefDexAsProgram { get; init; }

    private sbyte DexAdjustment(byte dexterity, int skill)
    {
        sbyte v = (sbyte)D(ThiefDex + dexterity * 5 + skill);
        return ThiefDexAsProgram ? v : LevelStatsTables.MendThiefDex(dexterity, skill, v);
    }

    private readonly byte[] _ds = new byte[0x10000];
    private readonly ConditionalWeakTable<EclCharacter, byte[]?[]> _equipment = new();

    /// <summary>The data segment (64 KB; <paramref name="ds"/> copied from offset 0, the rest zero).</summary>
    public SotsbRecalc(ReadOnlySpan<byte> ds)
    {
        ds[..Math.Min(ds.Length, _ds.Length)].CopyTo(_ds);
        Items = new BaseItemTable(_ds.AsSpan(ItemTable, ItemTableSize).ToArray()).WithSotsbTypes();
    }

    /// <summary>The segment the recalculations read: the program's DS (<paramref name="programDs"/>, START.EXE's
    /// image from the data segment on) with <paramref name="itemTable"/> (the <c>ITEMS</c> file's 2048 bytes after its
    /// header, as the start-up loads them) at DS:7524.</summary>
    public static SotsbRecalc Segment(ReadOnlySpan<byte> programDs, BaseItemTable itemTable)
    {
        var ds = new byte[0x10000];
        programDs[..Math.Min(programDs.Length, ds.Length)].CopyTo(ds);
        for (int t = 0; t < BaseItemTable.Count; t++)
            for (int k = 0; k < BaseItemTable.EntrySize; k++)
                ds[ItemTable + t * 16 + k] = itemTable[t, k];
        return new SotsbRecalc(ds);
    }

    /// <summary>Wires both routines into <paramref name="vm"/>: <see cref="EclVm.SotsbStatRecalc"/> (the party movement
    /// modifier from $7F72, [DS:67CA] + 0x6E4, at the time of the call) and <see cref="EclVm.SotsbClassRecalc"/>. The VM
    /// runs them where the program does: LoadChar and the join (<c>SotsbSaveGame</c>), ADDNPC, DESTROY ITEMS.
    /// A record that is not SotSB's 439 bytes (a host without SotSB's monster loader `SotsbNpcLoader`) is left as it is, with a
    /// diagnostic. LoadChar runs <see cref="Load"/> (<see cref="EclVm.SotsbLoadRecalc"/>): with
    /// <paramref name="faithful"/> false the original bug "Stats of an unreadied item" is fixed
    /// (docs/re/original-bugs.md).</summary>
    public void Attach(EclVm vm, bool faithful = false)
    {
        bool Sotsb(EclCharacter c, string routine)
        {
            if (c.Record.Length == EclCharacter.SotsbRecordSize)
                return true;
            vm.Diagnostics.Add($"(b) not a SotSB record (a test or another game's record): {routine} skipped: {c.Name} has a {c.Record.Length}-byte record, not SotSB's 439");
            return false;
        }
        vm.SotsbStatRecalc = c =>
        {
            if (Sotsb(c, "tpov_0151:2141"))
                Stat(c, vm.Memory.Read(FightRules.CotabPartyMoveCell));
        };
        vm.SotsbClassRecalc = c =>
        {
            if (Sotsb(c, "tpov_0164:0366"))
                Class(c);
        };
        // tpov_0100:1c0f for DESTROY ITEMS and ROB (outside a fight: context 0), with its item handler tpov_0100:1a23
        // (SotsbItemHandler, kinds 0, 1, 3, 5, 9) as the host set it (EclVm.SotsbItemHandler); without one reported.
        Func<EclCharacter, byte[], ReadyResult> ready = (c, item) => Sotsb(c, "tpov_0100:1c0f")
            ? Ready(c, item, 0, (m, it, removed) =>
            {
                if (vm.SotsbItemHandler is { } handler)
                    handler(m, it, removed);
                else
                    vm.Diagnostics.Add($"tpov_0100:1a23 (item handler kind {it[0x3E] & 0x7F}, {(removed ? "unready" : "ready")}) on {m.Name}: no SotSB spell kit, not run");
            })
            : new ReadyResult(ReadyRefusal.None, null, false);
        vm.SotsbReady = ready;
        vm.PartyRules.SotsbReady = ready;
        vm.SotsbLoadRecalc = c =>
        {
            if (Sotsb(c, "LoadChar's tpov_0151:2141 / tpov_0164:0366"))
                Load(c, vm.Memory.Read(FightRules.CotabPartyMoveCell), !faithful);
        };
    }

    /// <summary>
    /// LoadChar's pair (<c>tpov_00f8:1ceb</c>): <see cref="Stat"/> then <see cref="Class"/>. The class pass unreadies the
    /// items the classes cannot use only after the stats counted them (an original bug, as Curse's: the record keeps
    /// their hands, to-hit, damage and AC until the next load). <paramref name="fixStatsAfterUnready"/>: after an
    /// unready both run again, so a load of the saved character changes nothing.
    /// </summary>
    public void Load(EclCharacter c, ushort partyMove, bool fixStatsAfterUnready)
    {
        var readied = c.Items.Select(i => i[0x34]).ToArray();
        Stat(c, partyMove);
        Class(c);
        if (fixStatsAfterUnready && c.Items.Where((it, i) => it[0x34] != readied[i]).Any())
        {
            Stat(c, partyMove);
            Class(c);
        }
    }

    /// <summary>The item table at DS:7524 (the movement's view of it).</summary>
    public BaseItemTable Items { get; }

    /// <summary>DS:64DA as the last <see cref="Stat"/> left it: the summed weight of the readied items. No reader: its
    /// only accesses are this routine's stores (<c>tpov_0151:21a2</c>, <c>:21f7</c>; byte scan s160).</summary>
    public ushort ReadiedWeight { get; private set; }

    private byte D(int off) => _ds[off & 0xFFFF];
    private byte Item(int type, int k) => _ds[ItemTable + type * 16 + k];
    private static sbyte S(byte b) => (sbyte)b;

    /// <summary>The equipment pointers (record 0x165 + 4k, k = 0..12) the last <see cref="Stat"/> on
    /// <paramref name="c"/> set (all null before one ran: a record read from a file has them zeroed).</summary>
    public byte[]?[] Equipment(EclCharacter c) => _equipment.TryGetValue(c, out var eq) ? eq : new byte[]?[13];

    /// <summary>Sets <paramref name="c"/>'s equipment pointers (as a test or a host that holds them otherwise does).</summary>
    public void SetEquipment(EclCharacter c, byte[]?[] equipment) => _equipment.AddOrUpdate(c, equipment);

    /// <summary>
    /// <c>tpov_0100:1c0f</c>, Ready / unready on the current character (DS:7D38): PoR's 0x2250A
    /// (<see cref="ItemCommands.Ready"/>) on SotSB's record (hands 0x199, class mask 0x130, computer-controlled 0x1A9,
    /// the fight context DS:67E7 = 5) with the equipment pointers 0x165 + 4k as the last <see cref="Stat"/> left them
    /// (<see cref="Equipment"/>; the routine does not rebuild them) and SotSB's arrow / bolt types 0x1E / 0x0C (slots
    /// 11 / 12). The refusals and their texts are PoR's ("It's Cursed", "Wrong Class", "already using " + the slot's
    /// item, "Your hands are full!"). An item with +0x3E above 0x7F runs the item handler <c>tpov_0100:1a23</c> with 1
    /// after a ready and 0 after an unready: <paramref name="handler"/> gets PoR's sense (removed = true on the
    /// unready). Confirmed under emulation (<c>tools/scripts/sotsb_ready_oracle.py</c>, SotsbReadyTests).
    /// </summary>
    public ReadyResult Ready(EclCharacter c, byte[] item, byte context, Action<EclCharacter, byte[], bool>? handler) =>
        ItemCommands.Ready(Items, c, item, context, handler, ArrowType, BoltType, Equipment(c));

    /// <summary>
    /// <c>tpov_0151:2141</c>: the 13 equipment pointers rebuilt (readied items, in list order: item-table slot 0..8 →
    /// that slot, a later item wins; slot 9 → the first free of the two ring slots; then type 0x1E → slot 11, 0x0C →
    /// slot 12); 0x160 the item count, 0x199 the hands (+1) of the readied items, the word 0x19B the weight (each
    /// item's word +0x37, times +0x39 when that is not 0) plus the seven coin words 0x103..0x110, DS:64DA the readied
    /// weight; 0x1AF..0x1B4 from 0x123..0x128; THAC0 0x1AA from 0x6A, AC 0x1AB from 0x129, damage 0x1B3: the Strength
    /// bonuses without a weapon (<c>:1296</c>, <c>:1339</c>, when 0x12A ≠ 0), the weapon <c>:0000</c>, the armour
    /// <c>:0278</c> per readied item, the movement <c>:25ea</c> (0x1B6 = its return / 2), AC 0x1AB = the sum of the
    /// five parts, 0x1AC = armour + other + ring − 2, and the attack level 0xE6.
    /// </summary>
    public void Stat(EclCharacter c, ushort partyMove)
    {
        var r = c.Record;
        var eq = new byte[]?[13];
        r[0x160] = 0;
        r[0x199] = 0;
        ushort total = 0, readied = 0;
        foreach (var it in c.Items)
        {
            r[0x160]++;
            ushort w = (ushort)(it[0x37] | it[0x38] << 8);
            if (it[0x39] != 0)
                w = (ushort)(it[0x39] * w);
            total += w;
            if (it[0x34] == 0)
                continue;
            readied += w;
            byte slot = Item(it[0x2E], 0);
            if (slot < 9)
                eq[slot] = it;
            else if (slot == 9)
            {
                if (eq[9] is null)
                    eq[9] = it;
                else if (eq[10] is null)
                    eq[10] = it;
            }
            if (it[0x2E] == ArrowType)
                eq[11] = it;
            if (it[0x2E] == BoltType)
                eq[12] = it;
            r[0x199] = (byte)(r[0x199] + Item(it[0x2E], 1));
        }
        ReadiedWeight = readied;
        _equipment.AddOrUpdate(c, eq);
        for (int k = 0; k < 7; k++)
            total += (ushort)(r[0x103 + 2 * k] | r[0x104 + 2 * k] << 8);
        c.SetWord(0x19B, total);
        for (int j = 1; j <= 2; j++)
        {
            r[0x1AE + j] = r[0x122 + j];
            r[0x1B0 + j] = r[0x124 + j];
            r[0x1B2 + j] = r[0x126 + j];
        }
        var f = new sbyte[5]; // Dex, shield, other items, ring, armour
        bool magic = false;
        r[0x19A] = 0;
        r[0x1AB] = r[0x129];
        r[0x1AA] = r[0x6A];
        f[0] = DexAc(r[0x17]);
        if (eq[0] is null)
        {
            r[0x1AA] = (byte)(r[0x1AA] + StrHit(c));
            r[0x1B3] = (byte)(r[0x1B3] + StrDamage(c));
        }
        Weapon(c, eq);
        foreach (var it in c.Items)
            if (it[0x34] != 0)
                Armour(r, it, f, ref magic);
        if (magic)
            f[3] = 0;
        byte move = FightRules.SotsbMovement(c, partyMove, Items);
        r[0x1B6] = (byte)(move / 2);
        if (f[4] < r[0x1AB])
            f[4] = (sbyte)r[0x1AB];
        r[0x1AB] = (byte)(f[0] + f[1] + f[2] + f[3] + f[4]);
        r[0x1AC] = (byte)(f[4] + f[2] + f[3] - 2);
        if ((S(r[0x113]) < 1 && S(r[0x114]) < 1 && S(r[0x115]) < 1
             // the program tests 0x11A three times (not 0x11A, 0x11B, 0x11C), a slip in the
             // source: names only, ported as computed (matched under the recalculation oracle)
             && (S(r[0x11A]) < 1 || !SecondClassActive(r)))
            || r[0x6B] == 0 || r[0x6B] == 7)
            r[0xE6] = 1;
        else
        {
            r[0xE6] = r[0x113];
            if (r[0xE6] < r[0x115])
                r[0xE6] = r[0x115];
            if (r[0xE6] < r[0x114])
                r[0xE6] = r[0x114];
        }
    }

    /// <summary><c>tpov_0151:0000</c>: the readied weapon (slot 0): THAC0 0x1AA from 0x6A (+ the Dexterity missile
    /// bonus <c>:117c</c> for flag 2), damage 0x1B3 = the table's +0x0B (+ the Strength bonuses for flag 4), the plus
    /// (+ the bolt's for flag 0x80, + the arrow's for flag 1) on both, + 1 THAC0 for types 0x12, 0x13, 0x16..0x1A;
    /// 0x1AF / 0x1B1 = the table's +9 / +10.</summary>
    private void Weapon(EclCharacter c, byte[]?[] eq)
    {
        if (eq[0] is not { } w)
            return;
        var r = c.Record;
        int t = w[0x2E];
        byte flags = Item(t, 14);
        r[0x1AA] = r[0x6A];
        if ((flags & 2) != 0)
            r[0x1AA] = (byte)(r[0x1AA] + DexMissile(r[0x17]));
        r[0x1B3] = Item(t, 11);
        if ((flags & 4) != 0)
        {
            r[0x1AA] = (byte)(r[0x1AA] + StrHit(c));
            r[0x1B3] = (byte)(r[0x1B3] + StrDamage(c));
        }
        byte plus = w[0x32];
        if (flags > 0x7F && eq[12] is { } bolt)
            plus = (byte)(plus + bolt[0x32]);
        if ((flags & 1) != 0 && eq[11] is { } arrow)
            plus = (byte)(plus + arrow[0x32]);
        r[0x1B3] = (byte)(r[0x1B3] + plus);
        if (t is > 0x15 and < 0x1B or 0x13 or 0x12)
            plus++;
        r[0x1AA] = (byte)(r[0x1AA] + plus);
        r[0x1AF] = Item(t, 9);
        r[0x1B1] = Item(t, 10);
    }

    /// <summary><c>tpov_0151:0278</c>: a readied item's AC (table +6 with bit 7 set): slot 1 → the shield part = AC +
    /// plus; AC 0 → ring slot 9: the highest plus, else the other part + plus, and 0x19A + the item's +0x33; else the
    /// armour part, when higher (magic body armour sets the flag that drops the ring part).</summary>
    private void Armour(byte[] r, byte[] it, sbyte[] f, ref bool magic)
    {
        int t = it[0x2E];
        byte ac = Item(t, 6);
        if (ac <= 0x7F)
            return;
        ac &= 0x7F;
        byte slot = Item(t, 0);
        sbyte plus = S(it[0x32]);
        if (slot == 1)
            f[1] = (sbyte)(ac + plus);
        else if (ac == 0)
        {
            if (slot == 9)
            {
                if (f[3] < plus)
                    f[3] = plus;
            }
            else
                f[2] = (sbyte)(f[2] + plus);
            r[0x19A] = (byte)(r[0x19A] + it[0x33]);
        }
        else if (f[4] < ac + plus)
        {
            f[4] = (sbyte)(ac + plus);
            if (plus > 0 && slot == 2)
                magic = true;
        }
    }

    /// <summary><c>tpov_0151:10fa</c>: the AC part of Dexterity (1..3 → −4, 4..6 → Dex − 7, 15..18 → Dex − 14, 19..20
    /// → 4, 21..23 → 5, 24..25 → 6, else 0).</summary>
    public static sbyte DexAc(byte dex) => dex switch
    {
        >= 1 and <= 3 => -4,
        >= 4 and <= 6 => (sbyte)(dex - 7),
        >= 15 and <= 18 => (sbyte)(dex - 14),
        19 or 20 => 4,
        >= 21 and <= 23 => 5,
        24 or 25 => 6,
        _ => 0,
    };

    /// <summary><c>tpov_0151:117c</c>: the missile bonus of Dexterity (0..2 → −4, 3..5 → Dex − 6, 16..18 → Dex − 15,
    /// 19..20 → 3, 21..23 → 4, 24..25 → 5, else 0).</summary>
    public static sbyte DexMissile(byte dex) => dex switch
    {
        < 3 => -4,
        <= 5 => (sbyte)(dex - 6),
        >= 16 and <= 18 => (sbyte)(dex - 15),
        19 or 20 => 3,
        >= 21 and <= 23 => 4,
        24 or 25 => 5,
        _ => 0,
    };

    /// <summary><c>tpov_0151:11fe</c>, the strength code (<see cref="Carrying.StrengthCode"/>; the stray stack
    /// byte for Str above 25 or exceptional Str above 100: rule (b) stack residue, 0 here).</summary>
    private static int Code(EclCharacter c) => Carrying.StrengthCode(c) ?? 0;

    /// <summary><c>tpov_0151:1296</c>: the to-hit bonus of Strength, 0 unless 0x12A ≠ 0.</summary>
    public static sbyte StrHit(EclCharacter c)
    {
        if (c[0x12A] == 0)
            return 0;
        return Code(c) switch
        {
            >= 1 and <= 3 => -3,
            4 or 5 => -2,
            6 or 7 => -1,
            >= 0x11 and <= 0x13 => 1,
            >= 0x14 and <= 0x16 => 2,
            >= 0x17 and <= 0x19 => 3,
            0x1A or 0x1B => 4,
            var k and >= 0x1C and <= 0x1E => (sbyte)(k - 0x17),
            _ => 0,
        };
    }

    /// <summary><c>tpov_0151:1339</c>: the damage bonus of Strength, 0 unless 0x12A ≠ 0.</summary>
    public static sbyte StrDamage(EclCharacter c)
    {
        if (c[0x12A] == 0)
            return 0;
        return Code(c) switch
        {
            1 or 2 => -2,
            >= 3 and <= 5 => -1,
            0x10 => 1,
            var k and >= 0x11 and <= 0x13 => (sbyte)(k - 0x10),
            var k and >= 0x14 and <= 0x1D => (sbyte)(k - 0x11),
            0x1E => 14,
            _ => 0,
        };
    }

    /// <summary><c>tpov_0164:0d6b</c> (<see cref="EclMemory.SotsbSecondClassActive"/>): 0xEF below <c>:0cf9</c>.</summary>
    private static bool SecondClassActive(byte[] r)
    {
        sbyte v = 0;
        if (r[0x6B] == 6)
        {
            int i = 0;
            while (i < 6 && r[0x111 + i] == 0)
                i++;
            v = S(r[0x111 + i]);
        }
        return S(r[0xEF]) < v;
    }

    /// <summary>
    /// The class change's recalculations (<c>tpov_0164:0f49</c>, <see cref="SotsbClassChange"/>): <see cref="Class"/>
    /// (<c>:0366</c>), then the cleric slots <c>:062c</c>, the magic-user's Intelligence limit <c>:07be</c> (Int below 12 /
    /// 14 clears slot 6 / 7), the saves <c>:07f9</c> and the thief skills <c>:0ac6</c> again, the last whatever the thief
    /// level.
    /// </summary>
    public void AfterClassChange(EclCharacter c)
    {
        Class(c);
        var r = c.Record;
        ClericSlots(r);
        if (r[0x13] < 12)
            r[0x14C] = 0;
        if (r[0x13] < 14)
            r[0x14D] = 0;
        SavesOf(c);
        ThiefSkills(r);
    }

    /// <summary>
    /// <c>tpov_0164:0366</c>: THAC0 0x6A = the highest table value over the seven classes' levels 0x111+k (DS:4C0C +
    /// 19k + level), the highest level 0xEE, the attack-count byte 0x121 (paladin and fighter above 6 → 3, above 12 →
    /// 4; ranger above 7 → 3, above 14 → 4); the spell slots <c>:0000</c>, the saves <c>:07f9</c>, the thief skills
    /// <c>:0ac6</c> when 0x117 &gt; 0; the usability mask 0x130 = the sum of DS:4C92[k] over the classes held (level
    /// above 0, or a former class's level 0x118+k above 0 and below 0xEE); each equipment pointer
    /// (<see cref="Equipment"/>) whose item the mask misses (table +13) and that is not cursed (+0x36 = 0) is unreadied
    /// (+0x34 := 0); with the second class active (<c>:0d6b</c>) the former levels 0x118+k count for 0x121, THAC0 and
    /// (thief) the skills again.
    /// </summary>
    public void Class(EclCharacter c)
    {
        var r = c.Record;
        byte best = 0;
        void Rate(byte rate) => r[0x121] = best = FaithfulAttackRate ? rate : Math.Max(best, rate);
        r[0x6A] = 0;
        for (int k = 0; k < 7; k++)
        {
            sbyte lvl = S(r[0x111 + k]);
            byte t = D(Thac0 + k * 19 + lvl);
            if (r[0x6A] < t)
                r[0x6A] = t;
            if (S(r[0xEE]) < lvl)
                r[0xEE] = (byte)lvl;
            if (k is 3 or 2)
            {
                if (lvl > 6)
                    Rate(3);
                if (lvl > 12)
                    Rate(4);
            }
            else if (k == 4)
            {
                if (lvl > 7)
                    Rate(3);
                if (lvl > 14)
                    Rate(4);
            }
        }
        Slots(c);
        SavesOf(c);
        if (S(r[0x117]) > 0)
            ThiefSkills(r);
        r[0x130] = 0;
        for (int k = 0; k < 7; k++)
            if (S(r[0x111 + k]) > 0 || (S(r[0x118 + k]) > 0 && S(r[0x118 + k]) < S(r[0xEE])))
                r[0x130] = (byte)(r[0x130] + D(ClassItemBits + k));
        foreach (var it in Equipment(c))
            if (it is not null && (Item(it[0x2E], 13) & r[0x130]) == 0 && it[0x36] == 0)
                it[0x34] = 0;
        if (!SecondClassActive(r))
            return;
        for (int k = 0; k < 7; k++)
        {
            sbyte lvl = S(r[0x118 + k]);
            if (k is 2 or 3)
            {
                if (lvl >= 13)
                    Rate(4);
                else if (lvl > 6)
                    Rate(3);
            }
            else if (k == 4)
            {
                if (lvl >= 15)
                    Rate(4);
                else if (lvl > 7)
                    Rate(3);
            }
            else if (k == 6 && lvl > 0)
                ThiefSkills(r);
            byte t = D(Thac0 + k * 19 + lvl);
            if (r[0x6A] < t)
                r[0x6A] = t;
        }
    }

    /// <summary>
    /// <c>tpov_0164:0000</c>: the spell slots 0x132..0x14D cleared; per class with a level (the former level 0x118+k
    /// when the second class is active and it is not 0): cleric <c>:062c</c>; paladin above 8 the gains DS:52D2 for
    /// levels 9..level into the cleric slots; ranger above 7 DS:538D (spell levels 1..3 → 0x139.., 4..5 → 0x147..);
    /// magic-user: slot 1 + 1, the gains DS:5448 for levels 2..level, then <c>:07be</c> (Int below 12 / 14 clears
    /// 0x14C / 0x14D). After the cleric, paladin and ranger the known-spell bytes 0x70 + id (ids 1..0x75) are set for
    /// each spell of the class (DS:449D + 16 id: class 0 cleric, 1 druid, 3 magic-user) with a slot at its level. Each
    /// readied item with special +0x3E = 0x81 doubles 0x14B. The druid gets no slots here.
    /// </summary>
    private void Slots(EclCharacter c)
    {
        var r = c.Record;
        r.AsSpan(0x132, 0x1C).Clear();
        bool second = SecondClassActive(r);
        for (int k = 0; k < 7; k++)
        {
            sbyte lvl = second && r[0x118 + k] != 0 ? S(r[0x118 + k]) : S(r[0x111 + k]);
            if (lvl <= 0)
                continue;
            if (k == 0)
            {
                ClericSlots(r);
                KnownSpells(r, (cls, l) => cls == 0 && r[0x131 + l] != 0);
            }
            else if (k == 3)
            {
                if (lvl <= 8)
                    continue;
                for (int j = 9; ; j++)
                {
                    for (int s = 1; s <= 7; s++)
                        r[0x131 + s] = (byte)(r[0x131 + s] + D(PaladinGain + j * 7 + s));
                    if (j == lvl)
                        break;
                }
                KnownSpells(r, (cls, l) => cls == 0 && r[0x131 + l] != 0);
            }
            else if (k == 4)
            {
                if (lvl <= 7)
                    continue;
                for (int j = 8; ; j++)
                {
                    for (int s = 1; s <= 3; s++)
                        r[0x138 + s] = (byte)(r[0x138 + s] + D(RangerGain + j * 7 + s));
                    for (int s = 4; s <= 5; s++)
                        r[0x146 + s - 3] = (byte)(r[0x146 + s - 3] + D(RangerGain + j * 7 + s));
                    if (j == lvl)
                        break;
                }
                KnownSpells(r, (cls, l) => (cls == 1 && r[0x138 + l] != 0) || (cls == 3 && r[0x146 + l] != 0));
            }
            else if (k == 5)
            {
                r[0x147]++;
                if (lvl > 1)
                    for (int j = 2; ; j++)
                    {
                        for (int s = 1; s <= 7; s++)
                            r[0x146 + s] = (byte)(r[0x146 + s] + D(MageGain + j * 7 + s));
                        if (j == lvl)
                            break;
                    }
                if (r[0x13] < 12)
                    r[0x14C] = 0;
                if (r[0x13] < 14)
                    r[0x14D] = 0;
            }
        }
        foreach (var it in c.Items)
            if (it[0x3E] == 0x81 && it[0x34] != 0)
                r[0x14B] = (byte)(r[0x14B] + r[0x14B]);
    }

    /// <summary>The known-spell pass: 0x70 + id := 1 for each id 1..0x75 whose class byte (DS:449D + 16 id) and level
    /// byte (+1, signed) <paramref name="has"/> accepts.</summary>
    private void KnownSpells(byte[] r, Func<byte, sbyte, bool> has)
    {
        for (int id = 1; id <= SpellCount; id++)
            if (has(D(Spells + 16 * id), S(D(Spells + 16 * id + 1))))
                r[0x70 + id] = 1;
    }

    /// <summary><c>tpov_0164:062c</c>: the cleric slots from the effective level 0x111 + 0x118 × (second class active),
    /// in byte arithmetic: 2..7 cleared, 1 = 1, the gains DS:50A1 for levels 2..level, then the Wisdom bonus (Wis above
    /// 12 and 13: slot 1 + 1 each, 14 and 15: slot 2, 16: slot 3, 17: slot 4, each only on a slot already above 0;
    /// Wis below 17 clears slot 6, below 18 slot 7).</summary>
    internal void ClericSlots(byte[] r)
    {
        sbyte eff = (sbyte)(S(r[0x111]) + S(r[0x118]) * (SecondClassActive(r) ? 1 : 0));
        if (eff <= 0)
            return;
        for (int s = 2; s <= 7; s++)
            r[0x131 + s] = 0;
        r[0x132] = 1;
        if (eff > 1)
            for (int j = 2; ; j++)
            {
                for (int s = 1; s <= 7; s++)
                    r[0x131 + s] = (byte)(r[0x131 + s] + D(ClericGain + j * 7 + s));
                if (j == eff)
                    break;
            }
        byte wis = r[0x15];
        foreach (var (above, slot) in new[] { (12, 0x132), (13, 0x132), (14, 0x133), (15, 0x133), (16, 0x134), (17, 0x135) })
            if (wis > above && r[slot] != 0)
                r[slot]++;
        if (wis < 17)
            r[0x137] = 0;
        if (wis < 18)
            r[0x138] = 0;
    }

    /// <summary><c>tpov_0164:07f9</c>: the five saves 0xE8..0xEC = the lowest table value (DS:5592 + 0x5A k + 5 level +
    /// save) over the classes with a level above 0, and the thief row DS:57AE at the level 0x11E when 0x11E &lt; 0x117
    /// (names only, ported as computed: the test's intent unread, matched under the oracle); the first save gets the Constitution bonus (Con 4..6 +1, 7..10 +2, 11..13 +3, 14..17 +4, 18 +5) when a
    /// readied item has special 0x86 (+0x3E above 0x80, low bits 6; the first such item decides), and +1..+4 for Con
    /// 19..25.</summary>
    internal void SavesOf(EclCharacter c)
    {
        var r = c.Record;
        bool found = false;
        foreach (var it in c.Items)
        {
            if (found)
                break;
            if (it[0x3E] > 0x80 && it[0x34] != 0)
                found = (it[0x3E] & 0x7F) == 6;
        }
        for (int s = 0; s <= 4; s++)
        {
            r[0xE8 + s] = 0x14;
            for (int k = 0; k < 7; k++)
            {
                sbyte lvl = S(r[0x111 + k]);
                if (lvl > 0)
                {
                    byte v = D(Saves + k * 0x5A + lvl * 5 + s);
                    if (v < r[0xE8 + s])
                        r[0xE8 + s] = v;
                }
            }
            if (S(r[0x11E]) < S(r[0x117]))
            {
                byte v = D(SavesSecond + S(r[0x11E]) * 5 + s);
                if (v < r[0xE8 + s])
                    r[0xE8 + s] = v;
            }
            if (s != 0)
                continue;
            byte con = r[0x19];
            if (found)
                r[0xE8] = (byte)(r[0xE8] + con switch
                {
                    >= 4 and <= 6 => 1,
                    >= 7 and <= 10 => 2,
                    >= 11 and <= 13 => 3,
                    >= 14 and <= 17 => 4,
                    18 => 5,
                    _ => 0,
                });
            r[0xE8] = (byte)(r[0xE8] + con switch
            {
                19 or 20 => 1,
                21 or 22 => 2,
                23 or 24 => 3,
                25 => 4,
                _ => 0,
            });
        }
    }

    /// <summary><c>tpov_0164:0ac6</c>: the eight thief skills 0xF3..0xFA at the level 0x117 + 0x11E × (second class
    /// active) (byte arithmetic): base DS:4CAD + 8 level + skill plus the race's DS:4D3D + 8 race + skill (a negative
    /// race value larger than the base gives 0), skills 1..5 plus the Dexterity's DS:4D48 + 5 Dex + skill. A human's race
    /// values are 0 unless <see cref="FaithfulHumanThiefRow"/>.</summary>
    internal void ThiefSkills(byte[] r)
    {
        sbyte lvl = (sbyte)(S(r[0x117]) + S(r[0x11E]) * (SecondClassActive(r) ? 1 : 0));
        for (int s = 1; s <= 8; s++)
        {
            // Row 6 (Human) holds Curse's Half-Orc row: an original bug, fixed unless FaithfulHumanThiefRow.
            sbyte race = !FaithfulHumanThiefRow && r[0x6B] == HumanRace ? (sbyte)0 : S(D(ThiefRace + S(r[0x6B]) * 8 + s));
            byte b = D(ThiefBase + lvl * 8 + s);
            if (race < 0 && Math.Abs((int)race) > b)
            {
                r[0xF2 + s] = 0;
                continue;
            }
            r[0xF2 + s] = (byte)(b + race);
            if (s < 6)
                r[0xF2 + s] = (byte)(r[0xF2 + s] + DexAdjustment(r[0x17], s));
        }
    }
}

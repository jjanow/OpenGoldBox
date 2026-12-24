using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// Curse of the Azure Bonds v1.3's spells (docs/re/cotab-spells.md): the casting level tpov_00ed:286f, the castable test
// tpov_00c2:001e and the Cast list tpov_00c2:0a74 mode 0 (with the row builder :05b9), the memorised-spell removal
// tpov_00ed:1520, the cast tpov_00c2:12e1's miscast (effect 0x4A) and the routine table DS:72BA + 4·id built by
// tpov_00c2:658f. Range :0de5, duration :0e92 and the resolution :0f7f are PoR's code on Curse's table and casting
// level. Curse's spell table is at DS:37DC + 16·id (ids 1..100); its casting class (byte 0) is 0 cleric, 1 druid,
// 2 magic-user, 3 item power (read from :286f and :001e).
public sealed partial class FightSpells
{
    /// <summary>Curse's spells (<see cref="FightProgram.Cotab"/>): the casting level, list, cast and routines above.</summary>
    public bool Cotab { get; init; }

    /// <summary>Gateway to the Savage Frontier: Curse's routines (its flag is set too) with Gateway's differences.</summary>
    public bool Gtsf { get; init; }

    /// <summary>The effect whose carrier may miscast (tpov_00c2:12e1: effect 0x4A, then 1d2 = 1).</summary>
    public const byte CotabMiscastEffect = 0x4A;

    /// <summary>[Display hook] tpov_00c2:12e1 → :648d: the miscast message (caster, spell).</summary>
    public Action<EclCharacter, int>? Miscast { get; set; }

    private static sbyte L(EclCharacter c, int i) => (sbyte)c[CreatureField.Levels + i];
    private static sbyte Old(EclCharacter c, int i) => (sbyte)c[CreatureField.LevelsOld + i];

    /// <summary>
    /// tpov_00ed:286f(spell), on the current character (DS:6520), signed bytes throughout; a = <c>tpov_00fe:13d1</c>
    /// (the human dual-class's old class counts, 0 or 1). Cleric (+0x109) and magic-user (+0x10E) 0, paladin (+0x10C)
    /// under 9 and ranger (+0x10D) under 8 → 6. Else by casting class: 0 → the larger of cleric + old cleric × a and
    /// paladin + old paladin × a − 8; 1 → ranger + old ranger × a − 7, below 1 → 0; 2 → the larger of magic-user + old
    /// magic-user × a and ranger + old ranger × a − 8; 3 → 12; another class → 0 (rule (b) stack residue: the program
    /// leaves its local unset; no table entry has one, so play never meets it). With an item in use (DS:757D) any class but 3 → 6.
    /// </summary>
    public static byte CotabCasterLevel(EclCharacter? cur, byte castClass, bool usingItem)
    {
        sbyte lvl = 0;
        if (cur is null)
            lvl = 0;
        else if (L(cur, 0) == 0 && L(cur, 5) == 0 && L(cur, 3) < 9 && L(cur, 4) < 8)
            lvl = 6;
        else
        {
            int a = EclMemory.CotabSecondClassActive(cur);
            switch (castClass)
            {
                case 0:
                {
                    sbyte x = (sbyte)(L(cur, 0) + Old(cur, 0) * a);
                    lvl = (sbyte)(L(cur, 3) + Old(cur, 3) * a - 8);
                    if (lvl < x)
                        lvl = x;
                    break;
                }
                case 1:
                    lvl = (sbyte)(L(cur, 4) + Old(cur, 4) * a - 7);
                    if (lvl < 1)
                        lvl = 0;
                    break;
                case 2:
                {
                    sbyte x = (sbyte)(L(cur, 5) + Old(cur, 5) * a);
                    lvl = (sbyte)(L(cur, 4) + Old(cur, 4) * a - 8);
                    if (lvl < x)
                        lvl = x;
                    break;
                }
                case 3:
                    lvl = 12;
                    break;
            }
        }
        if (usingItem && castClass != 3)
            lvl = 6;
        return (byte)lvl;
    }

    /// <summary>
    /// tpov_00c2:001e(spell AND 0x7F, c): whether <paramref name="c"/> may cast the spell (unsigned ability bytes, signed
    /// levels; a = <c>tpov_00fe:13d1</c>). Class 0: Wisdom (+0x15) above 8 and a cleric level, an old cleric level with
    /// a, a paladin level above 8, or an old paladin level above 8 with a. Class 1: Wisdom above 8 and a ranger level
    /// above 6 (or an old one with a). Class 2: Intelligence (+0x13) above 8, and then always, except for a human
    /// (race +0x74 = 7) wearing body armour (readied slot 2, +0x159) in a fight (DS:4FD3 = 5) with a ranger level under
    /// 9: then only with a, an old ranger level above 8, and a magic-user level or an old one. Class 3 and others: no.
    /// </summary>
    public bool CotabCanCast(int spell, EclCharacter c, bool inFight) => CotabCanCast(Table[spell & 0x7F].CastClass, c, inFight, Gtsf);

    /// <inheritdoc cref="CotabCanCast(int, EclCharacter, bool)"/>
    public static bool CotabCanCast(byte castClass, EclCharacter c, bool inFight, bool gtsf = false)
    {
        bool Sa() => EclMemory.CotabSecondClassActive(c) != 0;
        byte wis = c[CreatureField.Abilities + 2], intel = c[CreatureField.Abilities + 1];
        switch (castClass)
        {
            case 0:
                if (wis <= 8)
                    return false;
                return L(c, 0) > 0 || (Sa() && Old(c, 0) > 0) || L(c, 3) > 8 || (Old(c, 3) > 8 && Sa());
            case 1:
                if (wis <= 8)
                    return false;
                return L(c, 4) > 6 || (Sa() && Old(c, 4) > 6);
            case 2:
            {
                if (intel <= 8)
                    return false;
                int armour = c.OffsetOf(CreatureField.ReadiedPointers) + 8;
                if (gtsf) // tpov_00d3:0000: a mage's level is needed; a ranger above level 8 casts in armour too
                    return L(c, 4) > 8 || (Sa() && Old(c, 4) > 8)
                        || ((L(c, 5) > 0 || (Sa() && Old(c, 5) > 0))
                            && (c[CreatureField.Race] != 7 || (c.Word(armour) | c.Word(armour + 2)) == 0 || !inFight));
                if (c[CreatureField.Race] != 7 || (c.Word(armour) | c.Word(armour + 2)) == 0 || !inFight || L(c, 4) > 8)
                    return true;
                if (!Sa() || Old(c, 4) <= 8)
                    return false;
                if (L(c, 5) > 0)
                    return true;
                return Sa() && Old(c, 5) > 0;
            }
            default:
                return false;
        }
    }

    /// <summary>
    /// tpov_00c2:0a74 mode 0 (the fight's and camp's Cast list) with the row builder :05b9: over the 84 memorised slots
    /// (+0x1E…+0x71) of the current character, a slot whose byte is 1..0x7F and whose spell <see cref="CotabCanCast"/>
    /// takes is added: a spell already listed counts once more (DS:4B60, shown as "(n)"); a new one goes before the
    /// first listed spell of a higher spell level (table byte 1), so the list runs by level, each level in slot order.
    /// The headings between levels are display. Returns the ids (DS:4BB4) with their counts.
    /// </summary>
    public List<(int Id, int Count)> CotabCastList(EclCharacter c, bool inFight)
    {
        if (!inFight || ArmourItems is not { } items || c.Layout is null)
            return CastRows(c, inFight);
        // The castable tests read the readied body armour from the record's equipment pointers, which the programs' stat pass
        // sets; the engine keeps no pointers there (a loaded save has the old program's), so slot 2's word is set from
        // the items for the test and put back (s235: until then armour held no spell back in a real fight).
        var at = CreatureField.ReadiedPointers + 8;
        var was = (c.Word(at), c.Word(at + 2));
        bool armour = c.Items.Any(it => it[CombatRules.ItemEquipped] != 0 && items[it[0x2E], BaseItemTable.Slot] == 2);
        c.SetWord(at, (ushort)(armour ? 1 : 0));
        c.SetWord(at + 2, 0);
        try
        {
            return CastRows(c, inFight);
        }
        finally
        {
            c.SetWord(at, was.Item1);
            c.SetWord(at + 2, was.Item2);
        }
    }

    /// <summary>The fight's item table, to find the readied body armour in <see cref="CotabCastList"/> (<see cref="FightKit"/>
    /// sets it); null (the oracle tests): the record's own equipment pointers.</summary>
    public BaseItemTable? ArmourItems { get; init; }

    private List<(int Id, int Count)> CastRows(EclCharacter c, bool inFight)
    {
        // CoK: its own list tpov_00ba:0b21 mode 0 (58 slots, castable test :0083; CokSpellLists)
        if (Cok)
            return [.. CokSpellLists.Build(0, c, Table, inFight).Select(r => (r.Spell, r.Count))];
        var rows = new List<(int Id, int Count)>();
        int n = c.Layout?.Slot(CreatureField.SpellsMemorised)?.Count ?? MemorisedSlots;
        for (int i = 0; i < n; i++)
        {
            byte s = c[Memorised + i];
            // SotSB: its own castable test tpov_0113:0000 (s157: Curse's refused a SotSB magic-user's spells, so the
            // fight's Cast list came up empty)
            if (s == 0 || s >= 0x80 || !(Pod ? PodCanCast((int)s, c, false, inFight) : Sotsb ? SotsbCanCast((int)s, c, false, inFight) : CotabCanCast((int)s, c, inFight)))
                continue;
            int level = (sbyte)Table[s].Level;
            int at = rows.FindIndex(r => r.Id == s || level < (sbyte)Table[r.Id].Level);
            if (at < 0)
                rows.Add((s, 1));
            else if (rows[at].Id == s)
                rows[at] = (s, rows[at].Count + 1);
            else
                rows.Insert(at, (s, 1));
        }
        return rows;
    }

    /// <summary>
    /// tpov_00c2:0a74's heading pass (modes 0, 1, 4 and 5; the scroll modes 2, 3 and 6 add none), after the rows are
    /// built: a heading node goes at the list's head for the level of the first id (DS:4BB4[0]), then the walk takes
    /// each row's id in turn and puts a heading before the row whose level (table byte 1, signed) is above the level
    /// before it. A heading is the string at DS:0877 + 41·level with the node's flag +0x29 = 1 (not a spell row). An
    /// empty list gets none. Returns (row index the heading goes before, its level) in list order.
    /// </summary>
    public static List<(int Before, int Level)> CotabListHeadings(IReadOnlyList<int> ids, Func<int, int> level)
    {
        var headings = new List<(int Before, int Level)>();
        if (ids.Count == 0)
            return headings;
        int last = (sbyte)level(ids[0]);
        headings.Add((0, last));
        for (int k = 1; k < ids.Count; k++)
        {
            int prev = last;
            if (ids[k] != 0)
                last = (sbyte)level(ids[k]);
            if (prev < last)
                headings.Add((k, last));
        }
        return headings;
    }

    /// <summary><see cref="CotabListHeadings"/> on this table's levels.</summary>
    public List<(int Before, int Level)> CotabListHeadings(IReadOnlyList<int> ids) =>
        CotabListHeadings(ids, s => Table[s & 0x7F].Level);

    /// <summary>
    /// tpov_00c2:12e1's miscast, after the combat-only refusal (which it follows either way): the current character
    /// carries effect 0x4A (<c>tpov_00ed:2345</c>) → 1d2; 1 → the miscast message (:648d) and no cast: nothing picked,
    /// no routine, the memorised copy kept. Returns true for a miscast.
    /// </summary>
    public bool CotabMiscasts(EclCharacter caster, int spell)
    {
        if (EffectHandlers.FindEffect(caster, CotabMiscastEffect) is null)
            return false;
        if (Dice(1, 2) != 1) // tpov_00e3:1381(2, 1): one die of 2
            return false;
        Miscast?.Invoke(caster, spell);
        return true;
    }

    /// <summary>
    /// DS:72BA + 4·id, as tpov_00c2:658f builds it (GAME.OVR unit tpov_00c2 offsets; 0 = no entry). Ids that share an
    /// offset share the routine.
    /// </summary>
    public static readonly ushort[] CotabRoutines =
    [
        0x114D, 0x1D60, 0x1D91, 0x1DBC, 0x1DF8, 0x1E3A, 0x1E74, 0x1E74, 0x1EB3, 0x1EE1, // 0-9
        0x1F2E, 0x1E3A, 0x2005, 0x213A, 0x21DA, 0x2221, 0x1E74, 0x1E74, 0x1E3A, 0x2284, // 10-19
        0x22B2, 0x2306, 0x1E3A, 0x2444, 0x24A7, 0x24E0, 0x2519, 0x25CD, 0x2681, 0x1E3A, // 20-29
        0x26D4, 0x270D, 0x2748, 0x27A6, 0x27EB, 0x2C5B, 0x2E19, 0x2FC4, 0x300A, 0x30DC, // 30-39
        0x30F9, 0x31E4, 0x359A, 0x3605, 0x371B, 0x3754, 0x31E4, 0x3782, 0x395C, 0x2444, // 40-49
        0x26D4, 0x3CD9, 0x1E74, 0x1E74, 0x1E74, 0x3D2E, 0x3D68, 0x3F2C, 0x3F6D, 0x3FB7, // 50-59
        0x403C, 0x408B, 0x40C2, 0x411C, 0x3782, 0x414A, 0x4185, 0x41DA, 0x42D0, 0x1E74, // 60-69
        0x435A, 0x43F0, 0x4431, 0x4479, 0x44DA, 0x451A, 0x45FD, 0x1E3A, 0x46BB, 0x4777, // 70-79
        0x47A4, 0x47DC, 0x486D, 0x4931, 0x4AE2, 0x4C42, 0x4DF6, 0x4F0B, 0x4F4E, 0x3605, // 80-89
        0x2E19, 0x4F95, 0x5550, 0x55F2, 0x2444, 0x569E, 0x56CC, 0x56FA, 0x5727, 0x57F1, // 90-99
        0x371B,                                                                         // 100
    ];

    /// <summary>
    /// Curse's routines that are PoR's routine for the same spell id as Core ports it (the ledger's SAME and
    /// CHANGED-layout pairs, the record offsets through <see cref="CreatureField"/>; each confirmed under emulation:
    /// cotab-spells.md). Every id that uses one of these has PoR's case for the same id in <see cref="PorRoutine"/>.
    /// </summary>
    private static readonly HashSet<ushort> CotabAsPor =
    [
        0x1D60, 0x1D91, 0x1DBC, 0x1DF8, 0x1EE1, 0x1F2E, 0x22B2, 0x2519, 0x25CD, 0x2681, 0x2FC4, 0x30F9, 0x359A,
        0x395C, 0x3D2E, 0x3F2C,
    ];

    /// <summary>The plain resolutions (<see cref="Resolve"/> with nothing extra; PoR's 0x28101 and its twins): the
    /// routine reads the spell's table entry, so every id that shares one is the same call.</summary>
    private static readonly HashSet<ushort> CotabPlain =
    [
        0x1E3A, 0x1E74, 0x1EB3, 0x2284, 0x24A7, 0x24E0, 0x26D4, 0x270D, 0x27A6, 0x300A, 0x371B, 0x3754, 0x408B, 0x411C,
    ];

    /// <summary>Curse routines Core runs (<see cref="CotabRoutine"/>): every routine of the table (cotab-spells.md "every
    /// routine in the table ... matched the program"), so false means an id outside 1..100.</summary>
    public bool CotabModelled(int spell) => spell is >= 1 and <= 100 && CotabModelledRoutine(CotabRoutines[spell]);

    /// <summary>Whether Core runs the Curse routine at <paramref name="r"/> (tpov_00c2 offset).</summary>
    private bool CotabModelledRoutine(ushort r) =>
        (CotabAsPor.Contains(r) || CotabPlain.Contains(r) || CotabOwn(r) || CotabLowOwn(r) || CotabHigh(r))
        // Restoration needs Curse's experience table (carried by modules since s116; null only without it)
        && !(r == 0x3D68 && CotabExperienceRows is null);

    private static bool CotabOwn(ushort r) => r is 0x2005 or 0x213A or 0x21DA or 0x2221;

    /// <summary>The Curse routine of <paramref name="spell"/> (DS:72BA + 4·id); the targets in <see cref="Targets"/>
    /// (DS:744E / 744F), DS:6FB1 = the spell.</summary>
    private void CotabRoutine(int spell, EclCharacter caster) =>
        CotabRoutineAt(spell is >= 0 and <= 100 ? CotabRoutines[spell] : (ushort)0, spell, caster);

    /// <summary>The Curse routine at <paramref name="r"/> (tpov_00c2 offset) for <paramref name="spell"/>: also SotSB's
    /// routines that are Curse's (<see cref="SotsbRoutine"/>).</summary>
    private void CotabRoutineAt(ushort r, int spell, EclCharacter caster)
    {
        if (CotabPlain.Contains(r))
        {
            Resolve(spell, 0, false, 0, 0, caster);
            return;
        }
        if (r == 0x1D60 && spell != 1)
        {
            // Bless's routine under another id (CoK 105, tpov_00ba:1efb): PoR's case is keyed by id 1
            CastOneSide(caster[FightRules.Hostile], caster);
            return;
        }
        if (CotabAsPor.Contains(r))
        {
            PorRoutine(spell, caster);
            return;
        }
        if (CotabLowRoutine(r, spell, caster))
            return;
        switch (r)
        {
            case 0x2005: // Enlarge
                CotabEnlarge(spell);
                return;
            case 0x213A: // Reduce
                CotabReduce(spell);
                return;
            case 0x21DA: // Friends
                CotabFriends(spell, caster);
                return;
            case 0x2221: // Magic Missile
                CotabMagicMissile(spell, caster);
                return;
        }
        if (CotabHighRoutine(r, spell, caster))
            return;
        Diag($"Curse spell routine {spell} (tpov_00c2:{r:x4}): no routine (every one of the table is ported)");
    }

    /// <summary>
    /// tpov_00c2:2221 Magic Missile: n = (casting level + 1) div 2 (PoR: level div 2); n d4 (<c>tpov_00e3:13cc</c>,
    /// count to DS:6FB2) + n, element 8, the plain resolution.
    /// </summary>
    private void CotabMagicMissile(int spell, EclCharacter caster)
    {
        byte n = (byte)((byte)(CasterLevel(spell) + 1) >> 1);
        F.DamageDice = n;
        byte d = (byte)(Dice(n, 4) + n);
        Resolve(spell, 0, false, d, 8, caster);
    }

    /// <summary>
    /// tpov_00c2:21da Friends: the plain resolution with strength 2d4 (drawn first) and removal on (PoR raises Charisma
    /// itself), then the caster's Charisma is recalculated (<c>tpov_00e3:18d9(5, current)</c>: effect 0x0E's strength
    /// is added).
    /// </summary>
    private void CotabFriends(int spell, EclCharacter caster)
    {
        byte add = Dice(2, 4);
        Resolve(spell, add, true, 0, 0, caster);
        Effects.CotabRecalculate(5, Current ?? caster);
    }

    /// <summary>
    /// tpov_00c2:213a Reduce: a first target (DS:744F, the count DS:744E above 0) that fails a saving throw of type 4
    /// and carries Enlarge (0x0C) loses it (<c>tpov_00e3:010a</c>, no record named: its removal handler runs), its
    /// Strength is recalculated (<c>:18d9(0)</c>) and the message shows.
    /// </summary>
    private void CotabReduce(int spell)
    {
        if (Targets.Count == 0 || First is not { } t)
            return;
        if (Effects.SavingThrow(t, 4, 0))
            return;
        if (EffectHandlers.FindEffect(t, 0x0C) is null)
            return;
        if (Gtsf)
            GtsfTakeOff(t, 0x0C); // tpov_00d3:22ac
        else
            Effects.RemoveEffect(t, 0x0C);
        Effects.CotabRecalculate(0, t);
        Event?.Invoke(t, spell, EffectEvent.SpellReduced);
    }

    /// <summary>
    /// tpov_00c2:2005 Enlarge: DS:4CCD = 18, DS:4CCE = 0, then by casting level 1 → 0, 2 → 1, 3 → 51, 4 → 76, 5 → 91,
    /// 6 → 100, 7 → 19 / 0, 8 → 20, 9 → 21, 10 and 11 → 22 (the Strength then; other levels keep 18 / 0). The first
    /// target (DS:744F) is tested (<c>tpov_00e3:1728</c>: its permanent Strength +0x10 below the new one, or 18 with
    /// a permanent exceptional +0x1D below it, gives the strength code <c>:16b0</c>): not raised → the "unaffected"
    /// message; raised → its message, effect 0x0C for the duration with that code, removal on (<c>:13f0</c>), and the
    /// Strength recalculated (<c>:18d9(0)</c>).
    /// </summary>
    private void CotabEnlarge(int spell)
    {
        byte str = 0x12, exc = 0;
        switch (CasterLevel(spell))
        {
            case 1: exc = 0; break;
            case 2: exc = 1; break;
            case 3: exc = 0x33; break;
            case 4: exc = 0x4C; break;
            case 5: exc = 0x5B; break;
            case 6: exc = 100; break;
            case 7: str = 0x13; break;
            case 8: str = 0x14; break;
            case 9: str = 0x15; break;
            case 10 or 11: str = 0x16; break;
        }
        Globals.Ds4844 = str;
        Globals.Ds4845 = exc;
        if (First is not { } t)
            return;
        if (t[CreatureField.AbilitiesPermanent] < str ||
            (str == 0x12 && t[CreatureField.StrengthExceptionalPermanent] < exc))
        {
            Event?.Invoke(t, spell, EffectEvent.SpellStrengthened);
            byte code = EffectHandlers.StrengthCode(str, exc);
            EffectHandlers.AddEffect(t, 0x0C, Duration(spell), code, true);
            Effects.CotabRecalculate(0, t);
        }
        else
            Event?.Invoke(t, spell, EffectEvent.Unaffected);
    }
}

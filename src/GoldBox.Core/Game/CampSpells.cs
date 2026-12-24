using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>Why a character cannot cast, memorise or scribe in camp (GAME.OVR 0x17B9D).</summary>
public enum CampRefusal
{
    None,
    /// <summary>Cast only: VM cell $49E5 (anti-magic area) is non-zero.</summary>
    NoMagicHere,
    /// <summary>Status 1 (animated) or not in play (record 0x10D = 0).</summary>
    NoCondition,
}

/// <summary>What the camp's spell activity check is for (0x17B9D's argument).</summary>
public enum CampActivity { Cast = 1, Memorise = 2, Scribe = 3 }

/// <summary>
/// One row of a camp spell list (GAME.OVR 0x274xx list builder): the spell id (pending bit removed), whether the
/// slot or scroll byte was pending, the scroll it is on (scroll lists), and the spell level when a level heading
/// comes before it (the level differs from the previous row's; the first row always has one).
/// </summary>
public sealed record CampSpellRow(int Spell, bool Pending, byte[]? Scroll, int? HeadingLevel)
{
    /// <summary>Curse's lists count a repeated spell on one row (DS:4B60, shown " (n)" above 1); PoR's rows are 1.</summary>
    public int Count { get; init; } = 1;
}

/// <summary>One line of the camp's Display list (0x187ED) for a character's effect.</summary>
/// <param name="Spell">The spell 1..56 whose table effect (+10) is the effect id, else 0.</param>
/// <param name="EffectId">The effect id.</param>
/// <param name="Funky">A spell-effect id no spell 1..56 produces (the program's fallback text and the number).</param>
public readonly record struct CampEffectLine(int Spell, byte EffectId, bool Funky);

/// <summary>
/// The camp's spell rules (GAME.OVR 0x17831–0x187ED, the time unit's spell preparation 0x246F1–0x2497E): pending
/// memorisation and scribing, the preparation time, the slots, the spell lists, the finishing of pending spells while
/// resting, and the Display list. Record offsets: memorised slots 0x17..0x2B (bit 7 = pending), preparation hours
/// 0x2C, spell book 0x32 + id, slots 0xB2 + 3·class + level − 1. Scroll bytes: item 0x3C..0x3E (bit 7 = to scribe).
/// </summary>
public sealed class CampSpells(SpellTable table, Func<byte[], bool> readable)
{
    public static readonly CreatureRef Memorised = CreatureField.SpellsMemorised,
        PrepHours = CreatureField.SpellPrepHours,
        Known = CreatureField.SpellsKnown.PastEnd, // 0x32 + spell id, any id (as the program)
        SlotBase = CreatureField.ClericSlots - 1,
        Status = CreatureField.Status,
        InPlay = CreatureField.InPlay,
        ClericLevel = CreatureField.Levels;
    public const int Slots = 21, Hidden = 0x35, ScrollBytes = 0x3C, ScrollWord = 0x30;

    /// <summary>VM cell the cast check reads (zone $4900 + 0x1CA bytes = $49E5): non-zero = no spells here.</summary>
    public const ushort AntiMagicCell = 0x49E5;
    /// <summary>Curse's cell of the same check (<c>tpov_009d:03b1</c>: the word [DS:4FB2]+0x1CA = VM $4BE5).</summary>
    public const ushort CotabAntiMagicCell = 0x4BE5;

    /// <summary>The game's no-magic cell: Curse's $4BE5 under Curse's and SotSB's handlers (SotSB <c>tpov_00e1:089c</c>:
    /// the word [DS:67C6]+0x1CA) and CoK's (<c>tpov_009a:08d8</c>: the word [DS:4B28]+0x1CA), else PoR's $49E5.</summary>
    public static ushort NoMagicCell(EclMemory memory) =>
        memory.Profile.Handlers is GoldBox.Core.Ecl.Profiles.EclHandlerSet.Cotab or GoldBox.Core.Ecl.Profiles.EclHandlerSet.Sotsb
            or GoldBox.Core.Ecl.Profiles.EclHandlerSet.Cok or GoldBox.Core.Ecl.Profiles.EclHandlerSet.Dkk
            ? CotabAntiMagicCell : AntiMagicCell;

    public SpellTable Table { get; } = table;

    /// <summary>Base item slot 11..13 (0x2A255; 0x2463D's scan): the item holds scroll spells.</summary>
    public Func<byte[], bool> Readable { get; } = readable;

    /// <summary>
    /// Curse (set by the Client on a Curse game): the castable test <c>tpov_00c2:001e</c>(character, id) the lists
    /// <see cref="CotabSpellLists"/> use; null = PoR's lists.
    /// </summary>
    public Func<EclCharacter, int, bool>? CotabCastable { get; init; }

    /// <summary>
    /// SotSB (set by the Client on a SotSB game): the castable test <c>tpov_0113:0000</c>(character, id, 0) the lists
    /// <see cref="SotsbSpellLists"/> use (modes 0, 1, 5); it wins over <see cref="CotabCastable"/>. The learn table
    /// <see cref="SotsbLearn"/> feeds mode 4.
    /// </summary>
    public Func<EclCharacter, int, bool>? SotsbCastable { get; init; }

    /// <summary>
    /// CoK (set by the Client on a CoK game): <see cref="CokSpellLists"/> (<c>tpov_00ba:0b21</c>, the camp's lists,
    /// outside a fight), modes 0, 1, 5 and the scroll modes 3, 6 (<see cref="CokSpellLists.Scrolls"/>); it wins over
    /// <see cref="CotabCastable"/>.
    /// </summary>
    public bool Cok { get; init; }

    /// <summary>Death Knights of Krynn v1.10 (backlog step 5): set together with <see cref="Cok"/>, whose routines run where the
    /// two programs agree; a test for a Death Knights difference comes before the Champions one.</summary>
    public bool Dkk { get; init; }

    /// <summary>SotSB's learn table DS:5851 (<see cref="SotsbSpellLists.LearnDsOffset"/>), null = not carried.</summary>
    public IReadOnlyList<byte>? SotsbLearn { get; init; }

    internal int Level(int spell) => Table[spell & 0x7F].Level;

    /// <summary>
    /// The memorised slots the routines walk: PoR 21 (record 0x17), Curse 84 (record 0x1E; <c>tpov_009d:0032</c>,
    /// <c>:018b</c>, <c>:028e</c>, <c>:086f</c> and <c>tpov_00b6:0960</c> all run to 0x53). Taken from the layout.
    /// </summary>
    public static int SlotCount(EclCharacter c) => c.Layout?.Count(CreatureField.SpellsMemorised) ?? Slots;

    /// <summary>Curse's record: five slot bytes per class (cleric 0x12D, druid 0x132, magic-user 0x137).</summary>
    public static bool CotabSlots(EclCharacter c) => c.Layout?.Count(CreatureField.ClericSlots) >= 5;

    /// <summary>SotSB's record (<see cref="CreatureLayout.Sotsb"/>): seven spell levels per class, 7 bytes apart from
    /// +0x132 (docs/re/sotsb-spells.md section 8).</summary>
    public static bool SotsbSlots(EclCharacter c) => ReferenceEquals(c.Layout, CreatureLayout.Sotsb);

    // ---- Checks (0x17B9D) -----------------------------------------------------------------------------------------

    /// <summary>
    /// 0x17B9D: casting is refused when $49E5 is non-zero; any activity when the character is animated (status 1) or
    /// not in play (0x10D = 0). Curse's <c>tpov_009d:03a0</c> is the same routine branch for branch (disassembled
    /// s117; under unicorn: cotab_memorize_oracle.py "check") on its own cells: the area word [DS:4FB2]+0x1CA
    /// (<see cref="CotabAntiMagicCell"/>, unsigned above 0) for activity 1 only, then status +0x195 = 1 or in play
    /// +0x196 = 0 for every activity (the record layout gives the offsets).
    /// </summary>
    public static CampRefusal Check(CampActivity a, EclCharacter c, EclMemory memory)
    {
        ushort cell = NoMagicCell(memory);
        if (a == CampActivity.Cast && memory.Read(cell) > 0)
            return CampRefusal.NoMagicHere;
        if (c[Status] == 1 || c[InPlay] == 0)
            return CampRefusal.NoCondition;
        return CampRefusal.None;
    }

    private static bool IsDkk(EclCharacter c) => ReferenceEquals(c.Layout, CreatureLayout.Dkk);

    // ---- Preparation time (0x17831) and resets (0x1798A, 0x179CD, 0x17A45) -----------------------------------------

    /// <summary>
    /// 0x17831: minutes this character needs: base hours (0; 4 when any memorising or scribing is pending; 6 when a
    /// pending spell's level is above 2) × 60 + 15 × the sum of the pending levels (byte sums; memorised slots with
    /// bit 7, then bytes of readable items above 0x7F). The base hours go to record 0x2C.
    /// SotSB (<c>tpov_00e1:0023</c>, record 0x69): a memorised level 0 counts 1, and a bundle (type 0x49) is read through
    /// its pieces (the whole +0x3F chain), not its own bytes (<c>sotsb_scribe_oracle.py</c>).
    /// CoK (<c>tpov_009a:0032</c>, record 0x58): a memorised level 0 counts 1 as in SotSB (<c>cok_camp_oracle.py</c>).
    /// </summary>
    public ushort PrepMinutes(EclCharacter c)
    {
        byte maxMem = 0, maxScr = 0, sumMem = 0, sumScr = 0;
        // DKoK tpov_0057:0023: the memorised spells of a member with a caster part and in play only; the scrolls of anyone
        int n = IsDkk(c) && (!DkkRecord.HasCaster(c.Record) || c[InPlay] == 0) ? 0 : SlotCount(c);
        for (int i = 0; i < n; i++)
            if (c[Memorised + i] > 0x7F)
            {
                byte l = (byte)Level(c[Memorised + i]);
                if (l == 0 && (SotsbSlots(c) || KrynnRecord.IsKrynn(c)))
                    l = 1; // SotSB tpov_00e1:0023, CoK tpov_009a:0032, DKoK tpov_0057:0023: a memorised level 0 counts 1 (scroll bytes do not)
                if (l > maxMem) maxMem = l;
                sumMem += l;
            }
        foreach (var it in c.Items)
            if (Readable(it))
                foreach (int at in ScrollRecords(c, it, chain: true))
                    for (int k = 0; k < 3; k++)
                        if (it[at + ScrollBytes + k] > 0x7F)
                        {
                            byte l = (byte)Level(it[at + ScrollBytes + k]);
                            if (l > maxScr) maxScr = l;
                            sumScr += l;
                        }
        byte hours = 0;
        if (sumMem > 0 || sumScr > 0)
            hours = 4;
        if (maxMem > 2 || maxScr > 2)
            hours = 6;
        c[PrepHours] = hours;
        return (ushort)(hours * 60 + sumMem * 15 + sumScr * 15);
    }

    /// <summary>
    /// The records of an item whose scroll bytes SotSB's camp reads, as offsets into the engine's item (a bundle's pieces
    /// are appended after its own record, <see cref="SotsbScrolls"/>): a SotSB bundle (type 0x49) gives its pieces, not
    /// itself; <paramref name="chain"/> walks the whole chain (<c>tpov_00e1:0023</c>), else the bundle's count +0x39
    /// pieces (<c>:10a7</c>, <c>tpov_010c:095e</c>; a count past the chain would read a nil pointer: (b) degenerate, the walk stops
    /// there). Any other item (and every PoR / Curse item): itself.
    /// </summary>
    public static IEnumerable<int> ScrollRecords(EclCharacter c, byte[] item, bool chain)
    {
        if (!SotsbSlots(c) || item.Length <= SotsbScrolls.Type || item[SotsbScrolls.Type] != SotsbItems.BundleType)
        {
            yield return 0;
            yield break;
        }
        int n = SotsbScrolls.Pieces(item);
        if (!chain)
            n = Math.Min(n, item[SotsbScrolls.Count]);
        for (int p = 1; p <= n; p++)
            yield return p * SotsbScrolls.Rec;
    }

    /// <summary>0x1798A: pending memorised slots (bit 7) become empty; record 0x2C := 0.</summary>
    public static void ResetMemorise(EclCharacter c)
    {
        int n = SlotCount(c);
        for (int i = 0; i < n; i++)
            if (c[Memorised + i] > 0x7F)
                c[Memorised + i] = 0;
        c[PrepHours] = 0;
    }

    /// <summary>0x179CD: bit 7 cleared on every scroll byte of the character's readable items. SotSB's
    /// <c>tpov_00e1:060c</c> (Scribe's No, the camp's party reset <c>:0700</c>): a bundle's count +0x39 pieces, not its
    /// own bytes (<see cref="ScrollRecords"/>; <c>sotsb_scribe_oracle.py</c> "reset").</summary>
    public void ResetScribe(EclCharacter c)
    {
        foreach (var it in c.Items)
            if (Readable(it))
                foreach (int at in ScrollRecords(c, it, chain: false))
                    for (int k = 0; k < 3; k++)
                        it[at + ScrollBytes + k] &= 0x7F;
    }

    /// <summary>0x17A45: both resets for every party member (camp entry and exit, 0x196A0).</summary>
    public void ResetParty(IEnumerable<EclCharacter> party)
    {
        foreach (var c in party)
        {
            ResetMemorise(c);
            ResetScribe(c);
        }
    }

    // ---- Slots (0x17A8D) and memorising (0x1813B, 0x18055) --------------------------------------------------------

    /// <summary>The slot byte for a class and level (PoR 0xB1 + 3·class + level; unchecked like the program, so a
    /// level above 3 reads other record bytes). Cleric (0) and magic-user (1) levels the layout has go through it (Curse
    /// keeps the magic-user list at 0x137); any other pair reads on from the cleric list as PoR's arithmetic does.</summary>
    public static byte SlotsFor(EclCharacter c, int cls, int level)
    {
        if (SotsbSlots(c))
        {
            // SotSB tpov_00e1:0744: record[0x131 + 7·class + level] (class 0 cleric, 1 druid, 3 magic-user; signed
            // bytes, unchecked like the program)
            int so = 0x131 + 7 * (sbyte)cls + (sbyte)level;
            return so >= 0 && so < c.Record.Length ? c[so] : (byte)0;
        }
        if (IsDkk(c)) // DKoK tpov_0057:0664: eight levels a list, classes 0 cleric, 1 druid, 2 special, 3 magic-user
            return DkkRecord.HasCaster(c.Record) ? CokCampSpells.SlotByte(c, (sbyte)cls, (sbyte)level) : (byte)0;
        if (CotabSlots(c))
        {
            // tpov_009d:0307 / :028e: record[0x12C + 5·class + level] (class 0 cleric, 1 druid, 2 magic-user; signed
            // bytes, unchecked like the program).
            int o = c.OffsetOf(CreatureField.ClericSlots) - 1 + 5 * (sbyte)cls + (sbyte)level;
            return o >= 0 && o < c.Record.Length ? c[o] : (byte)0;
        }
        if (c.Layout is { } l && level >= 1)
        {
            if (cls == 0 && level <= l.Count(CreatureField.ClericSlots))
                return c[CreatureField.ClericSlots + (level - 1)];
            if (cls == 1 && level <= l.Count(CreatureField.MageSlots))
                return c[CreatureField.MageSlots + (level - 1)];
        }
        int off = c.OffsetOf(CreatureField.ClericSlots) - 1 + 3 * cls + level;
        return off >= 0 && off < c.Record.Length ? c[off] : (byte)0;
    }

    /// <summary>
    /// 0x17A8D: the slots of a class and level less the memorised or pending spells of that level and class (a byte:
    /// it wraps below 0 after a level loss).
    /// </summary>
    public byte SlotsLeft(EclCharacter c, int level, int cls) => unchecked((byte)SlotsLeftWord(c, level, cls));

    /// <summary>
    /// The same count as a word: Curse's <c>tpov_009d:028e</c> returns slot byte − count in AX (the Memorize screen
    /// prints it through Str, so it can read "-1"; the marking tests only AL). PoR's 0x17A8D keeps a byte.
    /// </summary>
    public int SlotsLeftWord(EclCharacter c, int level, int cls)
    {
        byte n = 0;
        int count = SlotCount(c);
        for (int i = 0; i < count; i++)
        {
            byte s = c[Memorised + i];
            if (s > 0 && Table[s & 0x7F].Level == level && Table[s & 0x7F].CastClass == cls)
                n++;
        }
        byte slots = SlotsFor(c, cls, level);
        // SotSB tpov_00e1:0744 caps the count at the slot byte (never below 0)
        if (SotsbSlots(c) && n > slots)
            n = slots;
        return slots - n;
    }

    /// <summary>
    /// 0x17DD5's test: the character has any slot (cleric or magic-user, levels 1..3), whatever is memorised. The
    /// screen shows <see cref="SlotsLeft"/> per class and level (blank where the slot byte is 0).
    /// </summary>
    public static bool HasSlots(EclCharacter c)
    {
        if (SotsbSlots(c))
        {
            // SotSB tpov_00e1:0ac3: classes 0..3 (2 has no slots in play), levels 1..7
            for (int sc = 0; sc <= 3; sc++)
                for (int l = 1; l <= 7; l++)
                    if (SlotsFor(c, sc, l) != 0)
                        return true;
            return false;
        }
        if (IsDkk(c)) // DKoK tpov_0057:09c7: classes 0..3, levels 1..8 (the camp asks CokCampSpells, which adds the moons)
        {
            for (int dc = 0; dc <= 3; dc++)
                for (int l = 1; l <= CokCampSpells.Levels(c); l++)
                    if (SlotsFor(c, dc, l) != 0)
                        return true;
            return false;
        }
        bool cotab = CotabSlots(c); // tpov_009d:05d4: classes 0..2 (cleric, druid, magic-user), levels 1..5
        for (int cls = 0; cls <= (cotab ? 2 : 1); cls++)
            for (int l = 1; l <= (cotab ? 5 : 3); l++)
                if (SlotsFor(c, cls, l) != 0)
                    return true;
        return false;
    }

    /// <summary>
    /// 0x1813B's choice: when the spell's class and level have a slot left, the spell goes pending (+0x80) into the
    /// first empty byte from 0x17 on (the walk is not bounded by the 21 slots), then the slots are sorted. Returns
    /// whether it was marked.
    /// </summary>
    public bool MarkMemorise(EclCharacter c, int spell)
    {
        var t = Table[spell];
        if (SlotsLeft(c, t.Level, t.CastClass) == 0)
            return false;
        int off = c.OffsetOf(Memorised); // the walk runs on past the slots, by offset, as the program's
        while (off < c.Record.Length && c[off] != 0)
            off++;
        if (off >= c.Record.Length)
            return false;
        c[off] = (byte)(spell + 0x80);
        Sort(c);
        return true;
    }

    /// <summary>0x18055: an exchange sort of the 21 slots by id (bit 7 ignored, the bit kept with its spell); empty first.</summary>
    public static void Sort(EclCharacter c)
    {
        int n = SlotCount(c); // Curse tpov_009d:086f: i 0..0x52, j i..0x53
        for (int i = 0; i < n - 1; i++)
            for (int j = i; j < n; j++)
                if ((c[Memorised + i] & 0x7F) > (c[Memorised + j] & 0x7F))
                    (c[Memorised + i], c[Memorised + j]) = (c[Memorised + j], c[Memorised + i]);
    }

    // ---- Scribing (0x1838C) ---------------------------------------------------------------------------------------

    public enum ScribeResult { Marked, AlreadyKnown, AlreadyScribing, NoSlot }

    /// <summary>
    /// 0x1838C's choice of a scroll spell: known (0x32 + id ≠ 0) → refused; a readable item with that spell pending →
    /// refused; no slot byte for the spell's class and level → refused. Else the first byte equal to the spell (not
    /// pending) on any item, readable or not, gets bit 7. SotSB (<c>tpov_00e1:10a7</c>): a bundle is read through its
    /// count +0x39 pieces in both passes (<see cref="ScrollRecords"/>; <c>sotsb_scribe_oracle.py</c>).
    /// </summary>
    public ScribeResult MarkScribe(EclCharacter c, int spell)
    {
        if (c[Known + spell] != 0)
            return ScribeResult.AlreadyKnown;
        foreach (var it in c.Items)
            if (Readable(it))
                foreach (int at in ScrollRecords(c, it, chain: false))
                    for (int k = 0; k < 3; k++)
                        if (it[at + ScrollBytes + k] > 0x7F && (it[at + ScrollBytes + k] & 0x7F) == spell)
                            return ScribeResult.AlreadyScribing;
        var t = Table[spell];
        if (SlotsFor(c, t.CastClass, t.Level) == 0)
            return ScribeResult.NoSlot;
        foreach (var it in c.Items)
            foreach (int at in ScrollRecords(c, it, chain: false))
                for (int k = 0; k < 3; k++)
                    if (it[at + ScrollBytes + k] == spell)
                    {
                        it[at + ScrollBytes + k] |= 0x80;
                        return ScribeResult.Marked;
                    }
        return ScribeResult.Marked;
    }

    // ---- Spell lists (the list builder behind 0x2390x; menu types 0, 1, 3, 5, 6) ---------------------------------

    /// <summary>Gateway: its own identification of scrolls (<see cref="CotabSpellLists.Identifies"/>), and a member out of
    /// play finishes no pending spell.</summary>
    public bool Gtsf { get; init; }

    public enum ListKind { InMemory = 0, SpellBook = 1, OnScrolls = 3, ToMemorise = 5, ToScribe = 6 }

    /// <summary>
    /// The camp's spell lists: 0 memorised (byte 1..0x7F), 5 pending memorised (above 0x7F), 1 the spell book (ids
    /// 1..55 known: 56 is never listed), 3 / 6 the spells of the character's readable items (6: only those above 0x80).
    /// For the scroll lists each scroll identifies itself first when the reader has effect 0x10 (Read Magic) or a
    /// cleric level with a cleric scroll (slot 12); a scroll still hidden (0x35 ≠ 0) adds nothing.
    /// </summary>
    public List<CampSpellRow> List(EclCharacter c, ListKind kind, Func<byte[], int>? itemSlot = null)
    {
        // SotSB: tpov_0113:0b3e modes 0, 1, 5 (:05d3); its scroll modes 3 / 6 below (SotsbScrolls).
        if (SotsbCastable is { } sc && kind is ListKind.InMemory or ListKind.SpellBook or ListKind.ToMemorise)
            return SotsbSpellLists.Build((int)kind, c, Table, id => sc(c, id), SotsbLearn);
        // CoK: tpov_00ba:0b21 modes 0, 1, 5.
        if (Cok && kind is ListKind.InMemory or ListKind.SpellBook or ListKind.ToMemorise)
            return CokSpellLists.Build((int)kind, c, Table, inFight: false);
        // Curse: tpov_00c2:0a74 modes 0, 1, 5 (:05b9); the scroll modes 3 / 6 below with Curse's identification.
        if (CotabCastable is { } castable && kind is ListKind.InMemory or ListKind.SpellBook or ListKind.ToMemorise)
            return CotabSpellLists.Build((int)kind, c, Table, id => castable(c, id));
        var rows = new List<(int Spell, bool Pending, byte[]? Scroll)>();
        switch (kind)
        {
            case ListKind.InMemory:
                for (int i = 0; i < Slots; i++)
                    if (c[Memorised + i] is > 0 and < 0x80)
                        rows.Add((c[Memorised + i], false, null));
                break;
            case ListKind.ToMemorise:
                for (int i = 0; i < Slots; i++)
                    if (c[Memorised + i] > 0x7F)
                        rows.Add((c[Memorised + i] & 0x7F, true, null));
                break;
            case ListKind.SpellBook:
                for (int s = 1; s <= 55; s++)
                    if (c[Known + s] != 0)
                        rows.Add((s, false, null));
                break;
            case ListKind.OnScrolls:
            case ListKind.ToScribe:
                bool forScribe = kind == ListKind.ToScribe;
                if (SotsbCastable is not null)
                    return SotsbScrollList(c, forScribe ? 6 : 3, null, itemSlot, inFight: false);
                // CoK: tpov_00ba:0b21 modes 3 / 6 (:0a6f), its own readable test and identification.
                if (Cok)
                    return CokSpellLists.Scrolls(forScribe ? 6 : 3, c, Table, null, it => itemSlot?.Invoke(it) ?? 0);
                foreach (var it in c.Items)
                {
                    if (!Readable(it))
                        continue;
                    if (CotabCastable is not null
                            ? CotabSpellLists.Identifies(c, itemSlot?.Invoke(it) ?? 0, Gtsf)
                            : c.HasEffect(0x10) || ((sbyte)c[ClericLevel] > 0 && itemSlot?.Invoke(it) == 12))
                        it[Hidden] = 0;
                    if (it[Hidden] != 0)
                        continue;
                    for (int k = 0; k < 3; k++)
                    {
                        byte b = it[ScrollBytes + k];
                        if (forScribe ? b > 0x80 : b > 0)
                            rows.Add((b & 0x7F, b > 0x7F, it));
                    }
                }
                break;
        }
        return WithHeadings(rows, Level);
    }

    /// <summary>
    /// SotSB's scroll lists, <c>tpov_0113:0b3e</c> modes 2 (the item <paramref name="item"/>), 7 (its pieces, a bundle),
    /// 3 and 6 (every readable item; 6 only the bytes above 0x80) through <see cref="SotsbScrolls.List"/>: the reader's
    /// castable test from a scroll <c>tpov_0113:0000</c>(c, byte, 1) (<paramref name="inFight"/>: DS:67E7 = 5), the item
    /// class byte of the identification from <paramref name="itemSlot"/> (by type).
    /// </summary>
    public List<CampSpellRow> SotsbScrollList(EclCharacter c, int mode, byte[]? item, Func<byte[], int>? itemSlot, bool inFight) =>
        SotsbScrollList(Table, c, mode, item, itemSlot, inFight);

    /// <inheritdoc cref="SotsbScrollList(EclCharacter, int, byte[], Func{byte[], int}, bool)"/>
    public static List<CampSpellRow> SotsbScrollList(SpellTable table, EclCharacter c, int mode, byte[]? item,
        Func<byte[], int>? itemSlot, bool inFight) =>
        SotsbScrolls.List(mode, c, table, item, b => FightSpells.SotsbCanCast(table[b & 0x7F].CastClass, c, true, inFight),
            t => itemSlot is null ? 0 : itemSlot(SotsbScrolls.OfType(t)));

    /// <summary>
    /// List kind 2, a scroll's spells (0x275B4 → 0x27466(0), read s38): the scroll used (DS:6B80) identifies itself
    /// (0x35 := 0) when the reader has effect 0x10 or a cleric level with a cleric scroll (<paramref name="slot"/> 12); a
    /// scroll still hidden lists nothing; else each non-zero byte 0x3C–0x3E in order, through the row routine 0x272A5
    /// (level and name of the byte AND 0x7F, a byte above 0x7F marked pending), with the level headings.
    /// </summary>
    public static List<CampSpellRow> ScrollList(SpellTable table, EclCharacter c, byte[] scroll, int slot, bool cotab = false, bool gtsf = false)
    {
        // Curse (tpov_00c2:0a74 mode 2 → :0912(0) on DS:72B6): the same rows through :03ed, its own identification.
        if (cotab ? CotabSpellLists.Identifies(c, slot, gtsf) : c.HasEffect(0x10) || ((sbyte)c[ClericLevel] > 0 && slot == 12))
            scroll[Hidden] = 0;
        var rows = new List<(int Spell, bool Pending, byte[]? Scroll)>();
        if (scroll[Hidden] == 0)
            for (int k = 0; k < 3; k++)
                if (scroll[ScrollBytes + k] is var b and > 0)
                    rows.Add((b & 0x7F, b > 0x7F, scroll));
        return WithHeadings(rows, s => table[s & 0x7F].Level);
    }

    private static List<CampSpellRow> WithHeadings(List<(int Spell, bool Pending, byte[]? Scroll)> rows, Func<int, int> level)
    {
        var result = new List<CampSpellRow>();
        int last = 0;
        foreach (var (spell, pending, scroll) in rows)
        {
            int l = level(spell);
            result.Add(new CampSpellRow(spell, pending, scroll, l != last ? l : null));
            last = l;
        }
        return result;
    }

    // ---- Finishing pending spells while resting (0x246F1, 0x247B3) -------------------------------------------------

    /// <summary>
    /// 0x246F1: the memorised slots in order. A pending slot (above 0x7F): with <paramref name="done"/> clear it is
    /// finished (bit 7 removed, <paramref name="finished"/> called) and done is set; with done set the scan stops at the next
    /// pending spell whose level (table byte 1) is not 0 and returns it (a level-0 one is passed over: the loop runs while
    /// the level found is 0). Returns 0 when none follows.
    /// </summary>
    public int FinishMemorise(EclCharacter c, ref bool done, Action<EclCharacter, int> finished)
    {
        // Curse tpov_00b6:0960: 0..0x53; DKoK tpov_009a:09b9: nothing without a caster part or out of play
        // Gateway tpov_00c7:08c7: nothing out of play
        int n = Gtsf && c[InPlay] == 0 || IsDkk(c) && (!DkkRecord.HasCaster(c.Record) || c[InPlay] == 0) ? 0 : SlotCount(c);
        for (int i = 0; i < n; i++)
        {
            byte s = c[Memorised + i];
            if (s <= 0x7F)
                continue;
            if (done)
            {
                // the loop runs while i < n and the level found is 0: a pending spell of level 0 is passed over
                if (Level(s) is var l and not 0)
                    return l;
                continue;
            }
            c[Memorised + i] = (byte)(s - 0x80);
            finished(c, c[Memorised + i]);
            done = true;
        }
        return 0;
    }

    /// <summary>
    /// 0x247B3: the scribing counterpart over the readable items' scroll bytes above 0x80: finishing one marks the
    /// spell known (0x32 + id := 1), takes it off the scroll (<see cref="RemoveFromScroll"/>, which may drop the item;
    /// the scan goes on with the item that followed it) and calls <paramref name="finished"/>.
    /// <para>An original bug, fixed (s116, Curse's <c>tpov_00b6:0a22</c> under unicorn; <c>original-bugs.md</c>
    /// "Scribing finish after a used-up scroll"): the item removal <c>tpov_00ed:159c</c> clears the dropped item's link,
    /// so the program's scan ends with that item's bytes and returns 0 when the next pending scroll lies on a later
    /// item (the timer then takes a memorised spell's level, or 0, which wraps to 255 ticks). <paramref name="asProgram"/>
    /// keeps the program's stop (the oracle's comparison).</para>
    /// </summary>
    public int FinishScribe(EclCharacter c, ref bool done, Action<EclCharacter, int> finished, bool asProgram = false)
    {
        if (SotsbSlots(c))
            return FinishScribeSotsb(c, ref done, finished, asProgram);
        if (IsDkk(c) && !DkkRecord.HasCaster(c.Record))
            return 0; // DKoK tpov_009a:0aa3: nobody without a caster part learns a spell
        if (Gtsf && c[InPlay] == 0)
            return 0; // Gateway tpov_00c7:09b1
        var items = c.Items.ToList();
        bool dropped = false;
        foreach (var it in items)
        {
            if (dropped)
                break; // asProgram: the removed item's link is nil
            if (!Readable(it))
                continue;
            for (int k = 0; k < 3; k++)
            {
                byte b = it[ScrollBytes + k];
                if (b <= 0x80)
                    continue;
                if (done)
                {
                    if (Level(b) is var l and not 0) // as 0x246F1: a level of 0 does not stop the scan
                        return l;
                    continue;
                }
                int sp = b & 0x7F;
                c[Known + sp] = 1;
                if (KrynnRecord.IsKrynn(c)) // DKoK tpov_00a3:54b1, the same
                    FightSpells.CokRemoveScrollSpell(c, it, (byte)sp); // tpov_00ba:575d: the count +0x2F, below 100 it goes
                else
                    RemoveFromScroll(c, it, sp);
                dropped = asProgram && !c.Items.Contains(it);
                finished(c, sp);
                done = true;
            }
        }
        return 0;
    }

    /// <summary>
    /// SotSB's finish <c>tpov_010c:095e</c>(var done, c): Curse's <c>tpov_00b6:0a22</c> on SotSB's items. Each readable
    /// item in turn, until a level is found: a bundle (type 0x49) through its count +0x39 pieces (each piece's bytes
    /// +0x3C..+0x3E), another item its own bytes. A byte above 0x80: not done yet, the spell is learnt (book 0x70 + id
    /// := 1), the scroll spent (<see cref="SotsbScrolls.Spend"/>, <c>tpov_0113:647f</c>), the rest time shown
    /// (<c>tpov_010c:0553</c>) and the scribed message (<c>tpov_0113:6628</c>) through <paramref name="finished"/>, done;
    /// once done, its spell's level ends the scan (a level of 0 does not). The walk goes on along the pieces as they
    /// were linked when it started (a spent piece that left the chain keeps its link; the count read at the start).
    /// Another item dropped by the spend ends the scan in the program, as Curse's (<paramref name="asProgram"/>; the
    /// engine goes on, <c>original-bugs.md</c> "Scribing finish after a used-up scroll").
    /// </summary>
    private int FinishScribeSotsb(EclCharacter c, ref bool done, Action<EclCharacter, int> finished, bool asProgram)
    {
        foreach (var it in c.Items.ToList())
        {
            if (!Readable(it))
                continue;
            bool bundle = it[SotsbScrolls.Type] == SotsbItems.BundleType;
            // the records the walk reads: copies of the pieces (a bundle) or the item itself, kept up to date with the
            // spends below as the program's memory would be
            var recs = bundle
                ? ScrollRecords(c, it, chain: false).Select(at => it.AsSpan(at, SotsbScrolls.Rec).ToArray()).ToList()
                : [it];
            byte[] live = it;
            bool cut = false;
            foreach (var r in recs)
                for (int k = 0; k < 3; k++)
                {
                    byte b = r[ScrollBytes + k];
                    if (b <= 0x80)
                        continue;
                    if (done)
                    {
                        if (Level(b) is var l and not 0)
                            return l;
                        continue;
                    }
                    int sp = b & 0x7F;
                    c[Known + sp] = 1;
                    if (bundle)
                    {
                        // :647f spends the first piece holding the spell, its last such byte
                        foreach (var q in recs)
                            if (LastWith(q, sp) is var at and >= 0)
                            {
                                q[ScrollBytes + at] = 0;
                                break;
                            }
                    }
                    int j = c.Items.IndexOf(live);
                    SotsbScrolls.Spend(c, live, sp);
                    if (j >= 0 && j < c.Items.Count && !c.Items.Contains(live))
                        live = c.Items[j];
                    finished(c, sp);
                    done = true;
                    cut = !bundle && asProgram && !c.Items.Contains(it); // the program: the removed item's link is nil
                }
            if (cut)
                return 0;
        }
        return 0;
    }

    private static int LastWith(byte[] rec, int spell)
    {
        int found = -1;
        for (int k = 0; k < 3; k++)
            if ((rec[ScrollBytes + k] & 0x7F) == spell)
                found = k;
        return found;
    }

    /// <summary>
    /// The scroll-spell removal the scribing calls (far 0096:0043): the last byte of the three whose id (bit 7 off)
    /// is the spell becomes 0 and the item's name word 0x30 (0xD1 + spell count) goes down by one; below 0xD2 the item
    /// leaves the character (START 0x20A9, read: unlinked, its own link cleared, freed; the count and the stats wait for the
    /// next recalculation).
    /// </summary>
    public static void RemoveFromScroll(EclCharacter c, byte[] item, int spell)
    {
        int found = -1;
        for (int k = 0; k < 3; k++)
            if ((item[ScrollBytes + k] & 0x7F) == (spell & 0x7F))
                found = k;
        if (found < 0)
            return;
        item[ScrollBytes + found] = 0;
        item[ScrollWord]--;
        if (item[ScrollWord] < 0xD2)
            c.Items.Remove(item);
    }

    // ---- Display (0x187ED) ----------------------------------------------------------------------------------------

    /// <summary>Effect ids 0x187ED names by the spell that produces them (spell table field 10, ids 1..56).</summary>
    public static readonly byte[] SpellEffects =
        [1, 2, 5, 8, 9, 10, 11, 12, 13, 14, 16, 17, 19, 20, 21, 22, 23, 24, 25, 28, 29, 32, 33, 34, 36, 37, 38, 39, 41,
         42, 45, 46, 49, 51, 52, 53];

    /// <summary>Effect ids 0x187ED names with a fixed text of its own (code-segment strings, in this order).</summary>
    public static readonly byte[] LabelledEffects = [4, 7, 27, 31, 35, 44, 50, 54, 55, 59, 61, 71, 72, 89];

    /// <summary>Curse's Display (<c>tpov_009d:103a</c>) labels five more effects, after PoR's fourteen in the label
    /// keys <c>EffectLabel.14</c>…<c>18</c>: 0x3F Minor Globe of Invulnerability, 0x44 enfeebled, 0x45 invisible to
    /// animals, 0x49 protected from dragon breath, 0x4D berserk (s151).</summary>
    public static readonly byte[] CotabExtraLabelledEffects = [63, 68, 69, 73, 77];

    /// <summary>The label ids in the order of the label keys <c>EffectLabel.n</c>: PoR's, Curse's five more, Death Knights' four.</summary>
    public static readonly byte[] AllLabelledEffects = [.. LabelledEffects, .. CotabExtraLabelledEffects, .. DkkCampDisplay.ExtraLabelled];

    /// <summary>
    /// 0x187ED: a character's effects in list order: ids of <see cref="SpellEffects"/> named by the first spell 1..56
    /// whose effect byte equals the id (the fallback text and the id when none), ids of <see cref="LabelledEffects"/> by their text;
    /// every other effect is left out.
    /// </summary>
    public IReadOnlyList<CampEffectLine> Display(EclCharacter c, bool cotab = false)
    {
        if (IsDkk(c))
            return DkkCampDisplay.Lines(c, s => Table[s].Effect);
        var lines = new List<CampEffectLine>();
        foreach (var e in c.Effects)
        {
            byte id = e[0];
            // Curse (tpov_009d:103a, read s151): PoR's id list without 13, the labelled ids plus the five more.
            if (cotab ? SpellEffects.Contains(id) && id != 13 : SpellEffects.Contains(id))
            {
                int spell = 0;
                for (int s = 1; s <= 56 && spell == 0; s++)
                    if (Table[s].Effect == id)
                        spell = s;
                lines.Add(new CampEffectLine(spell, id, spell == 0));
            }
            else if (id == 7 && ReferenceEquals(c.Layout, CreatureLayout.Cok))
                continue; // tpov_009a:17ae names Curse's effects but this one
            else if (LabelledEffects.Contains(id) || cotab && CotabExtraLabelledEffects.Contains(id))
                lines.Add(new CampEffectLine(0, id, false));
        }
        return lines;
    }
}

using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// A PoD creature's combat record (the far pointer at record +0x1E7): its bytes, and the creature its +9 far pointer
/// names (the one it attacks or is engaged with; null = nil).
/// </summary>
public sealed class PodCombat(byte[] bytes)
{
    public byte[] Bytes { get; } = bytes;
    /// <summary>Combat record +9 (far pointer): the other creature.</summary>
    public EclCharacter? Target { get; set; }
    public byte this[int i]
    {
        get => Bytes[i];
        set => Bytes[i] = value;
    }
}

/// <summary>
/// A text a PoD handler builds before it hands it to a message routine: the source strings in order, each named by
/// its address (<c>tpov_007c:0162</c>, a constant in the handler unit's code; <c>ds:4025</c>, a data-segment string;
/// <c>carrier+0</c>, a creature's name), as the program's string load / concatenation (root 0825:0a6f / 0825:0afc)
/// put them together. The host resolves the addresses to the player's program's text.
/// </summary>
public readonly record struct PodText(string Key)
{
    public override string ToString() => $"str({Key})";

    /// <summary>The text's key in the module's texts: each piece as <see cref="PodEffectTexts.Key"/>, joined with '+'
    /// (the Client's <c>CombatText.Effect</c> puts the pieces together). A piece that starts with '=' is a catalogue key or a
    /// literal (a name) as it stands: Dark Queen's own handlers (<see cref="DqkEffects"/>).</summary>
    public string CatalogueKey =>
        string.Join(SotsbEffectTexts.Join, Key.Split('+').Select(p => p.StartsWith('=') ? p[1..] : PodEffectTexts.Key(p)));
}

/// <summary>
/// The catalogue keys of PoD's handler texts (PodTextCatalog's <c>PodFx.*</c> entries, s187): a piece named by its
/// address (<c>tpov_007c:0162</c>, <c>ds:4025</c>) is the program's string at that address.
/// </summary>
public static class PodEffectTexts
{
    public const string Prefix = "PodFx.";

    /// <summary>The key of one piece.</summary>
    public static string Key(string address) => Prefix + address;

    /// <summary>True for a key of this family (the Client loads them from the module's texts).</summary>
    public static bool IsKey(string key) => key.StartsWith(Prefix, StringComparison.Ordinal);
}

/// <summary>
/// Every routine outside tpov_007c that PoD's effect handlers call, in the program's argument order (docs/re/pod-effects.md
/// section 3). The fight / camp host implements it; the oracle tests answer it from the program's own runs.
/// </summary>
public interface IPodEffectCalls
{
    /// <summary>PoD tpov_00e2:1374(count, sides): count·d·sides.</summary>
    byte Dice(byte count, byte sides);
    /// <summary>PoD tpov_00e2:13bf(count, sides): the second dice routine (SotSB's tpov_0145:1211).</summary>
    byte Dice2(byte count, byte sides);
    /// <summary>PoD tpov_00e2:12c9(creature, type, modifier): a saving throw; true = saved.</summary>
    bool Save(EclCharacter c, byte type, byte modifier);
    /// <summary>PoD tpov_00e2:0104(creature, id, node): the effect leaves (node nil: the first record of the id).</summary>
    void RemoveEffect(EclCharacter c, byte id, byte[]? node);
    /// <summary>PoD tpov_00e2:13e5(creature, id, duration, param, removal): an effect is added.</summary>
    void AddEffect(EclCharacter c, byte id, ushort duration, byte param, byte removal);
    /// <summary>PoD tpov_00e2:2039(creature, id, duration, param, removal, a, b, text): the effect add with its message
    /// (lane E's port; SotSB's tpov_0145:20c8).</summary>
    void AddEffectText(EclCharacter c, byte id, ushort duration, byte param, byte removal, byte a, byte b, PodText text);
    /// <summary>PoD tpov_00e2:1d19(creature, damage, reduction, saved): non-weapon damage (SotSB tpov_0145:1d84).</summary>
    void Damage(EclCharacter c, ushort damage, byte reduction, byte saved);
    /// <summary>PoD tpov_00e2:00bd(id, creature, node, removed): run another effect's handler.</summary>
    void CallHandler(byte id, EclCharacter c, byte[]? node, byte removed);
    /// <summary>PoD tpov_00e2:212c(creature, amount, flag): heal by the amount, with the flag only below the maximum
    /// (SotSB's tpov_0145:21bf; PodRecalc.Heal); true when it healed.</summary>
    bool Heal(EclCharacter c, byte amount, byte flag);
    /// <summary>PoD tpov_00e2:0000(creature, a, text): the combat-screen line (SotSB tpov_0145:0000).</summary>
    void CombatLine(EclCharacter c, byte a, PodText text);
    /// <summary>PoD tpov_00ec:27c1(creature, id, var node): the creature's first effect record of the id.</summary>
    byte[]? FindEffect(EclCharacter c, byte id);
    /// <summary>PoD tpov_00ec:330e(creature, var item): the ranged ammunition it has readied.</summary>
    byte[]? FindAmmo(EclCharacter c);
    /// <summary>PoD tpov_00ec:0ebf(creature): the stat recalculation.</summary>
    void Recalc(EclCharacter c);
    /// <summary>PoD tpov_00ec:2cf6(creature): end a creature's actions this round.</summary>
    void EndActions(EclCharacter c);
    /// <summary>PoD tpov_00ec:2a17: count the teams; the answer (AL) is not used by the handlers.</summary>
    void CountTeams();
    /// <summary>PoD tpov_00ec:1b08(creature, text, row, pause): the combat / status message line (colour 10; in a fight
    /// the name at (0x17, row), the text from the next row; pause ≠ 0: the hold, then the lines cleared).</summary>
    void Message(EclCharacter c, PodText text, byte row, byte pause);
    /// <summary>PoD tpov_00ec:1bef: clear the message window.</summary>
    void ClearMessages();
    /// <summary>PoD tpov_00ec:2601(creature, flag, text): the effect message (text and pause).</summary>
    void EffectMessage(EclCharacter c, byte flag, PodText text);
    /// <summary>PoD tpov_00ec:296e(creature): the healed-amount message.</summary>
    void HealedMessage(EclCharacter c);
    /// <summary>PoD tpov_00ec:0c95(creature): its icon and status panel redrawn.</summary>
    void Panel(EclCharacter c);
    /// <summary>PoD tpov_00ec:0987(creature, is current): the status display.</summary>
    void Status(EclCharacter c, byte isCurrent);
    /// <summary>PoD tpov_00ec:186d(creature, spell): a memorised spell is forgotten.</summary>
    void ForgetSpell(EclCharacter c, byte spell);
    /// <summary>PoD tpov_00ec:2c22(a, b): the distance between two creatures.</summary>
    byte Distance(EclCharacter a, EclCharacter b);
    /// <summary>PoD tpov_00ec:29f3(creature): the side it fights against, 1 for side 0 and 0 for any other (compared with a record's 0x1EF).</summary>
    byte Side(EclCharacter c);
    /// <summary>PoD tpov_00ec:1712(creature): the Strength damage bonus.</summary>
    byte StrengthBonus(EclCharacter c);
    /// <summary>PoD tpov_0135:0ca2(creature): its map x.</summary>
    byte MapX(EclCharacter c);
    /// <summary>PoD tpov_0135:0cca(creature): its map y.</summary>
    byte MapY(EclCharacter c);
    /// <summary>PoD tpov_0135:0cf2(creature): its icon byte (wired in EffectHandlers.Pod.cs: the slot's size byte).</summary>
    byte MapIcon(EclCharacter c);
    /// <summary>PoD tpov_0130:08d7(x, y, range, filter, size): the area search (<see cref="CombatMap.PodAreaSearch"/>),
    /// its list DS:A6E2 + 3k (slot, distance, direction; count DS:A6E4); the handlers read entry 2's slot DS:A6E8.</summary>
    void DrawIcon(byte x, byte y, ushort a, byte b, byte icon);
    /// <summary>PoD tpov_0102:1276(creature, n) the class level, wired to PodRecalc.Level in EffectHandlers.Pod.cs (a NEW routine of the item unit; handlers 0x69 and 0x6E).</summary>
    byte Roll1276(EclCharacter c, byte n);
    /// <summary>PoD root 047f:0498(7 bytes, text): a text shown in a window (handler 0x74's damage line).</summary>
    void WindowText(byte a, byte b, byte d, byte e, byte f, byte g, byte h, PodText text);
    /// <summary>PoD DS:AB3E (a far routine pointer the host sets; tpov_007c's gaze handlers 0x3A, 0x46, 0x72 call it):
    /// (a, b, var found) picks a creature, put in DS:AD3B; null = none found. <paramref name="intoB16C"/>: its var
    /// is DS:B16C (else a local).</summary>
    EclCharacter? Pick(byte a, byte b, bool intoB16C);
    /// <summary>PoD tpov_00ec:1e6d(n): the hit / effect icon flash with its delays.</summary>
    void IconFlash(byte n);
    /// <summary>PoD tpov_00ec:1f07(x1, y1, x2, y2, a, b): a ray drawn from square to square (the gazes).</summary>
    void Ray(ushort x1, ushort y1, ushort x2, ushort y2, byte a, byte b);
    /// <summary>PoD tpov_00ec:18ef(creature, item): an item taken out of its list.</summary>
    void RemoveItem(EclCharacter c, byte[] item);
    /// <summary>PoD tpov_00ec:19de(creature, item): a copy of the item (0x3F bytes) put in its list.</summary>
    void AddItem(EclCharacter c, byte[] item);
    /// <summary>PoD tpov_00aa:1845(item): the current character readies the item.</summary>
    void ReadyItem(byte[] item);
    /// <summary>PoD tpov_0102:12d1(creature, level, class): the experience for a level (a long).</summary>
    int LevelXp(EclCharacter c, byte level, byte cls);
    /// <summary>PoD tpov_00aa:36ba(creature, class byte, classes, 0): a drained level's other bookkeeping (PodTraining.HitPointsLower, wired at EffectHandlers.PodWireLevelDrain).</summary>
    void LevelLost(EclCharacter c, byte classByte, byte classes, byte z);
    /// <summary>PoD tpov_0102:02f5(creature): the class-derived recalculation (THAC0 base, levels, attacks, slots, saves).</summary>
    void ClassRecalc(EclCharacter c);
    /// <summary>The program's root delay (root 047f:0d1a: game speed · 100 ms).</summary>
    void Delay();
}

/// <summary>
/// Pools of Darkness v1.10's effect handlers: the unit tpov_007c of GAME.OVR (docs/re/pod-effects.md). The handler table
/// DS:A7E6 + 4·id is built by <c>tpov_007c:32f6</c> (<see cref="Table"/>); each handler is called (creature var, node,
/// removed) and works on the data-segment cells DS:A7D0..A7E9 (<see cref="Cells"/>), the creatures' 510-byte records,
/// their combat records and the routines of <see cref="IPodEffectCalls"/>. Every handler is its routine read whole and
/// matched under emulation (tools/scripts/pod_handler_oracle.py, PodEffectHandlerTests).
/// </summary>
public sealed partial class PodEffects(IPodEffectCalls calls)
{
    public IPodEffectCalls Calls { get; } = calls;

    /// <summary>The cells DS:A7D0..A7E9 (PoD; SotSB's DS:87D2.. with PoD's own order): A7D0 save roll, A7D1 pending effect,
    /// A7D2 element mask, A7D3 / A7D4, A7D5 spell, A7D6 (cells kept as the program's), A7D8 damage (word), A7DA target blocked,
    /// A7DB effect lock, A7DC several targets, A7DE attack roll, A7E1 morale, A7E2..A7E5 the other creature
    /// (<see cref="Other"/>), A7E6 save type, A7E7 / A7E9 (cells kept as the program's).</summary>
    public byte[] Cells { get; } = new byte[0x1A];

    public const int CellBase = 0xA7D0;

    public byte Cell(int ds)
    {
        return Cells[ds - CellBase];
    }

    public void SetCell(int ds, int v)
    {
        Cells[ds - CellBase] = (byte)v;
    }

    /// <summary>DS:A7D0, the saving-throw roll.</summary>
    public byte SaveRoll { get => Cell(0xA7D0); set => SetCell(0xA7D0, value); }
    /// <summary>DS:A7D1, the effect being added.</summary>
    public byte PendingEffect { get => Cell(0xA7D1); set => SetCell(0xA7D1, value); }
    /// <summary>DS:A7D2, the element mask of the damage.</summary>
    public byte ElementMask { get => Cell(0xA7D2); set => SetCell(0xA7D2, value); }
    /// <summary>DS:A7D5, the spell being cast.</summary>
    public byte Spell { get => Cell(0xA7D5); set => SetCell(0xA7D5, value); }
    /// <summary>DS:A7D8 (word), the damage.</summary>
    public short Damage
    {
        get => (short)(Cell(0xA7D8) | Cell(0xA7D9) << 8);
        set { SetCell(0xA7D8, value); SetCell(0xA7D9, value >> 8); }
    }
    /// <summary>DS:A7DA, the target is blocked.</summary>
    public byte TargetBlocked { get => Cell(0xA7DA); set => SetCell(0xA7DA, value); }
    /// <summary>DS:A7DB, the effect lock.</summary>
    public byte Lock { get => Cell(0xA7DB); set => SetCell(0xA7DB, value); }
    /// <summary>DS:A7DC, the spell has several targets.</summary>
    public byte MultiTarget { get => Cell(0xA7DC); set => SetCell(0xA7DC, value); }
    /// <summary>DS:A7DE, the attack roll.</summary>
    public byte AttackRoll { get => Cell(0xA7DE); set => SetCell(0xA7DE, value); }
    /// <summary>Tests: Dark Queen's program (0x4EBC5) reads a weapon's plus without its sign, so a cursed -1 counts as 255 (original-bugs.md).</summary>
    public bool UnsignedPlus { get; set; }
    /// <summary>DS:A7E1, the morale.</summary>
    public byte Morale { get => Cell(0xA7E1); set => SetCell(0xA7E1, value); }
    /// <summary>DS:A7E6, the saving-throw type.</summary>
    public byte SaveType { get => Cell(0xA7E6); set => SetCell(0xA7E6, value); }

    /// <summary>DS:A7E2 (far pointer), the creature a handler looks at.</summary>
    public EclCharacter? Other { get; set; }

    /// <summary>DS:9CEE, the current character.</summary>
    public EclCharacter? Current { get; set; }

    /// <summary>DS:880C, the game mode (5 = a fight).</summary>
    public byte Mode { get; set; }

    /// <summary>A creature's combat record (record +0x1E7). The host's; null throws.</summary>
    public Func<EclCharacter, PodCombat> CombatOf { get; set; } = _ => throw new InvalidOperationException("no combat record");

    /// <summary>Every routine the program reports an id with no handler of its own (none with PoD's table).</summary>
    public List<string> Diagnostics { get; } = [];

    private PodCombat Combat(EclCharacter c) => CombatOf(c);

    private bool InFight => Mode == 5;

    private static PodText T(string key) => new(key);

    /// <summary>
    /// The handler of <paramref name="id"/> (PoD's table DS:A7E6, <see cref="Table"/>) on carrier
    /// <paramref name="c"/> with its effect node <paramref name="node"/> (9 bytes: id, duration, param +3 …).
    /// </summary>
    /// <summary>The handlers PoD's spell unit tpov_00bb puts in the table (EffectHandlers.PodSpellUnitHandler): true
    /// when handled.</summary>
    public Func<byte, EclCharacter, byte[], bool, bool>? SpellUnit { get; set; }

    public void Handler(byte id, EclCharacter c, byte[] node, bool removed)
    {
        if (!Table.TryGetValue(id, out var routine) || routine is null)
        {
            // the handlers in the spell unit tpov_00bb (0x53–0x55, 0x5A, 0x5B, 0x60, 0x7C: its builder :6dfb sets them)
            if (SpellUnit?.Invoke(id, c, node, removed) == true)
                return;
            Diagnostics.Add($"no PoD handler for id {id}");
            return;
        }
        // a handler in another unit (0x75: tpov_00a1:4c33, the eye rays) is the host's, through the same hook
        if (!Run(routine, c, node, removed) && !(routine.Contains(':') && SpellUnit?.Invoke(id, c, node, removed) == true))
            Diagnostics.Add($"PoD handler {routine} (id {id}) not ported");
    }

    // ---- unit helpers --------------------------------------------------------------------------------------------

    /// <summary>PoD tpov_007c:0081(id): the effect being added is nullified when it is <paramref name="id"/> (0: any):
    /// DS:A7D8 (damage) and DS:A7D1 := 0.</summary>
    private void Nullify(byte id)
    {
        if (id == 0 || PendingEffect == id)
        {
            Damage = 0;
            PendingEffect = 0;
        }
    }

    /// <summary>PoD tpov_007c:00dd(mask): an element of <paramref name="mask"/> in DS:A7D2 → nothing of it.</summary>
    private void NullifyElement(byte mask)
    {
        if ((ElementMask & mask) != 0)
            Nullify(0);
    }

    /// <summary>PoD tpov_007c:00a0(duration, param, id, creature): with the lock off, the effect is added (removal 1);
    /// true when it was (the lock was off).</summary>
    private bool AddUnlocked(ushort duration, byte param, byte id, EclCharacter c)
    {
        bool off = Lock == 0;
        if (off)
            Calls.AddEffect(c, id, duration, param, 1);
        return off;
    }

    /// <summary>The other creature of <paramref name="c"/>'s combat record (+9), also put in DS:A7E2.</summary>
    private EclCharacter? TakeOther(EclCharacter c) => Other = Combat(c).Target;
}

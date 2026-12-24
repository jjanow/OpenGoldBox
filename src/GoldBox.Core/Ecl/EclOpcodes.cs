using GoldBox.Core.Ecl.Profiles;

namespace GoldBox.Core.Ecl;

/// <summary>Where an opcode's tail of extra operands comes from (docs/re/ecl-format.md "Instructions and control flow").</summary>
public enum EclVariadic
{
    None,
    /// <summary>VMENU (0x15): count = 3rd fixed operand; the extra operands are menu texts.</summary>
    Menu,
    /// <summary>ON GOTO / ON GOSUB (0x25/0x26): count = 2nd fixed operand; the extra operands are jump targets.</summary>
    On,
    /// <summary>HMENU (0x2B): count = 2nd fixed operand; the extra operands are menu texts.</summary>
    HMenu,
    /// <summary>PoD's TREASURE (0x27): count = 4th fixed operand; the extra operands are item ids.</summary>
    Treasure,
}

/// <summary>Where the opcode's effect is taken from: the program (P) or Lee's FAQ only (L).</summary>
public enum EclEffectSource
{
    /// <summary>Checked in the game program (column "From" = P).</summary>
    Program,
    /// <summary>Only from Lee 12.3.3 (column "From" = L). No v1.3 opcode is one now: every row is program-checked (s171).</summary>
    Lee,
}

/// <summary>One row of the opcode table in docs/re/ecl-format.md.</summary>
/// <param name="Op">Opcode byte.</param>
/// <param name="Mnemonic">Our short name.</param>
/// <param name="Operands">Names of the fixed operands (count = column "Ops").</param>
/// <param name="Variadic">Variadic tail, if any.</param>
/// <param name="SkipCount">Operands the IF-skip consumes (column "Skip").</param>
/// <param name="Source">Effect source.</param>
public sealed record EclOpcodeInfo(byte Op, string Mnemonic, string[] Operands, EclVariadic Variadic, int SkipCount, EclEffectSource Source)
{
    public int FixedCount => Operands.Length;

    /// <summary>Index (0-based) of the fixed operand that holds the variadic count, or -1.</summary>
    public int CountOperandIndex => Variadic switch
    {
        EclVariadic.Menu => 2,
        EclVariadic.On or EclVariadic.HMenu => 1,
        EclVariadic.Treasure => 3,
        _ => -1,
    };

    /// <summary>Role of operand <paramref name="index"/> (0-based), including the variadic tail.</summary>
    public string Role(int index) => index < Operands.Length
        ? Operands[index]
        : Variadic switch
        {
            EclVariadic.On => "target",
            EclVariadic.Menu or EclVariadic.HMenu => "choice",
            EclVariadic.Treasure => "item",
            _ => "?",
        };
}

/// <summary>
/// The PoR v1.3 opcode table (docs/re/ecl-format.md "Opcode table"). Opcodes 0x00–0x3D except 0x1F have a handler;
/// 0x1F and ≥ 0x3E have none (the IF-skip still knows 0x1F, with 2 operands).
/// </summary>
public static class EclOpcodes
{
    public const byte Exit = 0x00, Goto = 0x01, Gosub = 0x02, Compare = 0x03, Add = 0x04, Sub = 0x05, Div = 0x06,
        Mul = 0x07, Random = 0x08, Save = 0x09, LoadChar = 0x0A, LoadMon = 0x0B, SetupMon = 0x0C, Approach = 0x0D,
        Picture = 0x0E, InputNum = 0x0F, InputStr = 0x10, Print = 0x11, PrintClr = 0x12, Return = 0x13, CmpAnd = 0x14,
        VMenu = 0x15, IfEq = 0x16, IfNe = 0x17, IfLt = 0x18, IfGt = 0x19, IfLe = 0x1A, IfGe = 0x1B, ClrMon = 0x1C,
        PartyStr = 0x1D, ChkParty = 0x1E, Undefined1F = 0x1F, NewEcl = 0x20, LoadFiles = 0x21, PSurprise = 0x22,
        Surprise = 0x23, Combat = 0x24, OnGoto = 0x25, OnGosub = 0x26, Treasure = 0x27, Rob = 0x28, EncMenu = 0x29,
        GetTable = 0x2A, HMenu = 0x2B, Parley = 0x2C, Call = 0x2D, Damage = 0x2E, And = 0x2F, Or = 0x30,
        SpriteOff = 0x31, FindItem = 0x32, PrintRet = 0x33, Clock = 0x34, SaveTable = 0x35, AddNpc = 0x36,
        LoadPieces = 0x37, Program = 0x38, Who = 0x39, Delay = 0x3A, Spell = 0x3B, Protect = 0x3C, ClearBox = 0x3D;

    /// <summary>Opcodes of the later dialects (Curse / SotSB, docs/re/survey-sotsb.md section 3.5); PoR has no handler for them.</summary>
    public const byte Dump = 0x3E, FindSpecial = 0x3F, DestroyItems = 0x40, AddEp = 0x41;

    /// <summary>
    /// The table as profile data (<see cref="EclProfiles.Por13"/>): the rows below, and the IF-skip counts of GAME.OVR
    /// 0x9379. These differ from the handler's count for 0C, 36 (one short) and 15, 25, 26, 2B (0); 0x1F = 2; opcodes
    /// ≥ 0x3E = 0.
    /// </summary>
    public static EclOpcodeTable Por13 { get; } = BuildTable();

    /// <summary>
    /// The Secret of the Silver Blades table (v1.00–v1.30, docs/re/survey-sotsb.md section 3.4–3.5; <see cref="EclProfiles.Sotsb"/>):
    /// PoR's rows with CLOCK taking a second operand, 0x3C a stub, and 3E–41 added; dispatcher OVR 0x458B covers
    /// 0x00–0x41 except 0x1F. The IF-skip counts are the chain at OVR 0xAFB0, given here as the program has them.
    /// </summary>
    public static EclOpcodeTable Sotsb { get; } = BuildSotsbTable();

    /// <summary>
    /// The Curse of the Azure Bonds v1.3 table (docs/re/cotab-ecl.md; <see cref="EclProfiles.Cotab13"/>): PoR's rows with
    /// SETUPMON's IF-skip fixed, CLOCK taking a second operand, PROTECT the copy-protection check, and 3E–40 added;
    /// dispatcher GAME.OVR 0x3CAB covers 0x00–0x40 except 0x1F. The IF-skip counts are the chain at OVR 0xA0AA.
    /// v1.2 (dispatcher OVR 0x3BEF, IF-skip OVR 0xA1C2) has the same table.
    /// </summary>
    public static EclOpcodeTable Cotab { get; } = BuildCotabTable();

    /// <summary>
    /// The Gateway to the Savage Frontier table (v1.2, docs/re/survey-gtsf.md section 3.2; <see cref="EclProfiles.Gtsf12"/>): Curse's rows and
    /// IF-skip, except that 32 and 40 take four operands (the skip still takes one) and 41 is handled (the skip takes none).
    /// </summary>
    public static EclOpcodeTable Gtsf { get; } = BuildGtsfTable();

    /// <summary>
    /// The Pools of Darkness table (v1.00 and v1.10, docs/re/survey-pod.md section 3.5; <see cref="EclProfiles.Pod110"/>):
    /// dispatcher GAME.OVR 0x28CB covers 0x00–0x41, 0x1F included; eleven rows change count or meaning (0C, 1D, 1F, 21,
    /// 22, 23, 27, 29, 2C, 31, 37). The IF-skip counts are the chain at OVR 0x7A4F, given here as the program has them.
    /// </summary>
    public static EclOpcodeTable Pod { get; } = BuildPodTable();

    /// <summary>
    /// The Death Knights of Krynn table (v1.10, docs/re/survey-dkk.md section 3; <see cref="EclProfiles.Dkk110"/>): dispatcher
    /// <c>tpov_002f:2a54</c> covers 0x00-0x41, 0x1F included. Pools of Darkness' rows, except that LOADFILES (21) and
    /// LOADPIECES (37) take three operands; IF-skip <c>tpov_0041:1b48</c>.
    /// </summary>
    public static EclOpcodeTable Dkk { get; } = BuildDkkTable();

    /// <summary>
    /// The Dark Queen of Krynn table (v1.1, docs/re/dqk-ecl.md section 4; <see cref="EclProfiles.Dqk11"/>): Pools of Darkness' rows
    /// under the dispatcher table 0x32A54, and an IF-skip (0x41645) that steps over every opcode whole.
    /// </summary>
    public static EclOpcodeTable Dqk { get; } = BuildDqkTable();

    /// <summary>Handler info, or null for an opcode with no handler (0x1F, ≥ 0x3E).</summary>
    public static EclOpcodeInfo? Get(byte op) => Por13.Get(op);

    public static bool IsHandled(byte op) => Por13.IsHandled(op);

    public static bool IsIf(byte op) => op is >= IfEq and <= IfGe;

    /// <summary>Mnemonic, also for opcodes with no handler.</summary>
    public static string Name(byte op) => Por13.Name(op);

    /// <summary>Operand count used by the IF-skip routine (GAME.OVR 0x9379); see <see cref="Por13"/>.</summary>
    public static int SkipCount(byte op) => Por13.SkipCount(op);

    private static EclOpcodeTable BuildTable()
    {
        var rows = Build();
        var skip = new int[256];
        for (int op = 0; op < 256; op++)
            skip[op] = op == Undefined1F ? 2 : rows[op]?.SkipCount ?? 0;
        return new EclOpcodeTable(rows, skip, new Dictionary<byte, string> { [Undefined1F] = "UNDEF1F" });
    }

    private static EclOpcodeTable BuildSotsbTable()
    {
        const EclEffectSource P = EclEffectSource.Program;
        var t = Build();
        EclOpcodeInfo With(byte op, int skip) => t[op]! with { SkipCount = skip };
        // Changed rows. SETUPMON: same 3 operands, the IF-skip now takes all 3 (PoR's mis-skip is fixed).
        t[SetupMon] = With(SetupMon, 3);
        // CLOCK (0x3D37) loads 2 operands; the IF-skip still takes 1 (the mis-skip Curse introduced).
        t[Clock] = new EclOpcodeInfo(Clock, "CLOCK", ["amount", "unit"], EclVariadic.None, 1, P);
        // 0x3C: the handler (0x4248) is an empty frame: it loads nothing and does not move the PC, so it is no handler
        // here: the run loop fetches the same byte forever, a hang (read, sotsb-party.md section 5). No script uses it.
        t[Protect] = null;
        // New rows. 3E–40 from Curse (names from the program's debug list, OVR 0x431CE), 41 new in SotSB.
        // DUMP (0x424F): PC + 1, then the current character is removed from the party (OVR 0x20E40, survey section 10.4).
        t[Dump] = new EclOpcodeInfo(Dump, "DUMP", [], EclVariadic.None, 0, P);
        // FIND SPECIAL (0x4282): "=" if the current character has effect v, else "≠".
        t[FindSpecial] = new EclOpcodeInfo(FindSpecial, "FINDSPECIAL", ["effect"], EclVariadic.None, 1, P);
        // DESTROY ITEMS (0x42D3): every member's items whose byte +0x2E equals the operand are removed (readied ones
        // unreadied first). +0x2E is the byte FINDITEM tests (the item type, item-format.md, as in PoR).
        t[DestroyItems] = new EclOpcodeInfo(DestroyItems, "DESTROYITEMS", ["item_type"], EclVariadic.None, 1, P);
        // ADD EP (0x43FF): o1 = 0 current character, else every member; o2 = amount, split over the member's classes.
        t[AddEp] = new EclOpcodeInfo(AddEp, "ADDEP", ["who", "amount"], EclVariadic.None, 2, P);

        // IF-skip, OVR 0xAFB0 (compare chain; anything not listed skips the opcode byte only).
        var skip = new int[256];
        void Skip(int n, params byte[] ops) { foreach (var op in ops) skip[op] = n; }
        Skip(1, 0x01, 0x02, 0x0A, 0x0E, 0x11, 0x12, 0x1D, 0x20, 0x2D, 0x32, 0x34, 0x36, 0x38, 0x39, 0x3C, 0x3F, 0x40);
        Skip(2, 0x03, 0x08, 0x09, 0x0F, 0x10, 0x1F, 0x22, 0x41);
        Skip(3, 0x04, 0x05, 0x06, 0x07, 0x0B, 0x0C, 0x21, 0x28, 0x2A, 0x2F, 0x30, 0x35, 0x37, 0x3B);
        Skip(4, 0x14, 0x23);
        Skip(5, 0x2E);
        Skip(6, 0x1E, 0x2C);
        Skip(8, 0x27);
        Skip(14, 0x29);
        return new EclOpcodeTable(t, skip, new Dictionary<byte, string> { [Undefined1F] = "UNDEF1F", [Protect] = "PROTECT" });
    }

    private static EclOpcodeTable BuildGtsfTable()
    {
        var rows = CotabRows();
        // Handlers tpov_0040:29bd, :361f and :3767: the item type (0 = any) and three values for the item's name parts.
        rows[FindItem] = rows[FindItem]! with { Operands = ["item_type", "name1", "name2", "name3"] };
        rows[DestroyItems] = rows[DestroyItems]! with { Operands = ["item_type", "name1", "name2", "name3"] };
        rows[AddEp] = new EclOpcodeInfo(AddEp, "ADDEP", ["who", "amount"], EclVariadic.None, 0, EclEffectSource.Program);
        return new EclOpcodeTable(rows, CotabSkip(), new Dictionary<byte, string> { [Undefined1F] = "UNDEF1F" });
    }

    private static EclOpcodeTable BuildCotabTable() =>
        new(CotabRows(), CotabSkip(), new Dictionary<byte, string> { [Undefined1F] = "UNDEF1F" });

    private static EclOpcodeInfo?[] CotabRows()
    {
        const EclEffectSource P = EclEffectSource.Program;
        var t = Build();
        // SETUPMON (OVR 0xCD2): 3 operands, and the IF-skip takes all 3 (PoR's mis-skip fixed).
        t[SetupMon] = t[SetupMon]! with { SkipCount = 3 };
        // CLOCK (OVR 0x35E3) loads 2 operands and passes both low bytes to tpov_00b6:03fa; the IF-skip takes 1.
        t[Clock] = new EclOpcodeInfo(Clock, "CLOCK", ["amount", "unit"], EclVariadic.None, 1, P);
        // PROTECT (OVR 0x3B48): the operand is loaded but never fetched; the handler runs the copy-protection check
        // (tpov_003f:0118), not PoR's glyph drawing.
        t[Protect] = new EclOpcodeInfo(Protect, "PROTECT", ["unused"], EclVariadic.None, 1, P);
        // DUMP (OVR 0x3B7A): PC + 1, the current character leaves the party (tpov_00a7:3a25 with (1, 0)).
        t[Dump] = new EclOpcodeInfo(Dump, "DUMP", [], EclVariadic.None, 0, P);
        // FIND SPECIAL (OVR 0x3BAE): "=" if the current character has effect v (tpov_00ed:2345), else "≠".
        t[FindSpecial] = new EclOpcodeInfo(FindSpecial, "FINDSPECIAL", ["effect"], EclVariadic.None, 1, P);
        // DESTROY ITEMS (OVR 0x3C02): every member's items whose byte +0x2E equals the operand go (tpov_00ed:159c).
        t[DestroyItems] = new EclOpcodeInfo(DestroyItems, "DESTROYITEMS", ["item_type"], EclVariadic.None, 1, P);
        return t;
    }

    private static int[] CotabSkip()
    {
        // IF-skip, OVR 0xA0AA (compare chain, the loader tpov_004c:0032 with the count; anything else: PC + 1).
        var skip = new int[256];
        void Skip(int n, params byte[] ops) { foreach (var op in ops) skip[op] = n; }
        Skip(1, 0x01, 0x02, 0x0A, 0x0E, 0x11, 0x12, 0x1D, 0x20, 0x2D, 0x32, 0x34, 0x36, 0x38, 0x39, 0x3C, 0x3F, 0x40);
        Skip(2, 0x03, 0x08, 0x09, 0x0F, 0x10, 0x1F, 0x22);
        Skip(3, 0x04, 0x05, 0x06, 0x07, 0x0B, 0x0C, 0x21, 0x28, 0x2A, 0x2F, 0x30, 0x35, 0x37, 0x3B);
        Skip(4, 0x14, 0x23);
        Skip(5, 0x2E);
        Skip(6, 0x1E, 0x2C);
        Skip(8, 0x27);
        Skip(14, 0x29);
        return skip;
    }

    private static EclOpcodeTable BuildPodTable()
    {
        const EclEffectSource P = EclEffectSource.Program;
        var t = Build();
        EclOpcodeInfo R(byte op, string name, params string[] ops) => new(op, name, ops, EclVariadic.None, ops.Length, P);
        // Handler offsets are GAME.OVR v1.10 (survey-pod.md section 3.5); meanings not yet read in full are `[?]` there.
        t[SetupMon] = R(SetupMon, "SETUPMON", "sprite", "distance", "picture", "extra"); // 0x529: 4th → DS:AEE8, the side mask (pod-ecl.md section 6)
        t[PartyStr] = R(PartyStr, "WAITKEY");                       // 0x1887: a one-item "continue" menu
        t[Undefined1F] = R(Undefined1F, "JOURNAL", "entry");        // 0x2643: prints the line naming journal entry n
        t[LoadFiles] = R(LoadFiles, "LOADFILES", "map", "wallset"); // 0xE9E: GEO map o1 (< 127, 3D), WALLDEF block o2
        t[PSurprise] = R(PSurprise, "YESNO");                       // 0x18BD: the "Yes No" menu, "=" on Yes
        t[Surprise] = R(Surprise, "CLEARTEXT");                     // 0x26F4: clear the text window, view refresh, EXIT
        t[Treasure] = new EclOpcodeInfo(Treasure, "TREASURE", ["platinum", "gems", "jewelry", "count"],
            EclVariadic.Treasure, 0, P);                            // 0x1626: adds 3 money dwords, then n item ids
        t[EncMenu] = R(EncMenu, "ENCMENU");                         // 0x275C: no-op (PC + 1)
        t[Parley] = R(Parley, "SOUND", "sound");                    // 0x2713: v >= 0x80 music v & 0x7F, 2–14 a sound effect
        t[SpriteOff] = new EclOpcodeInfo(SpriteOff, "HMENUWIN", ["dst", "count"], EclVariadic.HMenu, 0, P); // 0x1227 flag 1
        t[Clock] = R(Clock, "CLOCK", "amount", "unit");             // 0x1D69, Curse's two operands
        t[LoadPieces] = R(LoadPieces, "FINDNAME", "name", "dst");   // 0x1ECA: party member by name (NPC records)
        t[Protect] = R(Protect, "SHOP", "set");                    // 0x2765: opens shop stock set 1–11 (pod-ecl.md section 3.1)
        t[Dump] = R(Dump, "DUMP");                                  // 0x222C, Curse's
        t[FindSpecial] = R(FindSpecial, "FINDSPECIAL", "effect");   // 0x225B
        t[DestroyItems] = R(DestroyItems, "DESTROYITEMS", "item_type"); // 0x22AC
        t[AddEp] = R(AddEp, "ADDEXP", "who", "amount");            // 0x2405: who (0 = current), amount × 100 (pod-ecl.md 3.1)

        // IF-skip, OVR 0x7A4F (compare chain; anything not listed skips the opcode byte only). Read s175: equal to the
        // survey's column.
        var skip = new int[256];
        void Skip(int n, params byte[] ops) { foreach (var op in ops) skip[op] = n; }
        Skip(1, 0x01, 0x02, 0x0A, 0x0E, 0x11, 0x12, 0x1F, 0x20, 0x2C, 0x2D, 0x32, 0x34, 0x36, 0x38, 0x39, 0x3C, 0x3F, 0x40);
        Skip(2, 0x03, 0x08, 0x09, 0x0F, 0x10, 0x41, 0x21, 0x37);
        Skip(3, 0x04, 0x05, 0x06, 0x07, 0x0B, 0x28, 0x2A, 0x2F, 0x30, 0x35, 0x3B);
        Skip(4, 0x0C, 0x14);
        Skip(5, 0x2E);
        Skip(6, 0x1E);
        return new EclOpcodeTable(t, skip);
    }

    private static EclOpcodeTable BuildDkkTable()
    {
        const EclEffectSource P = EclEffectSource.Program;
        var t = Build();
        for (int op = 0; op < 256; op++)
            t[op] = Pod.Get((byte)op);
        var por = Build();
        // tpov_002f:0daa handles both, three operands each (Pools: 21 takes 2, 37 is FINDNAME).
        t[LoadFiles] = por[LoadFiles];
        t[LoadPieces] = por[LoadPieces];
        t[AddEp] = new EclOpcodeInfo(AddEp, "ADDEP", ["who", "amount"], EclVariadic.None, 2, P); // tpov_002f:25f1: the amount as it is

        // IF-skip, tpov_0041:1b48 (compare chain; anything not listed skips the opcode byte only).
        var skip = new int[256];
        void Skip(int n, params byte[] ops) { foreach (var op in ops) skip[op] = n; }
        Skip(1, 0x01, 0x02, 0x0A, 0x0E, 0x11, 0x12, 0x1F, 0x20, 0x2C, 0x2D, 0x32, 0x34, 0x36, 0x38, 0x39, 0x3C, 0x3F, 0x40);
        Skip(2, 0x03, 0x08, 0x09, 0x0F, 0x10, 0x41);
        Skip(3, 0x04, 0x05, 0x06, 0x07, 0x0B, 0x0C, 0x21, 0x28, 0x2A, 0x2F, 0x30, 0x35, 0x37, 0x3B);
        Skip(4, 0x14);
        Skip(5, 0x2E);
        Skip(6, 0x1E);
        return new EclOpcodeTable(t, skip);
    }

    private static EclOpcodeTable BuildDqkTable()
    {
        // The dispatcher table 0x32A54 handles 0x00-0x41, every one in the role Pools' handler has (dqk-ecl.md section 4).
        var t = Build();
        for (int op = 0; op < 256; op++)
            t[op] = Pod.Get((byte)op);
        // IF-skip 0x41645, the jump table 0x4166A (opcodes 0x01-0x41): each opcode's own operand count, the variadic
        // ones included (their fixed part here; the tail through <see cref="EclOpcodeTable.SkipsVariadicTail"/>).
        var skip = new int[256];
        for (int op = 1; op <= 0x41; op++)
            skip[op] = t[op]?.FixedCount ?? 0;
        return new EclOpcodeTable(t, skip, skipsVariadicTail: true);
    }

    private static EclOpcodeInfo?[] Build()
    {
        var t = new EclOpcodeInfo?[256];
        const EclEffectSource P = EclEffectSource.Program;

        void Row(byte op, string name, EclEffectSource src, int skip, params string[] ops) =>
            t[op] = new EclOpcodeInfo(op, name, ops, EclVariadic.None, skip, src);
        void RowVar(byte op, string name, EclEffectSource src, EclVariadic v, params string[] ops) =>
            t[op] = new EclOpcodeInfo(op, name, ops, v, 0, src);

        // Skip = number of fixed operands, except where noted (bold rows of the spec table).
        Row(Exit, "EXIT", P, 0);
        Row(Goto, "GOTO", P, 1, "target");
        Row(Gosub, "GOSUB", P, 1, "target");
        Row(Compare, "COMPARE", P, 2, "a", "b");
        Row(Add, "ADD", P, 3, "a", "b", "dst");
        Row(Sub, "SUB", P, 3, "a", "b", "dst");
        Row(Div, "DIV", P, 3, "a", "b", "dst");
        Row(Mul, "MUL", P, 3, "a", "b", "dst");
        Row(Random, "RANDOM", P, 2, "max", "dst");
        Row(Save, "SAVE", P, 2, "src", "dst");
        Row(LoadChar, "LOADCHAR", P, 1, "index");
        Row(LoadMon, "LOADMON", P, 3, "monster", "count", "picture");
        Row(SetupMon, "SETUPMON", P, 2, "monster", "distance", "picture"); // skip 2 of 3
        Row(Approach, "APPROACH", P, 0);
        Row(Picture, "PICTURE", P, 1, "picture");
        Row(InputNum, "INPUTNUM", P, 2, "digits", "dst");
        Row(InputStr, "INPUTSTR", P, 2, "length", "dst");
        Row(Print, "PRINT", P, 1, "text");
        Row(PrintClr, "PRINTCLR", P, 1, "text");
        Row(Return, "RETURN", P, 0);
        Row(CmpAnd, "CMPAND", P, 4, "a1", "b1", "a2", "b2");
        RowVar(VMenu, "VMENU", P, EclVariadic.Menu, "dst", "prompt", "count");
        Row(IfEq, "IFEQ", P, 0);
        Row(IfNe, "IFNE", P, 0);
        Row(IfLt, "IFLT", P, 0);
        Row(IfGt, "IFGT", P, 0);
        Row(IfLe, "IFLE", P, 0);
        Row(IfGe, "IFGE", P, 0);
        Row(ClrMon, "CLRMON", P, 0);
        Row(PartyStr, "PARTYSTR", P, 1, "dst");
        Row(ChkParty, "CHKPARTY", P, 6, "field", "effect", "dst_min", "dst_max", "dst_avg", "dst_any");
        Row(NewEcl, "NEWECL", P, 1, "script");
        Row(LoadFiles, "LOADFILES", P, 3, "map", "unused", "picture");
        Row(PSurprise, "PSURPRISE", P, 2, "dst_party", "dst_mon");
        Row(Surprise, "SURPRISE", P, 4, "party1", "party2", "mon1", "mon2");
        Row(Combat, "COMBAT", P, 0);
        RowVar(OnGoto, "ONGOTO", P, EclVariadic.On, "select", "count");
        RowVar(OnGosub, "ONGOSUB", P, EclVariadic.On, "select", "count");
        Row(Treasure, "TREASURE", P, 8, "cp", "sp", "ep", "gp", "pp", "gems", "jewelry", "items");
        Row(Rob, "ROB", P, 3, "whole_party", "money_pct", "item_chance");
        Row(EncMenu, "ENCMENU", P, 14, "monster", "distance", "picture", "dst", "r_combat", "r_wait", "r_flee",
            "r_advance", "r_parley", "msg0", "msg1", "msg2", "move1", "move2");
        Row(GetTable, "GETTABLE", P, 3, "table", "index", "dst");
        RowVar(HMenu, "HMENU", P, EclVariadic.HMenu, "dst", "count");
        Row(Parley, "PARLEY", P, 6, "haughty", "sly", "nice", "meek", "abusive", "dst");
        Row(Call, "CALL", P, 1, "routine");
        Row(Damage, "DAMAGE", P, 5, "attack", "dice", "sides", "bonus", "extra");
        Row(And, "AND", P, 3, "a", "b", "dst");
        Row(Or, "OR", P, 3, "a", "b", "dst");
        Row(SpriteOff, "SPRITEOFF", P, 0);
        Row(FindItem, "FINDITEM", P, 1, "item");
        Row(PrintRet, "PRINTRET", P, 0);
        Row(Clock, "CLOCK", P, 1, "minutes");
        Row(SaveTable, "SAVETABLE", P, 3, "src", "table", "index");
        Row(AddNpc, "ADDNPC", P, 1, "monster", "morale"); // skip 1 of 2
        Row(LoadPieces, "LOADPIECES", P, 3, "walldef1", "walldef2", "walldef3");
        Row(Program, "PROGRAM", P, 1, "program");
        Row(Who, "WHO", P, 1, "prompt");
        Row(Delay, "DELAY", P, 0);
        Row(Spell, "SPELL", P, 3, "spell", "dst_slot", "dst_char");
        Row(Protect, "PROTECT", P, 1, "src");
        Row(ClearBox, "CLEARBOX", P, 0);
        return t;
    }
}

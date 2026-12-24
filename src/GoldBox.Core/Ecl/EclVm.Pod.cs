using System.Globalization;
using GoldBox.Core.Ecl.Profiles;

namespace GoldBox.Core.Ecl;

/// <summary>
/// Pools of Darkness's opcode handlers (<see cref="EclHandlerSet.Pod"/>; docs/re/pod-ecl.md section 3, the dispatcher
/// <c>tpov_0040:2685</c>, OVR 0x28CB, and its handlers <c>tpov_0040:off</c> = OVR off + 0x246). Values go through PoD's value
/// fetch (<c>tpov_0055:0136</c>: types 1, 3 and 0x80 read memory with the operand's own type as the width) and every
/// write through the writer <see cref="EclMemory.WriteTyped"/> with the type byte the handler passes. Routines outside
/// the VM units 0x40 / 0x55 (the monster and item builders, saving throws, the fight, shops) are host hooks
/// (<see cref="IEclHost"/>'s PoD section).
/// </summary>
public sealed partial class EclVm
{
    /// <summary>True for PoD's handler set.</summary>
    private bool PodHandlers => Profile.Handlers is EclHandlerSet.Pod or EclHandlerSet.Dqk;

    // ---- PoD VM state (program variables the handlers keep; dumpable for a trace replay) --------------------------------

    /// <summary>DS:C595: monster records LOADMON appended (48 stops a LOADMON, 63 its copies); CLRMON / SHOP reset it.</summary>
    public int PodMonstersLoaded { get; set; }
    /// <summary>DS:B029: the next combat-icon slot (8 after the init, CLRMON and SHOP).</summary>
    public int PodIconSlot { get; set; } = 8;
    /// <summary>DS:C58A: monsters are present (LOADMON sets it, CLRMON clears it): COMBAT fights instead of the vault / temple / treasure.</summary>
    public bool PodMonstersPresent { get; set; }
    /// <summary>DS:C592: LOADMON's count of records with byte 0x13A set (the undead type row, <see cref="PodRecord.Undead"/>).</summary>
    public int PodC592 { get; set; }
    /// <summary>DS:A7BE / A7C2 / A7C6: the treasure pool's money dwords (platinum, gems, jewelry).</summary>
    public uint[] PodTreasureMoney { get; } = new uint[3];
    /// <summary>DS:A7CA: the treasure pool's items (63-byte records, newest first).</summary>
    public List<byte[]> PodTreasureItems { get; } = [];
    /// <summary>The monster records LOADMON appended to the party list (the fight takes them off, the VM at COMBAT's end).</summary>
    public List<EclCharacter> PodMonsters { get; } = [];
    /// <summary>DS:B027 (sprite), DS:B028 (close-up picture), DS:AEE8 (the side mask, FightPlacement.Pod): SETUPMON's operands 1, 3, 4.</summary>
    public (byte Sprite, byte Picture, byte Extra) PodSetup { get; set; }
    /// <summary>DS:C58E: LOADCHAR reached no record (WHO clears it).</summary>
    public bool PodNoCharacter { get; set; }
    /// <summary>DS:8814: the party is gone (DAMAGE with no member in play): the run loop and the area loop stop.</summary>
    public bool PodPartyGone { get; set; }

    // ---- Value fetch and writes ---------------------------------------------------------------------------------------

    /// <summary>
    /// PoD's value fetch <c>tpov_0055:0136</c> (OVR 0x6721): type 0 the low byte; 1, 3 and 0x80 the reader at the raw field
    /// with the operand's type as the width; 2 and 0x81 the raw field; any other type an uninitialised local.
    /// </summary>
    private int PodValue(int i)
    {
        byte t = _slotType[i];
        switch (t)
        {
            case 0: return _slotLo[i];
            case 2 or 0x81: return RawWord(i);
            case 1 or 3 or 0x80:
            {
                var a = RawWord(i);
                var v = Memory.ReadTyped(a, t);
                _step?.Reads.Add(new EclTraceRead(a, v));
                return v;
            }
            default:
                Diag($"(b) value of operand type {t:X2} is stack residue in the program, using {Policy.UndefinedValue}");
                return Policy.UndefinedValue;
        }
    }

    /// <summary>An operand's low byte; 255 when it came from an HP read above 255 (wide HP, EclMemory.WideHp.cs).</summary>
    private byte PodByte(int i)
    {
        int before = Memory.WideHpReads;
        int v = PodValue(i);
        return Memory.WideHpReads != before && v > 0xFF ? (byte)0xFF : (byte)v;
    }

    /// <summary>DAMAGE's bonus: the operand's low byte, or the whole value when it came from an HP read above 255
    /// (docs/re/wide-hp.md section 7).</summary>
    private int PodHpWhole(int i)
    {
        int before = Memory.WideHpReads;
        int v = PodValue(i);
        return Memory.WideHpReads != before && v > 0xFF ? v : (byte)v;
    }

    /// <summary>A write through the writer pushed (address, value, type).</summary>
    private void PodWrite(ushort address, int value, byte type) => Memory.WriteTyped(address, (ushort)value, type);

    /// <summary>Variadic load (PoR's scheme): the fixed part, the count from the last fixed operand's low byte, PC − 1, the tail.</summary>
    private int PodLoadVariadic(int fixedCount, Action? beforeTail = null)
    {
        LoadOperands(1, fixedCount);
        int count = PodValue(fixedCount) & 0xFF;
        if (count >= SlotCount)
            throw new EclVmFault($"variadic count {count} too large");
        beforeTail?.Invoke();
        Pc--;
        _textOperands = 0;
        LoadOperands(1, count);
        return count;
    }

    /// <summary>The global byte n (VM n + 1), raw.</summary>
    private byte G(int n) => Memory.PodGlobals[n];

    private void SetG(int n, byte v) => Memory.StoreRaw((ushort)(n + 1), v);

    // ---- Dispatch -----------------------------------------------------------------------------------------------------

    private EclRunResult? ExecutePod(byte op, EclOpcodeInfo info)
    {
        switch (op)
        {
            case EclOpcodes.Exit:
                PodExit();
                return null;
            case EclOpcodes.Goto:
                Pc = RawWord(1);
                return null;
            case EclOpcodes.Gosub:
            {
                var target = RawWord(1);
                _gosub.Push(Pc);
                Pc = target;
                return null;
            }
            case EclOpcodes.Return:
                // OVR 0xCE8: pop, or the EXIT handler on an empty stack.
                if (_gosub.Count > 0)
                    Pc = _gosub.Pop();
                else
                    PodExit();
                return null;
            case EclOpcodes.Compare:
                // tpov_0040:00bc: both types below 0x80 → unsigned words through the flag setter tpov_0055:1195; else
                // string slots 1 and 2 (tpov_0055:10c2).
                if (_slotType[1] < 0x80 && _slotType[2] < 0x80)
                {
                    int a = PodValue(1), b = PodValue(2);
                    SetFlags(a.CompareTo(b));
                }
                else
                    SetFlags(CompareText(_strings[1], _strings[2]));
                return null;
            case >= EclOpcodes.IfEq and <= EclOpcodes.IfGe:
            {
                bool taken = Flags[op - EclOpcodes.IfEq];
                _step!.IfTaken = taken;
                if (!taken)
                    SkipNextInstruction();
                return null;
            }
            case EclOpcodes.Add or EclOpcodes.Sub or EclOpcodes.Div or EclOpcodes.Mul:
            {
                // tpov_0040:010e: v1, v2, the raw destination; the result written with operand 3's type.
                int v1 = PodValue(1), v2 = PodValue(2);
                var dst = RawWord(3);
                int r;
                if (op == EclOpcodes.Add)
                    r = v1 + v2;
                else if (op == EclOpcodes.Sub)
                    r = v2 - v1;
                else if (op == EclOpcodes.Mul)
                    r = v1 * v2;
                else
                {
                    if (v2 == 0)
                        throw new EclVmFault("DIV by zero: the original ends with run-time error 200 (Turbo Pascal's INT 0 handler)");
                    r = v1 / v2;
                    SetG(0x28, (byte)(v1 % v2)); // the remainder's low byte straight into global byte 0x28 ($0029)
                }
                PodWrite(dst, (ushort)r, _slotType[3]);
                return null;
            }
            case EclOpcodes.Random:
            {
                // tpov_0040:01a5: n = the value's low byte + 1 unless 255; Random(n) as a byte, operand 2's type.
                byte n = PodByte(1);
                if (n != 0xFF)
                    n++;
                var dst = RawWord(2);
                ushort r = 0;
                HostCall("Random", [Num(n)], () => Num(r), () => r = Host.Random(n));
                PodWrite(dst, (byte)r, _slotType[2]);
                return null;
            }
            case EclOpcodes.Save:
                // tpov_0040:0207: a text source (type >= 0x80) is stored by tpov_0055:0a94, else the value with operand 2's type.
                if (_slotType[1] >= 0x80)
                    Memory.WriteText(RawWord(2), _strings[1]);
                else
                    PodWrite(RawWord(2), PodValue(1), _slotType[2]);
                return null;
            case EclOpcodes.LoadChar:
                PodLoadChar();
                return null;
            case EclOpcodes.LoadMon:
                if (DqkHandlers)
                    DqkLoadMon();
                else
                    PodLoadMon();
                return null;
            case EclOpcodes.SetupMon:
            {
                // tpov_0040:02e3: DS:B027, global byte 0x37 ($0038), DS:B028, DS:AEE8; byte 0x36 ($0037) := the free
                // distance ahead capped at byte 0x37; then the approach drawn (tpov_0055:046d).
                byte sprite = PodByte(1), distance = PodByte(2), picture = PodByte(3), extra = PodByte(4);
                PodSetup = (sprite, picture, extra);
                SetG(0x37, distance);
                byte ahead = 255;
                HostCall("DistanceAhead", [], () => Num(ahead), () => ahead = Host.PodDistanceAhead());
                SetG(0x36, Math.Min(ahead, G(0x37))); // capped by byte 0x37 as tpov_0055:03d7 left it (outdoors 2)
                if (DqkHandlers && G(0x37) == 0x10)
                {
                    SetG(0x36, 2); // Dark Queen 0x430DC
                    SetG(0x37, 2);
                }
                PodEncounterDrawFlags(sprite, picture); // PoD tpov_0055:046d's flags (EclVm.PodFightSetUp.cs)
                HostCall("SetupMonster", [Num(sprite), Num(G(0x36)), Num(picture)], null,
                    () => Host.SetupMonster(sprite, G(0x36), picture));
                return null;
            }
            case EclOpcodes.Approach:
                // tpov_0040:07a0: while global byte 0x36 ($0037) > 0 it is counted down and the approach redrawn.
                if (G(0x36) != 0)
                {
                    SetG(0x36, (byte)(G(0x36) - 1));
                    PodEncounterDrawFlags(PodSetup.Sprite, PodSetup.Picture); // PoD tpov_0055:046d's flags
                    HostCall("Approach", [], null, Host.Approach);
                }
                return null;
            case EclOpcodes.Picture:
            {
                byte v = PodByte(1); // tpov_0040:08e8 → :07db
                Memory.PodView.LastPicture = GoldBox.Core.Explore.PodViewRedraw.Picture(Memory, PodPartyGone, Memory.PodView, v); // PoD tpov_0040:07db's flags
                HostCall("Picture", [Num(v)], null, () => Host.Picture(v));
                return null;
            }
            case EclOpcodes.InputNum:
            {
                // tpov_0040:0903: v1 (the digits, passed to the input routine 047f:0a0a as its length), the number
                // written with operand 2's type.
                PodValue(1);
                var dst = RawWord(2);
                int r = 0;
                HostCall("InputNumber", [], () => Num(r), () => r = Host.InputNumber());
                PodWrite(dst, (ushort)r, _slotType[2]);
                return null;
            }
            case EclOpcodes.InputStr:
            {
                // tpov_0040:0963: v1 is the input routine 047f:0711's length; the line is cut to 40 (string[40]) and an
                // empty one becomes " "; stored by tpov_0055:0a94. The line editor's own rules (case, characters) are
                // the host's (presentation, s193).
                PodValue(1);
                var dst = RawWord(2);
                string r = "";
                HostCall("InputString", [], () => r, () => r = Host.InputString());
                if (r.Length > 40)
                    r = r[..40];
                if (r.Length == 0)
                    r = " ";
                Memory.WriteText(dst, r);
                return null;
            }
            case EclOpcodes.Print or EclOpcodes.PrintClr:
            {
                // tpov_0040:09e9: a number is converted into string slot 1; PRINTCLR (0x12) clears the window first.
                if (_slotType[1] < 0x80)
                    _strings[1] = ((ushort)PodValue(1)).ToString(CultureInfo.InvariantCulture);
                string text = _strings[1];
                bool clear = op == EclOpcodes.PrintClr;
                HostCall(clear ? "PrintClear" : "Print", [text], null, () => Host.Print(text, clear));
                return null;
            }
            case EclOpcodes.CmpAnd:
                PodCmpAnd();
                return null;
            case EclOpcodes.VMenu:
            {
                // tpov_0040:0e35: destination and its type and the prompt taken before the tail; the choices fill slots 1..n.
                ushort dst = 0;
                byte type = 0;
                string prompt = "";
                int count = PodLoadVariadic(3, () => { dst = RawWord(1); type = _slotType[1]; prompt = _strings[1]; });
                var choices = Enumerable.Range(1, count).Select(k => _strings[_slotString[k]]).ToList();
                ushort r = 0;
                HostCall("VerticalMenu", [prompt, .. choices], () => Num(r), () => r = Host.VerticalMenu(prompt, choices));
                PodWrite(dst, r, type);
                return null;
            }
            case EclOpcodes.HMenu or EclOpcodes.SpriteOff:
            {
                // tpov_0040:0fe1 (0x2B flag 0, 0x31 HMENUWIN flag 1: the text window cleared first). Dark Queen (0x422B7) prints
                // "what do you do?" behind the text there instead, as Death Knights.
                ushort dst = 0;
                byte type = 0;
                int count = PodLoadVariadic(2, () => { dst = RawWord(1); type = _slotType[1]; });
                var choices = Enumerable.Range(1, count).Select(k => _strings[_slotString[k]]).ToList();
                if (op == EclOpcodes.SpriteOff && DqkHandlers)
                    HostCall("MenuQuestion", [], null, Host.MenuQuestion);
                else if (op == EclOpcodes.SpriteOff)
                    HostCall("ClearTextWindow", [], null, Host.ClearTextWindow);
                ushort r = 0;
                HostCall("HorizontalMenu", [.. choices], () => Num(r), () => r = Host.HorizontalMenu(choices));
                PodWrite(dst, r, type);
                return null;
            }
            case EclOpcodes.ClrMon:
                PodClearMonsters(); // tpov_0040:114c → tpov_00ec:3e0e
                HostCall("ClearMonsters", [], null, Host.ClearMonsters);
                return null;
            case EclOpcodes.PartyStr:
                HostCall("WaitKey", [], null, Host.WaitKey); // tpov_0040:1641
                return null;
            case EclOpcodes.ChkParty:
                // tpov_0040:115a: a stub; operand 1 by raw field when its type is 1, else fetched; v2; nothing written.
                if (_slotType[1] != 1)
                    PodValue(1);
                PodValue(2);
                return null;
            case EclOpcodes.Undefined1F:
            {
                byte n = PodByte(1); // tpov_0040:23fd
                HostCall("Journal", [Num(n)], null, () => Host.Journal(n));
                HostCall("WaitKey", [], null, Host.WaitKey);
                return null;
            }
            case EclOpcodes.NewEcl:
                PodNewEcl();
                return null;
            case EclOpcodes.LoadFiles:
                PodLoadFiles();
                return null;
            case EclOpcodes.PSurprise:
            {
                // tpov_0040:1677: the six flags cleared, the "Yes No" menu; Yes → "=", No → "≠".
                PodClearFlags();
                bool yes = false;
                HostCall("YesNo", [], () => yes ? "yes" : "no", () => yes = Host.YesNo());
                Flags[yes ? FlagEq : FlagNe] = true;
                return null;
            }
            case EclOpcodes.Surprise:
                // tpov_0040:24ae: the text window cleared, CALL 1, then EXIT.
                HostCall("ClearTextWindow", [], null, Host.ClearTextWindow);
                PodViewRefresh();
                PodExit();
                return null;
            case EclOpcodes.Combat:
                PodCombat();
                return null;
            case EclOpcodes.OnGoto or EclOpcodes.OnGosub:
            {
                // tpov_0040:134b: selector and count are low bytes; ON GOSUB pushes the PC (tpov_0055:11f8).
                byte sel = 0;
                int count = PodLoadVariadic(2, () => sel = PodByte(1));
                if (sel < count)
                {
                    var target = RawWord(1 + sel);
                    if (op == EclOpcodes.OnGosub)
                        _gosub.Push(Pc);
                    Pc = target;
                }
                return null;
            }
            case EclOpcodes.Treasure:
                PodTreasure();
                return null;
            case EclOpcodes.Rob:
                PodRob();
                return null;
            case EclOpcodes.EncMenu:
                return null; // tpov_0040:2516: PC + 1 only
            case EclOpcodes.GetTable:
            {
                // tpov_0040:0d7e: read (raw 1 + low byte of v2) with operand 3's type, write it with operand 3's type.
                var table = RawWord(1);
                int index = PodValue(2) & 0xFF;
                var dst = RawWord(3);
                var a = (ushort)(table + index);
                var v = Memory.ReadTyped(a, _slotType[3]);
                _step?.Reads.Add(new EclTraceRead(a, v));
                PodWrite(dst, v, _slotType[3]);
                return null;
            }
            case EclOpcodes.SaveTable:
            {
                // tpov_0040:0de4: v1 written at (raw 2 + v3) with operand 1's type.
                int v = PodValue(1);
                var table = RawWord(2);
                int index = PodValue(3);
                PodWrite((ushort)(table + index), v, _slotType[1]);
                return null;
            }
            case EclOpcodes.Parley:
            {
                byte v = PodByte(1); // tpov_0040:24cd
                if (DqkHandlers) // Dark Queen 0x33140: the operand is the sound unit's word
                {
                    HostCall("Sound", [Num(v)], null, () => Host.Sound(true, v));
                    return null;
                }
                if (v >= 0x80)
                    HostCall("Music", [Num(v & 0x7F)], null, () => Host.Sound(true, (byte)(v & 0x7F)));
                else if (v is >= 2 and <= 14)
                    HostCall("Sound", [Num(v)], null, () => Host.Sound(false, v));
                return null;
            }
            case EclOpcodes.Call:
                PodCall(RawWord(1));
                return null;
            case EclOpcodes.Damage:
                PodDamage();
                return null;
            case EclOpcodes.And or EclOpcodes.Or:
            {
                // tpov_0040:0d0b: low bytes; flags from (0, result); operand 3's type.
                byte v1 = PodByte(1), v2 = PodByte(2);
                var dst = RawWord(3);
                byte r = (byte)(op == EclOpcodes.And ? v1 & v2 : v1 | v2);
                SetFlags(0.CompareTo(r));
                PodWrite(dst, r, _slotType[3]);
                return null;
            }
            case EclOpcodes.FindItem:
            {
                // tpov_0040:16b8: the flags cleared, "≠"; "=" when some member's item has byte 0x2E = v1.
                byte item = PodByte(1);
                Array.Clear(Flags);
                Flags[FlagNe] = true;
                if (Memory.Party?.Members.Any(m => Game.DqkBundles.Listed(m).Any(it => it.Length > PodRecord.ItemType && it[PodRecord.ItemType] == item)) == true)
                {
                    Flags[FlagEq] = true;
                    Flags[FlagNe] = false;
                }
                return null;
            }
            case EclOpcodes.PrintRet:
                HostCall("PrintReturn", [], null, Host.PrintReturn);
                return null;
            case EclOpcodes.Clock:
            {
                // tpov_0040:1b23 → tpov_00b2:02e7: counter v2 of global bytes 4–10 counted up v1 times (host).
                byte amount = PodByte(1), unit = PodByte(2);
                if (unit > 6)
                    Diag($"(b) CLOCK unit {unit}: the program indexes past the seven counters");
                HostCall("AdvanceClock", [Num(amount), Num(unit)], null, () => Host.AdvanceClock(amount, unit));
                return null;
            }
            case EclOpcodes.AddNpc:
                PodAddNpc();
                return null;
            case EclOpcodes.LoadPieces:
                PodFindName();
                return null;
            case EclOpcodes.Program:
                return PodProgram();
            case EclOpcodes.Who:
            {
                // tpov_0040:1bb5: DS:C58E := 0; the pick-a-character menu sets the current character.
                PodNoCharacter = false;
                var prompt = _strings[_slotString[1]];
                int? pick = null;
                HostCall("PickCharacter", [prompt], () => pick?.ToString(CultureInfo.InvariantCulture) ?? "none",
                    () => pick = Host.PickCharacter(prompt));
                if (pick is { } k && Memory.Party is { } party && k >= 0 && k < party.Members.Count)
                    party.CurrentIndex = k;
                return null;
            }
            case EclOpcodes.Delay:
                HostCall("Delay", [], null, Host.Delay);
                return null;
            case EclOpcodes.Spell:
                PodSpell();
                return null;
            case EclOpcodes.Protect:
                PodShop();
                return null;
            case EclOpcodes.ClearBox:
                Memory.PodView.OutdoorPictureUp = false; // PoD tpov_0040:1b81: DS:880F := 0, then the 3D frame redrawn
                HostCall("ClearBox", [], null, Host.ClearBox);
                return null;
            case EclOpcodes.Dump:
                PodDump();
                return null;
            case EclOpcodes.FindSpecial:
            {
                // tpov_0040:2015: the flags cleared; "=" when the current character has effect v1 (tpov_00ec:27c1).
                Array.Clear(Flags);
                byte effect = PodByte(1);
                bool has = false;
                if (Memory.Party?.Current is { } c)
                    has = c.HasEffect(effect);
                else
                    Diag("(b) FINDSPECIAL with no current character (the program reads through nil): \"≠\"");
                Flags[has ? FlagEq : FlagNe] = true;
                return null;
            }
            case EclOpcodes.DestroyItems:
                PodDestroyItems();
                return null;
            case EclOpcodes.AddEp:
                PodAddExp();
                return null;
        }
        throw new InvalidOperationException($"PoD opcode {op:X2} has a table row but no case");
    }

    // ---- Handlers -----------------------------------------------------------------------------------------------------

    /// <summary>
    /// EXIT <c>tpov_0040:0000</c>: after a LOADCHAR (DS:7DE8) the saved character is current again; the run ends; the
    /// GOSUB stack is freed.
    /// </summary>
    private void PodExit()
    {
        RestoreSelected();
        Memory.PodView.PictureDropped(); // PoD tpov_0040:0000: DS:C56E (2) := 0, DS:C584 := 0
        _gosub.Clear();
        StopFlag = true;
        Host.TextHome();
    }

    /// <summary>LOADCHAR <c>tpov_0040:0259</c>: n = v1 &amp; 0x7F steps down the list; DS:C58E := 1 when none was reached.</summary>
    private void PodLoadChar()
    {
        int n = PodByte(1) & 0x7F;
        if (Memory.Party is not { } party)
        {
            Diag("LOADCHAR with no party attached");
            PodNoCharacter = true;
            return;
        }
        party.ChangedByScript = true; // DS:7DE8 := 1
        PodNoCharacter = n >= party.Members.Count;
        if (!PodNoCharacter)
            party.CurrentIndex = n;
    }

    /// <summary>LOADMON's difficulty scaling as the program does it: the low byte of each product (oracle
    /// comparisons only; off, the engine keeps HP above 255).</summary>
    public bool PodLoadMonWraps { get; set; }

    /// <summary>
    /// LOADMON <c>tpov_0040:037c</c>: nothing at 48 monsters; else the record (host: the loader <c>tpov_0055:0367</c>),
    /// the difficulty scaling of HP (0x1FC) and HP max (0xB2) by global byte 0x26, the icon slot, then count − 1
    /// copies while fewer than 63 are loaded; all appended to the party list.
    /// </summary>
    private void PodLoadMon()
    {
        if (PodMonstersLoaded >= 48)
            return;
        byte id = PodByte(1);
        EclCharacter? rec = null;
        // count and picture are fetched after the loader in the program (operands 2, 3)
        int count = PodByte(2);
        byte pic = PodByte(3);
        if (count == 0)
            count = 1;
        int slot = PodIconSlot;
        HostCall("LoadMonster", [Num(id), Num(pic), Num(slot)], () => rec is null ? "none" : rec.Name,
            () => rec = Host.PodLoadMonster(id, pic, slot));
        if (rec is null)
        {
            Diag($"LOADMON {id}: the host built no record; nothing appended");
            return;
        }
        int g = G(0x26);
        if (rec[CreatureField.Hostile] == 1 && g is >= 1 and <= 5)
        {
            // The program keeps the low byte of each product (a wrap above 255, original-bugs.md "Scaled HP past
            // 255"); the engine keeps the whole product (wide HP, docs/re/wide-hp.md) unless PodLoadMonWraps.
            int hp = rec.Hp * (g + 1) >> 2, max = rec.HpMax * (g + 1) >> 2;
            if (PodLoadMonWraps)
                (hp, max) = (hp & 0xFF, max & 0xFF);
            rec.Hp = hp;
            rec.HpMax = max;
            if (rec.Hp == 0 || rec.HpMax == 0)
                rec.Hp = rec.HpMax = 1;
        }
        if (rec[PodRecord.Undead] != 0)
            PodC592++;
        rec[CreatureField.IconOrder] = (byte)slot;
        var party = Memory.Party ??= new EclParty();
        var saved = party.Current;
        party.Members.Add(rec);
        PodMonsters.Add(rec);
        PodMonstersLoaded++;
        for (int k = 2; k <= count && PodMonstersLoaded < 63; k++)
        {
            // PoD tpov_0040:05dd–:06a4: each node copied to the head of the copy's list, so a copy's items and effects
            // are in the reverse order (as tpov_0055:1740's copies, s176 lane A3).
            var copy = new EclCharacter(rec.Record, rec.Record.Length);
            copy.CopyHpFrom(rec);
            copy.Items.AddRange(Enumerable.Reverse(rec.Items).Select(i => (byte[])i.Clone()));
            copy.Effects.AddRange(Enumerable.Reverse(rec.Effects).Select(e => (byte[])e.Clone()));
            party.Members.Add(copy);
            PodMonsters.Add(copy);
            PodMonstersLoaded++;
        }
        PodIconSlot++;
        PodMonstersPresent = true;
        party.SetCurrent(saved);
    }

    /// <summary><c>tpov_00ec:3e0e</c> (CLRMON, SHOP, and the end of the step after combat <c>tpov_004f:145f</c> at
    /// <c>:162f</c>): the counters reset, the treasure money zeroed and its items freed.</summary>
    public void PodClearMonsters()
    {
        PodC592 = 0;
        PodMonstersLoaded = 0;
        PodMonstersPresent = false;
        PodIconSlot = 8;
        DqkMonsterQueue.Clear();
        Array.Clear(PodTreasureMoney);
        PodTreasureItems.Clear();
    }

    /// <summary>CMPAND's, YESNO's and the script init's reset: Dark Queen (0x322E4, 0x330E8, 0x402FB) clears four of the six flags, so &lt;= and &gt;= stay
    /// as the last compare left them (seen in the golden trace).</summary>
    private void PodClearFlags() => Array.Clear(Flags, 0, FlagsCleared);

    /// <summary>How many of the compare flags those resets, and the step after a fight (Dark Queen 0x4B68F), reach.</summary>
    public int FlagsCleared => DqkHandlers ? 4 : Flags.Length;

    /// <summary>CMPAND <c>tpov_0040:0af9</c>: two equality tests, each on numbers or on texts (string slots in order).</summary>
    private void PodCmpAnd()
    {
        PodClearFlags();
        bool first, second;
        int textSlot = 1;
        if (_slotType[1] < 0x80)
            first = PodValue(1) == PodValue(2);
        else
        {
            first = _strings[1] == _strings[2];
            textSlot = 3;
        }
        if (_slotType[3] < 0x80)
            second = PodValue(3) == PodValue(4);
        else
            second = _strings[textSlot] == _strings[textSlot + 1];
        Flags[first && second ? FlagEq : FlagNe] = true;
    }

    /// <summary>NEWECL <c>tpov_0040:0c04</c>: global byte 0x15 := the old id; the new script loaded and initialised; the run ends.</summary>
    private void PodNewEcl()
    {
        SetG(0x15, (byte)CurrentScript);
        int script = PodByte(1);
        HostCall("ScriptChanging", [Num(script)], null, () => Host.ScriptChanging((ushort)script));
        if (Scripts is null)
        {
            Diag($"no script source: script {script} not loaded until FollowScriptChanges");
            _pendingNotLoaded = true;
        }
        else
        {
            if (DqkHandlers)
                LoadingSave = false; // Dark Queen 0x42FD2 clears DS:B1ED before the init, so $0097-$00C8 are cleared
            LoadScript(script);
            _pendingNotLoaded = false;
        }
        PendingScript = script;
        StopFlag = true;
        ScriptChanged = true;
        _newEclThisRun = true;
    }

    /// <summary>
    /// LOADFILES <c>tpov_0040:0c58</c>: v1 &lt; 127 in 3D: map v1 (global byte 0x12), global byte 0x02 := 0; v2 ≠ 255 and not
    /// the loaded wall set: WALLDEF block v2.
    /// </summary>
    private void PodLoadFiles()
    {
        byte map = PodByte(1), walls = PodByte(2);
        if (DqkHandlers)
        {
            DqkLoadFiles(map, walls);
            return;
        }
        if (map < 127 && G(0x21) != 0)
        {
            SetG(0x12, map);
            HostCall("LoadMap", [Num(map)], null, () => Host.LoadMap(map));
            SetG(0x02, 0);
        }
        if (walls != 255 && walls != Memory.PodWallSet)
        {
            Memory.PodWallSet = walls;
            HostCall("LoadWallSet", [Num(0), Num(walls)], null, () => Host.LoadWallSet(0, walls));
        }
        // tpov_0040:0cfd: the position line when the party comes in from the overland (DS:880D = 3, DS:880C ≠ 3;
        // DS:C58F ≠ 0 too, not modelled: presentation, s193)
        if (Memory.PreviousGameMode == 3 && Memory.GameMode != 3)
            Memory.PodLineDrawn();
    }

    /// <summary>
    /// COMBAT <c>tpov_0040:11fd</c>: without monsters the vault ($0031 = 1, cleared), the temple ($0014 = 1, cleared) or
    /// the treasure screen; with them the fight and the treasure screen. Then the game mode from $0022 and global byte
    /// 0x18 &amp;= 1.
    /// </summary>
    private void PodCombat()
    {
        string screen;
        Memory.PodView.OutdoorPictureUp = false; // PoD tpov_0040:11fd: DS:880F := 0, DS:D91E := 1
        Memory.PodView.FrameCopy = true;
        if (!PodMonstersPresent)
        {
            if (G(0x30) == 1)
            {
                SetG(0x30, 0);
                screen = "vault";
            }
            else if (G(0x13) == 1)
            {
                screen = "temple";
                SetG(0x13, 0);
            }
            else
                screen = "treasure";
        }
        else
        {
            Memory.PodView.LoadedPicture = null; // PoD tpov_0040:11fd: tpov_0111:096e before the fight
            if (DqkHandlers)
                DqkBuildQueue();
            PodCombatFighters(); // PoD tpov_0040:1278 → tpov_0055:1740 (EclVm.PodFightSetUp.cs)
            screen = "fight";
        }
        HostCall("Combat", [screen], null, () => Host.PodCombat(screen));
        Memory.PodLineDrawn(); // the end redraw tpov_00ec:2ed1 draws the line (DOSBox-X s190: "8,8 S 00:02" after block 75's fight)
        if (screen == "fight" && Memory.Party is { } party)
        {
            // The host's step after the fight (PoD tpov_004f:1308, PodHostScreens.AfterCombat) takes the monsters off the
            // list; a host without it leaves them to this.
            var cur = party.Current;
            party.Members.RemoveAll(m => PodMonsters.Contains(m));
            PodMonsters.Clear();
            party.SetCurrent(cur);
            if (party.Current is null && party.Members.Count > 0)
                party.CurrentIndex = 0;
        }
        if (Profile.AreaLoop.CombatEndGameModes is { } modes) // Dark Queen 0x3253B: the first only while $0024 = 1 too
            Memory.GameMode = G(0x21) == 0 && (!DqkHandlers || G(0x23) == 1) ? modes.ViewFlagClear : modes.ViewFlagSet;
        SetG(0x18, (byte)(G(0x18) & 1));
        Memory.PodView.PictureDropped(); // PoD tpov_0040:11fd's end: DS:C56E (2) := 0, DS:C584 := 0
    }

    /// <summary>
    /// TREASURE <c>tpov_0040:13e0</c>: the three money dwords += v1..v3; then n item ids (255 a random item, else the
    /// template; a template starting 0xFF is skipped) as 63-byte items on the front of the treasure list.
    /// </summary>
    private void PodTreasure()
    {
        uint a = 0, b = 0, c = 0;
        int n = PodLoadVariadic(4, () => { a = (ushort)PodValue(1); b = (ushort)PodValue(2); c = (ushort)PodValue(3); });
        PodTreasureMoney[0] += a;
        PodTreasureMoney[1] += b;
        PodTreasureMoney[2] += c;
        for (int k = 1; k <= n; k++)
            PodPoolItem(PodByte(k), clearReadyBits: false);
    }

    private void PodPoolItem(byte id, bool clearReadyBits)
    {
        byte[]? t = null;
        HostCall("ItemTemplate", [Num(id)], () => t is null ? "none" : Convert.ToHexString(t), () => t = Host.PodItemTemplate(id));
        if (t is null || t.Length < 17)
        {
            Diag($"item id {id}: no template from the host; no item");
            return;
        }
        if (id != 255 && t[0] == 0xFF)
            return;
        var item = new byte[EclCharacter.ItemRecordSize];
        // Bytes 0x00–0x28 (the name) are the handler's uninitialised stack in the program (machine artifact, s193): left 0 here.
        t.AsSpan(0, 17).CopyTo(item.AsSpan(PodRecord.ItemType));
        if (clearReadyBits)
            item[0x35] &= 0xF8;
        PodTreasureItems.Insert(0, item);
    }

    /// <summary>
    /// ROB <c>tpov_0040:1556</c>: for the current character (v1 = 0) or every member, the money (<see cref="PodRob.Money"/>,
    /// PoD <c>tpov_0055:1314</c>) and the items (<see cref="PodRob.Items"/>, PoD <c>tpov_0055:1399</c>, the chance from operand 3
    /// for each member).
    /// </summary>
    private void PodRob()
    {
        byte who = PodByte(1), pct = PodByte(2), chance = PodByte(3);
        if (Memory.Party is not { } party)
        {
            Diag("ROB with no party attached");
            return;
        }
        var members = who == 0 ? (party.Current is { } c ? [c] : new List<EclCharacter>()) : party.Members.ToList();
        foreach (var m in members)
        {
            Ecl.PodRob.Money(m, pct);
            Ecl.PodRob.Items(m, chance, () => PartyRules.Random(100) + 1, PodUnreadyOrClear); // d100 via the dice routine tpov_00e2:1374 (Random(100) + 1; the sequence itself is machine, s193)
        }
    }

    /// <summary>
    /// The unready <c>tpov_00aa:1845</c> that ROB runs on a readied item it takes (not ported here), on the member robbed (the host's item rules
    /// attach it: hands, readied slots, the item handler <c>tpov_00aa:1675</c>). Unattached: the readied byte +0x34 is cleared.
    /// </summary>
    public Action<EclCharacter, byte[]>? PodUnready { get; set; }

    private void PodUnreadyOrClear(EclCharacter m, byte[] item)
    {
        if (PodUnready is { } u)
            u(m, item);
        else
            item[0x34] = 0;
    }

    /// <summary>CALL <c>tpov_0040:1e4a</c>: ids 1 (view refresh), 2 (one square forward), 3 (picture animation step).</summary>
    private void PodCall(ushort id)
    {
        switch (id)
        {
            case 1:
                PodViewRefresh();
                return;
            case 2:
            {
                // tpov_0055:1285: facing 0 y − 1, 2 x + 1, 4 y + 1, 6 x − 1, wrapping inside 0..15 (signed compares).
                var p = Memory.Position;
                Memory.PodLineHold(); // tpov_0055:1285 does not draw the line
                sbyte x = (sbyte)p.X, y = (sbyte)p.Y;
                // Dark Queen 0x41446 wraps at the map's own size.
                int right = DqkHandlers ? Memory.DqkMapSize.Width - 1 : 15, bottom = DqkHandlers ? Memory.DqkMapSize.Height - 1 : 15;
                switch (p.Facing)
                {
                    case 0: y = (sbyte)(y < 1 ? bottom : y - 1); break;
                    case 2: x = (sbyte)(x >= right ? 0 : x + 1); break;
                    case 4: y = (sbyte)(y >= bottom ? 0 : y + 1); break;
                    case 6: x = (sbyte)(x < 1 ? right : x - 1); break;
                }
                p.X = (byte)x;
                p.Y = (byte)y;
                Memory.PodMoved = 1;
                HostCall("Call", [JsonlTraceWriter.Hex(id)], null, () => Host.Call(id)); // event byte and wall ahead again
                return;
            }
            case 3:
                GoldBox.Core.Explore.PodViewRedraw.AnimationStep(Memory.PodView); // PoD tpov_0040:1e4a CALL 3's frame counter
                HostCall("Call", [JsonlTraceWriter.Hex(id)], null, () => Host.Call(id));
                return;
            default:
                return; // any other id does nothing
        }
    }

    /// <summary>CALL 1 <c>tpov_0055:16b9</c>: event byte read again; a redraw when a pending flag is set; the flags cleared.</summary>
    private void PodViewRefresh()
    {
        Memory.PodView.LastRefresh = GoldBox.Core.Explore.PodViewRedraw.Refresh(Memory, PodPartyGone, Memory.PodView); // PoD tpov_0055:16b9's flags
        if (Memory.PodView.LastRefresh is not null)
            Memory.PodLineDrawn(); // tpov_0055:1707: the line after the redraw
        HostCall("Call", ["0001"], null, () => Host.Call(1));
    }

    /// <summary>DAMAGE <c>tpov_0040:17bb</c> (pod-ecl.md section 3.1).</summary>
    private void PodDamage()
    {
        byte f = PodByte(1), n = PodByte(2), s = PodByte(3);
        int add = PodHpWhole(4);
        byte g = PodByte(5);
        if (Memory.Party is not { } party || party.Members.Count == 0)
        {
            Diag("DAMAGE with no party attached");
            return;
        }
        int Roll()
        {
            // tpov_00e2:1374 pushed (n, s): n dice of s sides, each System Random(s) + 1 (read s215: root:97e7 per die)
            int sum = 0;
            for (int k = 0; k < n; k++)
                sum += s == 0 ? 0 : PartyRules.Random(s) + 1;
            return sum + add;
        }
        var saved = party.Current;
        int dmg = Roll();
        void Apply(EclCharacter m, int d)
        {
            if (m[CreatureField.InPlay] == 0)
                return;
            HostCall("ApplyDamage", [m.Name, Num(d)], null, () => Host.PodApplyDamage(m, d));
        }
        void Saved(EclCharacter m, int bonus, int type, bool half)
        {
            bool made = false;
            HostCall("SavingThrow", [m.Name, Num(bonus), Num(type)], () => made ? "made" : "failed",
                () => made = Host.PodSavingThrow(m, bonus, type));
            if (!made)
                Apply(m, dmg);
            else if (half)
                Apply(m, dmg / 2);
        }
        if ((f & 0x80) != 0)
        {
            int type = f & 0x0F, bonus = g & 7;
            bool half = (f & 0x10) != 0;
            if ((f & 0x40) != 0)
            {
                foreach (var m in party.Members.ToList())
                {
                    if ((f & 0x20) != 0)
                        Apply(m, dmg);
                    else
                        Saved(m, bonus, type, half);
                }
            }
            else if ((g & 0x80) != 0)
            {
                if (party.Current is { } c)
                {
                    if (bonus == 0)
                        Apply(c, dmg);
                    else
                        Saved(c, bonus - 1, type, half);
                }
            }
            else
            {
                int size = Math.Max(1, (int)G(0x1F));
                int k = PartyRules.Random(size); // a roll 1..party size (the runtime's Random; the sequence itself is machine, s193)
                if (k < party.Members.Count)
                    Saved(party.Members[k], bonus, type, half);
            }
        }
        else
        {
            for (int a = 0; a < f; a++)
            {
                int k = PartyRules.Random(Math.Max(1, (int)G(0x1F)));
                if (k >= party.Members.Count)
                    continue;
                var m = party.Members[k];
                bool hit = true;
                HostCall("AttackHits", [m.Name, Num(g)], () => hit ? "hit" : "miss", () => hit = Host.PodAttackHits(m, g));
                if (hit)
                    Apply(m, dmg);
                dmg = Roll();
            }
        }
        bool gone = !party.Members.Any(m => m[CreatureField.InPlay] != 0);
        if (gone)
        {
            PodPartyGone = true; // DS:8814: "The entire party is killed!" and the run loop stops
            ExternalStop = true;
        }
        HostCall("DamageEnd", [gone ? "killed" : "alive"], null, () => Host.DamageEnd(gone));
        party.SetCurrent(saved);
    }

    /// <summary>PoD's recalculations for ADDNPC's join and stat pass (<see cref="Game.PodNpcLoader.AddNpc"/>); null (no
    /// tables): the NPC joins without them.</summary>
    public Func<Game.PodRecalc?>? PodRecalcSource { get; set; }

    /// <summary>ADDNPC <c>tpov_0040:1c1b</c> (PoD; <see cref="Game.PodNpcLoader.AddNpc"/>): with fewer than 8 members NPC
    /// v1 is loaded by the host (<c>tpov_006e:1aa3</c>), joins (<c>tpov_006e:1ea6</c>) and becomes current, 0x147 |= 0x80,
    /// 0x171 := v1; then 0x147 := (v2 &gt;&gt; 1) | 0x80 and the stat recalculation <c>tpov_00ec:0ebf</c>.</summary>
    private void PodAddNpc()
    {
        byte id = PodByte(1), morale = PodByte(2);
        if (DqkHandlers)
        {
            DqkAddNpc(id, morale);
            return;
        }
        var party = Memory.Party ??= new EclParty();
        bool loaded = false;
        var npc = Game.PodNpcLoader.AddNpc(party, Memory.PodGlobals, id, morale, k =>
        {
            EclCharacter? n = null;
            HostCall("CreateNpc", [Num(k)], () => n?.Name ?? "none", () => n = Host.CreateNpc(k));
            loaded = true;
            return n;
        }, PodRecalcSource?.Invoke());
        if (npc is null && loaded)
            HostCall("AddNpc", [Num(id), Num(morale)], null, () => Host.AddNpc(id, morale));
    }

    /// <summary>
    /// FIND BY NAME <c>tpov_0040:1c84</c>: the list index of the NPC record (0x147 &gt; 0x7F) named string slot 1, with bit
    /// 0x80 when it is out of play (0x1EE = 0); 255 if none; written with operand 1's type.
    /// </summary>
    private void PodFindName()
    {
        string text = _strings[1].Length > 40 ? _strings[1][..40] : _strings[1];
        var dst = RawWord(2);
        int r = 255;
        if (Memory.Party is { } party)
            for (int i = 0; i < party.Members.Count; i++)
            {
                var m = party.Members[i];
                string name = DqkHandlers ? m.Name : new(m.Record.AsSpan(1, Math.Min((int)m.PoolsRecord[0], 40)).ToArray().Select(b => (char)b).ToArray());
                if (name == text && m[CreatureField.Npc] > 0x7F)
                {
                    r = m[CreatureField.InPlay] == 0 ? i | 0x80 : i;
                    break;
                }
            }
        PodWrite(dst, r, _slotType[1]);
    }

    /// <summary>PROGRAM <c>tpov_0040:1f1f</c>: 0 the start menu, 1 save to slot Z and quit (Dark Queen: the ending film), 2 quit, 9 camp (EXIT while $0024 = 1).</summary>
    private int _podCampDepth;

    private EclRunResult? PodProgram()
    {
        RestoreSelected(); // DS:7DE8: the saved character back before the operand is loaded
        var v = (ushort)(PodValue(1) & 0xFF);
        if (v == 9)
        {
            // The camp runs vectors 2 and 3 nested; a PROGRAM 9 inside them would recurse in the program too.
            if (_podCampDepth > 0)
                throw new EclVmFault("PROGRAM 9 inside the camp's own vector: the program recurses");
            _podCampDepth++;
            try
            {
                HostCall("Program", [Num(v)], null, ProgramCamp);
            }
            finally
            {
                _podCampDepth--;
            }
        }
        else
            HostCall("Program", [Num(v)], null, () => Host.Program(v));
        // Dark Queen's 1 is the ending film (0x3878B) and the script goes on; 2 quits (0x12D5D) as Pools' does.
        if (v == 2 || (v == 1 && !DqkHandlers))
        {
            GameEnded = true; // root:6700: Halt
            return null;
        }
        if (Profile.ProgramIdsThatExit.Contains(v)
            && (Profile.ProgramExitGuardCell is not { } guard || Memory.Read(guard) == Profile.ProgramExitGuardValue))
            PodExit();
        return null;
    }

    /// <summary>
    /// SPELL <c>tpov_0040:1d47</c>: the first member in play with spell v1 in its memorised slots 0x1E + k (k = 0..0x8C):
    /// k (255 if none) to raw 2 with operand 2's type, the member index to raw 3 with operand 3's type.
    /// </summary>
    private void PodSpell()
    {
        byte spell = PodByte(1);
        ushort d2 = RawWord(2), d3 = RawWord(3);
        int slot = 255, index = 0;
        if (Memory.Party is { } party)
            for (int i = 0; i < party.Members.Count; i++)
            {
                index = i;
                var m = party.Members[i];
                if (m[CreatureField.InPlay] == 0)
                    continue;
                int k = Array.IndexOf(m.Record, spell, m.OffsetOf(CreatureField.SpellsMemorised),
                    DqkHandlers ? 137 : 0x8D); // Dark Queen 0x432A0: slots 0..0x88
                if (k >= 0)
                {
                    slot = k - m.OffsetOf(CreatureField.SpellsMemorised);
                    break;
                }
            }
        PodWrite(d2, slot, _slotType[2]);
        PodWrite(d3, index, _slotType[3]);
    }

    /// <summary>0x3C <c>tpov_0040:251f</c>: the treasure pool reset, shop stock set s (0 or &gt; 11 → 1), the shop, the reset again.</summary>
    private void PodShop()
    {
        PodClearMonsters();
        byte s = PodByte(1);
        if (s == 0 || s > (DqkHandlers ? 9 : 11)) // Dark Queen 0x4363E: nine sets
            s = 1;
        // The stock: ids DS:[0017 + j] for j = DS:[0001 + s] .. DS:[000C + s] (the program's tables, read through the
        // host); each as TREASURE builds it, byte 0x35 &= 0xF8, on the front of the treasure list.
        IReadOnlyList<byte> ids = [];
        HostCall("ShopStock", [Num(s)], () => string.Join(" ", ids), () => ids = Host.PodShopStock(s));
        foreach (var id in ids)
            PodPoolItem(id, clearReadyBits: true);
        HostCall("Shop", [Num(s)], null, () => Host.Shop(s));
        PodClearMonsters();
    }

    /// <summary>DUMP <c>tpov_0040:1fe6</c>: DS:880A + 1 (not modelled), the current character removed (<c>tpov_0075:3770</c>
    /// (keepCount 0, freeIcon 1) = <see cref="Game.PodPartyList.Remove"/>: at the head the next member becomes current,
    /// inside the predecessor; global byte 0x1F ($0020) counts down; the icon slot freed), DS:7DE9 := DS:9CEE, then the
    /// party list redrawn (<c>tpov_00ec:07c0</c>, the host's).</summary>
    private void PodDump()
    {
        if (Memory.Party is not { } party)
        {
            Diag("DUMP with no party attached: nothing removed");
            return;
        }
        var removed = Game.PodPartyList.Remove(party, Memory.PodGlobals, keepCount: false, freeIcon: true);
        if (removed is not null)
            _step?.HostCalls.Add(new EclTraceHostCall("RemoveFromParty", [removed.Name], null));
        party.Selected = party.Current; // DS:7DE9 := DS:9CEE
    }

    /// <summary>DESTROY ITEMS <c>tpov_0040:2066</c>: items with byte 0x2E = v &amp; 0x7F (and, with bit 0x80, the plus 0x32 ≠ 0):
    /// current := that member, unready when readied (+0x34 ≠ 0, <c>tpov_00aa:1845</c>), removed (<c>tpov_00ec:18ef</c>);
    /// after each member the recount <c>tpov_00ec:0ebf</c> (<see cref="PodRecalcSource"/>; none attached: skipped). The current
    /// character is restored.</summary>
    private void PodDestroyItems()
    {
        byte v = PodByte(1);
        if (Memory.Party is not { } party)
            return;
        var saved = party.Current;
        var recalc = PodRecalcSource?.Invoke();
        foreach (var m in party.Members.ToList())
        {
            foreach (var it in Game.DqkBundles.Listed(m))
            {
                if (it.Length <= PodRecord.ItemMagic || it[PodRecord.ItemType] != (v & 0x7F) || ((v & 0x80) != 0 && it[PodRecord.ItemMagic] == 0))
                    continue;
                party.SetCurrent(m);
                if (it.Length > 0x34 && it[0x34] != 0)
                    PodUnreadyOrClear(m, it);
                Game.DqkBundles.Remove(m, it);
            }
            recalc?.Stat(m, (sbyte)Memory.PodGlobals[0x1B]);
        }
        party.SetCurrent(saved);
    }

    /// <summary>
    /// ADD EXP <c>tpov_0040:21bf</c>: amount = v2 × 100; who ≠ 0: every member in play, else the current character; each
    /// gets amount / (its non-zero levels 0x151–0x157) in the dword 0x172, and record 0x1EC from the can-train test.
    /// </summary>
    private void PodAddExp()
    {
        uint amount = (uint)PodValue(2) * 100;
        byte who = PodByte(1);
        if (Memory.Party is not { } party)
            return;
        var members = who != 0 ? party.Members.Where(m => m[CreatureField.InPlay] != 0).ToList()
            : party.Current is { } c && c[CreatureField.InPlay] != 0 ? [c] : new List<EclCharacter>();
        HostCall("ExperienceMessage", [who != 0 ? "(party)" : party.Current?.Name ?? "(none)"], null,
            () => Host.ExperienceMessage(who != 0 ? null : party.Current?.Name));
        foreach (var m in members)
        {
            int classes = 0;
            for (int k = 0; k < 7; k++)
                if (m[CreatureField.Levels + k] != 0)
                    classes++;
            if (classes == 0)
            {
                Diag($"(b) ADD EXP: {m.Name} has no level: the program divides by 0 (no real member has no level); skipped");
                continue;
            }
            m.SetDWord(CreatureField.Experience, m.DWord(CreatureField.Experience) + amount / (uint)classes);
            byte train = 0;
            HostCall("CanTrain", [m.Name], () => Num(train), () => train = Host.PodCanTrain(m));
            m[DqkHandlers ? DqkRecord.CanTrain : PodRecord.CanTrain] = train;
        }
    }
}

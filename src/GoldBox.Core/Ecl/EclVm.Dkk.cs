using System.Globalization;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;

namespace GoldBox.Core.Ecl;

/// <summary>
/// Death Knights of Krynn's opcode handlers (docs/re/dkk-ecl.md section 3; dispatcher <c>tpov_002f:2a54</c>): Champions' program
/// with Pools of Darkness' typed operands (<see cref="PodValue"/>, <see cref="PodWrite"/>). Monsters, encounters, combat and
/// treasure go to the host through Champions' requests (<see cref="EncounterHost"/>), the new opcodes through Pools' ones.
/// </summary>
public sealed partial class EclVm
{
    private bool DkkHandlers => Profile.Handlers == EclHandlerSet.Dkk;

    /// <summary>Champions' handler set or Death Knights', where the program's routine is the same.</summary>
    private bool CokFamily => CokHandlers || DkkHandlers;

    /// <summary>SOUND 1-6: the sound effect numbers DS:0002-0007 (the argument of the player root:5dc0).</summary>
    public static IReadOnlyList<byte> DkkSoundEffects { get; } = [0x0C, 0x09, 0x04, 0x07, 0x0A, 0x0B];

    /// <summary>
    /// DS:8C5B: the start menu, opened by PROGRAM 0, emptied the party and reset the game (<c>tpov_0061:010b</c>). Set by
    /// the host after its own reset; the run loop then dispatches nothing and the area loop starts again from its entry
    /// (<see cref="RunAreaEntry"/>, a new game while $4BF2 is 0).
    /// </summary>
    public bool RestartArea { get; set; }

    /// <summary>The can-train test <c>tpov_00cf:38c7</c> (member to flag byte), attached by the game; ADDEP stores it at 0xC6.</summary>
    public Func<EclCharacter, byte>? DkkCanTrain { get; set; }

    private DkkEclRules? _dkkRules;

    /// <summary>The party opcodes' rules (<see cref="DkkEclRules"/>).</summary>
    public DkkEclRules DkkRules
    {
        get
        {
            if (_dkkRules is null)
            {
                _dkkRules = new DkkEclRules(PartyRules)
                {
                    Trigger = (m, cls, roll) => CokRollTrigger?.Invoke(m, cls, roll) ?? roll,
                    Unready = (m, item) => CokRules.Unready?.Invoke(m, item),
                };
                _dkkRules.Diagnostic += Diag;
            }
            return _dkkRules;
        }
    }

    private EclRunResult? ExecuteDkk(byte op, EclOpcodeInfo info)
    {
        switch (op)
        {
            case EclOpcodes.Exit:
                DoExit();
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
                if (_gosub.Count > 0)
                    Pc = _gosub.Pop();
                else
                    DoExit();
                return null;
            case EclOpcodes.Compare:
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
            case EclOpcodes.CmpAnd:
                PodCmpAnd();
                return null;
            case EclOpcodes.Add or EclOpcodes.Sub or EclOpcodes.Div or EclOpcodes.Mul:
            {
                int v1 = PodValue(1), v2 = PodValue(2), r;
                var dst = RawWord(3);
                if (op == EclOpcodes.Div)
                {
                    if (v2 == 0)
                        throw new EclVmFault("DIV by zero: the original ends with run-time error 200 (Turbo Pascal's INT 0 handler)");
                    r = v1 / v2;
                    if (Profile.AreaLoop.DivRemainderCell is { } rest)
                        Memory.WriteByteAt(rest, (byte)(v1 % v2)); // straight into the area, no view case
                }
                else
                    r = op == EclOpcodes.Add ? v1 + v2 : op == EclOpcodes.Sub ? v2 - v1 : v1 * v2;
                PodWrite(dst, (ushort)r, _slotType[3]);
                return null;
            }
            case EclOpcodes.And or EclOpcodes.Or:
            {
                byte v1 = PodByte(1), v2 = PodByte(2);
                byte r = (byte)(op == EclOpcodes.And ? v1 & v2 : v1 | v2);
                SetFlags(0.CompareTo(r));
                PodWrite(RawWord(3), r, _slotType[3]);
                return null;
            }
            case EclOpcodes.Random:
            {
                byte n = PodByte(1);
                if (n != 0xFF)
                    n++;
                ushort r = 0;
                HostCall("Random", [Num(n)], () => Num(r), () => r = Host.Random(n));
                PodWrite(RawWord(2), (byte)r, _slotType[2]);
                return null;
            }
            case EclOpcodes.Save:
                if (_slotType[1] >= 0x80)
                    Memory.WriteText(RawWord(2), _strings[1]);
                else
                    PodWrite(RawWord(2), PodValue(1), _slotType[2]);
                return null;
            case EclOpcodes.GetTable:
            {
                int index = PodValue(2) & 0xFF;
                var a = (ushort)(RawWord(1) + index);
                var v = Memory.ReadTyped(a, _slotType[3]);
                _step?.Reads.Add(new EclTraceRead(a, v));
                PodWrite(RawWord(3), v, _slotType[3]);
                return null;
            }
            case EclOpcodes.SaveTable:
            {
                int v = PodValue(1);
                int index = PodValue(3);
                PodWrite((ushort)(RawWord(2) + index), v, _slotType[1]);
                return null;
            }
            case EclOpcodes.OnGoto or EclOpcodes.OnGosub:
            {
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

            // ---- Text, menus, input ---------------------------------------------------------------------------------
            case EclOpcodes.Print or EclOpcodes.PrintClr:
            {
                if (_slotType[1] < 0x80)
                    _strings[1] = ((ushort)PodValue(1)).ToString(CultureInfo.InvariantCulture);
                string text = _strings[1];
                bool clear = op == EclOpcodes.PrintClr;
                Memory.TypesText = true;
                Memory.TextWindowCleared = false;
                HostCall(clear ? "PrintClear" : "Print", [text], null, () => Host.Print(text, clear));
                Memory.TypesText = false;
                return null;
            }
            case EclOpcodes.PrintRet:
                HostCall("PrintReturn", [], null, Host.PrintReturn);
                return null;
            case EclOpcodes.ClearBox:
                Memory.BigPictureCovers = false; // DS:8C53
                HostCall("ClearBox", [], null, Host.ClearBox);
                Memory.EntryLayoutDue = false; // DS:DB7A
                return null;
            case EclOpcodes.Delay:
                HostCall("Delay", [], null, Host.Delay); // 600 ms, no game-speed factor (section 3)
                return null;
            case EclOpcodes.PartyStr: // 1D WAITKEY tpov_002f:2850
                HostCall("WaitKey", [], null, Host.WaitKey);
                return null;
            case EclOpcodes.Undefined1F: // 1F JOURNAL tpov_002f:279f
            {
                byte n = PodByte(1);
                HostCall("Journal", [Num(n)], null, () => Host.Journal(n));
                HostCall("WaitKey", [], null, Host.WaitKey);
                return null;
            }
            case EclOpcodes.PSurprise: // 22 YESNO
            {
                Array.Clear(Flags);
                bool yes = false;
                HostCall("YesNo", [], () => yes ? "yes" : "no", () => yes = Host.YesNo());
                Flags[yes ? FlagEq : FlagNe] = true;
                return null;
            }
            case EclOpcodes.Surprise: // 23 CLEARTEXT: the window, CALL $2DCB, EXIT
                HostCall("ClearTextWindow", [], null, Host.ClearTextWindow);
                HostCall("Call", [JsonlTraceWriter.Hex(EncounterHost.CallRedrawSotsb)], null, () => Host.Call(EncounterHost.CallRedrawSotsb));
                DoExit();
                return null;
            case EclOpcodes.VMenu:
            {
                ushort dst = 0, r = 0;
                byte type = 0;
                string prompt = "";
                int count = PodLoadVariadic(3, () => { dst = RawWord(1); type = _slotType[1]; prompt = _strings[1]; });
                var choices = Enumerable.Range(1, count).Select(Text).ToList();
                Memory.TextWindowCleared = false;
                HostCall("VerticalMenu", [prompt, .. choices], () => Num(r), () => r = Host.VerticalMenu(prompt, choices));
                PodWrite(dst, r, type);
                return null;
            }
            case EclOpcodes.HMenu or EclOpcodes.SpriteOff: // 31 HMENUWIN prints the program's question first (tpov_002f:11fd)
            {
                ushort dst = 0, r = 0;
                byte type = 0;
                int count = PodLoadVariadic(2, () => { dst = RawWord(1); type = _slotType[1]; });
                var choices = Enumerable.Range(1, count).Select(Text).ToList();
                if (op == EclOpcodes.SpriteOff)
                    HostCall("MenuQuestion", [], null, Host.MenuQuestion);
                HostCall("HorizontalMenu", [.. choices], () => Num(r), () => r = Host.HorizontalMenu(choices));
                PodWrite(dst, r, type);
                return null;
            }
            case EclOpcodes.InputNum:
            {
                int r = 0;
                HostCall("InputNumber", [], () => Num(r), () => r = Host.InputNumber());
                PodWrite(RawWord(2), (ushort)r, _slotType[2]);
                return null;
            }
            case EclOpcodes.InputStr:
            {
                string r = "";
                HostCall("InputString", [], () => r, () => r = Host.InputString());
                Memory.WriteText(RawWord(2), NormaliseInput(r)); // 40 characters, " " for an empty line
                return null;
            }
            case EclOpcodes.Parley: // 2C SOUND tpov_002f:28c9..: 0x80 and up music, 1-6 an effect
            {
                byte v = PodByte(1);
                if (v >= 0x80)
                    HostCall("Music", [Num(v & 0x7F)], null, () => Host.Sound(true, (byte)(v & 0x7F)));
                else if (v is >= 1 and <= 6)
                    HostCall("Sound", [Num(v)], null, () => Host.Sound(false, DkkSoundEffects[v - 1]));
                return null;
            }

            // ---- World ------------------------------------------------------------------------------------------------
            case EclOpcodes.Picture:
            {
                byte v = PodByte(1);
                HostCall("Picture", [Num(v)], null, () => Host.Picture(v));
                return null;
            }
            case EclOpcodes.LoadFiles:
                Memory.FilesLoadedSinceSwitch = true; // DS:84B7
                Memory.FilesLoadedInLoop = true;      // DS:84B9
                DkkLoadFiles();
                LoadPairEndCotab();
                return null;
            case EclOpcodes.LoadPieces:
                Memory.FilesLoadedSinceSwitch = true;
                Memory.PiecesLoadedInLoop = true;     // DS:84B8
                DkkLoadPieces();
                LoadPairEndCotab();
                return null;
            case EclOpcodes.NewEcl:
            {
                Memory.WriteByteAt(Profile.Cells.OldScriptId, (byte)CurrentScript);
                int script = PodByte(1);
                HostCall("ScriptChanging", [Num(script)], null, () => Host.ScriptChanging((ushort)script));
                _pendingNotLoaded = Scripts is null;
                if (Scripts is null)
                    Diag($"no script source: script {script} not loaded until FollowScriptChanges");
                else
                    LoadScript(script);
                PendingScript = script;
                StopFlag = true;
                ScriptChanged = true;
                _newEclThisRun = true;
                return null;
            }
            case EclOpcodes.Clock:
            {
                byte amount = PodByte(1), unit = PodByte(2);
                HostCall("AdvanceClock", [Num(amount), Num(unit)], null, () => Host.AdvanceClock(amount, unit));
                return null;
            }
            case EclOpcodes.Call:
            {
                var routine = RawWord(1);
                HostCall("Call", [JsonlTraceWriter.Hex(routine)], null, () => Host.Call(routine));
                return null;
            }
            case EclOpcodes.Program:
                DkkProgram();
                return null;
            case EclOpcodes.EncMenu: // 29 does nothing
                return null;

            // ---- Party ------------------------------------------------------------------------------------------------
            case EclOpcodes.LoadChar:
            {
                byte v = PodByte(1);
                if (Memory.Party is null)
                    HostCall("LoadCharacter", [Num(v)], null, () => Host.LoadCharacter(v));
                else
                    PartyRules.LoadCharacter(v); // bit 0x80's removal never runs: nothing sets DS:DB60
                return null;
            }
            case EclOpcodes.Who:
            {
                var prompt = Text(1);
                int? pick = null;
                HostCall("PickCharacter", [prompt], () => pick?.ToString(CultureInfo.InvariantCulture) ?? "none",
                    () => pick = Host.PickCharacter(prompt));
                if (pick is { } k && Memory.Party is { } party && k >= 0 && k < party.Members.Count)
                    party.CurrentIndex = k;
                return null;
            }
            case EclOpcodes.ChkParty:
                DkkCheckParty();
                return null;
            case EclOpcodes.FindItem:
            {
                byte item = PodByte(1);
                bool found = Memory.Party?.Members.Any(m => m.Items.Any(it => it.Length > 0x2E && it[0x2E] == item)) == true;
                Array.Clear(Flags);
                Flags[found ? FlagEq : FlagNe] = true;
                return null;
            }
            case EclOpcodes.FindSpecial:
            {
                byte effect = PodByte(1);
                if (Memory.Party?.Current is null)
                    Diag("(b) FINDSPECIAL with no current character: the program reads through a nil pointer; not found");
                Array.Clear(Flags);
                Flags[Memory.Party?.Current?.HasEffect(effect) == true ? FlagEq : FlagNe] = true;
                return null;
            }
            case EclOpcodes.Spell:
            {
                byte spell = PodByte(1);
                if (!DkkParty("SPELL"))
                    return null;
                var (index, member) = DkkRules.Spell(spell);
                PodWrite(RawWord(2), index, _slotType[2]);
                PodWrite(RawWord(3), member, _slotType[3]);
                return null;
            }
            case EclOpcodes.AddNpc:
                if (DkkParty("ADDNPC"))
                    DoAddNpcCotab(Memory.Party!, PodByte(1)); // tpov_005a:1d02: Champions' steps
                return null;
            case EclOpcodes.Dump:
                DoDump(); // tpov_002f:2487
                return null;
            case EclOpcodes.Rob:
            {
                byte who = PodByte(1), percent = PodByte(2), chance = PodByte(3);
                if (DkkParty("ROB"))
                    DkkRules.Rob(who, percent, chance);
                return null;
            }
            case EclOpcodes.DestroyItems:
            {
                byte type = PodByte(1);
                if (DkkParty("DESTROYITEMS"))
                    CokRules.DestroyItems(type);
                return null;
            }
            case EclOpcodes.AddEp:
                DkkAddEp();
                return null;
            case EclOpcodes.Damage:
            {
                byte f = PodByte(1), n = PodByte(2), s = PodByte(3);
                int add = PodHpWhole(4);
                byte t = PodByte(5);
                if (!DkkParty("DAMAGE"))
                    return null;
                LeaveArea = DkkRules.Damage(f, n, s, add, t); // DS:8C5A
                bool killed = LeaveArea;
                HostCall("DamageEnd", [killed ? "killed" : "alive"], null, () => Host.DamageEnd(killed));
                return null;
            }

            // ---- Encounters (EncounterHost) -------------------------------------------------------------------------
            case EclOpcodes.LoadMon:
            {
                byte id = PodByte(1), count = PodByte(2), picture = PodByte(3);
                HostCall("LoadMonster", [Num(id), Num(count), Num(picture)], null, () => Host.LoadMonster(id, count, picture));
                return null;
            }
            case EclOpcodes.SetupMon:
            {
                byte sprite = PodByte(1), distance = PodByte(2), picture = PodByte(3), sides = PodByte(4);
                PodSetup = (sprite, picture, sides); // DS:C4CC: the sides the monsters come from, read by the fight's set-up
                HostCall("SetupMonster", [Num(sprite), Num(distance), Num(picture), Num(sides)], null,
                    () => Host.SetupMonster(sprite, distance, picture));
                return null;
            }
            case EclOpcodes.Approach:
                HostCall("Approach", [], null, Host.Approach);
                return null;
            case EclOpcodes.ClrMon:
                HostCall("ClearMonsters", [], null, Host.ClearMonsters);
                return null;
            case EclOpcodes.Combat:
                HostCall("Combat", [], null, Host.Combat);
                return null;
            case EclOpcodes.Treasure:
            {
                ushort steel = 0, gems = 0, jewelry = 0;
                int n = PodLoadVariadic(4, () =>
                {
                    steel = (ushort)PodValue(1);
                    gems = (ushort)PodValue(2);
                    jewelry = (ushort)PodValue(3);
                });
                ushort[] v = [steel, gems, jewelry, .. Enumerable.Range(1, n).Select(k => (ushort)PodByte(k))];
                HostCall("Treasure", v.Select(Num).ToArray(), null, () => Host.Treasure(v));
                return null;
            }
            case EclOpcodes.Protect: // 3C SHOP tpov_002f:28d2
            {
                byte set = PodByte(1);
                if (set is 0 or > 8)
                    set = 1;
                HostCall("Shop", [Num(set)], null, () => Host.Shop(set));
                return null;
            }
        }
        throw new InvalidOperationException($"Death Knights opcode {op:X2} has a table row but no case");
    }

    private bool DkkParty(string opcode)
    {
        if (Memory.Party is not null)
            return true;
        Diag($"{opcode} with no party attached: nothing done");
        return false;
    }

    /// <summary>LOADFILES, the first half of <c>tpov_002f:0daa</c>: the map alone (section "Wall slots").</summary>
    private void DkkLoadFiles()
    {
        byte map = PodByte(1);
        if (map is 255 or 127 || Memory.ReadByteAt(Profile.Cells.ViewFlag) == 0)
            return;
        Memory.WriteByteAt(Profile.Cells.MapId, map);
        HostCall("LoadMap", [Num(map)], null, () => Host.LoadMap(map));
        Memory.WriteByteAt(Profile.Cells.MapLoadedClear, 0);
    }

    /// <summary>LOADPIECES: the wall slots 0-3 (section "Wall slots"); the scripts only load a set into slot 0.</summary>
    private void DkkLoadPieces()
    {
        byte v1 = PodByte(1), v2 = PodByte(2), v3 = PodByte(3);
        static int? Set(byte v) => v == 255 ? null : v;
        var flags = Profile.Cells.WallFlags;
        if (v1 == 127)
            WallSet(1, 0);
        else if (Memory.ReadByteAt(flags[0]) == 0 || Memory.ReadByteAt(flags[1]) == 0)
        {
            WallSet(1, Set(v1));
            WallSet(2, Set(v2));
            WallSet(3, Set(v3));
        }
        else
        {
            WallSet(0, Set(v1));
            WallSet(3, v3 == 127 ? null : Set(v3));
        }
    }

    /// <summary>PROGRAM <c>tpov_002f:23dd</c>: 0 the start menu, 9 the camp (EXIT after it only while $4CF7 = 1), any other id nothing.</summary>
    private void DkkProgram()
    {
        RestoreSelected();
        byte v = PodByte(1);
        if (v == 0)
            HostCall("Program", [Num(v)], null, () => Host.Program(v));
        else if (v == 9)
        {
            HostCall("Program", [Num(v)], null, ProgramCamp);
            if (Profile.ProgramExitGuardCell is { } guard && Memory.ReadByteAt(guard) == Profile.ProgramExitGuardValue)
                DoExit();
        }
    }

    /// <summary>CHKPARTY <c>tpov_002f:1452</c>: the selector is the raw field for a type-1 operand; each result with its own operand's type.</summary>
    private void DkkCheckParty()
    {
        var selector = _slotType[1] == 1 ? RawWord(1) : (ushort)PodValue(1);
        byte effect = PodByte(2);
        if (!DkkParty("CHKPARTY") || DkkRules.CheckParty(selector, effect) is not { } r)
            return;
        PodWrite(RawWord(3), r.Min, _slotType[3]);
        PodWrite(RawWord(4), r.Max, _slotType[4]);
        PodWrite(RawWord(5), r.Average, _slotType[5]);
        PodWrite(RawWord(6), r.Any, _slotType[6]);
    }

    /// <summary>
    /// ADDEP <c>tpov_002f:25f1</c>: the whole list, or the current member (the program tests "in play" there through a
    /// pointer it has not set yet: fixed, docs/re/original-bugs.md).
    /// </summary>
    private void DkkAddEp()
    {
        var amount = (ushort)PodValue(2);
        byte who = PodByte(1);
        if (!DkkParty("ADDEP"))
            return;
        var party = Memory.Party!;
        List<EclCharacter> members = who != 0 ? [.. party.Members] : party.Current is { } c ? [c] : [];
        if (members.Count == 0 || (who == 0 && members[0][CreatureField.InPlay] == 0))
            return;
        string? name = who != 0 ? null : members[0].Name;
        HostCall("ExperienceMessage", [name ?? "party"], null, () => Host.ExperienceMessage(name));
        foreach (var m in members)
            if (DkkRules.AddEp(m, amount) is { } r)
            {
                _step?.HostCalls.Add(new EclTraceHostCall("ExperienceAdded", [m.Name, Num(r.Share)], Num((int)r.Total)));
                if (DkkCanTrain is { } can)
                    m[DkkEclRules.CanTrain] = can(m);
                else
                    Diag("ADDEP: the can-train test tpov_00cf:38c7 is not attached; record 0xC6 left as it is");
            }
    }
}

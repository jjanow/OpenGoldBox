using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Pools of Darkness v1.10's turn menu (docs/re/pod-combat.md section 6 "Turn menu"), taken when
/// <see cref="Fight.Pod"/> is set: PoD <c>tpov_005f:09c4</c> (<see cref="PodRun"/>), its menu line PoD
/// <c>tpov_005f:0de4</c> (<see cref="PodEntries"/>, <see cref="PodRead"/>), the speed menu PoD <c>tpov_005f:15d0</c>
/// (<see cref="PodSpeed"/>) and "make quick" PoD <c>tpov_005f:16bd</c> (<see cref="MakeQuick"/>, PoR's 0xAA32 with PoD's
/// offsets). PoD folds SotSB's Done menu into one line of twelve words (DS:2F8C "Move Aim Use Cast Turn Guard
/// Quick@Delay Bandage View Speed End", the '@' starting the second row), and has Turn again. Every routine out of the
/// unit goes through <see cref="PodMenuCalls"/>. Run whole under emulation: <c>tools/scripts/pod_fight_menu_oracle.py</c>
/// (PodFightMenuProgramTests).
/// </summary>
public sealed partial class FightMenu
{
    /// <summary>The words of PoD's menu line (DS:2F8C), by code: the menu routine answers a word's code.</summary>
    public const byte PodMove = 0, PodAim = 1, PodUse = 2, PodCast = 3, PodTurn = 4, PodGuard = 5, PodQuick = 6,
        PodDelay = 7, PodBandage = 8, PodView = 9, PodSpeedWord = 10, PodEnd = 11;

    /// <summary>Ours (option WEAPON SETS, standard on every game since s193): FIRE's code on PoD's line, past the
    /// program's twelve words (the program has no such word).</summary>
    public const byte PodFire = 12;

    /// <summary>Dark Queen's Taunt (its line's word 9, between Bandage and View, 0x22CCF; its later words are one
    /// higher than Pools'): a code past the shared ones, so the shared ones keep their numbers.</summary>
    public const byte PodTaunt = 13;

    /// <summary>The speed menu's words (DS:2F11 "Faster Slower Exit").</summary>
    public const byte PodFaster = 0, PodSlower = 1, PodSpeedExit = 2;

    /// <summary>PoD <c>tpov_005f:0de4</c>'s extended keys (the set CS:0DC4): Alt-Q 0x10, Alt-R 0x13, Alt-A 0x1E, 0x20 (Alt-D,
    /// or keypad 5 through the menu routine's DS:5364), Alt-X 0x2D, Alt-M 0x32.</summary>
    public static readonly byte[] PodMenuKeys = [0x10, 0x13, 0x1E, 0x20, 0x2D, 0x32];

    /// <summary>The global byte of the game speed (PoD's global area +0x11, <see cref="PodGameSpeed.SpeedGlobal"/>).</summary>
    public const int PodSpeedGlobal = 0x11;

    /// <summary>The routines PoD's turn menu calls out of its unit; null = <see cref="PodMenuCalls"/>'s defaults (the
    /// ports this menu wires). Tests override every one.</summary>
    public PodMenuCalls? PodCalls { get; init; }

    private PodMenuCalls? _podK;
    private PodMenuCalls PodK => _podK ??= PodCalls ?? new PodMenuCalls(this);

    /// <summary>
    /// PoD <c>tpov_005f:0de4</c>, the words offered (in this order, each a <c>tpov_0108:00ab</c>): Move when the combat
    /// record's movement (PoD +5) &gt; 0; Aim; Use when the item count +0x1A6 &gt; 0; Cast when a memorised byte of
    /// +0x1E .. +0x1E + 0x8C is not 0 in its low seven bits, may cast (+1) ≠ 0 and the global byte 1 is 0; Turn when
    /// (the cleric level <c>tpov_0102:1276</c>(c, 0) &gt; 0 or the paladin level (c, 3) &gt; 2) and the combat byte
    /// +0x10 (PoD) is below DS:C592; Guard when no ranged weapon is readied (<c>tpov_00ec:3280</c>) or a throwing one is
    /// (<c>:32c3</c>); Quick, Delay; Bandage when <c>tpov_00ec:33e6</c>(0) finds a dying party member; View, Speed, End.
    /// </summary>
    public List<byte> PodEntries()
    {
        var c = Creature;
        PodRecordView r = c.Record;
        var rec = Record;
        var k = PodK;
        var e = new List<byte>();
        if (rec[CombatRecord.Movement] > 0 || Fight.Dqk) // 0x230D7 has no such word: the cursor keys walk at any time, to strike too
            e.Add(PodMove);
        e.Add(PodAim);
        if (WeaponSets is { } sets && sets.FireOffered(Fight, c))
            e.Add(PodFire); // ours, option WEAPON SETS
        if (r[0x1A6] > 0)
            e.Add(PodUse);
        bool spells = false;
        for (int i = 0; i <= 0x8C; i++)
            if ((r[0x1E + i] & 0x7F) != 0)
                spells = true;
        if (spells && rec[CombatRecord.CastAllowed] != 0 && k.Global(1) == 0)
            e.Add(PodCast);
        if (PodTurnOffered(c))
            e.Add(PodTurn);
        if (!k.Ranged(c) || k.Thrown(c))
            e.Add(PodGuard);
        e.Add(PodQuick);
        e.Add(PodDelay);
        if (k.Bandage(false))
            e.Add(PodBandage);
        if (Fight.DqkTauntOffered(c))
            e.Add(PodTaunt); // 0x22CCF
        e.Add(PodView);
        e.Add(PodSpeedWord);
        e.Add(PodEnd);
        return e;
    }

    /// <summary>Turn's test (<c>tpov_005f:0de4</c>, made again by <c>:09c4</c> before it turns).</summary>
    private bool PodTurnOffered(EclCharacter c) =>
        (PodK.Level(c, 0) > 0 || PodK.Level(c, 3) > 2) && Record[CombatRecord.TriedTurning] < PodK.TurnLimit;

    /// <summary>
    /// PoD <c>tpov_005f:0de4</c>'s read: the menu routine <c>tpov_0108:1009</c>(CS:0DC3 "", DS:2F8C, 1, 0) until it
    /// answers a word (code &lt; 0x0C, not extended) or an extended key of <see cref="PodMenuKeys"/> (any other extended
    /// key reads as 0xFF and is read again; a key &gt;= 0x0C not extended is read again); then the text row is cleared
    /// (root:1637(0, 0x17, 0x27, 0x18)).
    /// </summary>
    public (byte Key, bool Extended) PodRead(IReadOnlyList<byte> entries)
    {
        var k = PodK;
        byte key;
        bool ext;
        bool first = true;
        while (true)
        {
            (key, ext) = k.Pick(PodMenu.Main, first ? entries : []);
            first = false;
            if (ext && Array.IndexOf(PodMenuKeys, key) < 0)
                key = 0xFF;
            if (key < 0x0C || (!ext && (key is PodFire or PodTaunt) && entries.Contains(key))) // offered only
                break;
            if (ext && Array.IndexOf(PodMenuKeys, key) >= 0)
                break;
        }
        k.ClearRow();
        return (key, ext);
    }

    /// <summary>
    /// A key (ReadKey's <paramref name="ascii"/>, and for 0 the extended key's <paramref name="scan"/>) as the menu routine
    /// PoD <c>tpov_0108:1009</c> answers it on the turn menu line (<see cref="PodRead"/>: the keypad flag set,
    /// <c>tpov_0108:1009</c>): an extended key its scan code; Escape 0x1B extended; the digits '1'..'9' and '\' the
    /// extended keys of DS:5364 (<see cref="DigitKeys"/>: '5' is 0x20, as Alt-D; '\' 0x37) after '4' / '6' moved
    /// the lit entry; any other key upper-cased, not extended (a word's hotkey, else read on). Plain space is 0x20 not
    /// extended: no word, so <see cref="PodRead"/> reads again.
    /// </summary>
    public static (byte Key, bool Extended) PodMenuRead(byte ascii, byte scan)
    {
        if (ascii == 0)
            return (scan, true);
        if (ascii == 0x1B)
            return (0x1B, true);
        if (ascii is >= (byte)'1' and <= (byte)'9')
            return (DigitKeys[ascii - '1'], true);
        if (ascii == '\\')
            return (0x37, true);
        return (ascii is >= (byte)'a' and <= (byte)'z' ? (byte)(ascii - 0x20) : ascii, false);
    }

    /// <summary>The menus PoD's turn menu reads (<see cref="PodMenuCalls.Pick"/>).</summary>
    public enum PodMenu { Main, Speed }

    /// <summary>DS:5364: the keys the digits '1'..'9' answer as (extended) on a menu with the keypad flag.</summary>
    public static readonly byte[] DigitKeys = [0x4F, 0x50, 0x51, 0x4B, 0x20, 0x4D, 0x47, 0x48, 0x49];

    /// <summary>
    /// PoD <c>tpov_005f:09c4</c>, the player's turn. Out of play (+0x1EE = 0): its actions end (<c>tpov_00ec:2cf6</c>). A
    /// spell begun earlier (combat +0 ≠ 0): +0 cleared, cast now (<c>tpov_00bb:121c</c>(spell, 0, 1, var done)), actions end.
    /// Else until done: DS:AAE5 := 1, the menu line (<see cref="PodEntries"/>, <see cref="PodRead"/>), then a word: Move
    /// (<c>:11d4</c>), Aim (<c>tpov_00a1:3713</c>), Use (DS:AAE5 := 2, <c>tpov_00aa:1067</c>, the attacks left
    /// <c>tpov_00a1:0e67</c>, redrawn by <c>tpov_00ec:324c</c> when not done), Cast (<c>tpov_00a1:24cd</c>(0, 0)), Turn
    /// (its test again; turned by <c>tpov_00a1:10d8</c>, then the actions end), Guard (<c>tpov_00ec:2d45</c>), Quick
    /// (<see cref="MakeQuick"/>, the view <c>tpov_0108:167d</c>, the keys flushed, 200 ms, done, the AI's turn
    /// <c>tpov_0062:000f</c>), Delay (initiative 1, the creature to the end of the turn order, DS:B011 − 1, done),
    /// Bandage (<c>tpov_00ec:33e6</c>(1), the actions end), View (<c>tpov_00aa:0c9d</c>, then as Use), Speed
    /// (<see cref="PodSpeed"/>), End (the actions end). An extended key: 0x20 every party member (NPC byte +0x147 &lt;
    /// 0x80) back under the player (+0x1F0 = 0); Alt-M quick magic toggled (DS:AEDA) with its line; Alt-Q / Alt-A
    /// DS:B011 − 1, initiative 0x14, every creature made quick, the view, 200 ms, done; Alt-X the gods
    /// (<c>tpov_00a1:3d7e</c>): their panel and done, else "doesn't work"; Alt-R nothing. Not done: the creature's panel
    /// (<c>tpov_0135:141f</c>(c, 2, 1)), DS:AEEF := 1, shown (<c>tpov_00ec:0c95</c>), and the menu again.
    /// </summary>
    public void PodRun()
    {
        var c = Creature;
        var rec = Record;
        var k = PodK;
        if (c.PoolsRecord[0x1EE] == 0)
        {
            k.EndActions(c);
            return;
        }
        if (rec[CombatRecord.SpellCast] > 0)
        {
            byte begun = rec[CombatRecord.SpellCast];
            rec[CombatRecord.SpellCast] = 0;
            k.CastNow(begun);
            k.EndActions(c);
            return;
        }
        bool done = false;
        while (!done)
        {
            k.Lit = 1;
            var (key, ext) = PodRead(PodEntries());
            if (!ext)
            {
                switch (key)
                {
                    case PodMove:
                        done = k.Move(c);
                        break;
                    case PodAim:
                        MeleeSetIfCornered(); // ours, option WEAPON SETS
                        done = k.Aim(c);
                        break;
                    case PodFire:
                        // Ours (option WEAPON SETS), as on the other games: the missile set readied through PoD's Ready
                        // tpov_00aa:1845 (Fight.ReadyItem), attacks left, then the menu's Aim; a refusal leaves
                        // everything as it was and the menu comes back.
                        if (WeaponSets is { } ws && ws.ReadyMissile(Fight, c))
                            done = k.Aim(c);
                        break;
                    case PodUse:
                        k.Lit = 2;
                        done = k.Use(c);
                        k.AttacksLeft(c);
                        if (!done)
                            k.Redraw();
                        break;
                    case PodCast:
                        done = k.Cast(c);
                        break;
                    case PodTurn:
                        if (PodTurnOffered(c))
                        {
                            k.TurnUndead(c);
                            done = k.EndActions(c);
                        }
                        break;
                    case PodGuard:
                        done = k.Guard(c);
                        break;
                    case PodQuick:
                        MakeQuick(Fight, c);
                        k.ViewNow();
                        k.FlushKeys();
                        k.Pause(200);
                        done = true;
                        k.Ai(c);
                        break;
                    case PodDelay:
                        rec.InitiativeValue = 1;
                        PodDelayOrder(k.Order, k.Slot, c);
                        k.Slot--;
                        done = true;
                        break;
                    case PodBandage:
                        k.Bandage(true);
                        done = k.EndActions(c);
                        break;
                    case PodTaunt:
                        Fight.DqkTaunt(c); // 0x06CF5
                        done = k.EndActions(c);
                        break;
                    case PodView:
                        done = k.View(c);
                        k.AttacksLeft(c);
                        if (!done)
                            k.Redraw();
                        break;
                    case PodSpeedWord:
                        PodSpeed();
                        break;
                    case PodEnd:
                        done = k.EndActions(c);
                        break;
                }
            }
            else
            {
                switch (key)
                {
                    case 0x20:
                        foreach (var x in Fight.List)
                            if (x.PoolsRecord[0x147] < 0x80)
                                x.PoolsRecord[0x1F0] = 0;
                        break;
                    case 0x32:
                        Fight.State.QuickMagic = !Fight.State.QuickMagic;
                        k.Line(Fight.State.QuickMagic ? FightNotice.MagicOn : FightNotice.MagicOff);
                        break;
                    case 0x10 or 0x1E:
                        k.Slot--;
                        rec.InitiativeValue = Fight.SotsbQuickInitiative;
                        foreach (var x in Fight.List)
                            MakeQuick(Fight, x);
                        k.ViewNow();
                        k.Pause(200);
                        done = true;
                        break;
                    case 0x2D:
                        if (k.Gods())
                        {
                            k.Panel(c, 3, 0);
                            done = true;
                        }
                        else
                            k.Line(FightNotice.DoesNotWork);
                        break;
                }
            }
            if (!done)
            {
                k.Panel(c, 2, 1);
                k.PanelShown = 1;
                k.Show(c);
            }
        }
    }

    /// <summary>
    /// Delay's move in the turn order (PoD <c>tpov_005f:09c4</c> at <c>:0b79</c>; DS:AEED + 4k, 1-based, the end its
    /// first nil): from slot <paramref name="slot"/> (DS:B011) each later creature moves up one slot (DS:B16D the
    /// walk, which stops at slot 0x48), and <paramref name="c"/> goes into the slot the walk ends on. The creature that
    /// was in slot <paramref name="slot"/> leaves the order (in play it is <paramref name="c"/> itself).
    /// </summary>
    public static void PodDelayOrder(IList<EclCharacter> order, int slot, EclCharacter c)
    {
        int t = slot;
        while (t < order.Count && t < 0x48)
        {
            order[t - 1] = order[t];
            t++;
        }
        if (t - 1 < order.Count)
            order[t - 1] = c;
        else if (t - 1 == order.Count)
            order.Add(c); // outside the turns (an empty order): the creature alone
        // else: a slot past the order's end (no fight reaches it; the program writes past its first nil: machine artifact, s193)
    }

    /// <summary>
    /// PoD <c>tpov_005f:15d0</c>, the speed menu: until Exit, the game speed (global byte 0x11) shown ("game speed:
    /// (n)", DS:29F3, <c>tpov_00ec:142f</c>) with Faster (when &gt; 0), Slower (when &lt; 9) and Exit
    /// (<c>tpov_0108:1009</c>("", DS:2F11, 0, 0)); Faster −1, Slower +1. The answer's extended flag DS:AAE6 is not read:
    /// AL alone is compared with 0 and 1 (<c>:169c</c>, <c>:16aa</c>) and with 2 at the loop's top (<c>:15db</c>), as here.
    /// The menu routine does return extended answers here (keypad flag 0: an extended key's scan code, Escape 0x1B,
    /// <c>tpov_0108:1009</c>); Escape and the cursor keys are no word and the menu is read again.
    /// Only a BIOS key 0 with scan code 0..2 would count as Faster / Slower / Exit (Ctrl-Break's 0x0000; the 101-key
    /// Alt-Esc 0x0100 needs INT 16h function 0x10): whether the key read root:6887 ever passes one is not read
    /// (machine key codes, s193); the Client gives none.
    /// </summary>
    public void PodSpeed()
    {
        var k = PodK;
        byte r = 0xFF;
        while (r != PodSpeedExit)
        {
            byte g = k.Global(PodSpeedGlobal);
            var e = new List<byte>(3);
            if (g > 0)
                e.Add(PodFaster);
            if (g < 9)
                e.Add(PodSlower);
            e.Add(PodSpeedExit);
            r = k.Pick(PodMenu.Speed, e).Key;
            if (r == PodFaster)
                k.SetGlobal(PodSpeedGlobal, (byte)(k.Global(PodSpeedGlobal) - 1));
            else if (r == PodSlower)
                k.SetGlobal(PodSpeedGlobal, (byte)(k.Global(PodSpeedGlobal) + 1));
        }
    }

    /// <summary>The word of a <see cref="FightCommand"/> on PoD's line (null: not a word of it).</summary>
    public static byte? PodCode(FightCommand cmd) => cmd switch
    {
        FightCommand.Move => PodMove, FightCommand.Aim => PodAim, FightCommand.Use => PodUse, FightCommand.Cast => PodCast,
        FightCommand.Turn => PodTurn, FightCommand.Guard => PodGuard, FightCommand.Quick => PodQuick,
        FightCommand.Delay => PodDelay, FightCommand.Bandage => PodBandage, FightCommand.View => PodView,
        FightCommand.Speed => PodSpeedWord, FightCommand.End => PodEnd, FightCommand.Fire => PodFire,
        FightCommand.Yell => PodTaunt, _ => null,
    };

    /// <summary>The <see cref="FightCommand"/> of a word on PoD's line.</summary>
    public static FightCommand PodCommand(byte code) => code switch
    {
        PodMove => FightCommand.Move, PodAim => FightCommand.Aim, PodUse => FightCommand.Use, PodCast => FightCommand.Cast,
        PodTurn => FightCommand.Turn, PodGuard => FightCommand.Guard, PodQuick => FightCommand.Quick,
        PodDelay => FightCommand.Delay, PodBandage => FightCommand.Bandage, PodView => FightCommand.View,
        PodSpeedWord => FightCommand.Speed, PodFire => FightCommand.Fire, PodTaunt => FightCommand.Yell,
        _ => FightCommand.End,
    };

    // For PodMenuCalls' defaults.
    internal bool PodReject() => Reject();
    internal void PodCastNow(int spell)
    {
        BegunSpell = spell;
        try
        {
            CastNow(spell, true);
        }
        finally
        {
            BegunSpell = 0;
        }
    }
    internal bool PodAimDefault()
    {
        MeleeSetIfCornered();
        return Aim();
    }
}

/// <summary>
/// The routines PoD's turn menu (<see cref="FightMenu.PodRun"/>) calls out of its unit, one virtual per routine with its
/// PoD address. The defaults wire the ports in play (display-only routines do nothing); PodFightMenuProgramTests
/// overrides every one with the oracle's answers and logs the calls.
/// </summary>
public class PodMenuCalls(FightMenu menu)
{
    public FightMenu Menu { get; } = menu;
    public Fight Fight => Menu.Fight;

    /// <summary>PoD <c>tpov_0108:1009</c>: the menu routine's answer (a word's code, or with DS:AAE6 set an extended key's
    /// scan code); <paramref name="offered"/> the words offered (<c>tpov_0108:00ab</c>), empty when the same line is
    /// read again. Default: the chooser (<see cref="IFightMenuChooser.Choose"/> / <see cref="IFightMenuChooser.ChooseSpeed"/>).</summary>
    public virtual (byte Key, bool Extended) Pick(FightMenu.PodMenu which, IReadOnlyList<byte> offered)
    {
        // The program's menu routine returns only offered words: a chooser answering anything else is asked again,
        // up to FightMenu's rejection cap (then the actions end, answered as End).
        if (which == FightMenu.PodMenu.Speed)
        {
            var words = offered.Select(w => w switch
            {
                FightMenu.PodFaster => SpeedCommand.Faster, FightMenu.PodSlower => SpeedCommand.Slower, _ => SpeedCommand.Exit,
            }).ToList();
            while (true)
            {
                var s = Menu.Chooser.ChooseSpeed(Menu, Global(FightMenu.PodSpeedGlobal), words);
                if (words.Contains(s))
                    return (s switch { SpeedCommand.Faster => FightMenu.PodFaster, SpeedCommand.Slower => FightMenu.PodSlower, _ => FightMenu.PodSpeedExit }, false);
                if (Menu.PodReject())
                    return (FightMenu.PodSpeedExit, false);
            }
        }
        if (offered.Count > 0)
            _offered = [.. offered.Select(FightMenu.PodCommand)];
        while (true)
        {
            var cmd = Menu.Chooser.Choose(Menu, _offered);
            if (FightMenu.PodCode(cmd) is byte code && _offered.Contains(cmd))
                return (code, false);
            (byte, bool)? key = cmd switch
            {
                FightCommand.ToggleQuickMagic => (0x32, true),
                FightCommand.AllQuick => (0x10, true),
                FightCommand.GodsIntervene => (0x2D, true),
                FightCommand.PartyToManual => (0x20, true),
                FightCommand.AltR => (0x13, true),
                _ => null,
            };
            if (key is { } k)
                return k;
            if (Menu.PodReject())
                return (FightMenu.PodEnd, false);
        }
    }

    private List<FightCommand> _offered = [];

    /// <summary>DS:AAE5, the menu's lit word.</summary>
    public virtual byte Lit { get; set; }
    /// <summary>DS:AEEF, set when the creature's panel is shown.</summary>
    public virtual byte PanelShown { get; set; }

    /// <summary>The global area byte n (PoD's <see cref="EclMemory.PodGlobals"/>).</summary>
    public virtual byte Global(int n) => Fight.Memory.PodGlobals.Length > n ? Fight.Memory.PodGlobals[n] : (byte)0;
    public virtual void SetGlobal(int n, byte v)
    {
        if (Fight.Memory.PodGlobals.Length > n)
            Fight.Memory.PodGlobals[n] = v;
    }

    /// <summary>DS:C592, Turn's limit on the combat byte +0x10: LOADMON's count of records with byte 0x13A
    /// (<see cref="Fight.PodC592"/>, set by the host from <c>EclVm.PodC592</c>).</summary>
    public virtual byte TurnLimit => Fight.PodC592;

    /// <summary>The turn order DS:AEED + 4k (slot k = index k − 1) and DS:B011 (1-based) of the round in play.</summary>
    public virtual IList<EclCharacter> Order => Fight.PodOrder;
    public virtual int Slot { get => Fight.PodSlot; set => Fight.PodSlot = value; }

    /// <summary>PoD <c>tpov_0102:1276</c>(creature, class): the creature's level in a class.</summary>
    public virtual byte Level(EclCharacter c, byte cls) => PodRecalc.Level(c.Record, cls);
    /// <summary>PoD <c>tpov_00ec:3280</c>: a ranged weapon readied.</summary>
    public virtual bool Ranged(EclCharacter c) => FightRules.HasRangedWeapon(c, Fight.Items);
    /// <summary>PoD <c>tpov_00ec:32c3</c>: a throwing weapon readied.</summary>
    public virtual bool Thrown(EclCharacter c) => FightRules.HasThrowableWeapon(c, Fight.Items);
    /// <summary>PoD <c>tpov_00ec:33e6</c>(flag): the first party-side dying creature in list order (combat +0x12 = 0,
    /// side 0, status 5); with the flag it is bandaged (status 4, combat +0x0D = 0, its line).</summary>
    public virtual bool Bandage(bool bandage)
    {
        var b = FightMenu.Bandage(Fight, bandage);
        if (b is not null && bandage)
            Menu.Chooser.Notice(FightNotice.Bandaged, b);
        return b is not null;
    }

    /// <summary>PoD <c>tpov_00ec:2cf6</c>: the creature's actions end (combat +3, +0, +6, +5 = 0); answers 1.</summary>
    public virtual bool EndActions(EclCharacter c)
    {
        Fight.EndActions(c);
        return true;
    }

    /// <summary>PoD <c>tpov_00bb:121c</c>(spell, 0, 1, var done): a spell begun earlier cast now.</summary>
    public virtual void CastNow(byte spell) => Menu.PodCastNow(spell);
    /// <summary>PoD <c>tpov_005f:11d4</c>(creature, var done): Move.</summary>
    public virtual bool Move(EclCharacter c) => Menu.Move();
    /// <summary>PoD <c>tpov_00a1:3713</c>(creature, 0xFF, 1, 0, 1, var done, var target): Aim.</summary>
    public virtual bool Aim(EclCharacter c) => Menu.PodAimDefault();
    /// <summary>PoD <c>tpov_00aa:1067</c>(var done): the Use screen.</summary>
    public virtual bool Use(EclCharacter c) => Fight.PodUse is { } use ? WithMenu(() => use(c)) : Menu.Screens.Use(Fight, c, Menu);
    /// <summary>PoD <c>tpov_00aa:0c9d</c>(var done): the View screen.</summary>
    public virtual bool View(EclCharacter c) => Fight.PodView is { } view ? WithMenu(() => view(c)) : Menu.Screens.View(Fight, c, Menu);

    private bool WithMenu(Func<bool> screen)
    {
        var saved = Fight.PodMenu;
        Fight.PodMenu = Menu;
        try
        {
            return screen();
        }
        finally
        {
            Fight.PodMenu = saved;
        }
    }
    /// <summary>PoD <c>tpov_00a1:0e67</c>(creature): the attacks left.</summary>
    public virtual void AttacksLeft(EclCharacter c) =>
        FightRules.RecalcAttacksLeft(c, Fight.Record(c), Fight.Items, Fight.State, Fight.Effects, cotab: true);
    /// <summary>PoD <c>tpov_00ec:324c</c>: the fight screen redrawn.</summary>
    public virtual void Redraw() { }
    /// <summary>PoD <c>tpov_00a1:24cd</c>(0, 0, var done): the player's Cast.</summary>
    public virtual bool Cast(EclCharacter c) => Menu.PodCastDefault(c);
    /// <summary>PoD <c>tpov_00a1:10d8</c>(creature): turn undead.</summary>
    public virtual void TurnUndead(EclCharacter c) => PodTurnUndead.Run(Fight, c, Fight.PodTurn);
    /// <summary>PoD <c>tpov_00ec:2d45</c>(creature): guard (the actions end; answers 1).</summary>
    public virtual bool Guard(EclCharacter c)
    {
        Fight.Guard(c);
        return true;
    }
    /// <summary>PoD <c>tpov_0108:167d</c>: the view brought up to date.</summary>
    public virtual void ViewNow() { }
    /// <summary>PoD root:6a11: the keyboard buffer emptied.</summary>
    public virtual void FlushKeys() { }
    /// <summary>PoD root:76ac(ms): a pause.</summary>
    public virtual void Pause(int ms) { }
    /// <summary>PoD <c>tpov_0062:000f</c>(creature): the AI's turn (after Quick).</summary>
    public virtual void Ai(EclCharacter c) => Menu.Ai.Act(Fight, c, true);
    /// <summary>PoD <c>tpov_00ec:1aac</c>(text): a line (Alt-M's DS:21F3 / DS:221C, Alt-X's CS:09B2).</summary>
    public virtual void Line(FightNotice text) => Menu.Chooser.Notice(text, null);
    /// <summary>PoD <c>tpov_00a1:3d7e</c>: the gods intervene (the program's debugging switch).</summary>
    public virtual bool Gods()
    {
        if (!Menu.CheatEnabled)
            return false;
        Menu.Chooser.Notice(FightNotice.GodsIntervene, null);
        FightMenu.GodsIntervene(Fight);
        return true;
    }
    /// <summary>PoD <c>tpov_0135:141f</c>(creature, margin, cursor): the creature's panel (<see cref="PodCombatSquares.Panel"/>:
    /// arena +4 / +5 set, the view stepped to the creature with the margin, +4 / +5 back). Ghidra lists the parameters in
    /// reverse; the creature is pushed first (s185).</summary>
    public virtual void Panel(EclCharacter c, byte a, byte b)
    {
        if (Fight.Map is CombatMap m)
            m.PodSquares.Panel(b, a, c);
    }
    /// <summary>PoD <c>tpov_00ec:0c95</c>(creature): the creature shown.</summary>
    public virtual void Show(EclCharacter c) { }
    /// <summary>PoD root:1637(0, 0x17, 0x27, 0x18): the text row cleared.</summary>
    public virtual void ClearRow() { }
}

using GoldBox.Core.Shell;

namespace GoldBox.Core.Game;

/// <summary>
/// What Pools of Darkness's hall rules call (each one the program's routine; the host asks the player, the commands
/// with their own ports run there: Create <see cref="PodCharacterCreation"/>, Modify <see cref="PodModify"/>, Train
/// <see cref="PodTraining"/>, Drop <see cref="PodDrop"/>, Add <see cref="PodAdd"/>).
/// </summary>
public interface IPodHallCalls
{
    /// <summary>DS:9CEE not nil.</summary>
    bool HasCurrent { get; }

    /// <summary>DS:9CF2 not nil.</summary>
    bool HasParty { get; }

    /// <summary>The current character's NPC byte 0x147.</summary>
    byte CurrentNpcByte { get; }

    /// <summary>A command the menu hands to its own routine: Create, Drop, Modify, Train, View, Add.</summary>
    void Run(PodMenuEntry entry);

    /// <summary>PoD <c>tpov_00aa @3594</c>: the one-line gate; false ends the command.</summary>
    bool Gate();

    /// <summary>PoD <c>tpov_0102 @0e0c</c>(record): the class change; its new class (0x11: none).</summary>
    byte ClassChange();

    bool HasEffect(byte id);
    void RemoveEffect(byte id);
    void AddEffect(byte id);

    /// <summary>PoD <c>tpov_006e @0ad8</c>(record, ""): the record written to its roster file.</summary>
    void WriteOut();

    /// <summary>PoD <c>tpov_0075:3770</c>(keepCount, freeIcon): <see cref="PodPartyList.Remove"/>.</summary>
    void RemoveCurrent(bool keepCount, bool freeIcon);

    /// <summary>PoD <c>tpov_006e @203e</c>(0): Load Saved Game.</summary>
    void Load();

    /// <summary>PoD <c>tpov_006e @2989</c>(0, 0): the save writer.</summary>
    void Save();

    /// <summary>The start routine Begin picks (root:1557 / root:153b).</summary>
    void Start(PodBeginStart start);

    /// <summary>PoD <c>tpov_0108 @2254</c>: the yes / no question at DS:<paramref name="text"/>; true for the answer
    /// <paramref name="yes"/> asks about (the Yes key DS:5362 or the No key DS:5363).</summary>
    bool Ask(int text, bool yes);

    /// <summary>root:6700(0): the program's end.</summary>
    void Quit();

    /// <summary>PoD <c>tpov_0079 @08a7</c>: the new-game reset.</summary>
    void NewGame();
}

/// <summary>
/// Pools of Darkness's training hall rules (its party menu <c>tpov_0075:011f</c>, docs/re/pod-start-menu.md section 1)
/// for the shell's hall (<see cref="ShellHall"/>, backlog step 18b merge step 11): the enabled bytes as the offered
/// entries, the saved flag, and the commands the routine runs itself (H, Remove, Begin, Exit, the start-over after Drop
/// / Remove). The list, its position and frames are the shell's. The DS cells it reads and writes are properties.
/// Confirmed by <c>tools/scripts/pod_menu_oracle.py</c> (<c>PodStartMenuTests</c>, which drives the shell's hall with
/// the program's picks).
/// </summary>
public sealed class PodHall(IPodHallCalls calls, byte[] globals)
{
    public const int QuitText = 0x199F, UnsavedText = 0x19C8;

    public bool[] Enabled { get; set; } = Enumerable.Repeat(true, PodStartMenu.Count).ToArray();

    /// <summary>DS:94D5, the game saved since the last change.</summary>
    public bool Saved { get; set; }

    public byte C5C3 { get; set; }
    public byte D880C { get; set; }
    public byte D880D { get; set; }
    public bool D880E { get; set; }
    public bool D8811 { get; set; }
    public byte DAAD5 { get; set; }
    public byte C594 { get; set; }

    /// <summary>The program's command for a hall entry (DELETE is PoD's Drop, HUMAN CHANGE CLASS its H); NEW NAME has none.</summary>
    public static PodMenuEntry Command(HallEntry e) => e switch
    {
        HallEntry.Create => PodMenuEntry.Create,
        HallEntry.Delete => PodMenuEntry.Drop,
        HallEntry.Modify => PodMenuEntry.Modify,
        HallEntry.Train => PodMenuEntry.Train,
        HallEntry.ChangeClass => PodMenuEntry.HumanChangeClass,
        HallEntry.View => PodMenuEntry.View,
        HallEntry.Add => PodMenuEntry.Add,
        HallEntry.Remove => PodMenuEntry.Remove,
        HallEntry.Load => PodMenuEntry.Load,
        HallEntry.Save => PodMenuEntry.Save,
        HallEntry.Begin => PodMenuEntry.Begin,
        _ => PodMenuEntry.Exit,
    };

    /// <summary>The hall entry of a program command; null for Initialize Mouse/Joystick (a machine setting, not in the
    /// shell's hall).</summary>
    public static HallEntry? Entry(PodMenuEntry k) => k == PodMenuEntry.InitializeInput ? null
        : Enum.GetValues<HallEntry>().First(e => e != HallEntry.Rename && Command(e) == k);

    /// <summary>The routine's entry (PoD <c>tpov_0075:0125</c>–<c>:0130</c>), also run on a start-over.</summary>
    public void Enter()
    {
        C5C3 = 0;
        D880D = D880C;
        D880C = 0;
    }

    /// <summary>The hall's rules: the program's commands on <see cref="IPodHallCalls"/>; <paramref name="memberKey"/> the
    /// host's member keys.</summary>
    public HallRules Rules(Action<int>? memberKey = null) => new()
    {
        // tpov_0075:014b–:01d7: the enabled bytes written before each list
        Before = () => Enabled = PodStartMenu.Enabled(calls.HasCurrent, globals[PodStartMenu.TrainGlobal], Enabled),
        Offered = e => Enabled[(int)Command(e)],
        // tpov_0075:030b–:0317: every result but Save and Exit, no command too, clears DS:94D5
        Picked = e =>
        {
            if (PodStartMenu.ClearsSaved(e is { } h and not HallEntry.Rename ? (int)Command(h) : PodStartMenu.Count))
                Saved = false;
        },
        Create = () => calls.Run(PodMenuEntry.Create),
        Delete = () =>
        {
            calls.Run(PodMenuEntry.Drop);
            StartOver(PodMenuEntry.Drop);
        },
        Modify = () => calls.Run(PodMenuEntry.Modify),
        Train = () => calls.Run(PodMenuEntry.Train),
        Add = () => calls.Run(PodMenuEntry.Add),
        View = () =>
        {
            if (calls.Gate())
                calls.Run(PodMenuEntry.View);
        },
        ChangeClass = ChangeClass,
        Remove = () =>
        {
            Remove();
            StartOver(PodMenuEntry.Remove);
        },
        Load = calls.Load,
        Save = () =>
        {
            if (calls.HasParty)
                calls.Save();
        },
        Begin = Begin,
        Exit = Exit,
        MemberKey = memberKey,
    };

    /// <summary>H (PoD <c>tpov_0075:036e</c>–<c>:043a</c>, <see cref="PodStartMenu.ClassChangeEffects"/>).</summary>
    private void ChangeClass()
    {
        if (!calls.Gate())
            return;
        var (remove, add) = PodStartMenu.ClassChangeEffects(calls.ClassChange());
        if (remove.Length == 0)
            return;
        foreach (var id in remove)
            if (calls.HasEffect(id))
                calls.RemoveEffect(id);
        if (add != 0)
            calls.AddEffect(add);
    }

    /// <summary>Remove (PoD <c>tpov_0075:0470</c>–<c>:04c2</c>, <see cref="PodStartMenu.RemoveDrops"/>).</summary>
    private void Remove()
    {
        if (!calls.HasCurrent || !calls.Gate())
            return;
        if (calls.CurrentNpcByte >= 0x80)
            calls.Run(PodMenuEntry.Drop);
        else
        {
            calls.WriteOut();
            calls.RemoveCurrent(keepCount: false, freeIcon: true);
        }
    }

    /// <summary>After Drop or Remove with nobody left the hall starts over (<see cref="PodStartMenu.StartsOver"/>).</summary>
    private void StartOver(PodMenuEntry k)
    {
        if (!PodStartMenu.StartsOver((int)k, calls.HasCurrent, calls.HasParty))
            return;
        calls.NewGame();
        Enter();
        C594 = 1;
    }

    /// <summary>Begin (<see cref="PodStartMenu.Begin"/>): true when the party sets out; the training flag 0x2F goes.</summary>
    private bool Begin()
    {
        C5C3 = 1;
        var (leaves, start, _) = PodStartMenu.Begin(calls.HasParty, D880E, D880D, D8811, DAAD5,
            globals[PodStartMenu.BeginGlobal]);
        if (!leaves)
            return false;
        D880C = D880D;
        if (start != PodBeginStart.None)
            calls.Start(start);
        globals[PodStartMenu.TrainGlobal] = 0;
        return true;
    }

    /// <summary>Exit (<see cref="PodStartMenu.Exit"/>): true when the program ends.</summary>
    private bool Exit()
    {
        if (!calls.Ask(QuitText, yes: true))
            return false;
        bool no = calls.HasParty && !Saved && calls.Ask(UnsavedText, yes: false);
        if (PodStartMenu.Exit(true, calls.HasParty, Saved, no) == PodExit.SaveThenQuit)
            calls.Save();
        calls.Quit();
        return true;
    }
}

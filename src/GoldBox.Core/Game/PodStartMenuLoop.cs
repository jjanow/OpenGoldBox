namespace GoldBox.Core.Game;

/// <summary>
/// What PoD's party menu <c>tpov_0075:011f</c> calls (each one the program's routine; the host draws and asks, the
/// commands with their own ports run there: Create <see cref="PodCharacterCreation"/>, Modify <see cref="PodModify"/>,
/// Train <see cref="PodTraining"/>, Drop <see cref="PodDrop"/>, Add <see cref="PodAdd"/>).
/// </summary>
public interface IPodStartMenuCalls
{
    /// <summary>DS:9CEE not nil.</summary>
    bool HasCurrent { get; }

    /// <summary>DS:9CF2 not nil.</summary>
    bool HasParty { get; }

    /// <summary>The current character's NPC byte 0x147.</summary>
    byte CurrentNpcByte { get; }

    /// <summary>root:14f4(1): the menu's frame (the window 1637(0x16, 0x26, 0, 0) and its parts).</summary>
    void Frame();

    /// <summary>PoD <c>tpov_00ec @07c0</c>: the party list redraw.</summary>
    void PartyRedraw();

    /// <summary>PoD <c>tpov_0108 @22b0</c>: the list of <paramref name="count"/> nodes (the names come next).</summary>
    void BuildList(int count);

    /// <summary>PoD <c>tpov_0108 @00cb</c>(<paramref name="kind"/>): the input window set-up.</summary>
    void Window(int kind);

    /// <summary>PoD <c>tpov_0108 @1d45</c>: the vertical list of <paramref name="names"/> (column 9, rows 12..0x16, right
    /// 0x26, the word "Select"); returns the picked node's string (null: the list's exit, the node pointer left).
    /// <paramref name="position"/> is the list's position ([bp-0x20]), kept from pass to pass and zeroed only on entry
    /// and on a start-over.</summary>
    string? Pick(IReadOnlyList<string> names, ref int position);

    /// <summary>PoD <c>tpov_0108 @2363</c>: the list freed.</summary>
    void FreeList();

    /// <summary>A command the menu hands to its own routine: Create, Drop, Modify, Train, View, Add, Initialize.</summary>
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

    /// <summary>PoD <c>tpov_0108 @167d</c>.</summary>
    void Begun();

    /// <summary>PoD <c>tpov_00ec @301c</c>: the position line.</summary>
    void PositionLine();

    /// <summary>PoD <c>tpov_0108 @2254</c>: the yes / no question at DS:<paramref name="text"/>; true for the answer
    /// <paramref name="yes"/> asks about (the Yes key DS:5362 or the No key DS:5363).</summary>
    bool Ask(int text, bool yes);

    /// <summary>root:6700(0): the program's end.</summary>
    void Quit();

    /// <summary>PoD <c>tpov_0079 @08a7</c>: the new-game reset.</summary>
    void NewGame();
}

/// <summary>
/// PoD's party menu loop <c>tpov_0075:011f</c> run on <see cref="IPodStartMenuCalls"/> (docs/re/pod-start-menu.md
/// section 1): one <see cref="Pass"/> per pick; confirmed against the program by <c>tools/scripts/pod_menu_oracle.py</c>
/// (<c>PodStartMenuTests</c>). The DS cells it reads and writes are properties.
/// </summary>
public sealed class PodStartMenuLoop(IPodStartMenuCalls calls, byte[] globals, IReadOnlyList<string> names)
{
    public const int QuitText = 0x199F, UnsavedText = 0x19C8;

    public enum Result { Again, Begun, Quit }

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

    /// <summary>The list's kept position ([bp-0x20]).</summary>
    public int Position { get; set; }

    /// <summary>The routine's entry (PoD <c>tpov_0075:0125</c>–<c>:0130</c>), also run on a start-over.</summary>
    public void Enter()
    {
        C5C3 = 0;
        D880D = D880C;
        D880C = 0;
        Position = 0;
    }

    /// <summary>One pass: the list, the pick and its command (PoD <c>tpov_0075:014b</c>–<c>:064e</c>).</summary>
    public Result Pass()
    {
        calls.Frame();
        bool current = calls.HasCurrent;
        if (current)
            calls.PartyRedraw();
        Enabled = PodStartMenu.Enabled(current, globals[PodStartMenu.TrainGlobal], Enabled);
        var listed = PodStartMenu.Listed(Enabled);
        calls.BuildList(listed.Count);
        calls.Window(0);
        int position = Position;
        string? picked = calls.Pick(listed.Select(k => names[k]).ToList(), ref position);
        Position = position;
        calls.FreeList();
        int k = PodStartMenu.Match(names, picked);
        if (PodStartMenu.ClearsSaved(k))
            Saved = false;
        var r = Command(k);
        if (r != Result.Again)
            return r;
        if (PodStartMenu.StartsOver(k, calls.HasCurrent, calls.HasParty))
        {
            calls.NewGame();
            Enter();
            C594 = 1;
        }
        return Result.Again;
    }

    private Result Command(int k)
    {
        if (!PodStartMenu.Runs(k, Enabled))
            return Result.Again;
        var e = (PodMenuEntry)k;
        switch (e)
        {
            case PodMenuEntry.Create or PodMenuEntry.Drop or PodMenuEntry.Modify or PodMenuEntry.Train
                or PodMenuEntry.Add or PodMenuEntry.InitializeInput:
                calls.Run(e);
                break;
            case PodMenuEntry.View:
                if (calls.Gate())
                    calls.Run(e);
                break;
            case PodMenuEntry.HumanChangeClass:
                if (!calls.Gate())
                    break;
                var (remove, add) = PodStartMenu.ClassChangeEffects(calls.ClassChange());
                if (remove.Length == 0)
                    break;
                foreach (var id in remove)
                    if (calls.HasEffect(id))
                        calls.RemoveEffect(id);
                if (add != 0)
                    calls.AddEffect(add);
                break;
            case PodMenuEntry.Remove:
                if (!calls.HasCurrent || !calls.Gate())
                    break;
                if (calls.CurrentNpcByte >= 0x80)
                    calls.Run(PodMenuEntry.Drop);
                else
                {
                    calls.WriteOut();
                    calls.RemoveCurrent(keepCount: false, freeIcon: true);
                }
                break;
            case PodMenuEntry.Load:
                calls.Load();
                break;
            case PodMenuEntry.Save:
                if (calls.HasParty)
                    calls.Save();
                break;
            case PodMenuEntry.Begin:
                C5C3 = 1;
                var (leaves, start, redraw) = PodStartMenu.Begin(calls.HasParty, D880E, D880D, D8811, DAAD5,
                    globals[PodStartMenu.BeginGlobal]);
                if (!leaves)
                    break;
                D880C = D880D;
                if (start != PodBeginStart.None)
                    calls.Start(start);
                if (redraw)
                    calls.PartyRedraw();
                calls.Begun();
                globals[PodStartMenu.TrainGlobal] = 0;
                calls.PositionLine();
                return Result.Begun;
            case PodMenuEntry.Exit:
                if (!calls.Ask(QuitText, yes: true))
                    break;
                bool no = calls.HasParty && !Saved && calls.Ask(UnsavedText, yes: false);
                if (PodStartMenu.Exit(true, calls.HasParty, Saved, no) == PodExit.SaveThenQuit)
                    calls.Save();
                calls.Quit();
                return Result.Quit;
        }
        return Result.Again;
    }
}

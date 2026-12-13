using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;

namespace GoldBox.Core.Game;

/// <summary>The pages of PoD's introduction <c>tpov_003d:00fc</c> (PoD), in order.</summary>
public enum PodIntroStep
{
    /// <summary>TITLE block 1, wait 5 s.</summary>
    First,
    /// <summary>TITLE block 2 (the screen cleared first), wait 5 s; skipped when a key ended <see cref="First"/>.</summary>
    Second,
    /// <summary>TITLE block 3, the title page (<c>tpov_003d:008e</c>), wait 20 s; then the mouse cursor shown
    /// (<c>tpov_003d:007e</c>).</summary>
    Title,
    Done,
}

/// <summary>
/// Pools of Darkness's introduction <c>tpov_003d:00fc</c> (PoD; docs/re/pod-explore.md section 8.2): DS:7DE1 (the
/// picture) := nil, the pictures freed (<c>tpov_0111:096e</c>), the mouse cursor hidden (<c>root:6e21</c>), the screen
/// cleared (<c>root:5417</c>), song 1 (<c>root:5a31(1)</c>); then TITLE block 1 with its palette at (0, 0), wait 5 s;
/// a key there goes straight to the title page, else the screen is cleared and block 2 shown, wait 5 s; the title page
/// <c>tpov_003d:008e</c>: TITLE block 3 with its palette, wait 20 s; the mouse cursor on (<c>tpov_003d:007e</c>,
/// <c>root:6e00</c>). The wait <c>tpov_003d:0000</c>(n) (PoD) empties the key buffer, waits until a key, until
/// n × 100 hundredths of a second (16-bit product) have passed by the DOS clock, or until the clock reads less than at
/// the start (midnight), empties the buffer again and returns 0 for the time out, 1 otherwise. The clock is the
/// caller's (rule (b)).
/// </summary>
public sealed class PodIntro
{
    // PoD tpov_003d:00fc the introduction; PoD tpov_003d:0000 the wait (Advance / Key); PoD tpov_003d:008e the title page;
    // PoD tpov_003d:007e the mouse cursor on (the host's); PoD tpov_003d:0201 the unit's empty initialisation

    /// <summary>The block each page shows (TITLE.DAX).</summary>
    public static int Block(PodIntroStep step) => step switch { PodIntroStep.First => 1, PodIntroStep.Second => 2, _ => 3 };

    /// <summary>The page's wait (<c>tpov_003d:0000</c>'s argument: seconds).</summary>
    public static TimeSpan Length(PodIntroStep step) => step switch
    {
        PodIntroStep.First or PodIntroStep.Second => TimeSpan.FromSeconds(5),
        PodIntroStep.Title => TimeSpan.FromSeconds(20),
        _ => TimeSpan.Zero,
    };

    /// <summary>The song the introduction starts (<c>root:5a31(1)</c>).</summary>
    public const int Song = 1;

    private TimeSpan? _stepStart;

    public PodIntroStep Step { get; private set; } = PodIntroStep.First;

    /// <summary>A key at <paramref name="now"/>: ends the page's wait; on the first page it skips the second.</summary>
    public void Key(TimeSpan now)
    {
        Advance(now);
        if (Step == PodIntroStep.Done)
            return;
        Next(now, key: true);
    }

    /// <summary>Runs the clock to <paramref name="now"/>.</summary>
    public void Advance(TimeSpan now)
    {
        while (Step != PodIntroStep.Done)
        {
            _stepStart ??= now;
            var end = _stepStart.Value + Length(Step);
            if (now < end)
                return;
            Next(end, key: false);
        }
    }

    private void Next(TimeSpan at, bool key)
    {
        Step = Step == PodIntroStep.First && key ? PodIntroStep.Title : Step + 1;
        _stepStart = at;
    }
}

/// <summary>What PoD's main program asks of its host (the Client): the screens and the other lanes' routines.</summary>
public interface IPodMainHost
{
    /// <summary>ParamStr(1) is the word root:0000 ("1"): the game resumes from the loader <c>tpov_006e:203e(1)</c>.</summary>
    bool Resume { get; }
    /// <summary>The loader <c>tpov_006e:203e(1)</c> (the saves lane's).</summary>
    void LoadResume();
    /// <summary>The view drawn again after the resume (<c>tpov_00ec:2ed1</c>).</summary>
    void RedrawAll();
    /// <summary>The introduction <c>tpov_003d:00fc</c> (<see cref="PodIntro"/>).</summary>
    void Introduction();
    /// <summary>
    /// The title menu <c>tpov_0108:1009</c> with the prompt DS:27B5 (the version line) and the words DS:2B3B (Play,
    /// Demo), under the menu's time-out DS:AAE8 = <paramref name="timeout"/> in hundredths of a second (PoD
    /// <c>tpov_0108:1009</c> at <c>:1335</c>–<c>:136c</c> compares the DOS clock <c>root:539d</c> since the menu opened with
    /// the long DS:AAE8 / AAEA; at or past it the answer is DS:AAEC = 1, Demo: <see cref="PodMainProgram.TimeoutAnswer"/>;
    /// DOSBox-X s176: the title menu at 41 s, the demo at 71 s): the word chosen (0 Play, 1 Demo).
    /// </summary>
    int TitleMenu(int timeout);
    /// <summary>The start / character menu <c>tpov_0075:011f</c> (the menus lane's).</summary>
    void StartMenu();
    /// <summary>The interface before the area loop: the overland's frame (<c>root:1557</c>) or the 3D view's
    /// (<c>root:153b</c>), then the party list (<c>tpov_00ec:07c0</c>).</summary>
    void DrawInterface(bool overland);
    /// <summary>The area loop (<c>tpov_012a:0156</c>'s view window, then <c>tpov_0040:2a30</c>).</summary>
    void AreaLoop();
    /// <summary>The effect routine <c>root:5a00</c>(word) (the sound unit's <c>PlayEffect</c>: any song stopped first):
    /// the demo's words DS:3DE8 (255) before the introduction and DS:3DEA (0) after the menu.</summary>
    void SoundWord(ushort word);
    /// <summary>A song stopped: <c>root:5a98</c> at the top of every pass, <c>root:5a1b</c> after the demo's introduction.</summary>
    void StopSong();
}

/// <summary>
/// Pools of Darkness's main program <c>root:0002</c> (PoD; docs/re/pod-explore.md section 8.1) after the unit
/// initialisations (among them PoD <c>root:73f0</c>, the developer word DS:C5A6 := DS:3D41 (string[20]), read only by the
/// left-out developer switches; and the empty initialisers PoD <c>root:5822</c>, PoD <c>root:5bf9</c>, PoD <c>root:5c22</c>,
/// PoD <c>root:6b69</c>, PoD <c>tpov_0043:0018</c>, PoD <c>tpov_0046:027b</c>: nothing to port): the configuration <c>root:1896</c> (POOL4.CFG's machine choices, the host's settings: rule (b)),
/// the start values <c>tpov_0079:01d1</c> (<see cref="PodStart"/>); then with ParamStr(1) = "1" the resume (DS:C5C0 := 1,
/// the loader, game mode := the previous mode, the redraw), else the introduction, the title menu (time-out 3000;
/// Demo sets DS:880E). The loop: the demo runs with the game speed global byte 0x11 := 9; otherwise (and not resumed)
/// the start menu, the copy protection <c>tpov_0049:00f4</c> (with its string helper PoD <c>tpov_0049:0000</c>) and its four checks DS:C5BB–C5BE (left out, as Curse's
/// PROTECT: not ported), the interface; the area loop; the reset <c>tpov_0079:08a7</c>; after a demo run the effect word 255,
/// the introduction, the song stopped, the key buffer emptied, the title menu again (time-out 5000) and the effect word 0.
/// </summary>
public sealed class PodMainProgram(EclVm vm, IPodMainHost host)
{
    // PoD root:0002 the main program (Start, Pass); PoD root:1896 the configuration (the host's settings, rule (b))

    /// <summary>The title menu's time-outs (DS:AAE8 before the first menu, and after a demo run).</summary>
    public const int FirstTimeout = 3000, DemoTimeout = 5000;

    /// <summary>What the title menu answers at its time-out (DS:AAEC := 1 before each title menu, PoD root:014d /
    /// root:02ab): Demo.</summary>
    public const int TimeoutAnswer = 1;

    /// <summary>The time-out DS:AAE8 as a span (hundredths of a second: 3000 = 30 s, 5000 = 50 s).</summary>
    public static TimeSpan Timeout(int hundredths) => TimeSpan.FromMilliseconds(hundredths * 10);

    /// <summary>The demo's sound words: DS:3DE8 (255) before its introduction, DS:3DEA (0) after its title menu.</summary>
    public const ushort DemoSoundBefore = 0xFF, DemoSoundAfter = 0;

    /// <summary>DS:C5C0: the game was resumed (the start menu is skipped in every pass).</summary>
    public bool Resumed { get; private set; }

    /// <summary>DS:880E: the demo runs.</summary>
    public bool Demo { get => vm.NewGameAlternate; private set => vm.NewGameAlternate = value; }

    /// <summary>The start before the loop.</summary>
    public void Start()
    {
        PodStart.Apply(vm, PodStartKind.StartUp);
        bool demo = false;
        if (host.Resume)
        {
            Resumed = true;
            host.LoadResume();
            vm.Memory.GameMode = vm.Memory.PreviousGameMode;
            host.RedrawAll();
        }
        else
        {
            host.Introduction();
            demo = host.TitleMenu(FirstTimeout) == 1;
            Resumed = false;
        }
        if (demo)
            Demo = true;
    }

    /// <summary>One pass of the main loop (the program loops for ever; PROGRAM 1 / 2 quit from inside the area loop).</summary>
    public void Pass()
    {
        BeforeAreaLoop();
        host.AreaLoop();
        AfterAreaLoop();
    }

    /// <summary>The pass up to the area loop (a host that runs the area loop one command at a time calls this, the area
    /// loop's entry, then <see cref="AfterAreaLoop"/> when it ends): the song stopped, the demo's speed, the start menu
    /// and the interface.</summary>
    public void BeforeAreaLoop()
    {
        var m = vm.Memory;
        host.StopSong(); // root:5a98
        if (Demo)
            m.PodGlobals[0x11] = 9;
        if (!Demo && !Resumed)
        {
            host.StartMenu();
            host.DrawInterface(m.GameMode == 3 && m.PodGlobals[PodExplore.OverlandCommandsByte] == 1);
        }
    }

    /// <summary>The pass after the area loop: the reset <c>tpov_0079:08a7</c>; after a demo run the introduction and the
    /// title menu again.</summary>
    public void AfterAreaLoop()
    {
        PodStart.Apply(vm, PodStartKind.Reset);
        if (Demo)
        {
            host.SoundWord(DemoSoundBefore);
            host.Introduction();
            host.StopSong(); // root:5a1b (then the keys emptied)
            Demo = host.TitleMenu(DemoTimeout) == 1;
            host.SoundWord(DemoSoundAfter);
        }
    }
}

using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Data.Pod;

/// <summary>
/// Pools of Darkness's chain of programs on one <see cref="PodGame"/> (docs/re/pod-explore.md section 6a, s176 lane W2):
/// CONTROL.EXE's loop (<see cref="PodControl"/>: the VACE intro, GAME with "0", after PROGRAM 1 the VACE ending and GAME
/// with "1") and GAME's main program (lane A2's <see cref="PodMainProgram"/>: the introduction <see cref="PodIntro"/>
/// with song 1, the title menu, the start menu <see cref="PodStartMenuHost"/>, the area loop, the reset). The area loop
/// runs one command at a time in the Client, so a pass is split: <see cref="Enter"/> up to the area loop's entry,
/// <see cref="AreaLoopEnded"/> after it. Everything runs on the game's logic thread.
/// </summary>
public sealed class PodGameFlow : IPodMainHost
{
    // PoD ctl:0038 CONTROL's loop (PodControl); PoD root:0002 the main program (PodMainProgram)

    private readonly PodGame _g;
    private readonly PodStartFiles _files;
    private readonly PodProgram? _program;
    private PodMainProgram _main;
    private bool _endGame;

    /// <summary>CONTROL's state (the step and GAME's argument).</summary>
    public PodControl Control { get; } = new();

    /// <summary>
    /// PROGRAM 1's save to slot Z (<c>tpov_006e:2989(0, 1)</c>: no party trimming; the Client's <c>saves/pod/</c>), and
    /// the resume's load of it: returns the save's path, or null.
    /// </summary>
    public Func<PodGame, string?>? SaveSlotZ { get; init; }

    /// <summary>The resume's erase of slot Z's files after reading them (the loader with kind 2; the Client's file).</summary>
    public Action<string>? EraseSlotZ { get; init; }

    private string? _slotZ;

    public PodGameFlow(PodGame g, PodStartFiles files, PodProgram? program)
    {
        _g = g;
        _files = files;
        _program = program;
        _main = new PodMainProgram(g.Vm, this);
        g.Hooks.StartMenu ??= _ => StartMenu();
        g.Hooks.AutoSave ??= _ =>
        {
            _slotZ = SaveSlotZ?.Invoke(_g);
            _endGame = true;
        };
    }

    /// <summary>The run's start: a save given (<c>--save</c>) enters the area loop at once; otherwise CONTROL's intro,
    /// GAME's start (introduction, title menu) and the first pass up to the area loop.</summary>
    public EclRunResult Enter()
    {
        if (_g.Loaded)
        {
            Control.VaceDone(); // the intro is not shown for a save given: GAME runs
            return _g.Begin();
        }
        _g.Player.Animation("intro");
        Control.VaceDone();
        _main.Start();
        return Next();
    }

    private EclRunResult Next()
    {
        if (!_g.Quit)
            _main.BeforeAreaLoop();
        return _g.Quit ? default : _g.Begin();
    }

    /// <summary>
    /// The area loop left (the party gone, or the program ended): after PROGRAM 1 the ending (CONTROL: exit code 17h,
    /// FINAL, GAME again with "1": slot Z loaded, the start menu skipped); after PROGRAM 2 or Exit to DOS nothing (the
    /// program ended; false); otherwise the reset and the next pass. True when the game goes on.
    /// </summary>
    public bool AreaLoopEnded()
    {
        if (_g.Quit)
        {
            Control.GameExited(_endGame ? PodControl.EndGameExitCode : 0);
            if (Control.Step != PodControlStep.Ending)
                return false;
            _g.Player.Animation("ending"); // FINAL: no key ends it (no op 13)
            Control.VaceDone();
            _endGame = false;
            _g.Vm.GameEnded = false;
            _main = new PodMainProgram(_g.Vm, this);
            _resume = PodGameStart.FromArgument(Control.GameArgument).ContinueAfterEnding;
            _main.Start();
            _resume = false;
            Next();
            return !_g.Quit;
        }
        _g.NewAdventure(); // the next party's journal, automap and vault start empty
        _main.AfterAreaLoop();
        Next();
        return !_g.Quit;
    }

    // ---- IPodMainHost ----------------------------------------------------------------------------------------------
    private bool _resume;
    public bool Resume => _resume;

    /// <summary>The loader <c>tpov_006e:203e(1)</c>: slot Z read, then its files erased.</summary>
    public void LoadResume()
    {
        if (_slotZ is not { } path || !File.Exists(path))
            return;
        _g.LoadSave(path);
        EraseSlotZ?.Invoke(path);
        _slotZ = null;
    }

    public void RedrawAll() { }

    /// <summary>The introduction <c>tpov_003d:00fc</c>: song 1 (<c>root:5a31(1)</c>), then the pages.</summary>
    public void Introduction()
    {
        _g.Hooks.Sound?.Invoke(true, _g.IsDqk ? (byte)Core.Sound.DqkSoundUnit.TitleSong : (byte)PodIntro.Song);
        _g.Player.Introduction(new PodIntro());
    }

    /// <summary>The title menu <c>tpov_0108:1009</c>: the version line DS:27B5 and the words DS:2B3B (Play, Demo); the
    /// time-out is not run (the demo: presentation, not chased: s193).</summary>
    public int TitleMenu(int timeout)
    {
        var texts = _g.Content.ModuleTexts();
        string prompt = texts?.GetValueOrDefault("PodStart.Version") ?? "";
        var words = (texts?.GetValueOrDefault("PartyMsg.TitleWords") ?? "Play Demo").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        prompt = FitTitle(prompt, words);
        _g.Player.ClearText();
        int answer = _g.Player.Menu(prompt, words, false); // the prompt on the menu line (tpov_0108:1009)
        _g.Player.ClearText();
        if (_g.IsDqk && answer == 2) // third word: quit
            _g.Vm.GameEnded = true;
        return answer;
    }

    /// <summary>Dark Queen's version line (31 characters), a space and the words are one more than the line's 40 columns: the gap
    /// inside the version line gives way.</summary>
    public static string FitTitle(string prompt, IReadOnlyList<string> words)
    {
        int room = 40 - 1 - words.Sum(w => w.Length) - (words.Count - 1);
        prompt = prompt.TrimEnd();
        while (prompt.Length > room && prompt.LastIndexOf("  ", StringComparison.Ordinal) is >= 0 and var at)
            prompt = prompt.Remove(at, 1);
        return prompt;
    }

    /// <summary>The start menu <c>tpov_0075:011f</c> on <see cref="PodStartMenuHost"/>.</summary>
    public void StartMenu() => new PodStartMenuHost(_g, _files, _program).Run();

    public void DrawInterface(bool overland) { }
    public void AreaLoop() => _g.Begin();
    /// <summary>root:5a00(word): the demo's effect words (255 / 0) through the sound hook's effect (any song stopped; neither
    /// is an effect 2..12, so nothing plays).</summary>
    public void SoundWord(ushort word) => _g.Hooks.Sound?.Invoke(false, (byte)word);
    /// <summary>root:5a98 / root:5a1b: the song stopped (<see cref="PodHooks.StopMusic"/>).</summary>
    public void StopSong() => _g.Hooks.StopMusic?.Invoke();
}

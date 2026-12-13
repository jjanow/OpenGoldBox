namespace GoldBox.Core.Game;

/// <summary>What runs next in Pools of Darkness's chain of programs (docs/re/pod-end-game.md section 1).</summary>
public enum PodControlStep
{
    /// <summary><c>vace.exe &lt;mode&gt; INTRO 1 &lt;sound&gt;</c>: the introduction (<see cref="PodVacePlayer"/>).</summary>
    Intro,
    /// <summary><c>game.exe</c> with <see cref="PodControl.GameArgument"/> first.</summary>
    Game,
    /// <summary><c>vace.exe &lt;mode&gt; FINAL 1 &lt;sound&gt;</c>: the ending.</summary>
    Ending,
    /// <summary>CONTROL ends (the display mode set back): back to DOS.</summary>
    Quit,
}

/// <summary>
/// CONTROL.EXE's loop (PoD ctl:0038; pod-end-game.md section 1): the intro, then GAME with the argument <c>0</c>; when
/// GAME quits with code 17h (ECL PROGRAM 1, after the slot-Z save) the ending and GAME again with the argument
/// <c>1</c>; any other exit code ends the loop. CONTROL's own two parameters follow the argument (<c>"0 " + p1 + " " +
/// p2</c>, the constants ctl:001d / ctl:0035); GAME reads only the first word.
/// </summary>
public sealed class PodControl
{
    /// <summary>GAME.EXE's exit code after ECL PROGRAM 1 (PoD root:6700(17h)).</summary>
    public const int EndGameExitCode = 0x17;

    public PodControlStep Step { get; private set; } = PodControlStep.Intro;

    /// <summary>The first word GAME.EXE gets: <c>"0"</c>, or <c>"1"</c> after an ending.</summary>
    public string GameArgument { get; private set; } = "0";

    /// <summary>The intro or the ending finished (VACE's exit code is not looked at).</summary>
    public void VaceDone()
    {
        if (Step == PodControlStep.Intro)
            Step = PodControlStep.Game;
        else if (Step == PodControlStep.Ending)
        {
            GameArgument = "1";
            Step = PodControlStep.Game;
        }
    }

    /// <summary>GAME.EXE ended with <paramref name="exitCode"/>.</summary>
    public void GameExited(int exitCode)
    {
        if (Step != PodControlStep.Game)
            return;
        Step = exitCode == EndGameExitCode ? PodControlStep.Ending : PodControlStep.Quit;
    }

    /// <summary>ECL PROGRAM <paramref name="id"/>'s exit code (PoD tpov_0040:1f1f): 1 saves to slot Z and quits with 17h,
    /// 2 quits with 0; others do not quit (null).</summary>
    public static int? ProgramExitCode(int id) => id switch { 1 => EndGameExitCode, 2 => 0, _ => null };
}

/// <summary>
/// How GAME.EXE starts (PoD root:0106..01b0; pod-end-game.md section 2): <c>ParamStr(1) = "1"</c> (the constant at
/// root:0000) loads the slot-Z save at once and goes straight to the area loop; anything else shows the title and the
/// start menu. (The start-up's unit chain also calls PoD root:3d9b, segment 01C3's init: empty.)
/// </summary>
public sealed record PodGameStart
{
    /// <summary>After the ending: DS:C5C0 = 1, the save loader <c>tpov_006e:203e</c> with its argument set (kind 2:
    /// <c>savgamz.pty</c> and the members in the program's folder, DS:8750 being empty; every file erased after reading),
    /// the mode := the saved previous mode (DS:880C := DS:880D), the view redrawn (<c>tpov_00ec:2ed1</c>). The title
    /// (<c>tpov_003d:00fc</c>), the demo / play choice, the copy-protection question (<c>tpov_0049:00f4</c>) and the start
    /// menu (<c>tpov_0075:011f</c>) are all skipped, now and whenever the area loop returns in this run (DS:C5C0 is never
    /// cleared). The script init after this load clears $0097–$00C8 (DS:8811 is set only by kind 1; pod-ecl.md).</summary>
    public bool ContinueAfterEnding { get; init; }

    public static PodGameStart FromArgument(string? firstParameter) =>
        new() { ContinueAfterEnding = firstParameter == "1" };
}

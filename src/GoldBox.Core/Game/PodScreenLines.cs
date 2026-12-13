namespace GoldBox.Core.Game;

/// <summary>
/// PoD's small screen-line routines of root segments 0142 and 047F (docs/re/pod-start-menu.md section 11), as the
/// calls they make (push order). Confirmed under emulation (<c>tools/scripts/pod_root_lines_oracle.py</c>,
/// <c>PodScreenLinesTests</c>). The callees are the Client's: root:1637 (the rectangle cleared, <see cref="PodScreen"/>
/// "clear"), root:14e6 (the frame, <see cref="Explore.PodFrame"/>), root:5524 (the box blank), root:531e (the row-24 key
/// prompt), root:4b44 (a string), root:6a11 (the keyboard flushed), root:6e21 / :6e00 (the mouse cursor off / on).
/// </summary>
public static class PodScreenLines
{
    /// <summary>PoD <c>root:15e7</c>: the big window (1, 1)–(0x26, 0x16) cleared and the frame drawn.</summary>
    public static IReadOnlyList<PodCall> WindowCleared() => Window(0x16);

    /// <summary>PoD <c>root:160f</c>: the upper window (1, 1)–(0x26, 0x10) cleared and the frame drawn.</summary>
    public static IReadOnlyList<PodCall> UpperWindowCleared() => Window(0x10);

    private static IReadOnlyList<PodCall> Window(int bottom) =>
        [new("root:6e21", []), new("root:1637", [1, 1, 0x26, bottom]), new("root:14e6", []), new("root:6e00", [])];

    /// <summary>PoD <c>root:56f7</c>(a, b, c, d): root:5524(a, b, c, d, 0).</summary>
    public static IReadOnlyList<PodCall> BoxBlank(byte a, byte b, byte c, byte d) => [new("root:5524", [a, b, c, d, 0])];

    /// <summary>PoD <c>root:578d</c>: the bottom row blanked (root:56f7(0, 0x18, 0x27, 0x18)).</summary>
    public static IReadOnlyList<PodCall> BottomCleared() => BoxBlank(0, 0x18, 0x27, 0x18);

    /// <summary>PoD <c>root:5715</c>: the keyboard flushed, the key prompt root:531e(0, 15, DS:0E12) (the "press a key"
    /// line, <paramref name="text"/>), the bottom row blanked.</summary>
    public static IReadOnlyList<PodCall> PressKey(string text) =>
        [new("root:6a11", []), new("root:531e", [0, 15], text), .. BottomCleared()];

    /// <summary>PoD <c>root:5754</c>: the bottom row blanked from column 0x15 (root:56f7(0x15, 0x18, 0x27, 0x18)), then
    /// the loading line (CS:0F4E, <paramref name="text"/>, 21 characters) at column 0 row 0x18 in colour 10.</summary>
    public static IReadOnlyList<PodCall> Loading(string text) =>
        [.. BoxBlank(0x15, 0x18, 0x27, 0x18), new("root:4b44", [0, 0x18, 10, 0], text)];

    /// <summary>PoD <c>root:57e0</c>(width, string): spaces put in front (the string kept to 40 characters each time)
    /// until it is <paramref name="width"/> long. A width past 40 never ends in the program (the string stays at 40;
    /// no caller asks for it); here it stops at 40.</summary>
    public static string PadLeft(string s, int width)
    {
        while (s.Length < width && s.Length < 40)
            s = " " + s;
        return s;
    }
}

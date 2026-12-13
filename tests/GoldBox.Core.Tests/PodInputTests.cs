using System.Security.Cryptography;
using System.Text.Json;
using GoldBox.Core.Explore;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Pod;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's text input of root segment 047F (docs/re/pod-start-menu.md section 12) against the program: fixture
/// <c>pod/program-v1.10/input.json</c> from <c>tools/scripts/pod_input_oracle.py</c> (the routines run whole under
/// emulation with scripted keys).
/// </summary>
public sealed class PodInputTests
{
    private static string Path_(params string[] parts)
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine([d.FullName, "tests", "fixtures-private", "pod", .. parts]);
            if (File.Exists(p))
                return p;
        }
        throw new FileNotFoundException(string.Join("/", parts));
    }

    private static readonly Lazy<JsonElement> Oracle =
        new(() => JsonDocument.Parse(File.ReadAllText(Path_("program-v1.10", "input.json"))).RootElement);

    private sealed class Log : IPodTextOut
    {
        public List<int[]> Events { get; } = [];
        public void Glyph(int col, int row, byte ch, int count, byte bg, byte fg, bool upper) =>
            Events.Add([col & 0xFF, row & 0xFF, ch, count, bg, fg, upper ? 1 : 0]);
        public void Clear(int x0, int y0, int x1, int y1) => throw new InvalidOperationException("clear");
        public void ClearBox(int x0, int y0, int x1, int y1) => throw new InvalidOperationException("clearbox");
        public void PagePrompt() => throw new InvalidOperationException("page");
        public void Delay(int ms) => throw new InvalidOperationException("delay");
    }

    private static void Same(JsonElement want, List<int[]> got, string what)
    {
        var w = want.EnumerateArray().Select(e => e.EnumerateArray().Select(v => v.GetInt32()).ToArray()).ToList();
        Assert.True(w.Count == got.Count, $"{what}: {got.Count} events, the program {w.Count}");
        for (int i = 0; i < w.Count; i++)
            Assert.True(w[i].SequenceEqual(got[i]), $"{what}: event {i}: [{string.Join(",", got[i])}], the program [{string.Join(",", w[i])}]");
    }

    private static byte[] Hex(JsonElement c, string name) => Convert.FromHexString(c.GetProperty(name).GetString()!);

    private static byte B(JsonElement c, string name) => (byte)c.GetProperty(name).GetInt32();

    /// <summary>
    /// PoD <c>root:4f01</c>, the line input, on 300 key scripts (letters, spaces first and later, Backspace, extended
    /// keys with the keypad mapping, keys outside '!'..'z', lengths 0..255, the demo flag): every glyph in order, the
    /// keys it read, the answer (trimmed, upper-cased, at most 40); 12 scripts with no Return / Escape run out of keys
    /// in both.
    /// </summary>
    [PodFact]
    public void The_line_input_is_the_programs()
    {
        int n = 0, outs = 0;
        foreach (var c in Oracle.Value.GetProperty("line").EnumerateArray())
        {
            var log = new Log();
            var input = new PodLineInput(log, Hex(c, "prompt"), B(c, "fg"), B(c, "bg"), B(c, "maxLen"), c.GetProperty("demo").GetInt32() != 0).Start();
            var keys = Hex(c, "keys");
            int used = 0;
            bool done = false;
            while (!done && used < keys.Length)
                done = input.Key(keys[used++]);
            Same(c.GetProperty("events"), log.Events, $"line {n}");
            Assert.Equal(c.GetProperty("used").GetInt32(), used);
            Assert.Equal(c.GetProperty("out").GetBoolean(), !done);
            if (done)
                Assert.Equal(c.GetProperty("result").GetString(), Convert.ToHexString(input.Result).ToLowerInvariant());
            else
                outs++;
            n++;
        }
        Assert.Equal((300, 12), (n, outs));
    }

    /// <summary>
    /// PoD <c>root:51fa</c>, the number input, on 200 scripts of one to three entries (digits, 9–14 digit numbers,
    /// 2,147,483,647 and past it, letters and signs, Escape, Backspace): every glyph (the re-asks included), the keys
    /// read, the value and DS:B16D after.
    /// </summary>
    [PodFact]
    public void The_number_input_is_the_programs()
    {
        int n = 0, outs = 0;
        foreach (var c in Oracle.Value.GetProperty("number").EnumerateArray())
        {
            var log = new Log();
            var input = new PodNumberInput(log, Hex(c, "prompt"), B(c, "fg"), B(c, "bg"), B(c, "maxLen")).Start();
            var keys = Hex(c, "keys");
            int used = 0;
            bool done = false;
            while (!done && used < keys.Length)
                done = input.Key(keys[used++]);
            Same(c.GetProperty("events"), log.Events, $"number {n}");
            Assert.Equal(c.GetProperty("used").GetInt32(), used);
            Assert.Equal(c.GetProperty("out").GetBoolean(), !done);
            if (done)
            {
                Assert.Equal(c.GetProperty("value").GetInt64(), input.Value);
                Assert.Equal(c.GetProperty("index").GetInt32(), input.Index ?? 0xEE);
            }
            else
                outs++;
            n++;
        }
        Assert.Equal((200, 29), (n, outs));
    }

    /// <summary>
    /// PoD <c>root:531e</c>, the row-24 key prompt, on 100 cases: glyphs, keys read, mouse polls. The oracle traps the key
    /// read root:6887 and sets DS:C5C5 by hand, so "mouse" is the flag of the key that answered.
    /// </summary>
    [PodFact]
    public void The_key_prompt_is_the_programs()
    {
        int n = 0;
        foreach (var c in Oracle.Value.GetProperty("key").EnumerateArray())
        {
            var log = new Log();
            var p = new PodKeyPrompt(log, Hex(c, "prompt"), B(c, "fg"), B(c, "bg")).Start();
            bool fromMouse = c.GetProperty("mouse").GetInt32() != 0; // the oracle's DS:C5C5 as the last key's flag
            var keys = Hex(c, "keys");
            var buttons = c.GetProperty("buttons").EnumerateArray().Select(v => v.GetInt32()).ToArray();
            int used = 0, polls = 0;
            bool answered = false;
            while (!answered && used < keys.Length)
                answered = p.Key(keys[used++], fromMouse);
            while (answered && !p.Done)
                p.Buttons(polls < buttons.Length ? buttons[polls++] : (polls++ * 0));
            Same(c.GetProperty("events"), log.Events, $"key {n}");
            Assert.Equal(c.GetProperty("used").GetInt32(), used);
            Assert.Equal(c.GetProperty("polls").GetInt32(), polls);
            Assert.Equal(c.GetProperty("out").GetBoolean(), !p.Done);
            n++;
        }
        Assert.Equal(100, n);
    }

    /// <summary>
    /// PoD <c>root:6887</c> with the mouse (<c>root:67e8</c>) or the joystick (<c>root:6735</c>) present and no key waiting,
    /// 200 cases: the key returned (no key = the stack's 0xEE), the device polls and key reads used, DS:C5C5.
    /// </summary>
    [PodFact]
    public void The_mouse_and_joystick_key_reads_are_the_programs()
    {
        int n = 0;
        foreach (var c in Oracle.Value.GetProperty("device").EnumerateArray())
        {
            bool mouse = c.GetProperty("mouse").GetInt32() != 0;
            var pressed = c.GetProperty("pressed").EnumerateArray().Select(v => v.GetInt32() != 0).ToArray();
            var polls = c.GetProperty("polls").EnumerateArray().ToArray();
            var keys = Hex(c, "keys");
            int np = 0, polled = 0, used = 0;
            byte key = PodInput.KeyWhileBusy(() => np < pressed.Length && pressed[np++], () => keys[used++], mouse, !mouse, false,
                () => polled < polls.Length ? polls[polled++].GetInt32() : (polled++ * 0),
                () =>
                {
                    var p = polled < polls.Length ? polls[polled].EnumerateArray().Select(v => v.GetInt32()).ToArray() : [0xFF, 0];
                    polled++;
                    return ((byte)p[0], p[1]);
                }, out bool fromMouse, 0xEE);
            Assert.Equal(c.GetProperty("key").GetInt32(), key);
            Assert.Equal(c.GetProperty("polled").GetInt32(), polled);
            Assert.Equal(c.GetProperty("used").GetInt32(), used);
            Assert.Equal(c.GetProperty("c5c5").GetInt32(), fromMouse ? 1 : 0);
            n++;
        }
        Assert.Equal(200, n);
    }

    /// <summary>PoD <c>root:57a2</c>, Str of a byte, for all 256 bytes.</summary>
    [PodFact]
    public void Str_of_a_byte_is_the_programs() =>
        Assert.Equal(Oracle.Value.GetProperty("str").EnumerateArray().Select(v => v.GetString()), Enumerable.Range(0, 256).Select(b => PodInput.Str((byte)b)));

    /// <summary>PoD <c>root:5524</c> in VGA on 100 boxes and colours: the whole A000 segment after, byte for byte (SHA-256).</summary>
    [PodFact]
    public void The_box_blank_is_the_programs()
    {
        int n = 0;
        foreach (var c in Oracle.Value.GetProperty("blank").EnumerateArray())
        {
            var a = c.GetProperty("args").EnumerateArray().Select(v => v.GetInt32()).ToArray();
            var screen = new byte[0x10000];
            Array.Fill(screen, (byte)0xEE);
            PodInput.BoxBlank(screen, a[0], a[1], a[2], a[3], (byte)a[4]);
            Assert.Equal(c.GetProperty("sha256").GetString(), Convert.ToHexString(SHA256.HashData(screen)).ToLowerInvariant());
            n++;
        }
        Assert.Equal(100, n);
    }

    /// <summary>
    /// PoD <c>root:4f01</c> under DOSBox-X: Create's name prompt (the call at <c>tpov_0075:20c4</c>, PoD: the prompt
    /// CS:06A5 of the unit (GAME.OVR 0x14785) in 13 on 0, at most 15 characters). Row 24 (pixels 192–199) of five EGA
    /// shots (fixture <c>pod/dosbox-v1.10/start-menu/name_input_row24.bin</c>, README "start-menu"): the prompt and
    /// cursor; "tes" typed; a space; two Backspaces; "a b" typed. Each equals the row drawn by <see cref="PodLineInput"/>
    /// through <see cref="PodTextScreen"/> with the font 8X8D0 201, pixel for pixel.
    /// </summary>
    [PodFact]
    public void Creates_name_prompt_is_the_dosbox_rows()
    {
        var strips = File.ReadAllBytes(Path_Dosbox("start-menu", "name_input_row24.bin"));
        var ovr = File.ReadAllBytes(Directory.EnumerateFiles(PodData.Dir!).First(f => Path.GetFileName(f).Equals("GAME.OVR", StringComparison.OrdinalIgnoreCase)));
        var prompt = ovr.AsSpan(0x14786, ovr[0x14785]).ToArray();
        var font = PodArtFiles.Open(PodData.Dir!, "8X8D0")!.Block(201)!;
        var screen = new IndexedFrame(320, 200);
        var input = new PodLineInput(new PodTextScreen(screen, font), prompt, 13, 0, 15).Start();
        byte[][] steps = [[], [(byte)'t', (byte)'e', (byte)'s'], [(byte)' '], [8, 8], [(byte)'a', (byte)' ', (byte)'b']];
        for (int k = 0; k < steps.Length; k++)
        {
            foreach (var key in steps[k])
                Assert.False(input.Key(key));
            var want = strips.AsSpan(k * 2560, 2560);
            var got = screen.Pixels.AsSpan(192 * 320, 2560);
            int diff = 0;
            for (int i = 0; i < 2560; i++)
                diff += want[i] != got[i] ? 1 : 0;
            Assert.True(diff == 0, $"step {k}: {diff} pixels differ");
        }
        Assert.True(input.Key(13));
        Assert.Equal("TEA B", System.Text.Encoding.Latin1.GetString(input.Result));
    }

    private static string Path_Dosbox(params string[] parts)
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine([d.FullName, "tests", "fixtures-private", "pod", "dosbox-v1.10", .. parts]);
            if (File.Exists(p))
                return p;
        }
        throw new FileNotFoundException(string.Join("/", parts));
    }
}

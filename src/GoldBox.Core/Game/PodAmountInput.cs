using System.Globalization;

namespace GoldBox.Core.Game;

/// <summary>
/// PoD v1.10's amount question <c>tpov_00b5:019b</c>(max, prompt, colour) (read s186 lane C from the instructions; its
/// callers are the coin screens' amount <c>tpov_00aa:2a03</c> / <c>:2d62</c> / <c>tpov_00b5:0dd1</c>, all with colour 10):
/// <list type="bullet">
/// <item>The prompt (cut to 40 characters, <c>root:0a89</c>(0x28)) at (0, 24) in the caller's colour on row 24 cleared
/// (<c>047F:030B</c>(0, 0x18, 0, 0x28)); the digits typed follow it in colour 15.</item>
/// <item>The maximum as text: Str(max) into a string[5] (<c>root:173d</c>, so only its first five characters).</item>
/// <item>A key (<c>root:0670:0187</c>): a digit '0'–'9' is added to the digits (a string[6]: a seventh is cut), then
/// Val; a value above the maximum (signed compare) puts the maximum's text in its place (clamped, not refused).
/// Backspace (8) with digits takes the last one off. Return (0x0D) or Escape (0x1B) ends: row 24 cleared, Escape
/// answers 0, Return Val(digits) (0 for none). Any other key is ignored.</item>
/// </list>
/// Display difference (machine leftovers, not copied): the program writes the clamped text over the old digits without
/// clearing the longer tail; here the line shows the prompt and the digits only.
/// </summary>
public sealed class PodAmountInput
{
    public const int PromptLength = 0x28, DigitsLength = 6, MaxTextLength = 5, Row = 0x18, DigitColour = 15;

    private readonly long _max;
    private readonly string _maxText;

    public PodAmountInput(string prompt, long max, byte colour)
    {
        Prompt = prompt.Length > PromptLength ? prompt[..PromptLength] : prompt;
        Colour = colour;
        _max = max;
        var s = max.ToString(CultureInfo.InvariantCulture);
        _maxText = s.Length > MaxTextLength ? s[..MaxTextLength] : s;
    }

    /// <summary>The prompt at (0, 24) in <see cref="Colour"/>.</summary>
    public string Prompt { get; }

    /// <summary>The caller's colour for the prompt.</summary>
    public byte Colour { get; }

    /// <summary>The digits typed so far, at column <see cref="Prompt"/>.Length in colour 15.</summary>
    public string Digits { get; private set; } = "";

    /// <summary>True once Return or Escape ended the question (<see cref="Value"/> is then the answer).</summary>
    public bool Done { get; private set; }

    /// <summary>The answer once <see cref="Done"/>: Escape 0, Return Val(digits).</summary>
    public long Value { get; private set; }

    /// <summary>One key's ASCII code (0 for an extended key's first byte: ignored, as is its scan code).</summary>
    public void Key(byte ascii)
    {
        if (Done)
            return;
        if (ascii is >= (byte)'0' and <= (byte)'9')
        {
            var d = Digits + (char)ascii;
            if (d.Length > DigitsLength)
                d = d[..DigitsLength];
            Digits = Val(d) <= _max ? d : _maxText.Length > DigitsLength ? _maxText[..DigitsLength] : _maxText;
        }
        else if (ascii == 8)
        {
            if (Digits.Length > 0)
                Digits = Digits[..^1];
        }
        else if (ascii is 0x0D or 0x1B)
        {
            Done = true;
            Value = ascii == 0x1B ? 0 : Val(Digits);
        }
    }

    /// <summary>Turbo Pascal's Val on a run of digits (<c>root:1788</c>): 0 for an empty line.</summary>
    public static long Val(string digits) =>
        long.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out long v) ? v : 0;

    /// <summary>The whole question on a key source (ASCII codes; 0 for an extended key, whose scan code the caller
    /// reads and drops).</summary>
    public static long Run(string prompt, long max, byte colour, Func<byte> key, Action<PodAmountInput>? shown = null)
    {
        var q = new PodAmountInput(prompt, max, colour);
        shown?.Invoke(q);
        while (!q.Done)
        {
            q.Key(key());
            shown?.Invoke(q);
        }
        return q.Value;
    }
}

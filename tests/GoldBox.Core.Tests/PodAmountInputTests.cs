using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's amount question tpov_00b5:019b (s186 lane C, read from the instructions): <see cref="PodAmountInput"/>.
/// </summary>
public class PodAmountInputTests
{
    private static (long Value, PodAmountInput Last) Run(long max, string keys)
    {
        PodAmountInput? last = null;
        int i = 0;
        long v = PodAmountInput.Run("How much? ", max, 10, () => (byte)keys[i++], q => last = q);
        Assert.Equal(keys.Length, i);
        return (v, last!);
    }

    [Fact]
    public void Return_answers_the_digits()
    {
        Assert.Equal(125, Run(250, "125\r").Value);
        Assert.Equal(0, Run(250, "\r").Value); // Val of nothing
    }

    [Fact]
    public void A_digit_past_the_maximum_puts_the_maximum_in()
    {
        var (v, q) = Run(250, "300\r");
        Assert.Equal(250, v);
        Assert.Equal("250", q.Digits);
        Assert.Equal(25, Run(250, "300\b\r").Value); // clamped to "250", Backspace "25"
    }

    [Fact]
    public void Escape_answers_zero_whatever_was_typed()
    {
        Assert.Equal(0, Run(250, "99\x1b").Value);
    }

    [Fact]
    public void Other_keys_are_ignored_and_backspace_takes_the_last_digit()
    {
        Assert.Equal(17, Run(500, "1a8\b7\r").Value);
        Assert.Equal(0, Run(500, "\b\b\r").Value);
    }

    [Fact]
    public void The_digits_are_a_string_of_six_and_the_maximum_text_a_string_of_five()
    {
        Assert.Equal(123456, Run(9_999_999, "1234567\r").Value); // the seventh digit cut
        Assert.Equal(12345, Run(123_456, "200000\r").Value);     // Str(max) into string[5]: "12345"
    }

    [Fact]
    public void The_prompt_is_cut_to_forty()
    {
        var q = new PodAmountInput(new string('x', 50), 10, 10);
        Assert.Equal(40, q.Prompt.Length);
        Assert.Equal(10, q.Colour);
    }
}

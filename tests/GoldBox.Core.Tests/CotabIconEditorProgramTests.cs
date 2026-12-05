using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// Curse's icon editor (<c>tpov_00a7:3ec6</c>, OVR 0x23EAD) against the program itself: the private fixture
/// <c>cotab/icon-oracle.json</c> (<c>tools/scripts/cotab_icon_oracle.py</c>) holds, per case, the icon bytes
/// 0x141..0x14A before, the video byte DS:5000, the menu answers (a hotkey, '0' for Escape, 'x' for an extended key),
/// the question's answers, the number of bottom-line messages and the bytes the routine left. <see cref="IconEditor"/>
/// on a Curse record fed the same answers must leave the same bytes and refuse as often.
/// </summary>
public class CotabIconEditorProgramTests
{
    private const int Rec = 0x1A6, First = 0x141;

    private static readonly string? File_ = CotabData.Fixtures is { } d ? Path.Combine(d, "icon-oracle.json") : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_))
                Skip = "needs the private fixture cotab/icon-oracle.json";
        }
    }

    [OracleFact]
    public void Matches_tpov_00a7_3ec6_under_emulation()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var fails = new List<string>();
        int n = 0, refusals = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var c = new EclCharacter(new byte[Rec], Rec, CreatureLayout.Cotab);
            Convert.FromHexString(k.GetProperty("icon").GetString()!).CopyTo(c.Record, First);
            var ed = new IconEditor(c) { NoColour = k.GetProperty("video").GetInt32() == 0 };
            var answers = new Queue<char>(k.GetProperty("answers").GetString()!);
            int messages = 0;
            foreach (char key in k.GetProperty("keys").GetString()!)
            {
                if (key == 'x')
                    continue; // an extended key: the routine does nothing with it
                bool left = ed.Key(key == '0' ? '\0' : key);
                if (ed.Refused)
                    messages++;
                if (left)
                {
                    if (answers.Dequeue() == 'Y')
                        break;
                    ed.Restart();
                }
            }
            refusals += messages;
            var got = Convert.ToHexString(c.Record, First, 10).ToLowerInvariant();
            if (got != k.GetProperty("after").GetString() || messages != k.GetProperty("messages").GetInt32() || answers.Count != 0)
                fails.Add($"case {n}: {got} != {k.GetProperty("after").GetString()}, messages {messages} (keys {k.GetProperty("keys").GetString()})");
        }
        Assert.True(n >= 700 && refusals > 0);
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} differ:\n" + string.Join("\n", fails.Take(10)));
    }

    [Fact]
    public void Cga_refuses_the_colour_menus_and_stays_on_the_main_menu()
    {
        var c = new EclCharacter(new byte[Rec], Rec, CreatureLayout.Cotab);
        c.Record[First + 4] = 0x21;
        var ed = new IconEditor(c) { NoColour = true };
        Assert.False(ed.Key('1'));
        Assert.True(ed.Refused);
        Assert.Equal(IconEditor.Menu.Main, ed.State);
        Assert.False(ed.Key('P'));
        Assert.False(ed.Refused);
        Assert.Equal(IconEditor.Menu.Parts, ed.State);
        var ega = new IconEditor(c);
        ega.Key('2');
        Assert.Equal(IconEditor.Menu.Colours, ega.State);
        ega.Key('B');
        ega.Key('N');
        Assert.Equal(0x31, c.Record[First + 4]);
    }
}

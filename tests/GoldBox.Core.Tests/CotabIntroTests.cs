using GoldBox.Core.Tests.Support;
using GoldBox.Core.Game;
using GoldBox.Data.Cotab;

namespace GoldBox.Core.Tests;

/// <summary>
/// Curse's introduction <c>tpov_0039:0632</c> and START's title menu rules (Core <see cref="CotabIntro"/>,
/// <see cref="CotabTitle"/>; docs/re/cotab-start-menu.md section 1, section 1a). The pages' times are DOSBox-X's (s117: 5, 10, 10 and
/// 10 seconds, the menu's time-out 30 and 10 seconds).
/// </summary>
public class CotabIntroTests
{
    private static TimeSpan S(double s) => TimeSpan.FromSeconds(s);

    [Fact]
    public void The_pages_run_five_ten_ten_and_ten_seconds()
    {
        int tunes = 0;
        var intro = new CotabIntro { Tune = () => tunes++ };
        intro.Advance(S(0));
        Assert.Equal(CotabIntroStep.Logo, intro.Step);
        intro.Advance(S(4.99));
        Assert.Equal(CotabIntroStep.Logo, intro.Step);
        intro.Advance(S(5));
        Assert.Equal(CotabIntroStep.Title, intro.Step);
        intro.Advance(S(14.99));
        Assert.Equal(CotabIntroStep.Title, intro.Step);
        Assert.Equal(0, tunes);
        intro.Advance(S(15));
        Assert.Equal(CotabIntroStep.TitleNames, intro.Step);
        Assert.Equal(1, tunes); // tune 12 starts with block 4
        intro.Advance(S(25));
        Assert.Equal(CotabIntroStep.Credits, intro.Step);
        intro.Advance(S(34.99));
        Assert.Equal(CotabIntroStep.Credits, intro.Step);
        intro.Advance(S(35));
        Assert.Equal(CotabIntroStep.Done, intro.Step);
        Assert.Equal(1, tunes);
    }

    [Fact]
    public void A_long_frame_runs_through_every_page_once()
    {
        int tunes = 0;
        var intro = new CotabIntro { Tune = () => tunes++ };
        intro.Advance(S(0));
        intro.Advance(S(100));
        Assert.Equal(CotabIntroStep.Done, intro.Step);
        Assert.Equal(1, tunes);
    }

    [Fact]
    public void A_key_ends_one_page_and_the_next_waits_its_whole_time()
    {
        // root:6952 empties the key buffer after each wait (PoR's flush does nothing and one key ends its whole intro)
        var intro = new CotabIntro();
        intro.Advance(S(0));
        intro.Key(S(1));
        Assert.Equal(CotabIntroStep.Title, intro.Step);
        intro.Advance(S(10.99));
        Assert.Equal(CotabIntroStep.Title, intro.Step);
        intro.Advance(S(11));
        Assert.Equal(CotabIntroStep.TitleNames, intro.Step);
        intro.Key(S(12));
        Assert.Equal(CotabIntroStep.Credits, intro.Step);
        intro.Key(S(12.5));
        Assert.Equal(CotabIntroStep.Done, intro.Step);
        intro.Key(S(13));
        Assert.Equal(CotabIntroStep.Done, intro.Step);
    }

    [Fact]
    public void Under_the_Amiga_art_the_Amiga_page_follows_the_credits_for_ten_seconds()
    {
        // h0:21242: after the credits' wait, TITLE.TLB tile 5 and h0:20e88(10)
        var intro = new CotabIntro(amigaPage: true);
        intro.Advance(S(0));
        intro.Advance(S(35));
        Assert.Equal(CotabIntroStep.AmigaCredits, intro.Step);
        intro.Advance(S(44.99));
        Assert.Equal(CotabIntroStep.AmigaCredits, intro.Step);
        intro.Advance(S(45));
        Assert.Equal(CotabIntroStep.Done, intro.Step);
        var key = new CotabIntro(amigaPage: true);
        key.Advance(S(0));
        key.Advance(S(36));
        key.Key(S(37)); // a key ends the page
        Assert.Equal(CotabIntroStep.Done, key.Step);
        Assert.Equal(TimeSpan.FromSeconds(10), CotabIntro.Length(CotabIntroStep.AmigaCredits));
    }

    [Fact]
    public void Without_the_intro_letter_only_the_logo_shows()
    {
        int tunes = 0;
        var intro = new CotabIntro(full: false) { Tune = () => tunes++ };
        intro.Advance(S(0));
        Assert.Equal(CotabIntroStep.Logo, intro.Step);
        intro.Advance(S(5));
        Assert.Equal(CotabIntroStep.Done, intro.Step);
        Assert.Equal(0, tunes);
        var keyed = new CotabIntro(full: false);
        keyed.Key(S(1));
        Assert.Equal(CotabIntroStep.Done, keyed.Step);
    }

    [Fact]
    public void The_credit_lines_use_every_text_and_stay_inside_the_frame()
    {
        Assert.Equal(34, CotabIntro.CreditLines.Count);
        Assert.Equal(Enumerable.Range(0, CotabIntro.CreditTexts), CotabIntro.CreditLines.Select(l => l.Text).Distinct().Order());
        Assert.All(CotabIntro.CreditLines, l =>
        {
            Assert.InRange(l.Column, 1, 38);
            Assert.InRange(l.Row, 1, 22);
            Assert.DoesNotContain(l.Row, CotabIntro.CreditDividers);
            Assert.Contains(l.Colour, new byte[] { 10, 11, 14 });
        });
        // no two lines start on the same cell
        Assert.Equal(CotabIntro.CreditLines.Count, CotabIntro.CreditLines.Select(l => (l.Column, l.Row)).Distinct().Count());
    }

    [Theory]
    [InlineData(null, "STING", true)]
    [InlineData("", "STING", true)]
    [InlineData("STING", "STING", false)]
    [InlineData("sting", "STING", true)] // a Pascal string compare: case counts
    [InlineData("STING", null, true)] // no word known (no program): the introduction plays
    public void The_start_word_skips_the_introduction(string? param, string? word, bool plays) =>
        Assert.Equal(plays, CotabTitle.PlaysIntro(param, word));

    [Fact]
    public void The_second_word_is_ParamStr_2()
    {
        Assert.Equal("STING", CotabTitle.ParamStr(" STING  Two three", 1));
        Assert.Equal("Two", CotabTitle.ParamStr(" STING  Two three", 2));
        Assert.Equal("", CotabTitle.ParamStr("STING", 2));
        Assert.Equal("", CotabTitle.ParamStr(null, 1));
        Assert.True(CotabTitle.IsDebugWord("Two", "Two"));
        Assert.False(CotabTitle.IsDebugWord("two", "Two"));
        Assert.False(CotabTitle.IsDebugWord("", ""));
        Assert.False(CotabTitle.IsDebugWord("Two", null));
    }

    [Fact]
    public void The_title_menu_shows_at_start_up_and_after_a_demo_only()
    {
        Assert.Equal(S(30), CotabTitle.TimeOut(startUp: true, afterDemo: false));
        Assert.Equal(S(10), CotabTitle.TimeOut(startUp: false, afterDemo: true));
        Assert.Null(CotabTitle.TimeOut(startUp: false, afterDemo: false));
        Assert.True(CotabTitle.StartsDemo(CotabTitle.Demo));
        Assert.False(CotabTitle.StartsDemo(CotabTitle.Play));
    }

    [CotabFact]
    public void The_program_holds_the_title_menus_words_and_the_credits_texts()
    {
        var texts = CotabProgram.Open(new GoldBox.Data.Games.CotabGameDirectory(CotabData.Dir!))!.Texts();
        string words = texts[CotabTextCatalog.TitleWordsKey];
        var two = words.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(2, two.Length);
        Assert.Equal('P', two[CotabTitle.Play][0]);
        Assert.Equal(CotabTitle.DemoKey, two[CotabTitle.Demo][0]);
        // the prompt and the words fill the 40-column menu line
        Assert.True(texts[CotabTextCatalog.TitlePromptKey].Length + words.Length <= 40);
        Assert.Equal(5, texts[CotabTextCatalog.StartWordKey].Length);
        Assert.Equal(6, texts[CotabTextCatalog.DebugWordKey].Length);
        Assert.NotEqual(texts["PartyMsg.FreeTrainingOn"], texts["PartyMsg.FreeTrainingOff"]);
        for (int i = 0; i < CotabIntro.CreditTexts; i++)
            Assert.True(texts.ContainsKey(CotabTextCatalog.IntroKey + i), "credit text " + i);
        // every line fits its row
        Assert.All(CotabIntro.CreditLines, l => Assert.True(l.Column + texts[CotabTextCatalog.IntroKey + l.Text].Length <= 39));
    }
}

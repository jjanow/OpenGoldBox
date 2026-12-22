using GoldBox.Client.Play;
using GoldBox.Core.Ecl;

namespace GoldBox.Client.Tests;

/// <summary>
/// ECL DAMAGE's lines and its end (GAME.OVR 0x959F, 0x375A–0x37E4), and the after-combat "party destroyed" window
/// (0x6B37): the outcomes (who is named, which key waits come, when the window goes). Rows, colours and pause lengths
/// are the shell's own (s193) and are not pinned here.
/// </summary>
public class DamageScreenTests
{
    private static (ClientPlayer Player, ScriptRunner Runner) Rig()
    {
        var runner = new ScriptRunner();
        var player = new ClientPlayer(runner, () => throw new InvalidOperationException("no memory in this test")) { TypesText = false };
        player.InstallPaging();
        return (player, runner);
    }

    private static EclCharacter Member(string name) => new() { Name = name };

    private static bool Shows(TextWindow text, string word)
    {
        for (int row = 0; row < 25; row++)
        {
            var line = new string(Enumerable.Range(0, 40).Select(c => text.Cell(row, c).Char is var ch && ch != '\0' ? ch : ' ').ToArray());
            if (line.Contains(word))
                return true;
        }
        return false;
    }

    [Fact]
    public void Every_damage_names_the_member_and_ends_with_a_key_wait()
    {
        var (player, runner) = Rig();
        using (runner)
        {
            runner.Start(() =>
            {
                var anna = Member("ANNA");
                player.DamageReport(new EclDamageReport(anna, 1, false));
                player.DamageApplied(anna);
                player.DamageEnd(false);
            });
            Assert.IsType<KeyRequest>(runner.Pending);
            Assert.True(Shows(player.Text, "ANNA"));
            runner.Answer(null);
            Assert.Null(runner.Pending);
            Assert.Null(player.Window);
        }
    }

    [Fact]
    public void A_wipe_shows_the_killed_message_then_waits_for_a_key()
    {
        var (player, runner) = Rig();
        using (runner)
        {
            runner.Start(() => player.DamageEnd(true));
            Assert.False(player.SidePanels); // the killed page alone, no map nor party beside it (s233)
            while (runner.Pending is DelayRequest)
            {
                var w = Assert.IsAssignableFrom<IReadOnlyList<WindowLine>>(player.Window);
                Assert.Contains(w, l => !string.IsNullOrWhiteSpace(l.Text));
                runner.Answer(null);
            }
            Assert.IsType<KeyRequest>(runner.Pending);
            Assert.NotNull(player.Window);
            runner.Answer(null);
            Assert.Null(runner.Pending);
            Assert.Null(player.Window);
        }
    }

    [Fact]
    public void Six_damage_lines_page_with_one_prompt_before_the_sixth()
    {
        var (player, runner) = Rig();
        using (runner)
        {
            runner.Start(() =>
            {
                for (int i = 0; i < 6; i++)
                    player.DamageReport(new EclDamageReport(Member("MEMBER " + i), 200, true));
                player.DamageEnd(true);
            });
            // The sixth line needs a new page: the page prompt comes first.
            Assert.IsType<KeyRequest>(runner.Pending);
            int keys = 0;
            for (int i = 0; i < 20 && runner.Pending is not null; i++)
            {
                if (runner.Pending is KeyRequest)
                    keys++;
                runner.Answer(null);
            }
            Assert.Null(runner.Pending);
            Assert.Equal(2, keys); // the page prompt and the wipe's key wait
        }
    }

    [Fact]
    public void Party_destroyed_after_a_fight_shows_a_title_and_a_message_then_waits()
    {
        var (player, runner) = Rig();
        using (runner)
        {
            runner.Start(() => player.PartyDestroyed(null!));
            Assert.IsType<KeyRequest>(runner.Pending);
            var w = player.Window!;
            Assert.True(w.Count(l => !string.IsNullOrWhiteSpace(l.Text)) >= 2);
            runner.Answer(null);
            Assert.Null(runner.Pending);
            Assert.Null(player.Window);
        }
    }

    [Fact]
    public void The_party_list_is_drawn_after_the_hit_not_before()
    {
        // 0x959F: the line (0x96B0), the hit (START 0x2DC8), the blank and the party list (0x96DD). DOSBox-X s60: at
        // the sixth line's page prompt the fifth member already shows 0 HP in red; the Client took the list one line late.
        var party = new EclParty();
        var anna = new EclCharacter { Name = "ANNA", [EclPartyRules.Hp] = 9, [EclPartyRules.InPlay] = 1 };
        party.Members.Add(anna);
        party.CurrentIndex = 0;
        var memory = new EclMemory { Party = party };
        var runner = new ScriptRunner();
        var player = new ClientPlayer(runner, () => memory) { TypesText = false };
        player.InstallPaging();
        using (runner)
        {
            var rules = new EclPartyRules(memory, _ => 0);
            rules.Damaged += player.DamageReport;
            rules.DamageApplied += player.DamageApplied;
            player.ReleaseRosterNames();
            runner.Start(() => rules.Apply(anna, 4));
            Assert.Null(runner.Pending);
            Assert.Equal(5, player.RosterAsDrawn(anna)[EclPartyRules.Hp]);
            Assert.True(player.PositionLineErased);
        }
    }
}

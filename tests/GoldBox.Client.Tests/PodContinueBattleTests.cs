using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Pod;
using GoldBox.Data.Pod;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace GoldBox.Client.Tests;

/// <summary>
/// s186 lane U: PoD's end-of-round question <c>tpov_005f:0fdc</c> (DS:2A6E "continue battle? ", the yes / no
/// <c>tpov_0108:2254</c> opening on DS:5363 No) on the Client: the gate fight (save <c>dragons</c>) with the enemies
/// taken out of play at round 1's end (its clock), every member on Quick, so that end asks it; the key Y answers Yes.
/// </summary>
[Collection("PodHostScreens")] // PodClientWiring.Attach sets the host's static hooks
public class PodContinueBattleTests
{
    /// <summary>s187 lane K: the same by keyboard Y, the pad's route (left onto Yes, then A = Confirm) and a click on YES
    /// (row 24 after the prompt); each answers Yes and the question comes again at the next round's end.</summary>
    [Theory]
    [InlineData("key")]
    [InlineData("pad")]
    [InlineData("click")]
    public void The_continue_question_is_PoDs_and_Y_answers_yes(string how)
    {
        if (!PodData.Present || PodRig.Fixture("saves", "dragons", "SAVGAMA.PTY") is not { } pty)
            return;
        using var r = new PodRig(pty, rate: 40); // about 60 s of fight delays
        var (runner, screen) = (r.Runner, r.Screen);
        var run = PodHostScreens.RunFight!;
        Fight? fight = null;
        int rounds = -1;
        PodHostScreens.RunFight = f =>
        {
            fight = f;
            foreach (var c in f.List)
                if (c[FightRules.Hostile] != 1)
                    c[0x1F0] = 1; // Quick
            var minute = f.MinutePassed;
            f.MinutePassed = () =>
            {
                minute?.Invoke();
                foreach (var c in f.List) // round 1's end (the clock, before the team count): the enemies gone
                    if (c[FightRules.Hostile] == 1)
                        c[FightRules.InPlay] = 0;
            };
            run(f);
            rounds = f.State.RoundCounter;
        };
        void Step(Keys? key = null, GameAction? action = null) => r.Step(action, key);
        try
        {
            // the limit only catches a hang
            var end = DateTime.UtcNow.AddSeconds(240);
            ChoiceRequest? question = null;
            var seen = new List<string>();
            while (question is null)
            {
                Assert.True(DateTime.UtcNow < end, $"waiting for the question, pending {runner.Pending}, fight {fight is not null}, rounds {rounds}, seen {string.Join(",", seen.Distinct())}");
                if (runner.Pending is { } pp) seen.Add(pp.GetType().Name + (pp is ChoiceRequest cq ? ":" + cq.MenuPrompt + "/" + string.Join(" ", cq.Items) : ""));
                if (runner.Pending is ChoiceRequest { MenuPrompt: not null } c && fight is not null && c.Items.Count == 2)
                    question = c;
                else
                    Step(runner.Pending is KeyRequest or ChoiceRequest ? Keys.Enter : null);
                Step();
                Thread.Sleep(2);
            }
            Assert.Equal("CONTINUE BATTLE? ", question.MenuPrompt?.ToUpperInvariant()); // DS:2A6E, not the fallback "FIGHT ON:"
            Assert.Equal(1, question.Selected); // DS:5363: No lit
            switch (how)
            {
                case "key":
                    Step(Keys.Y);
                    break;
                case "pad": // the d-pad's left and A arrive as these actions
                    Step(action: GameAction.MenuLeft);
                    Step();
                    Step(action: GameAction.Confirm);
                    break;
                default: // YES at column 17 of row 24 ("continue battle? " is 17 characters)
                    Step(action: screen.MapClick(new ScreenClick(17 * 8 + 4, 24 * 8 + 4, false)));
                    break;
            }
            Step();
            Assert.NotSame(question, runner.Pending);
            // Yes: the fight goes on (done cleared), so the next round's end asks again; No would end it
            end = DateTime.UtcNow.AddSeconds(240);
            while (!(runner.Pending is ChoiceRequest { MenuPrompt: not null } again && !ReferenceEquals(again, question)))
            {
                Assert.True(DateTime.UtcNow < end, $"waiting for the second question, pending {runner.Pending}, rounds {rounds}");
                Assert.Equal(-1, rounds); // the fight has not ended
                Step();
                Thread.Sleep(2);
            }
            Assert.True(fight!.State.RoundCounter >= 2);
        }
        finally
        {
            PodHostScreens.RunFight = null;
        }
    }
}

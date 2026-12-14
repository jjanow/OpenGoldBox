using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Pod;

namespace GoldBox.Core.Tests;

/// <summary>
/// The PoD fight's View and the AI turn's key check on the host (lane I, s185): the turn menu's View
/// (<c>tpov_005f:09c4</c> → <c>tpov_00aa:0c9d</c> with the game mode 5) runs PoD's own View page, not SotSB's (whose
/// money field PoD's record lacks); the AI turn's key check <c>tpov_0062:10d1</c> reads the host's key, so space puts
/// an all-Quick party back under the player.
/// </summary>
[Collection("PodHostScreens")] // the static fight hooks (RunFight / AiKey / FightPage)
public class PodFightViewTests
{
    private static bool HaveSave() =>
        PodFightHostingTests.Fixture(Path.Combine("pod", "dosbox-v1.10", "saves", "dragons", "SAVGAMA.PTY")) is not null;

    [PodFact]
    public void Fight_view_runs_pods_view_page_in_mode_5()
    {
        if (!HaveSave())
            return;
        var player = new PodGameTests.QueuePlayer();
        var g = PodFightHostingTests.FromSave("dragons", player);
        var program = PodProgram.Open(PodData.Dir!)!;
        var hooks = g.Hooks;
        PodHostScreens.AttachItems(hooks, program);
        Assert.NotNull(hooks.FightView);
        var member = g.Memory.Party!.Members.First(m => m.Word(0x14B) + m.Word(0x14D) + m.Word(0x14F) > 0 && m.Items.Count > 0);
        // the explore View offers Trade for a member with money; the fight's (mode 5) does not
        player.Answers.Enqueue(99); // past the end: Exit
        g.Memory.Party.CurrentIndex = g.Memory.Party.Members.IndexOf(member);
        hooks.View!(g);
        string explore = player.Log.Last(l => l.StartsWith("menu ", StringComparison.Ordinal));
        var pages = new List<bool>();
        PodHostScreens.FightPage = pages.Add;
        Fight? seen = null;
        bool? done = null;
        bool modeKept = false;
        PodHostScreens.RunFight = f =>
        {
            if (seen is not null)
                return;
            seen = f;
            Assert.NotNull(f.PodView); // the turn menu's View goes to the host's page
            player.Answers.Enqueue(99);
            byte before = g.Memory.GameMode;
            done = f.PodView!(member);
            modeKept = g.Memory.GameMode == before; // DS:880C is the host's again after the page
        };
        try
        {
            g.Begin();
        }
        finally
        {
            PodHostScreens.RunFight = null;
            PodHostScreens.FightPage = null;
        }
        Assert.NotNull(seen);
        Assert.False(done);
        Assert.Equal([true, false], pages);
        string fight = player.Log.First(l => l.StartsWith("menu ", StringComparison.Ordinal) && !ReferenceEquals(l, explore) && player.Log.IndexOf(l) > player.Log.IndexOf(explore));
        var trade = PodTownScreens.Words(a => program.Program.Ds[a & 0xFFFF], PodTownScreens.ViewWords)[PodTownScreens.ViewTrade];
        Assert.Contains(trade, explore.Split('/', ' '));
        Assert.DoesNotContain(trade, fight.Split('/', ' '));
        Assert.True(modeKept);
    }

    [PodFact]
    public void Ai_turn_key_space_puts_an_all_quick_party_back_under_the_player()
    {
        if (!HaveSave())
            return;
        var player = new PodGameTests.QueuePlayer();
        var g = PodFightHostingTests.FromSave("dragons", player);
        var party = g.Memory.Party!.Members.ToList();
        int reads = 0;
        Fight? seen = null;
        // the fight start drops a waiting key (the first read); the next read is space
        PodHostScreens.AiKey = () => ++reads == 3 ? (byte)0x20 : (byte)0;
        PodHostScreens.RunFight = f =>
        {
            if (seen is not null)
                return;
            seen = f;
            foreach (var m in party)
                m[0x1F0] = 1; // every member on Quick
            f.Run();
        };
        try
        {
            g.Begin();
        }
        finally
        {
            PodHostScreens.RunFight = null;
            PodHostScreens.AiKey = null;
        }
        Assert.NotNull(seen);
        Assert.True(reads >= 3);
        Assert.All(party, m => Assert.Equal(0, m[0x1F0])); // tpov_0062:10d1: +0x1F0 := 0 for every member
    }

    private sealed class Wrapped(IFightMoves inner) : IFightMoves, IFightMovesWrapper
    {
        public IFightMoves Inner { get; } = inner;
        public StepResult Step(Fight fight, EclCharacter c, int direction) => Inner.Step(fight, c, direction);
        public bool Flee(Fight fight, EclCharacter c) => Inner.Flee(fight, c);
        public void StepCotab(Fight fight, EclCharacter c, int direction) => Inner.StepCotab(fight, c, direction);
    }

    /// <summary>s185: under the Client's wrapped moves (<c>CombatChooser</c>'s shown moves) PoD's AI found no
    /// <see cref="FightMoves"/>, so nobody stepped or attacked; the gate fight ran to the round limit with every monster
    /// standing and the summary gave 0 experience points. Through <see cref="Fight.OwnMoves"/> the fight is fought (the
    /// headless run of this save kills or routs every hostile within 7..10 rounds) and the share is above 0.</summary>
    [PodFact]
    public void Wrapped_moves_still_let_pods_ai_fight_and_the_share_is_paid()
    {
        if (!HaveSave())
            return;
        var player = new PodGameTests.QueuePlayer();
        var g = PodFightHostingTests.FromSave("dragons", player);
        Fight? seen = null;
        PodHostScreens.RunFight = f =>
        {
            if (seen is not null)
                return;
            seen = f;
            f.Moves = new Wrapped(f.Moves);
            f.Run();
        };
        try
        {
            g.Begin();
        }
        finally
        {
            PodHostScreens.RunFight = null;
        }
        Assert.NotNull(seen);
        Assert.Equal(0, seen!.State.TeamCount[1]); // no hostile left standing (before the fix: 19, round limit 16)
        Assert.True(seen.State.RoundLimit > 16);   // attacks were made (each sets the limit to round + 15)
        Assert.True(PodHostScreens.LastAfterCombat!.Share > 0);
    }
}

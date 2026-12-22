using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;

namespace GoldBox.Client.Tests;

/// <summary>Death Knights' temple, vault and after-combat screens driven headless with scripted answers on its own records (no
/// window, no game files). The rules behind them: DkkTownProgramTests.</summary>
public class DkkTownScreenTests
{
    /// <summary>Answers choices and lists from a queue; key waits, windows and delays pass with null.</summary>
    private sealed class Script(params object?[] answers)
    {
        private readonly Queue<object?> _answers = new(answers);
        public List<PlayerRequest> Asked { get; } = [];

        public object? Ask(PlayerRequest r)
        {
            Asked.Add(r);
            if (r is not (ChoiceRequest or ListRequest))
                return null;
            return _answers.Count > 0 ? _answers.Dequeue() : throw new InvalidOperationException($"no answer left for {r}");
        }

        public int Left => _answers.Count;
    }

    private static EclCharacter Member(string name)
    {
        var c = new EclCharacter(new byte[436], 436, CreatureLayout.Dkk) { Name = name };
        c[CreatureField.InPlay] = 1;
        c[CreatureField.Race] = 6;
        return c;
    }

    private static EclParty Party(params EclCharacter[] members)
    {
        var p = new EclParty { CurrentIndex = 0 };
        p.Members.AddRange(members);
        return p;
    }

    private static TradeContext Trade(Script s, EclParty p) => new()
    {
        Dialog = new Dialog(s.Ask, new TextWindow()) { SotsbMemberKeys = () => true },
        Text = new GameText(),
        Party = p,
        Pool = new uint[7],
        Treasure = [],
        Random = _ => 0,
        Cotab = true,
        CokItemRules = true,
        Dkk = true,
        CotabRecalculate = _ => { },
        Effects = new EffectHandlers(_ => 0) { List = () => p.Members, CurrentCharacter = () => p.Current, Cotab = true, Cok = true, Dkk = true },
    };

    [Fact]
    public void The_temple_heals_for_free_and_its_list_has_eleven_rows()
    {
        var s = new Script(new ListAnswer(0, 2), new ListAnswer(-1, 0)); // Cure Light Wounds, then leave
        var c = Member("ANNA");
        c.HpMax = 20;
        c.Hp = 5;
        c.SetWord(CreatureField.Steel, 77);
        GoldBox.Core.Shell.ShellTemple.Heal(Trade(s, Party(c)) is var t ? t.Dialog : null!, VenueScreens.TempleVenueOf(t));
        Assert.Equal(6, c.Hp); // 1d8 with every draw 0
        Assert.Equal(77, c.Word(CreatureField.Steel));
        Assert.Equal(11, s.Asked.OfType<ListRequest>().First().Rows.Count);
        Assert.Equal(0, s.Left);
    }

    [Fact]
    public void The_vault_menu_offers_take_and_items_only_with_something_there()
    {
        var s = new Script(-1);
        VenueScreens.DkkVault(Trade(s, Party(Member("ANNA"))));
        var empty = s.Asked.OfType<ChoiceRequest>().Last().Items;
        Assert.DoesNotContain("TAKE", empty);
        Assert.Contains("VIEW", empty);
        Assert.Contains("EXIT", empty);

        s = new Script(-1);
        var t = Trade(s, Party(Member("ANNA")));
        t.Pool[5] = 2; // gems
        VenueScreens.DkkVault(t);
        Assert.Contains("TAKE", s.Asked.OfType<ChoiceRequest>().Last().Items);
    }

    [Fact]
    public void An_item_deposited_in_the_vault_goes_onto_its_list()
    {
        var c = Member("ANNA");
        var kept = new byte[0x3F];
        kept[0x2E] = 0x0A;
        c.Items.Add(kept);
        var probe = new Script(new ListAnswer(-1, 0));
        CharacterView.Items(Trade(probe, Party(c)), Venue.Vault);
        var actions = probe.Asked.OfType<ListRequest>().First().Actions!.ToList();
        int deposit = actions.IndexOf("DEPOSIT");
        Assert.True(deposit >= 0, string.Join(' ', actions));

        var s = new Script(new ListAnswer(deposit, 0), new ListAnswer(-1, 0));
        var t = Trade(s, Party(c));
        CharacterView.Items(t, Venue.Vault);
        Assert.Empty(c.Items);
        Assert.Equal(kept, Assert.Single(t.Treasure));
    }

    /// <summary>ClientPlayer is the fight host's ICombatRunner: $4D00 = 1 reaches its vault, which loads the game's vault, and
    /// keeps it when the player leaves; the pool is empty after.</summary>
    [Fact]
    public void The_games_vault_is_loaded_and_kept_through_the_combat_runner()
    {
        var memory = new EclMemory(profile: EclProfiles.Dkk110) { Party = Party(Member("ANNA")) };
        (uint[] Money, int Items)? kept = null;
        string? name = null, line = null;
        var runner = new ScriptRunner();
        var player = new ClientPlayer(runner, () => memory)
        {
            DkkVaultRead = () => ([10, 2, 1], [new byte[0x3F]]),
            DkkVaultStore = (money, items) => kept = (money, items.Count),
            PositionLineSource = () => "7,5 N 00:18",
        };
        var state = new EncounterState();
        ICombatRunner combat = player;
        var run = Task.Run(() => combat.DkkVault(state));
        var stop = DateTime.UtcNow.AddSeconds(20);
        while (!run.IsCompleted && DateTime.UtcNow < stop)
        {
            if (runner.Pending is ChoiceRequest)
            {
                (name, line) = (player.VaultName, player.DrawnPositionLine);
                runner.Answer(-1);
            }
            Thread.Sleep(5);
        }
        Assert.True(run.IsCompletedSuccessfully, run.Exception?.ToString() ?? $"waits on {runner.Pending}");
        // tpov_00cf:2db0 mode 7: the loaded picture whatever the view, the bank's name under it, the position line drawn.
        Assert.Equal("THE BANK", name);
        Assert.Equal("7,5 N 00:18", line);
        Assert.Null(player.VaultName);
        memory.Write(memory.Profile.Cells.ViewFlag, 1);
        Assert.True(EncounterHost.VenueDrawsPicture(memory));
        Assert.NotNull(kept);
        Assert.Equal([10u, 2u, 1u], kept.Value.Money);
        Assert.Equal(1, kept.Value.Items);
        Assert.All(state.Money, v => Assert.Equal(0u, v));
        Assert.Empty(state.TreasureItems);
    }
}

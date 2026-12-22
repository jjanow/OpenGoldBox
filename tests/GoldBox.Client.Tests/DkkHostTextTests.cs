using System.Reflection;
using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Data.Dkk;
using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Dkk;
using GoldBox.Data.Por;

namespace GoldBox.Client.Tests;

/// <summary>Death Knights' text opcodes (WAITKEY, JOURNAL, CLEARTEXT) from the script engine's host down to the Client: every host in
/// between must pass them on, since the interface's own bodies do nothing.</summary>
public sealed class DkkHostTextTests
{
    private static readonly Lazy<string> ModuleDir =
        new(() => TestImportCache.Import("dkk-module", DkkData.Dir!, importer: (g, o) => DkkImporter.Import(g, o)).Dir);

    /// <summary>Members of <see cref="IEclHost"/> only Pools of Darkness' engine calls, whose host stands alone (PodGameHost).</summary>
    private static bool PodOnly(string name) => name.StartsWith("Pod", StringComparison.Ordinal);

    [Theory]
    [InlineData(typeof(AreaHost))]
    [InlineData(typeof(EncounterHost))]
    [InlineData(null)] // PorGame's forwarding host
    public void A_host_in_the_chain_leaves_no_default_body(Type? host)
    {
        host ??= typeof(PorGame).GetNestedType("ForwardingHost", BindingFlags.NonPublic)!;
        var map = host.GetInterfaceMap(typeof(IEclHost));
        var silent = map.InterfaceMethods.Where((m, i) => !m.IsStatic && !PodOnly(m.Name) && map.TargetMethods[i]?.DeclaringType is not { IsInterface: false })
            .Select(m => m.Name).ToList();
        Assert.Empty(silent);
    }

    [DkkFact]
    public void Wait_key_and_journal_reach_the_player_through_the_games_own_host()
    {
        using var runner = new ScriptRunner();
        var content = GameModule.OpenContent(ModuleDir.Value);
        PorGame? game = null;
        var player = new ClientPlayer(runner, () => game!.Memory) { Resources = ClientResources.Load(content), Game = () => game };
        game = PorGame.LoadDkkSave(content, PorViewArt.Load(content), Path.Combine(ModuleDir.Value, "saves", "a.json"),
            new PorPlayer(player, player, player, player, QuickFight: true, Qol: player.Qol), 1);
        player.Journal.Where = () => JournalPlace.Of(game);
        IEclHost host = game.Vm.Host;

        runner.Start(() =>
        {
            host.Journal(42);
            host.WaitKey();
        });
        for (int i = 0; i < 500 && runner.Pending is DelayRequest; i++) // the line is typed
            runner.Answer(null);
        var key = Assert.IsType<ChoiceRequest>(runner.Pending);
        Assert.Contains("continue", Assert.Single(key.Items), StringComparison.OrdinalIgnoreCase);
        string Shown() => string.Join(' ', player.Text.WindowLines().Select(l => l.Text.Trim())).ToUpperInvariant();
        Assert.Contains("THIS IS RECORDED AS JOURNAL ENTRY 42.", Shown());
        Assert.Contains(player.Journal.Entries, e => e.Number == 42);
        runner.Answer(0);
        Assert.Null(runner.Pending);
        Assert.Contains("JOURNAL ENTRY 42.", Shown()); // only the prompt's row is blanked
        host.ClearTextWindow();
        Assert.Equal("", Shown().Trim());
    }
}

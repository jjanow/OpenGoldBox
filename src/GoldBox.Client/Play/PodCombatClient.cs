using GoldBox.Client.Screens;
using GoldBox.Core.Game;
using GoldBox.Data.Pod;

namespace GoldBox.Client.Play;

/// <summary>
/// A PoD fight on the Client (docs/re/pod-combat.md "Hosting"): the host's fight hook (<see cref="PodHostScreens.Fight"/>,
/// PoD <c>tpov_005f:010e</c>) gets the Client's combat chooser, so party members not on Quick get the combat menu, and
/// runs the rounds on the logic thread while <see cref="Screen"/> (the shared combat screen, SotSB's path) shows them and
/// answers the menu with keyboard, mouse or pad. The PoD drawing (VGA icons <c>tpov_013e</c>, the view <c>tpov_0135</c>)
/// goes through <see cref="CombatArt"/> where the content gives the pictures.
/// </summary>
public sealed class PodCombatClient
{
    public CombatView View { get; } = new();
    public CombatChooser Chooser { get; }
    public CombatScreen Screen { get; }
    public PodCombatDrawer Drawer { get; }

    /// <summary>The fights run on this Client (the smoke check's record).</summary>
    public int Fights { get; private set; }

    public PodCombatClient(PodGame game, ScriptRunner runner, Core.Explore.TextFont font)
    {
        // The module's texts: the fight's messages and the item name words (Item.WordN). PoD's item naming
        // tpov_00ec:0484 is not ported: SotSB's composition stands in [?].
        var keyed = game.Content.ModuleTexts();
        Func<int, string?> word = keyed is null ? _ => null
            : w => keyed.TryGetValue(Data.Cotab.CotabTextCatalog.ItemWordKey + w, out var t) ? t : w is >= 1 and <= 255 ? "" : null;
        var resources = new ClientResources
        {
            Texts = keyed is null ? new() : new(keyed),
            CombatTexts = new CombatText(keyed),
            ItemWord = word,
            SotsbItemNames = true,
        };
        Chooser = new CombatChooser(runner.Ask, View)
        {
            Typing = () => game.Memory.TypesText,
            Resources = () => resources,
            Text = resources.CombatTexts,
            // The turn menu's words DS:2F8C (tpov_005f:0de4) and its speed menu's DS:2F11 (tpov_005f:15d0)
            PodMenuWords = CombatChooser.PodWords(keyed?.GetValueOrDefault("PodCombat.Menu"), 12),
            PodSpeedWords = CombatChooser.PodWords(keyed?.GetValueOrDefault("PodCamp.Speed"), 3),
        };
        Drawer = new PodCombatDrawer(game,
            (name, id) => game.Content is Data.Module.GameModule m ? m.ArtData(name, id) : null,
            PodClientWiring.View is { } v ? v.LoadColours : null);
        Screen = new CombatScreen(View, new CombatArt(), font, runner, Chooser.Text, word)
        {
            SotsbItemNames = true,
            MapDrawer = Drawer.Draw,
        };
        PodHostScreens.Chooser = Chooser;
        PodHostScreens.RunFight = Run;
        PodHostScreens.AiKey = Screen.TakeAiKey; // the AI turn's key check tpov_0062:10d1
        PodHostScreens.FightPage = up => Volatile.Write(ref _pageUp, up);
    }

    private bool _pageUp;

    /// <summary>The fight's screen shows and answers: a fight is attached and no page of the fight's View
    /// (<c>tpov_00aa:0c9d</c>, <see cref="PodHostScreens.FightView"/>) is up; while one is, the explore screen's page and
    /// menu path answers it.</summary>
    public bool Showing => Screen.Active && !Volatile.Read(ref _pageUp);

    /// <summary>The rounds on the logic thread: the view and the menu attached around <see cref="Fight.Run"/>.</summary>
    public void Run(Fight fight)
    {
        Fights++;
        int speed = fight.Memory.GameSpeed;
        View.Speed = (byte)(speed <= 9 ? speed : 0);
        View.Dungeon = FightPlacement.PodDungeonArena(fight.Memory);
        Chooser.BattleBegins(fight.Program);
        Chooser.Attach(fight);
        try
        {
            fight.Run();
        }
        finally
        {
            Chooser.Detach(fight);
            fight.Memory.GameSpeed = View.Speed;
        }
    }
}

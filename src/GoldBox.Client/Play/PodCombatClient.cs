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
        var keyed = PodAimTexts(game.Content.ModuleTexts());
        Func<int, string?> word = keyed is null ? _ => null
            : w => keyed.TryGetValue(Data.Cotab.CotabTextCatalog.ItemWordKey + w, out var t) ? t : w is >= 1 and <= 255 ? "" : null;
        var spellNames = game.Content.ModuleSpellNames();
        var resources = new ClientResources
        {
            Texts = keyed is null ? new() : new(keyed),
            CombatTexts = new CombatText(keyed),
            ItemWord = word,
            SotsbItemNames = true,
            // the fight's spell lists and lines: the module's names (DS:53CD + 0x23·id, as camp Cast's; s186, was "SPELL n")
            SpellName = id => spellNames is { } sn && id >= 1 && id <= sn.Count && sn[id - 1] is { Length: > 0 } nm ? nm : null,
        };
        Chooser = new CombatChooser(runner.Ask, View)
        {
            Typing = () => game.Memory.TypesText,
            TypeUnitMs = 3, // root:4bd3: Delay(global byte 0x11 × 3) a glyph (PoR's 10 typed PoD's fight lines 3.3 times slower)
            Resources = () => resources,
            Text = resources.CombatTexts,
            // The turn menu's words DS:2F8C (tpov_005f:0de4) and its speed menu's DS:2F11 (tpov_005f:15d0)
            PodMenuWords = CombatChooser.PodWords(keyed?.GetValueOrDefault("PodCombat.Menu"), 12),
            PodSpeedWords = CombatChooser.PodWords(keyed?.GetValueOrDefault("PodCamp.Speed"), 3),
            PodYesNo = true,
            SpellName = resources.SpellName, // the spell list and the SPELL: line read the chooser's (CombatItemScreens)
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

    /// <summary>The shared aim's texts from PoD's own lines: Aim's menu DS:3006 (PoD <c>tpov_00a1:2abb</c>: Next Prev
    /// Manual Target Center Exit) and its prompt DS:2A1C, the walk's prompt DS:2A45 (<c>:2de8</c>, whose words DS:302F
    /// are Aim's Target and Exit); the range line and the ally question are the catalogue's own keys.</summary>
    public static IReadOnlyDictionary<string, string>? PodAimTexts(IReadOnlyDictionary<string, string>? keyed)
    {
        if (keyed is null)
            return null;
        var t = new Dictionary<string, string>(keyed);
        if (CombatChooser.PodWords(keyed.GetValueOrDefault("PodCombat.AimMenu"), 6) is { } w)
        {
            t["CombatMsg.AimNextPrevManual"] = string.Join(' ', w[..3]);
            t["CombatMsg.Target"] = w[3];
            t["CombatMsg.AimCenterExit"] = string.Join(' ', w[4..]);
        }
        if (keyed.TryGetValue("PodCombat.AimPrompt", out var prompt))
            t["CombatMsg.AimPrompt"] = prompt;
        if (keyed.TryGetValue("PodCombat.WalkPrompt", out var walk))
            t["CombatMsg.UseCursorKeys"] = walk;
        return t;
    }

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
        fight.PodTurn.Noticed = Chooser.Notice; // turn undead's lines (PoD tpov_00a1:10d8), the menu's and the AI's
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

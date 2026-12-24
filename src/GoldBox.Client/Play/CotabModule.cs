using System.Globalization;
using GoldBox.Characters;
using GoldBox.Client.Screens;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using CotabTextCatalog = GoldBox.Data.Cotab.CotabTextCatalog;
using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Por;

namespace GoldBox.Client.Play;

/// <summary>
/// Curse of the Azure Bonds in the shell (PLAN step 1, G6): its start menu tpov_00a7:01cc (<see cref="PartyMenuFlow"/>'s
/// <c>Cotab</c> hooks) on the same screen as PoR's party menu and as its hall (PROGRAM 0), a save into play on the game host
/// (<see cref="PorGame.FromCotabSave"/>), an <c>--area</c> jump (<see cref="PorGame.EnterCotab"/>), its introduction
/// tpov_0039:0632 and the start menu again after the area loop.
/// </summary>
public class CotabModule : PorFamilyModule
{
    private readonly string? _cotabDirectory;
    private readonly Func<CotabProgram?> _programOf;
    // Curse's recalculations behind ADDNPC and the loader (CotabVmHooks) read Curse's program: --cotab DIR. Without it,
    // the recalculations' tables come from the content (a module imported since s117, or the folder):
    // CotabProgram.FromContent; the menu's Create, Modify and Train still need --cotab.
    private readonly Lazy<CotabProgram?> _program;
    private readonly Lazy<CotabProgram?> _recalc;
    private IReadOnlyDictionary<string, string> _texts = new Dictionary<string, string>();
    // The next new game's start (tpov_0060:0054 at start-up; tpov_0060:06e5 after an area loop).
    private CotabStartState _next = CotabStartState.StartUp;
    // The title menu (Play / Demo) before the next start menu: START's main program shows it at start-up and after a
    // demo run (root:017f, root:02d1), by its time-out; null: none.
    private TimeSpan? _title = CotabTitle.TimeOut(startUp: true, afterDemo: false);

    public CotabModule(IGameContent content, string? cotabDirectory, Func<CotabProgram?> programOf) : base(content)
    {
        _cotabDirectory = cotabDirectory;
        if (Gateway)
            _title = null;
        _programOf = programOf;
        _program = new Lazy<CotabProgram?>(programOf);
        _recalc = new Lazy<CotabProgram?>(() => _program.Value ?? GoldBox.Characters.CotabProgram.FromContent(content));
    }

    /// <summary>The game is Gateway to the Savage Frontier, the same program with its own rules here and there.</summary>
    protected virtual bool Gateway => false;

    /// <summary>The next new game's start.</summary>
    protected void NextStart(CotabStartState start) => _next = start;

    public override void UseEffectLabels() =>
        EffectLabels.UseCotab(Content.RulesTables()?.Spells?.Spells, Content.ModuleSpellNames()); // the info panels' names

    public override Action<EclVm>? ConfigureVm
    {
        get
        {
            var recalc = _recalc.Value;
            return vm =>
            {
                if (recalc is not null)
                    CotabVmHooks.Attach(vm, recalc);
                else
                    vm.Diagnostics.Add("Curse's record recalculations (ADDNPC, the loader) need its tables: re-import the module (goldbox-import cotab) or start with --cotab DIR");
            };
        }
    }

    protected override void WireMenus()
    {
        var w = W;
        var player = w.Player;
        var texts = new PartyMenuTexts(w.Program, player.Resources);
        var moduleTexts = Content.ModuleTexts() ?? new Dictionary<string, string>();
        _texts = moduleTexts;
        CotabMenuHooks Hooks(CotabStartState start) => new()
        {
            NewGame = (party, st) => w.Use(PorGame.CotabNewGame(Content, w.Art, party, w.Who, w.Seed, st)),
            Load = slot =>
            {
                var g = PorGame.LoadCotabSave(Content, w.Art, w.SlotPath(slot), w.Who, w.Seed);
                w.Use(g);
                return g;
            },
            Save = (slot, g) => player.SaveCotab(slot, g, "menu"),
            RosterFolder = w.CotabRoster,
            Texts = moduleTexts,
            Start = start,
            Program = _program.Value,
            TitleTimeOut = _title,
            Gtsf = Gateway,
        };
        MakeFlow = () => new PartyMenuFlow(w.Runner.Ask, texts, null, null, w.Roster, w.Seed)
        {
            AddFrom = w.AddFrom,
            CharacterImport = player.Features.CharacterImport, // features.characterImport (step 18c)
            Qol = player.Qol,
            Cotab = Hooks(_next),
            ProgramWord = () => player.ProgramWord,
            SaveSlots = w.Slots,
            Saves = player.Saves,
            SaveGame = (slot, party, g) => g is null ? texts.NotBuilt("SAVE") : player.SaveCotab(slot, g, "menu"),
            Highlight = w.Highlight,
            Resources = player.Resources,
        };
        HallFlow = MakeFlow();
        var hf = HallFlow;
        // The camp's Alter Icon (tpov_009d:1dcd) runs the same icon editor tpov_00a7:3ec6 on the current character.
        player.IconEditor = hf.EditIcon;
        // PROGRAM 0: the same menu routine on the running game (Train and H offered while $7EA8 is set).
        if (_cotabDirectory is { } endDir && new CotabGameDirectory(endDir).Find("GAME.OVR") is { } ovrPath)
        {
            var ovr = File.ReadAllBytes(ovrPath);
            player.CotabEndText = off => CotabEndGame.Text(ovr, off); // tpov_00ac:111c's pages
            if (CotabEndGame.SaveQuestion(ovr) is { } endQuestion)
                player.CotabEndSave = () =>
                {
                    if (w.Game() is { } running)
                        hf.Cotab!.Hall = running;
                    hf.CotabEndSaveQuestion(endQuestion);
                };
        }
        player.CotabHall = () =>
        {
            if (w.Game() is not { } running)
                return;
            hf.Cotab!.Hall = running;
            hf.Run();
        };
        if (w.PartyPages)
            player.ViewPage = (c, words) =>
            {
                if (w.Game() is { } g)
                    hf.GameMemory = g.Memory;
                return hf.ViewPage(c, words);
            };
        if (w.PartyPages)
        {
            player.ItemsPage = (c, words, row, name) => hf.ItemsPage(c, words, row, name);
            player.ItemsTalk = t => hf.TextOverPage = t;
            player.ItemsTalkFramed = on => hf.TextOverPageFramed = on;
            player.Coins = (c, kinds, words) => hf.Coins(c, kinds, words);
        }
        LoadSlot = (slot, started) => w.Use(PorGame.FromCotabSave(Content, w.Art, w.SlotPath(slot), w.Who, w.Seed, g =>
        {
            w.Use(g);
            started(g);
        }));
    }

    public override PorGame Enter(int script, int x, int y, int facing) =>
        PorGame.EnterCotab(Content, W.Art, script, x, y, facing, W.Who, W.Seed, g => W.Use(g));

    public override PorGame FromSave(string savePath) =>
        PorGame.FromCotabSave(Content, W.Art, savePath, W.Who, W.Seed, g =>
        {
            W.Use(g);
        });

    // The introduction tpov_0039:0632 unless ParamStr(1) is the program's start word (root:0169), then the title menu
    // (the flow's first request, PartyMenuFlow.CotabTitleMenu) on the menu's screen.
    public override IScreen StartScreen(IScreenHost host, IScreen menu)
    {
        if (!CotabTitle.PlaysIntro(CotabTitle.ParamStr(W.Player.ProgramWord, 1), _texts.GetValueOrDefault(CotabTextCatalog.StartWordKey))
            || IntroScreen(host, host.Pop) is not { } intro)
            return menu;
        host.Push(menu);
        return intro;
    }

    // After its area loop (DS:4FE0): the new-game reset tpov_0060:06e5 (party emptied, facing east, DS:4FD7 / 4FD8 kept),
    // then START's main loop shows the start menu again.
    public override Func<IScreen?>? MenuAfter(PorGame ended, IScreenHost host, Func<IScreen?> newMenu) => () =>
    {
        _next = new CotabStartState(Facing: 2, Pictures: ended.CotabPictures, Animation: ended.CotabAnimation);
        // After a demo run (DS:4FD5 still set): the introduction again, then the title menu with the shorter time-out
        // (root:02c7–031f); after a played game the start menu at once.
        bool afterDemo = ended.Vm.NewGameAlternate;
        _title = CotabTitle.TimeOut(startUp: false, afterDemo);
        if (newMenu() is not { } menu)
            return null;
        return afterDemo && IntroScreen(host, () => host.Replace(menu)) is { } intro ? intro : menu;
    };

    public override CotabProgram? PartyToolsProgram() => _programOf();

    // The introduction tpov_0039:0632 (TITLE blocks 1–4, tune 12, the credits page), or null when the module lacks its
    // pictures or texts (an older import).
    private CotabIntroScreen? IntroScreen(IScreenHost host, Action done)
    {
        var w = W;
        var blocks = w.ClientArt.CotabIntroBlocks();
        var texts = _texts;
        var intro = new CotabIntroScreen(blocks, [.. blocks.Select(b => b is null ? 0 : w.Palette.Base(b.PaletteRgb))], w.Art.Font,
            i => texts.GetValueOrDefault(CotabTextCatalog.IntroKey + i.ToString(CultureInfo.InvariantCulture)),
            () => w.Player.Sound.Cue(GoldBox.Core.Sound.SoundCue.Title), done);
        return intro.Empty ? null : intro;
    }
}

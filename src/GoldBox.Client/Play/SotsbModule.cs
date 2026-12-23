using System.Globalization;
using GoldBox.Client.Screens;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Por;
using GoldBox.Data.Sotsb;

namespace GoldBox.Client.Play;

/// <summary>
/// Secret of the Silver Blades in the shell (PLAN step 2 G6): Curse's path where its program is Curse's, its own saves
/// (<see cref="PorGame.FromSotsbSave"/> / SaveSotsb), START's title menu and start menu tpov_00ef:01a1
/// (<see cref="PartyMenuFlow"/>'s <c>Sotsb</c> hooks, which PROGRAM 0 runs as the training hall), <c>--area</c>
/// (<see cref="PorGame.EnterSotsb"/>), its title tpov_0047:0571 and the start menu again after the area loop.
/// </summary>
public sealed class SotsbModule : PorFamilyModule
{
    private readonly string? _gameDir;
    private readonly bool _gameFolderIsSotsb;
    // SotSB played from the cache: the recalculations' data segment from the game folder, else the module's rules files
    // (SotsbProgram.RecalcFor). One instance for the VM and the start menu's hooks (its equipment table).
    private readonly Lazy<SotsbRecalc?> _recalc;
    private IReadOnlyDictionary<string, string> _texts = new Dictionary<string, string>();
    // The title music (SOUND.DAX song 0, sound.md section 9.5), from the module; null: none.
    private GoldBox.Core.Sound.SotsbMusicImage? _music;
    // The start menu's hooks (its title time-out is set again after an area loop).
    private SotsbMenuHooks? _hooks;

    public SotsbModule(IGameContent content, string? gameDir, bool gameFolderIsSotsb) : base(content)
    {
        _gameDir = gameDir;
        _gameFolderIsSotsb = gameFolderIsSotsb;
        _recalc = new Lazy<SotsbRecalc?>(() => gameFolderIsSotsb
            ? SotsbProgram.RecalcFor(new SotsbGameDirectory(gameDir!))
            : SotsbProgram.RecalcFor(content));
    }

    public override void UseEffectLabels() =>
        EffectLabels.UseSotsb(Content.RulesTables()?.Spells?.Spells, Content.ModuleSpellNames()); // SotSB's own ids

    public override Action<EclVm>? ConfigureVm =>
        _recalc.Value is { } recalc ? vm => recalc.Attach(vm) : null;

    protected override void WireMenus()
    {
        var w = W;
        var player = w.Player;
        var folderRecalc = _recalc.Value;
        // A Load in the game is SotSB's loader (tpov_00f8:2813) into the area loop. Create, Modify, Train, H and Add's
        // Curse import read the program's data segment: the game folder's START.EXE, else the module's rebuilt one
        // (SotsbProgram.StartMenuSegment: its rules files and rules/startMenu.json).
        var sotsbDs = _gameFolderIsSotsb
            ? SotsbProgram.StartMenuSegment(new SotsbGameDirectory(_gameDir!))
            : SotsbProgram.StartMenuSegment(Content);
        var menuRecalc = folderRecalc;
        var texts = new PartyMenuTexts(w.Program, player.Resources);
        var moduleTexts = Content.ModuleTexts() ?? new Dictionary<string, string>();
        _music = (Content as GameModule)?.Music(); // a module's audio/dos/music.json
        _texts = moduleTexts;
        var hooks = _hooks = new SotsbMenuHooks
        {
            NewGame = (party, demo) => w.Use(PorGame.SotsbNewGame(Content, w.Art, party, w.Who, w.Seed, demo)),
            Load = slot =>
            {
                var g = PorGame.LoadSotsbSave(Content, w.Art, w.SlotPath(slot), w.Who, w.Seed);
                w.Use(g);
                return g;
            },
            Save = (slot, g) => player.SaveSotsb(slot, g, "menu"),
            RosterFolder = w.CotabRoster,
            Texts = moduleTexts,
            TitleTimeOut = CotabTitle.StartTimeOut, // DS:8A63 = 3000 hundredths
            Training = sotsbDs is not null && menuRecalc is not null ? new SotsbTraining(sotsbDs) : null,
            ChangeClass = sotsbDs is not null ? new SotsbClassChange(sotsbDs) : null,
            Recalc = menuRecalc,
            ProgramDs = sotsbDs,
            AmigaWord = word => player.CotabAmigaCommand?.Invoke(word),
        };
        MakeFlow = () => new PartyMenuFlow(w.Runner.Ask, texts, null, null, w.Roster, w.Seed)
        {
            AddFrom = w.AddFrom,
            CharacterImport = player.Features.CharacterImport, // features.characterImport (step 18c)
            Qol = player.Qol,
            Sotsb = hooks,
            ProgramWord = () => player.ProgramWord,
            SaveSlots = w.Slots,
            Saves = player.Saves,
            SaveGame = (slot, party, g) => g is null ? texts.NotBuilt("SAVE") : player.SaveSotsb(slot, g, "menu"),
            Highlight = w.Highlight,
            Resources = player.Resources,
            SotsbEquipment = c => (w.Game()?.SotsbRecalc ?? folderRecalc)?.Equipment(c) ?? [],
        };
        // PROGRAM 0 (tpov_0050:3596): the same start menu on the running game (Train and H offered while $7EA8 is set)
        HallFlow = MakeFlow();
        var hall = HallFlow;
        // The camp's Alter Icon (the shell's) runs the start menu's icon editor tpov_00ef:3dfc on the current character.
        player.IconEditor = hall.EditIcon;
        // The camp's, loot's, shop's, temple's and vault's View call the same tpov_0100:0041 as the start menu's: its
        // page on the explore screen's PartyPages overlay (s156 Y2).
        if (w.PartyPages)
            player.ViewPage = (c, words) =>
            {
                if (w.Game() is { } g)
                    hall.GameMemory = g.Memory;
                return hall.ViewPage(c, words);
            };
        // Its Items page tpov_0100:136a (Curse's page, ItemsPages) on the same overlay; without it View's Items fell
        // back to the Client's own list (s158 B: DOSBox-X draws the framed page).
        if (w.PartyPages)
        {
            player.ItemsPage = (c, words, row, name) => hall.ItemsPage(c, words, row, name);
            player.ItemsTalk = t => hall.TextOverPage = t;
            player.ItemsTalkFramed = on => hall.TextOverPageFramed = on;
        }
        player.SotsbHall = () =>
        {
            if (w.Game() is not { } running)
                return;
            hooks.Hall = running;
            hall.Random = running.Rng;
            try
            {
                hall.Run();
            }
            finally
            {
                hooks.Hall = null;
            }
        };
        LoadSlot = (slot, started) => w.Use(PorGame.FromSotsbSave(Content, w.Art, w.SlotPath(slot), w.Who, w.Seed, g =>
        {
            w.Use(g);
            started(g);
        }));
    }

    public override PorGame Enter(int script, int x, int y, int facing) =>
        PorGame.EnterSotsb(Content, W.Art, script, x, y, facing, W.Who, W.Seed, g => W.Use(g), JumpParty());

    public override PorGame FromSave(string savePath) =>
        PorGame.FromSotsbSave(Content, W.Art, savePath, W.Who, W.Seed, g =>
        {
            W.Use(g);
        });

    // --area: the party of save A (the player's, else the module's shipped one), since the area loop leaves at once with
    // nobody in play (tpov_0050:3d56); none when there is no save A.
    private EclParty? JumpParty() =>
        ClientOptions.ResolveSave("A", W.OwnSaves, Content.SaveFolder) is { } a && PorGame.IsSotsbSave(a)
            ? PorGame.LoadSotsbSave(Content, W.Art, a, W.Who, W.Seed).Memory.Party : null;

    // The title tpov_0047:0571 unless ParamStr(1) is the start word (root:0000), then the title menu (the flow's first
    // request, PartyMenuFlow.SotsbTitleMenu).
    public override IScreen StartScreen(IScreenHost host, IScreen menu)
    {
        if (!CotabTitle.PlaysIntro(CotabTitle.ParamStr(W.Player.ProgramWord, 1), _texts.GetValueOrDefault("PartyMsg.StartWord"))
            || TitleScreen(host, host.Pop) is not { } title)
            return menu;
        host.Push(menu);
        return title;
    }

    // After its area loop (DS:67F5): the new-game reset tpov_00a1:07c2 (the next menu's new game is made fresh), then
    // START's loop: after a demo run (DS:67E9 still set) the title and the title menu with DS:8A63 = 1000 (10 s), else the
    // start menu at once (root:008b).
    public override Func<IScreen?>? MenuAfter(PorGame ended, IScreenHost host, Func<IScreen?> newMenu) => () =>
    {
        bool afterDemo = ended.Vm.NewGameAlternate;
        if (_hooks is not null)
        {
            _hooks.TitleTimeOut = afterDemo ? CotabTitle.AfterDemoTimeOut : null;
            _hooks.TitleAfterDemo = afterDemo;
        }
        if (newMenu() is not { } menu)
            return null;
        return afterDemo && TitleScreen(host, () => host.Replace(menu)) is { } title ? title : menu;
    };

    public override SotsbTraining? Training => _hooks?.Training;

    // SotSB: tpov_0151:2141, never PoR's weight word.
    public override Action<EclCharacter>? WatchRecalc(PorGame? running) =>
        base.WatchRecalc(running) ?? running?.Vm.SotsbStatRecalc ?? (_ => { });

    // The title tpov_0047:0571 (TITLE blocks 1–4, the credits page, song 0), or null when the module lacks its pictures
    // or texts.
    private SotsbTitleScreen? TitleScreen(IScreenHost host, Action done)
    {
        var w = W;
        var audio = w.Audio();
        var blocks = w.ClientArt.CotabIntroBlocks();
        var texts = _texts;
        bool music = audio?.StartTitleMusic(_music) == true;
        var title = new SotsbTitleScreen(blocks, [.. blocks.Select(b => b is null ? 0 : w.Palette.Base(b.PaletteRgb))], w.Art.Font,
            i => texts.GetValueOrDefault("PartyMsg.SotsbCredit" + i.ToString(CultureInfo.InvariantCulture)),
            music, () =>
            {
                w.Audio()?.StopTitleMusic(); // tpov_0047:006f: function 3
                done();
            });
        if (title.Empty)
        {
            audio?.StopTitleMusic();
            return null;
        }
        return title;
    }
}

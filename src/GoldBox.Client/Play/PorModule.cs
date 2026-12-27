using System.Globalization;
using GoldBox.Client.Screens;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Games;
using GoldBox.Data.Por;

namespace GoldBox.Client.Play;

/// <summary>
/// Pool of Radiance in the shell (and a custom module, which goes by its rules): the party menu 0x19AE0 at start-up and
/// after a destroyed party, the training hall (PROGRAM 0) on the same menu routine, a load in the game
/// (<see cref="PorGame.FromSave"/>), and the introduction (GAME.OVR 0x6FB, or the Amiga intro's pages) before the menu.
/// </summary>
public sealed class PorModule(IGameContent content) : PorFamilyModule(content)
{
    private CreationTables? _tables;
    private BaseItemTable? _items;

    public override void UseEffectLabels() => EffectLabels.UsePor();

    public override BaseItemTable? MenuItems() => PorFight.Kit(Content)?.Items;

    public override void Prepare(bool startAtMenu, PorProgramData? program, BaseItemTable? items)
    {
        // The party menu's pieces (the menu at start-up and after a destroyed party; the training hall's roster entries).
        _tables = program?.Play.CreationTables();
        _items = items;
        if (startAtMenu && _tables is null)
            throw new InvalidOperationException("the party menu's tables were not found (not Pool of Radiance DOS v1.3?)");
        if (startAtMenu && items is null)
            throw new InvalidOperationException("no item types");
    }

    protected override void WireMenus()
    {
        if (_tables is not { } tables || _items is not { } items)
            return;
        var w = W;
        var player = w.Player;
        var texts = new PartyMenuTexts(w.Program, player.Resources);
        MakeFlow = () => new PartyMenuFlow(w.Runner.Ask, texts, tables, items, w.Roster, w.Seed)
        {
            AddFrom = w.AddFrom,
            CharacterImport = player.Features.CharacterImport, // features.characterImport (step 18c)
            Qol = player.Qol,
            NewGame = (party, s) => w.Use(PorGame.NewGame(Content, w.Art, party, w.Who, s)),
            SaveSlots = w.Slots,
            Saves = player.Saves,
            // DS:6DDC (the overland marker's counter) is not saved: a load goes on from the session's. The player's
            // hosts read the running game, so it is the loaded one before vector 4 runs (the entry may open the hall).
            LoadGame = (slot, s, started) =>
            {
                try
                {
                    var running = w.Game();
                    return w.Use(PorGame.LoadAtPartyMenu(Content, w.Art, w.SlotPath(slot), w.Who, s,
                        running?.Memory.MarkerCounter ?? 0, g =>
                        {
                            w.Use(g);
                            // vector 4 draws over the party menu's page until START 0x3379 runs (DOSBox-X s42)
                            player.PartyMenuUnder = g.LoadedInterfaceState != 0;
                            started(g);
                        }, running?.Loop.Map)); // the map buffer keeps the session's map when the save reads none
                }
                finally
                {
                    player.PartyMenuUnder = false; // the entry ended (DS:49F3 = 3: the first command draws the interface)
                }
            },
            SaveGame = (slot, party, loaded) => player.SaveAtPartyMenu(slot, party, Content, loaded),
            Highlight = w.Highlight,
            // J and Train at the start-up menu (the hall's, on the menu's party).
            Resources = player.Resources,
            ProgramWord = () => player.ProgramWord,
            PlaySong = w.PlaySong,
        };
        // The training hall (PROGRAM 0) runs the same menu routine 0x19AE0 on the game's party: its Create, Drop, Add,
        // Remove and Load are the party menu's, drawing from the game's generator.
        HallFlow = MakeFlow();
        var hf = HallFlow;
        void OnGame(Action a)
        {
            if (w.Game() is { } g)
            {
                hf.Party = g.Memory.Party ??= new EclParty();
                hf.Random = g.Rng;
                hf.GameMemory = g.Memory;
            }
            a();
        }
        player.HallHooks.Create = () => OnGame(hf.Create);
        player.HallHooks.Drop = () => OnGame(hf.Drop);
        player.HallHooks.Modify = () => OnGame(hf.Modify);
        player.HallHooks.Rename = () => OnGame(hf.Rename);
        player.HallHooks.Add = () => OnGame(hf.Add);
        player.HallHooks.Remove = () => OnGame(hf.Remove);
        player.HallHooks.View = () => OnGame(hf.View);
        player.HallHooks.Load = () =>
        {
            if (hf.PickSlot() is not { } slot)
                return;
            // Load copies the save over the running game (PorGame.LoadInHall). 0x19D8A: a save with interface state 0
            // keeps the hall's menu up, and the script goes on at its PC after Begin; any other leaves the menu at once
            // and the running script goes on at its PC in the loaded script area (DOSBox-X s39).
            if (w.Game() is { } g && g.Memory.Party is { } party)
            {
                try
                {
                    // A save of another area enters it afresh (user decision s39), as HallLoadException does below.
                    switch (g.LoadInHall(w.SlotPath(slot), party))
                    {
                        case HallLoad.StayInMenu:
                            return;
                        case HallLoad.CarryOn:
                            if (player.Hall is { } hallState)
                                hallState.LeaveAfterLoad = true;
                            return;
                    }
                }
                catch (Exception e) when (e is FormatException or IOException or System.Text.Json.JsonException)
                {
                    Console.Error.WriteLine($"load {slot}: {e.Message}");
                    hf.CouldNotLoad(slot);
                    return;
                }
            }
            throw new HallLoadException(slot);
        };
        player.HallHooks.Notice = hf.TakeNotice;
        // The camp's Alter Icon runs the same icon editor 0x1D1AC on the current character.
        player.IconEditor = hf.EditIcon;
        // The camp's, shop's, temple's and loot menu's View call the same 0x21AED: the party menu's page (drawn by the
        // explore screen's PartyPages overlay, so only when that exists), with the game's memory for the portrait rule
        // (disk byte and portraits flag).
        if (w.PartyPages)
            player.ViewPage = (c, words) =>
            {
                if (w.Game() is { } g)
                    hf.GameMemory = g.Memory;
                return hf.ViewPage(c, words);
            };
        if (w.PartyPages)
        {
            // Its Items page (0x21F32) and Drop's coin list (0x234E1), on the same overlay.
            player.ItemsPage = (c, words, row, name) => hf.ItemsPage(c, words, row, name);
            player.ItemsTalk = t => hf.TextOverPage = t;
            player.ItemsTalkFramed = on => hf.TextOverPageFramed = on;
            player.Coins = (c, kinds, words) => hf.Coins(c, kinds, words);
        }
        LoadSlot = (slot, started) =>
        {
            // DS:84E1 (the picture animation's arm) is not in the save and Load (0x1F5E8) does not write it: the loaded
            // game goes on with the running one's. So does the typing flag DS:4A00 (only the start-up, PRINT, ENCMENU and
            // the after-combat end write it).
            var running = w.Game();
            bool armed = running?.Memory.PictureArmed ?? false;
            bool typing = running?.Memory.TypesText ?? true;
            return w.Use(PorGame.FromSave(Content, w.Art, w.SlotPath(slot), w.Who, w.Seed,
                running?.Memory.MarkerCounter ?? 0, g =>
                {
                    g.Memory.PictureArmed = armed;
                    g.Memory.TypesText = typing;
                    w.Use(g);
                    started(g);
                }, running?.Loop.Map));
        };
    }

    public override PorGame Enter(int script, int x, int y, int facing) =>
        PorGame.Enter(Content, W.Art, script, x, y, facing, W.Who, W.Seed, g => W.Use(g));

    public override PorGame FromSave(string savePath) =>
        PorGame.FromSave(Content, W.Art, savePath, W.Who, W.Seed, started: g => W.Use(g));

    // The introduction first (GAME.OVR 0x6FB: logo, title, credits), as the program runs it before the code wheel and
    // the party menu. A start from a save or an area skips it, as the program's debug start does, and so does the start
    // word when it is the program's debugging word (START 0x116: ParamStr(1) equal skips the introduction and the code
    // wheel; DOSBox-X s24, START STING: straight to the party menu).
    public override IScreen StartScreen(IScreenHost host, IScreen menu)
    {
        var w = W;
        if (HallScreens.IsProgramWord(w.Player.Resources.HallTexts, w.Player.ProgramWord))
            return menu;
        // Best / Amiga with the Amiga intro's pages: the Amiga intro (its credits panels and the painting, faded).
        if (w.ClientArt.AmigaIntroPages() is { } pages)
        {
            host.Push(menu);
            // Song 1 plays while the intro runs and stops after it (hunk 10 +0x580 / +0x59A, docs/re/sound.md section 5.3).
            w.Audio()?.PlaySong(1);
            return new AmigaIntroScreen(pages, w.Palette, host) { Done = () => w.Audio()?.PlaySong(0) };
        }
        var logo = w.ClientArt.IntroLogo();
        var titlePage = w.ClientArt.IntroTitle();
        var intro = new IntroScreen(logo, logo is null ? 0 : w.Palette.Base(logo.PaletteRgb),
            titlePage, titlePage is null ? 0 : w.Palette.Base(titlePage.PaletteRgb), w.Art.Font,
            i => w.Program?.Texts.GetValueOrDefault("Intro." + i.ToString(CultureInfo.InvariantCulture)), host);
        if (intro.Empty)
            return menu;
        host.Push(menu);
        return intro;
    }
}

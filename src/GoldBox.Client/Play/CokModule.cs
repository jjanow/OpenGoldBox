using System.Globalization;
using GoldBox.Client.Screens;
using GoldBox.Core.Game;
using GoldBox.Data.Cok;
using GoldBox.Data.Cotab;
using GoldBox.Data.Por;

namespace GoldBox.Client.Play;

/// <summary>
/// Champions of Krynn in the shell (backlog step 4 G6; played since s227): the game
/// host's CoK wiring is <see cref="PorGame"/>'s own (<c>PorGame.WireCok</c>, picked by the content's game, and
/// <see cref="PorFight.Kit"/>'s CoK kit), so this module only starts the game: <c>--save</c> / a Load in the game through
/// CoK's loader (<see cref="PorGame.FromCokSave"/>, SotSB's order, docs/re/cok-save.md section 1) and <c>--area</c>
/// through CoK's jump (<see cref="PorGame.EnterCok"/>, the block entered as a NEWECL from no area) with save A's party.
/// A start at the menu runs CoK's start menu <c>tpov_00a4:01b4</c> (<see cref="PartyMenuFlow"/>'s <c>Cok</c> hooks): Load,
/// Save, View, Create, Modify, Add, Remove, Drop, Train, K, Begin and Exit; I (input devices) is not offered, ours by
/// platform. Death Knights of Krynn has the same start menu and shell: <see cref="DkkModule"/> changes the loader, the writer and
/// the title.
/// </summary>
public class CokModule(GoldBox.Data.Games.IGameContent content, string? gameDir = null) : PorFamilyModule(content)
{
    // Create, Modify, Train and K need the program's data segment: an imported module's own (rules/recalc.json, s227),
    // else the game folder's START.EXE when this run was given CoK's folder (a module imported before).
    private readonly Lazy<CokProgramTables?> _tables = new(() => TablesOf(content, gameDir));

    internal static CokProgramTables? TablesOf(GoldBox.Data.Games.IGameContent content, string? gameDir) =>
        content.Game == GoldBox.Data.Games.GameProfiles.Dkk ? PartyMenuFlow.DkkProgramTables(content)
            : ModuleTables(content) ?? FolderTables(gameDir);

    internal static CokProgramTables? ModuleTables(GoldBox.Data.Games.IGameContent content)
    {
        try
        {
            return content is GoldBox.Data.Module.GameModule m && GoldBox.Data.Cok.CokRecalcRules.SegmentOf(m) is { } ds
                && GoldBox.Data.Cok.CokFight.Kit(m) is { CokRecalc: { } recalc, CokTraining: { } training }
                ? new CokProgramTables(ds, recalc, training) : null;
        }
        catch (Exception e) when (e is IOException or FormatException or System.Text.Json.JsonException)
        {
            return null;
        }
    }

    internal static CokProgramTables? FolderTables(string? dir)
    {
        if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir)
            || GoldBox.Data.Games.GameDetector.Detect(dir).Game != GoldBox.Data.Games.GameProfiles.Cok)
            return null;
        try
        {
            var game = new GoldBox.Data.Games.CokGameDirectory(dir);
            if (GoldBox.Data.Cok.CokProgram.Open(game) is not { } program)
                return null;
            var kit = GoldBox.Data.Cok.CokFight.Kit(game);
            return kit?.CokRecalc is { } recalc && kit.CokTraining is { } training
                ? new CokProgramTables(program.Program.Ds.ToArray(), recalc, training) : null;
        }
        catch (Exception e) when (e is IOException or FormatException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    // The info panels' effect names: by the Curse routine each CoK id runs (docs/re/cok-effects.md section 2), CoK's
    // spell names for the ids it leaves unnamed.
    public override void UseEffectLabels() =>
        EffectLabels.UseCok(Content.RulesTables()?.Spells?.Spells, Content.ModuleSpellNames());

    protected override void WireMenus()
    {
        var w = W;
        var player = w.Player;
        var texts = new PartyMenuTexts(w.Program, player.Resources);
        var templates = new PorEncounterData(Content);
        var hooks = new CokMenuHooks
        {
            Load = slot =>
            {
                var g = LoadSave(w.SlotPath(slot));
                w.Use(g);
                return g;
            },
            Save = (slot, g) => player.SaveKrynn(slot, g, "menu"),
            // Add / Remove before a Load: the start-up's new game (tpov_0061:005b); Begin then runs script 36
            NewGame = party => w.Use(NewGame(party)),
            PartyGone = PartyGone,
            RosterFolder = w.CotabRoster,
            Texts = Content.ModuleTexts() ?? new Dictionary<string, string>(),
            Program = () => _tables.Value,
            // Death Knights' hall tpov_0061:010b: its Add, roster files and the starting kit's item templates
            Dkk = Content.Game == GoldBox.Data.Games.GameProfiles.Dkk,
            ItemTemplate = id => templates.DkkItemTemplate((byte)id),
        };
        if (hooks.Dkk)
        {
            // The vault is the running game's: a load brings its own, a save writes it.
            player.DkkVaultRead = () => w.Game() is { } g && g.DkkVaultNow() is var (money, items, _) ? (money, items) : ([], []);
            player.DkkVaultStore = (money, items) =>
            {
                if (w.Game() is { } g)
                    g.DkkVaultFile = GoldBox.Data.Module.Pod.PodVault.Write(money, items);
            };
        }
        MakeFlow = () => new PartyMenuFlow(w.Runner.Ask, texts, null, null, w.Roster, w.Seed)
        {
            Cok = hooks,
            ProgramWord = () => player.ProgramWord,
            Champions = hooks.Dkk ? w.Champions : null,
            AddFrom = w.AddFrom,
            CharacterImport = player.Features.CharacterImport, // features.characterImport (step 18c)
            Qol = player.Qol,
            SaveSlots = w.Slots,
            Saves = player.Saves,
            SaveGame = (slot, party, g) => g is null ? texts.NotBuilt("SAVE") : player.SaveKrynn(slot, g, "menu"),
            Highlight = w.Highlight,
            Resources = player.Resources,
        };
        // PROGRAM 0 (tpov_003e:3473 -> tpov_00a4:01b4): the same start menu on the running game (Train and K offered
        // while $7EA8 is set, a training hall)
        HallFlow = MakeFlow();
        var hall = HallFlow;
        player.IconEditor = hall.EditIcon; // the camp's ALTER > ICON
        // The camp's, loot's, shop's and temple's View and Items call the start menu's routines (tpov_00a8:0d74, :17f9):
        // the same pages on the explore screen's overlay (s227: without them the Client's own lists showed).
        if (w.PartyPages)
        {
            player.ViewPage = (c, words) =>
            {
                if (w.Game() is { } g)
                    hall.GameMemory = g.Memory;
                return hall.ViewPage(c, words);
            };
            player.ItemsPage = (c, words, row, name) => hall.ItemsPage(c, words, row, name);
            player.ItemsTalk = t => hall.TextOverPage = t;
            player.ItemsTalkFramed = on => hall.TextOverPageFramed = on;
            player.Coins = (c, kinds, words) => hall.Coins(c, kinds, words);
        }
        player.CokHall = () =>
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
        LoadSlot = (slot, started) => w.Use(BeginSave(w.SlotPath(slot), g =>
        {
            w.Use(g);
            started(g);
        }));
    }

    public override PorGame Enter(int script, int x, int y, int facing) =>
        PorGame.EnterCok(Content, W.Art, script, x, y, facing, W.Who, W.Seed, g => W.Use(g), JumpParty());

    public override PorGame FromSave(string savePath) =>
        BeginSave(savePath, g => W.Use(g));

    /// <summary>The start menu's Load: the game of a save, nothing run.</summary>
    protected virtual PorGame LoadSave(string path) => PorGame.LoadCokSave(Content, W.Art, path, W.Who, W.Seed);

    /// <summary>A save loaded and entered as Begin enters it.</summary>
    protected virtual PorGame BeginSave(string path, Action<PorGame> started) =>
        PorGame.FromCokSave(Content, W.Art, path, W.Who, W.Seed, started);

    /// <summary>The start-up's new game with the menu's party.</summary>
    protected virtual PorGame NewGame(GoldBox.Core.Ecl.EclParty party) => PorGame.CokNewGame(Content, W.Art, party, W.Who, W.Seed);

    /// <summary>What Remove and Drop do once the last member has left; null: nothing (Champions).</summary>
    protected virtual Action<PorGame>? PartyGone => null;

    // --area: the party of save A (the player's engine save, else the module's shipped SAVGAMA.DAT); none when there is
    // no CoK save A (another game's save is refused by CoK's loader with a FormatException).
    protected GoldBox.Core.Ecl.EclParty? JumpParty()
    {
        if (ClientOptions.ResolveSave("A", W.OwnSaves, Content.SaveFolder) is not { } a)
            return null;
        try
        {
            return LoadSave(a).Memory.Party;
        }
        catch (FormatException)
        {
            return null;
        }
    }

    // The title tpov_003b:063c unless ParamStr(1) is the start word (root:0000), then the start menu; a module without the
    // pictures or the credits' texts goes straight to the menu.
    public override IScreen StartScreen(IScreenHost host, IScreen menu)
    {
        var w = W;
        var texts = Content.ModuleTexts() ?? new Dictionary<string, string>();
        if (!CotabTitle.PlaysIntro(CotabTitle.ParamStr(w.Player.ProgramWord, 1), texts.GetValueOrDefault(CotabTextCatalog.StartWordKey)))
            return menu;
        var blocks = w.ClientArt.CotabIntroBlocks();
        var title = new CokTitleScreen(blocks, [.. blocks.Select(b => b is null ? 0 : w.Palette.Base(b.PaletteRgb))], w.Art.Font,
            i => texts.GetValueOrDefault(CokTextCatalog.CreditKey + i.ToString(CultureInfo.InvariantCulture)),
            () =>
            {
                (w.Player.Sound as ITitleSound)?.StopTitle();
                host.Pop();
            });
        if (title.Empty)
            return menu;
        (w.Player.Sound as ITitleSound)?.StartTitle();
        host.Push(menu);
        return title;
    }
}

using GoldBox.Client.Screens;
using GoldBox.Data.Por;

namespace GoldBox.Client.Play;

/// <summary>
/// Champions of Krynn in the shell (backlog step 4 G6 wave 3, behind <c>--unplayable</c> until the flip gate): the game
/// host's CoK wiring is <see cref="PorGame"/>'s own (<c>PorGame.WireCok</c>, picked by the content's game, and
/// <see cref="PorFight.Kit"/>'s CoK kit), so this module only starts the game: <c>--save</c> / a Load in the game through
/// CoK's loader (<see cref="PorGame.FromCokSave"/>, SotSB's order, docs/re/cok-save.md section 1) and <c>--area</c>
/// through CoK's jump (<see cref="PorGame.EnterCok"/>, the block entered as a NEWECL from no area) with save A's party.
/// A start at the menu runs CoK's start menu <c>tpov_00a4:01b4</c> (<see cref="PartyMenuFlow"/>'s <c>Cok</c> hooks): Load,
/// Save, View, Add, Remove, Drop, Train, K, Begin and Exit; Create, Modify and I (routines not read) say so [?].
/// </summary>
public sealed class CokModule(GoldBox.Data.Games.IGameContent content, string? gameDir = null) : PorFamilyModule(content)
{
    // Create, Modify, Train and K need the program's data segment, which a module's rules files do not carry: the game
    // folder's START.EXE when this run was given CoK's folder (s223: the hall's Train said "needs the game folder's
    // program" with --game pointing at it).
    private readonly Lazy<CokProgramTables?> _tables = new(() => FolderTables(gameDir));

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
        var hooks = new CokMenuHooks
        {
            Load = slot =>
            {
                var g = PorGame.LoadCokSave(Content, w.Art, w.SlotPath(slot), w.Who, w.Seed);
                w.Use(g);
                return g;
            },
            Save = (slot, g) => player.SaveCok(slot, g, "menu"),
            // Add / Remove before a Load: the start-up's new game (tpov_0061:005b); Begin then runs script 36
            NewGame = party => w.Use(PorGame.CokNewGame(Content, w.Art, party, w.Who, w.Seed)),
            RosterFolder = w.CotabRoster,
            Texts = Content.ModuleTexts() ?? new Dictionary<string, string>(),
            Program = () => _tables.Value,
        };
        MakeFlow = () => new PartyMenuFlow(w.Runner.Ask, texts, null, null, w.Roster, w.Seed)
        {
            Cok = hooks,
            SaveSlots = w.Slots,
            Saves = player.Saves,
            SaveGame = (slot, party, g) => g is null ? texts.NotBuilt("SAVE") : player.SaveCok(slot, g, "menu"),
            Highlight = w.Highlight,
            Resources = player.Resources,
        };
        // PROGRAM 0 (tpov_003e:3473 -> tpov_00a4:01b4): the same start menu on the running game (Train and K offered
        // while $7EA8 is set, a training hall)
        HallFlow = MakeFlow();
        var hall = HallFlow;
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
        LoadSlot = (slot, started) => w.Use(PorGame.FromCokSave(Content, w.Art, w.SlotPath(slot), w.Who, w.Seed, g =>
        {
            w.Use(g);
            started(g);
        }));
    }

    public override PorGame Enter(int script, int x, int y, int facing) =>
        PorGame.EnterCok(Content, W.Art, script, x, y, facing, W.Who, W.Seed, g => W.Use(g), JumpParty());

    public override PorGame FromSave(string savePath) =>
        PorGame.FromCokSave(Content, W.Art, savePath, W.Who, W.Seed, g => W.Use(g));

    // --area: the party of save A (the player's engine save, else the module's shipped SAVGAMA.DAT); none when there is
    // no CoK save A (another game's save is refused by CoK's loader with a FormatException).
    private GoldBox.Core.Ecl.EclParty? JumpParty()
    {
        if (ClientOptions.ResolveSave("A", W.OwnSaves, Content.SaveFolder) is not { } a)
            return null;
        try
        {
            return PorGame.LoadCokSave(Content, W.Art, a, W.Who, W.Seed).Memory.Party;
        }
        catch (FormatException)
        {
            return null;
        }
    }

    public override IScreen StartScreen(IScreenHost host, IScreen menu) => menu;
}

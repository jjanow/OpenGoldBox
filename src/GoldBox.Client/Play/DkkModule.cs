using System.Globalization;
using GoldBox.Client.Screens;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Cotab;
using GoldBox.Data.Dkk;
using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Por;

namespace GoldBox.Client.Play;

/// <summary>
/// Death Knights of Krynn in the shell (played since s232): Champions' start menu (<c>tpov_0061:010b</c> is its <c>tpov_00a4:01b4</c>), camp and
/// screens (<see cref="CokModule"/>) on Death Knights' new game, loader and writer (<see cref="PorGame.DkkNewGame"/>,
/// <see cref="PorGame.LoadDkkSave"/>, <see cref="PorGame.SaveDkkDocument"/>), and its own title.
/// </summary>
public sealed class DkkModule(IGameContent content, string? gameDir = null) : CokModule(content, gameDir)
{
    /// <summary>The program's segment with the recalculations and training on it (Create, Modify, Train, K), or null until
    /// <see cref="DkkFight.Kit(GameModule)"/> carries them.</summary>
    internal static CokProgramTables? Tables(IGameContent content)
    {
        try
        {
            return content is GameModule m && DkkRecalcRules.SegmentOf(m) is { } ds
                && DkkFight.Kit(m) is { CokRecalc: { } recalc, CokTraining: { } training } ? new CokProgramTables(ds, recalc, training) : null;
        }
        catch (Exception e) when (e is IOException or FormatException or System.Text.Json.JsonException)
        {
            return null;
        }
    }

    protected override PorGame LoadSave(string path) => PorGame.LoadDkkSave(Content, W.Art, path, W.Who, W.Seed);

    protected override PorGame BeginSave(string path, Action<PorGame> started) =>
        PorGame.FromDkkSave(Content, W.Art, path, W.Who, W.Seed, started);

    protected override PorGame NewGame(EclParty party) => PorGame.DkkNewGame(Content, W.Art, party, W.Who, W.Seed);

    public override void UseEffectLabels() =>
        EffectLabels.UseDkk(Content.RulesTables()?.Spells?.Spells, Content.ModuleSpellNames());

    protected override Action<PorGame>? PartyGone => g => g.DkkReset();

    public override PorGame Enter(int script, int x, int y, int facing) =>
        PorGame.EnterDkk(Content, W.Art, script, x, y, facing, W.Who, W.Seed, g => W.Use(g), JumpParty());

    /// <summary>The title <c>tpov_002c:051c</c>, then the start menu; a module without its pictures or credits goes straight to the
    /// menu.</summary>
    public override IScreen StartScreen(IScreenHost host, IScreen menu)
    {
        var w = W;
        var texts = Content.ModuleTexts() ?? new Dictionary<string, string>();
        if (!CotabTitle.PlaysIntro(CotabTitle.ParamStr(w.Player.ProgramWord, 1), texts.GetValueOrDefault(CotabTextCatalog.StartWordKey)))
            return menu;
        var blocks = w.ClientArt.CotabIntroBlocks();
        var title = new DkkTitleScreen(blocks, [.. blocks.Select(b => b is null ? 0 : w.Palette.Base(b.PaletteRgb))], w.Art.Font,
            i => texts.GetValueOrDefault(DkkTextCatalog.CreditKey + i.ToString(CultureInfo.InvariantCulture)),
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

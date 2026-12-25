using GoldBox.Client.Screens;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Games;
using GoldBox.Data.Por;

namespace GoldBox.Client.Play;

/// <summary>
/// Gateway to the Savage Frontier in the shell: Curse's start menu, saves and screens (<see cref="CotabModule"/>) on Gateway's tables,
/// read from its own content, with its own title (<see cref="GtsfTitle"/>) and ending. It has no demo and no title menu.
/// </summary>
/// <param name="gameDir">The game folder of this run, whose own characters the roster starts with; null: a module.</param>
public sealed class GtsfModule(IGameContent content, string? gameDir = null)
    : CotabModule(content, null, () => GoldBox.Characters.CotabProgram.FromContent(content))
{
    protected override bool Gateway => true;

    protected override void WireMenus()
    {
        W.Player.GtsfTexts = Content.ModuleTexts();
        OfferShippedCharacters(gameDir, W.CotabRoster);
        base.WireMenus();
    }

    /// <summary>
    /// The game comes with six characters in its folder (<c>NAME.GUY</c> and side files), which its Add lists: copied into the
    /// Client's Gateway roster when that does not exist yet, so one the player removes later does not come back.
    /// </summary>
    internal static void OfferShippedCharacters(string? gameDir, string roster)
    {
        if (string.IsNullOrWhiteSpace(gameDir) || !Directory.Exists(gameDir) || Directory.Exists(roster)
            || GameDetector.Detect(gameDir).Game != GameProfiles.Gtsf)
            return;
        try
        {
            var files = Directory.EnumerateFiles(gameDir)
                .Where(f => Path.GetExtension(f).ToUpperInvariant() is ".GUY" or ".SWG" or ".FX").ToList();
            if (files.Count == 0)
                return;
            Directory.CreateDirectory(roster);
            foreach (var f in files)
                File.Copy(f, Path.Combine(roster, Path.GetFileName(f).ToUpperInvariant()));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"the game's own characters: {e.Message}");
        }
    }

    /// <summary>The title <c>tpov_003d:0085</c>, then the start menu; a module without its pictures goes straight to the menu.</summary>
    public override IScreen StartScreen(IScreenHost host, IScreen menu)
    {
        var w = W;
        var blocks = w.ClientArt.GtsfTitleBlocks();
        var title = new GtsfTitleScreen(blocks, w.Palette.PictureRun, w.Palette.Base,
            () => (w.Player.Sound as ITitleSound)?.StartTitle(),
            () => w.Player.Sound is GtsfClientSound { SongPlaying: true },
            () =>
            {
                (w.Player.Sound as ITitleSound)?.StopTitle();
                host.Pop();
            });
        if (title.Empty)
            return menu;
        host.Push(menu);
        return title;
    }

    /// <summary>After the area loop: the new-game reset, then the start menu.</summary>
    public override Func<IScreen?>? MenuAfter(PorGame ended, IScreenHost host, Func<IScreen?> newMenu) => () =>
    {
        NextStart(new CotabStartState(Facing: 2, Pictures: ended.CotabPictures, Animation: ended.CotabAnimation));
        return newMenu();
    };
}

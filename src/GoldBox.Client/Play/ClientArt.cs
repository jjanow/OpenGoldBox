using GoldBox.Data.Module.Por;
using GoldBox.Data.Por;
using GoldBox.Data.Games;

namespace GoldBox.Client.Play;

/// <summary>
/// The player's art setting (PLAN section 4.3: Original DOS / Best / Amiga) and everything drawn through it: the 3D view's
/// tiles (<see cref="PorViewArt.UseArt"/>), the combat pictures (<see cref="CombatArt"/>), the encounter pictures
/// (<see cref="ViewPictures"/>) and the title painting. Original DOS draws the DOS art exactly as before; Best takes
/// each category from the variant the module's <c>art.defaults</c> names (PoR: Amiga, DOS filling the gaps); Amiga takes
/// the Amiga art wherever the module has it. A module without the Amiga overlay draws DOS under every setting.
/// A change applies at once (the wall slots and caches are loaded again) and is remembered in the settings.
/// </summary>
public sealed class ClientArt
{
    private readonly IGameContent? _content;
    private readonly PorViewArt? _view;

    public ScreenPalette Palette { get; }
    public CombatArt Combat { get; }
    public ViewPictures Pictures { get; }
    /// <summary>The overland view's tiles and party marker (<see cref="OverlandArt"/>).</summary>
    public OverlandArt Overland { get; }
    public PorArtChoice Choice { get; private set; }

    /// <summary>
    /// PROTECT's glyphs in the Amiga rune font (<see cref="RuneGlyphs"/>) under Best / Amiga when the module has it;
    /// null draws the DOS font's glyphs (Original DOS, or no Amiga font).
    /// </summary>
    public RuneGlyphs? Runes { get; private set; }

    /// <summary>Called after a change (the Client saves the setting).</summary>
    public Action<PorArtChoice>? Changed { get; set; }

    /// <summary>DOS art only, no content (tests, screens without art).</summary>
    public ClientArt() : this(null, null, new ScreenPalette(), PorArtChoice.Dos)
    {
    }

    public ClientArt(IGameContent? content, PorViewArt? view, ScreenPalette palette, PorArtChoice choice)
    {
        _content = content;
        _view = view;
        Palette = palette;
        Combat = content is null ? new CombatArt() : new CombatArt(content);
        Pictures = new ViewPictures(content);
        Overland = new OverlandArt(content);
        Use(choice);
    }

    /// <summary>Switches the art (see the class summary) and reports the change.</summary>
    public void Set(PorArtChoice choice)
    {
        Use(choice);
        Changed?.Invoke(choice);
    }

    private void Use(PorArtChoice choice)
    {
        Choice = choice;
        // Gateway's Amiga art is 32 colours everywhere, and the wall and overland tiles are kept with their indices moved as the fight's
        // pictures are: all of them pinned. Every kept picture is made again here, so the other art's runs are free.
        bool gateway = _content?.Game == GameProfiles.Gtsf;
        Func<byte[], int> kept = gateway ? Palette.PinnedBase : Palette.Base;
        if (gateway)
            Palette.ForgetArt();
        _view?.UseArt(choice, kept);
        Combat.UseArt(choice, Palette.PinnedBase); // its pictures are kept with their indices moved
        Pictures.UseArt(choice, Palette.Base, Palette.PictureRun);
        Overland.UseArt(choice, kept);
        Runes = RuneGlyphs.Load(_content, choice, Palette.Base);
        if (_view is not null)
        {
            // SotSB Amiga's own glyphs (SECRET.FON) under the Amiga art; the DOS glyphs otherwise.
            _view.Font.AmigaOwnGlyphs = choice == PorArtChoice.Amiga ? _content?.SotsbAmigaFont() : null;
        }
    }

    /// <summary>
    /// The Amiga title painting under this setting, or null: only a variant's own title (the Amiga intro painting, module
    /// path <c>art/amiga/intro/0/1</c>); Original DOS has none. The introduction (<see cref="IntroTitle"/>) shows it in
    /// place of DOS TITLE block 2; a start from a save shows it alone.
    /// </summary>
    public PorArtImage? Title() =>
        Choice != PorArtChoice.Dos
        && _content?.Art(PorAmigaArt.IntroContainer.ToUpperInvariant(), PorAmigaArt.TitleId, Choice) is { Variant: not "dos", Frames: [{ Items.Count: > 0 }, ..] } t
            ? t : null;

    /// <summary>
    /// The Amiga intro's pages under this setting (the eight credits panels <c>art/amiga/intro/0/2</c>–<c>/9</c>, then the
    /// title painting), or null when Original DOS is chosen or the module lacks any of them (an older module has the
    /// painting only: the DOS introduction then shows it as its title page).
    /// </summary>
    public IReadOnlyList<PorArtImage>? AmigaIntroPages()
    {
        if (Title() is not { } title)
            return null;
        var pages = new List<PorArtImage>();
        for (int i = 0; i < PorAmigaArt.PanelCount; i++)
            if (_content?.Art(PorAmigaArt.IntroContainer.ToUpperInvariant(), PorAmigaArt.FirstPanelId + i, Choice)
                is { Variant: not "dos", Frames: [{ Items.Count: > 0 }, ..] } p)
                pages.Add(p);
            else
                return null;
        pages.Add(title);
        return pages;
    }

    /// <summary>The introduction's logo page: DOS TITLE block 1 (the Amiga has no such screen), or null.</summary>
    public PorArtImage? IntroLogo() => _content?.Art(IntroContainer, 1, PorArtChoice.Dos);

    /// <summary>
    /// The introduction's title page: the Amiga painting under Best / Amiga when the module has it (<see cref="Title"/>),
    /// else DOS TITLE block 2, or null.
    /// </summary>
    public PorArtImage? IntroTitle() => Title() ?? _content?.Art(IntroContainer, 2, PorArtChoice.Dos);

    /// <summary>
    /// Curse's and SotSB's introduction pictures: TITLE blocks 1–4 (<c>tpov_0039:0632</c> / <c>tpov_0047:0571</c>) in the
    /// variant this setting picks (the Amiga's TITLE.TLB under Best / Amiga when the module has it, DOS filling gaps),
    /// null where missing; then the Amiga's own page (block 5, <see cref="AmigaTitlePage"/>), null under Original DOS or
    /// when the module lacks it.
    /// </summary>
    public IReadOnlyList<PorArtImage?> CotabIntroBlocks() =>
        [.. Enumerable.Range(1, 4).Select(b => _content?.Art(IntroContainer, b, Choice)), AmigaTitlePage()];

    /// <summary>Gateway's five title pictures (<see cref="GoldBox.Core.Game.GtsfTitle"/>), null where missing.</summary>
    public IReadOnlyList<PorArtImage?> GtsfTitleBlocks() =>
        [.. Enumerable.Range(1, GoldBox.Core.Game.GtsfTitle.Pictures).Select(b => _content?.Art(IntroContainer, b, Choice))];

    /// <summary>The Amiga's "Amiga version by" page (Curse's and SotSB's TITLE.TLB tile 5, module title block 5) under
    /// Best / Amiga, or null.</summary>
    public PorArtImage? AmigaTitlePage() =>
        Choice != PorArtChoice.Dos
        && _content?.Art(IntroContainer, GoldBox.Core.Game.CotabIntro.AmigaPageBlock, Choice) is { Variant: not "dos", Frames: [{ Items.Count: > 0 }, ..] } p
            ? p : null;

    /// <summary>The DOS pictures of the introduction (TITLE.DAX, GAME.OVR 0x6F5 names the file).</summary>
    public const string IntroContainer = "TITLE";

    /// <summary>The setting after <paramref name="c"/> in the settings row's cycle.</summary>
    public static PorArtChoice Next(PorArtChoice c) => c switch
    {
        PorArtChoice.Dos => PorArtChoice.Best,
        PorArtChoice.Best => PorArtChoice.Amiga,
        _ => PorArtChoice.Dos,
    };

    /// <summary>The setting before <paramref name="c"/>.</summary>
    public static PorArtChoice Previous(PorArtChoice c) => Next(Next(c));

    /// <summary>The words the settings row shows.</summary>
    public static string Label(PorArtChoice c) => c switch
    {
        PorArtChoice.Dos => "ORIGINAL DOS",
        PorArtChoice.Best => "BEST",
        _ => "AMIGA",
    };

    /// <summary>
    /// The command-line / settings-file word: <c>dos</c>, <c>best</c> or <c>amiga</c> (any case; <c>original</c> also
    /// means DOS), or null for anything else.
    /// </summary>
    public static PorArtChoice? Parse(string? s) => s?.Trim().ToLowerInvariant() switch
    {
        "dos" or "original" or "original-dos" => PorArtChoice.Dos,
        "best" => PorArtChoice.Best,
        "amiga" => PorArtChoice.Amiga,
        _ => null,
    };
}

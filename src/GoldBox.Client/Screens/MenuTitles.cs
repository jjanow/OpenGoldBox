using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Por;

namespace GoldBox.Client.Screens;

/// <summary>
/// The main menu's title pictures (backlog step 17): each game's own title, read from the module the player's Client
/// already imported into the cache (<see cref="PorModuleCache.Find"/>: nothing is imported here, so a game not played
/// yet with this build shows none). Pool of Radiance under Best / Amiga with its Amiga folder: the Amiga intro's
/// painting (<c>art/amiga/intro/0/1</c>, as <see cref="Play.ClientArt.Title"/>); Curse and SotSB under Best / Amiga
/// with their Amiga folder: TITLE block 2 from the Amiga's TITLE.TLB (docs/re/cotab-amiga-art.md section 6a,
/// sotsb-amiga-art.md section 5a); otherwise DOS TITLE block 2, the title screen of every game.
/// </summary>
public static class MenuTitles
{
    /// <summary>The DOS title screen's block in TITLE.DAX.</summary>
    public const int DosTitleBlock = 2;

    /// <summary>
    /// The title picture of the game in <paramref name="entry"/>, or null when its folder is not set up or not imported
    /// with this build (or the module cannot be read). The Amiga folder's module is looked for first, then the DOS-only
    /// one (a folder the Client found unusable was imported without it).
    /// </summary>
    public static PorArtImage? Load(LibraryGame entry, string cacheRoot, PorArtChoice choice)
    {
        if (entry.Folder is not { Length: > 0 } folder || !Directory.Exists(folder))
            return null;
        try
        {
            string? amiga = entry.AmigaFolder is { Length: > 0 } a && Directory.Exists(a) ? a : null;
            string? module = null;
            bool withAmiga = false;
            if (amiga is not null)
            {
                try
                {
                    module = PorModuleCache.Find(folder, cacheRoot, amiga);
                    withAmiga = module is not null;
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or FormatException or ArgumentException)
                {
                    // An Amiga folder whose files cannot be read: the DOS-only module.
                }
            }
            module ??= PorModuleCache.Find(folder, cacheRoot);
            if (module is null || PorModuleCache.IsDqk(folder)) // her title has more than the menu's 32 colours: none, as Pools
                return null;
            return Pick(GameModule.OpenContent(module), withAmiga ? choice : PorArtChoice.Dos);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or FormatException
                                      or System.Text.Json.JsonException or InvalidDataException or ArgumentException)
        {
            Console.Error.WriteLine($"title picture of {entry.Folder}: {e.Message}");
            return null;
        }
    }

    /// <summary>The title picture in <paramref name="content"/>: the Amiga painting (any setting but Original DOS) when
    /// the module has it, else TITLE block 2 in the variant <paramref name="choice"/> picks (Curse's and SotSB's Amiga
    /// block when imported), else DOS TITLE block 2.</summary>
    public static PorArtImage? Pick(IGameContent content, PorArtChoice choice)
    {
        if (choice != PorArtChoice.Dos
            && content.Art(PorAmigaArt.IntroContainer.ToUpperInvariant(), PorAmigaArt.TitleId, PorArtChoice.Amiga)
                is { Variant: not "dos", Frames: [{ Items.Count: > 0 }, ..] } amiga)
            return amiga;
        if (choice != PorArtChoice.Dos
            && content.Art(Play.ClientArt.IntroContainer, DosTitleBlock, choice) is { Variant: not "dos", Frames: [{ Items.Count: > 0 }, ..] } title)
            return title;
        return content.Art(Play.ClientArt.IntroContainer, DosTitleBlock, PorArtChoice.Dos)
            is { Frames: [{ Items.Count: > 0 }, ..] } dos ? dos : null;
    }

    /// <summary>The share of each colour the picture keeps behind the menu's text.</summary>
    public const double Dim = 0.35;

    /// <summary><paramref name="rgb"/> (16 or 32 triplets) darkened to <see cref="Dim"/>.</summary>
    public static byte[] Dimmed(byte[] rgb) => [.. rgb.Take(32 * 3).Select(c => (byte)Math.Round(c * Dim))];
}

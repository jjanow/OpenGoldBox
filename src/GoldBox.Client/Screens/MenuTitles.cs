using GoldBox.Client.Play;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Data.Dax;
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
/// sotsb-amiga-art.md section 5a); the two VGA games use their own intro pages. The other games use DOS TITLE block 2.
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
            if (GameDetector.Detect(folder).Game == GameProfiles.Pod)
            {
                string pools = PodModule.CachePath(folder, cacheRoot);
                return File.Exists(Path.Combine(pools, ModuleManifest.FileName))
                    ? Pick(GameModule.OpenContent(pools), PorArtChoice.Dos) : null;
            }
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
            if (module is null)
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
        if (content is GameModule pools && pools.Game == GameProfiles.Pod)
            return Vga(TitlePagesMovie.Load(pools.Origin, PodIntro.Block(PodIntroStep.Second))); // block 2 has the game's name; 3, the "title page", is the credits
        if (content is GameModule m && m.Game == GameProfiles.Dqk)
            return Vga(DqkTitleMovie.Page(m, 4)); // the title lettering over its background, parts 7 and 5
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

    // The menu has two 16-colour runs. Split the widest colour range at its population median,
    // then use the pixel-weighted mean of each group. All of this runs on the title loader thread.
    private static PorArtImage? Vga((byte[] Pixels, VgaPalette Dac)? page)
    {
        if (page is not { } p)
            return null;
        byte[] rgb = p.Dac.Rgb8();
        var counts = new int[256];
        foreach (byte pixel in p.Pixels)
            counts[pixel]++;
        var groups = new List<int[]> { Enumerable.Range(0, 256).Where(i => counts[i] > 0).ToArray() };
        while (groups.Count < 32)
        {
            int widest = 0, channel = 0;
            int[]? split = null;
            foreach (var group in groups)
                for (int c = 0; c < 3; c++)
                {
                    int range = group.Max(i => rgb[3 * i + c]) - group.Min(i => rgb[3 * i + c]);
                    if (range > widest)
                        (widest, channel, split) = (range, c, group);
                }
            if (split is null)
                break;
            Array.Sort(split, (i, j) => rgb[3 * i + channel].CompareTo(rgb[3 * j + channel]));
            int half = split.Sum(i => counts[i]) / 2, cut = 1;
            int sum = counts[split[0]];
            while (sum < half && cut < split.Length - 1)
                sum += counts[split[cut++]];
            groups.Remove(split);
            groups.Add(split[..cut]);
            groups.Add(split[cut..]);
        }

        var map = new byte[256];
        var palette = new byte[32 * 3];
        for (int k = 0; k < groups.Count; k++)
        {
            var group = groups[k];
            foreach (int i in group)
                map[i] = (byte)k;
            int total = group.Sum(i => counts[i]);
            for (int c = 0; c < 3; c++)
                palette[3 * k + c] = (byte)(group.Sum(i => rgb[3 * i + c] * counts[i]) / total);
        }
        var frame = DaxPicture.Create(320, 200, 0, 0, [Array.ConvertAll(p.Pixels, i => map[i])]);
        return new PorArtImage("dos", [frame], palette);
    }

    /// <summary>The share of each colour the picture keeps behind the menu's text.</summary>
    public const double Dim = 0.35;

    /// <summary><paramref name="rgb"/> (16 or 32 triplets) darkened to <see cref="Dim"/>.</summary>
    public static byte[] Dimmed(byte[] rgb) => [.. rgb.Take(32 * 3).Select(c => (byte)Math.Round(c * Dim))];
}

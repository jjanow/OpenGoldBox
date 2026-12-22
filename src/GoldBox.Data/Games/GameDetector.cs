using System.Security.Cryptography;
using System.Text;

namespace GoldBox.Data.Games;

/// <summary>What <see cref="GameDetector.Detect"/> found in a folder.</summary>
/// <param name="Game">The game, or null when the folder names none or more than one.</param>
/// <param name="Release">The release by START.EXE's hash (<see cref="GameProfile.KnownReleases"/>), or null when unknown.</param>
/// <param name="Reason">For messages: why the folder was or was not taken as <paramref name="Game"/>.</param>
public sealed record GameDetection(GameProfile? Game, string? Release, string Reason);

/// <summary>
/// A game folder is not the game an importer was asked for (or names no game). An <see cref="IOException"/>, so the
/// importer's callers (the command line, the module cache, the Client's game-folder screen) report it as they report
/// a missing file.
/// </summary>
public sealed class WrongGameFolderException(string message, GameDetection detection) : IOException(message)
{
    public GameDetection Detection { get; } = detection;
}

/// <summary>
/// Tells the Gold Box games' DOS folders apart (docs/multi-game.md "Build order" 1). By files, not by the program's
/// hash, so other releases of a known game still import: <c>ECL1.DAX</c>… must be there, then each game's signs count:
/// the configuration file named in START.EXE's text (<see cref="GameProfile.ConfigFile"/>; every program reads its own),
/// and the files only that game has (<see cref="GameProfile.MarkerFiles"/>). When signs of several games are
/// there, the one START.EXE names wins (Champions of Krynn's folder holds Curse's TILES.DAX and SotSB's SOUND.DAX). The hash only names the release.
/// </summary>
public static class GameDetector
{
    public static GameDetection Detect(string folder)
    {
        if (!Directory.Exists(folder))
            return new GameDetection(null, null, $"{folder} is not a folder");
        if (Data.Dqk.DqkFiles.IsGame(folder)) // HLIB libraries instead of DAX files: only the Dark Queen has them
        {
            var dqk = GameProfiles.Dqk;
            string? version = dqk.KnownReleases.GetValueOrDefault(
                Convert.ToHexStringLower(SHA256.HashData(new Data.Dqk.DqkFiles(folder).Read(dqk.ReleaseFile)!)));
            return new GameDetection(dqk, version, $"{dqk.Title}: {dqk.ReleaseFile}, ECL.GLB" +
                                                   (version is null ? $" (release not known by its {dqk.ReleaseFile})" : $" (v{version})"));
        }
        var files = Directory.EnumerateFiles(folder)
            .GroupBy(f => Path.GetFileName(f).ToUpperInvariant())
            .ToDictionary(g => g.Key, g => g.First());
        if (!files.Keys.Any(f => f.Length == "ECL1.DAX".Length && f.StartsWith("ECL", StringComparison.Ordinal)
                                  && f.EndsWith(".DAX", StringComparison.Ordinal) && char.IsAsciiDigit(f[3])))
            return new GameDetection(null, null, $"{folder} has no ECL1.DAX …: not a Gold Box game folder");

        byte[]? exe = files.TryGetValue("START.EXE", out var exePath) ? File.ReadAllBytes(exePath) : null;
        string? text = exe is null ? null : Encoding.Latin1.GetString(exe).ToUpperInvariant();
        var signs = new Dictionary<GameProfile, List<string>>();
        foreach (var g in GameProfiles.All)
        {
            var found = g.MarkerFiles.Where(files.ContainsKey).ToList();
            if (text is not null && text.Contains(g.ConfigFile, StringComparison.Ordinal))
                found.Add($"START.EXE names {g.ConfigFile}");
            if (found.Count > 0)
                signs[g] = found;
        }
        if (signs.Count == 0)
            return new GameDetection(null, null,
                $"{folder} has Gold Box scripts but no sign of {string.Join(", ", GameProfiles.All.Select(g => g.Title))}");
        if (signs.Count > 1 && text is not null
            && signs.Where(kv => kv.Value.Contains($"START.EXE names {kv.Key.ConfigFile}")).ToList() is [var named])
            signs = new Dictionary<GameProfile, List<string>> { [named.Key] = named.Value }; // the program decides: CoK's folder holds TILES.DAX and SOUND.DAX too
        if (signs.Count > 1)
            return new GameDetection(null, null, $"{folder} mixes games' files: " +
                string.Join("; ", signs.Select(kv => $"{kv.Key.Title} ({string.Join(", ", kv.Value)})")));
        var (game, why) = signs.First();
        byte[]? releaseExe = game.ReleaseFile == "START.EXE" ? exe
            : files.TryGetValue(game.ReleaseFile, out var releasePath) ? File.ReadAllBytes(releasePath) : null;
        string? release = releaseExe is null ? null
            : game.KnownReleases.GetValueOrDefault(Convert.ToHexStringLower(SHA256.HashData(releaseExe)));
        return new GameDetection(game, release, $"{game.Title}: {string.Join(", ", why)}" +
                                                (release is null ? $" (release not known by its {game.ReleaseFile})" : $" (v{release})"));
    }

    /// <summary>
    /// The detection of <paramref name="folder"/> when it is <paramref name="expected"/>'s folder; otherwise throws
    /// <see cref="WrongGameFolderException"/> naming what the folder is (and the importer that takes it).
    /// </summary>
    public static GameDetection Require(string folder, GameProfile expected)
    {
        var d = Detect(folder);
        if (d.Game == expected)
            return d;
        string what = d.Game is { } other
            ? $"{folder} is {other.Title}, not {expected.Title}" +
              (other.Importable ? $" (import it with 'goldbox-import {other.Id}')" : " (not importable yet)")
            : d.Reason;
        throw new WrongGameFolderException(what, d);
    }
}

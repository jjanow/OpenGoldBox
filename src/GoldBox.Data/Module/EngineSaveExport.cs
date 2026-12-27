using GoldBox.Core.Ecl.Profiles;
using GoldBox.Data.Module.Cok;
using GoldBox.Data.Module.Cotab;
using GoldBox.Data.Module.Dkk;
using GoldBox.Data.Module.Dqk;
using GoldBox.Data.Module.Pod;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Module.Sotsb;

namespace GoldBox.Data.Module;

/// <summary>What an export of a whole save game would do in a folder, before anything is written.</summary>
/// <param name="Files">The files in order (the save game first), each with the file of that name already there (in any
/// case), or null.</param>
/// <param name="Stale">Files of the replaced save that this one does not have (a member's items or effects, the slot's
/// vault): the DOS game would read them with the new save, so a write removes them.</param>
/// <param name="Cuts">What the DOS files cannot hold: hit points above 255 (one byte), what Pool of Radiance's vault keeps
/// (<see cref="PorVault.ExportNotes"/>).</param>
public sealed record SaveExportPlan(string Folder, IReadOnlyList<(string Name, byte[] Bytes, string? Existing)> Files,
    IReadOnlyList<string> Stale, IReadOnlyList<string> Cuts)
{
    /// <summary>The files a write would replace or remove.</summary>
    public IEnumerable<string> Existing => Files.Select(f => f.Existing).OfType<string>().Concat(Stale);
}

/// <summary>
/// An engine save as its DOS game's own save files, for any of the eight games (docs/character-format.md section 9): the
/// game is the save's VM profile, the files are its <c>*EngineSave.ToOriginalFiles</c>. The importer tool's
/// <c>save-export</c> and the Client's character manager both call it.
/// </summary>
public static class EngineSaveExport
{
    private sealed record Game(Func<EngineSaveDocument, char?, IReadOnlyList<(string Name, byte[] Bytes)>> Files, string Record,
        string[] Side, bool Vault = false, bool GtsfVault = false);

    private static readonly Dictionary<string, Game> Games = new(StringComparer.Ordinal)
    {
        [EclProfiles.Por13Name] = new(PorFiles, ".SAV", [".ITM", ".SPC"]),
        [EclProfiles.Cotab13Name] = new(CotabEngineSave.ToOriginalFiles, ".SAV", [CotabEngineSave.ItemExtension, CotabEngineSave.EffectExtension]),
        [EclProfiles.Gtsf12Name] = new(CotabEngineSave.ToOriginalFiles, ".SAV", [CotabEngineSave.ItemExtension, CotabEngineSave.EffectExtension], GtsfVault: true),
        [EclProfiles.Sotsb13Name] = new(SotsbEngineSave.ToOriginalFiles, ".SAV", [SotsbSaveGame.ItemExtension, SotsbSaveGame.EffectExtension]),
        [EclProfiles.Pod110Name] = new(PodEngineSave.ToOriginalFiles, ".SAV", [PodSaveGame.ItemExtension, PodSaveGame.EffectExtension], true),
        [EclProfiles.Cok12Name] = new(CokEngineSave.ToOriginalFiles, ".SAV", [CokSaveGame.ItemExtension, CokSaveGame.EffectExtension]),
        [EclProfiles.Dkk110Name] = new(DkkEngineSave.ToOriginalFiles, DkkSaveGame.RecordExtension,
            [DkkSaveGame.CasterExtension, DkkSaveGame.ItemExtension, DkkSaveGame.EffectExtension], true),
        [EclProfiles.Dqk11Name] = new(DqkEngineSave.ToOriginalFiles, ".QSV", [], true), // the members are in the save itself
    };

    /// <summary>PoR's, its effect files without what the DOS game does not know (<see cref="GoldBox.Core.Game.PorKnights.ForDos"/>).</summary>
    private static IReadOnlyList<(string Name, byte[] Bytes)> PorFiles(EngineSaveDocument save, char? letter) =>
        [.. PorEngineSave.ToOriginalFiles(save, letter)
            .Select(f => f.Name.EndsWith(".SPC", StringComparison.OrdinalIgnoreCase) && f.Bytes.Length > 0
                ? (f.Name, Bytes: GoldBox.Core.Game.PorKnights.ForDos(f.Bytes), Marks: true) : (f.Name, f.Bytes, Marks: false))
            .Where(f => !f.Marks || f.Bytes.Length > 0) // the game writes no empty file
            .Select(f => (f.Name, f.Bytes))];

    /// <summary>The original files of <paramref name="save"/>, named after slot <paramref name="letter"/> (A to J; null: the
    /// save's own, an error when it has none).</summary>
    public static IReadOnlyList<(string Name, byte[] Bytes)> Files(EngineSaveDocument save, char? letter = null) =>
        Of(save).Files(save, letter);

    private static Game Of(EngineSaveDocument save) =>
        Games.GetValueOrDefault(save.Vm) ?? throw new FormatException($"no original save files for VM profile {save.Vm}");

    public static SaveExportPlan Plan(EngineSaveDocument save, string folder, char? letter = null)
    {
        var game = Of(save);
        var there = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (Directory.Exists(folder))
            foreach (var f in Directory.EnumerateFiles(folder).Order(StringComparer.Ordinal))
                there.TryAdd(Path.GetFileName(f), f);
        var files = game.Files(save, letter);
        var written = files.Select(f => f.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var side = files.Where(f => f.Name.EndsWith(game.Record, StringComparison.OrdinalIgnoreCase))
            .SelectMany(f => game.Side.Select(x => Path.ChangeExtension(f.Name, x)));
        if (game.Vault)
            side = side.Append(PodVault.FileName(files[0].Name[6])); // SAVGAMx
        if (game.GtsfVault)
            side = side.Append(Gtsf.GtsfVault.FileName(files[0].Name[6]));
        return new SaveExportPlan(folder, [.. files.Select(f => (f.Name, f.Bytes, there.GetValueOrDefault(f.Name)))],
            [.. side.Where(n => !written.Contains(n)).Select(n => there.GetValueOrDefault(n)).OfType<string>()],
            [.. SavedHitPoints.Cuts(save), .. PorVault.ExportNotes(save)]);
    }

    /// <summary>The first letter A to J the folder has no save game of, or null when all ten are taken.</summary>
    public static char? FreeLetter(string folder)
    {
        var used = Directory.Exists(folder)
            ? Directory.EnumerateFiles(folder).Select(f => Path.GetFileNameWithoutExtension(f).ToUpperInvariant()).ToHashSet() : [];
        for (char c = 'A'; c <= 'J'; c++)
            if (!used.Contains("SAVGAM" + c))
                return c;
        return null;
    }

    /// <summary>Writes the plan's files and removes the stale ones; without <paramref name="overwrite"/> any file in the
    /// way stops it before anything is written. Gives the names written.</summary>
    public static IReadOnlyList<string> Write(SaveExportPlan plan, bool overwrite)
    {
        if (!overwrite && plan.Existing.Concat(plan.Files.Select(f => Path.Combine(plan.Folder, f.Name)).Where(File.Exists)).FirstOrDefault() is { } there)
            throw new IOException($"{there} exists");
        Directory.CreateDirectory(plan.Folder);
        foreach (var (name, bytes, existing) in plan.Files)
            File.WriteAllBytes(existing ?? Path.Combine(plan.Folder, name), bytes);
        foreach (var s in plan.Stale)
            File.Delete(s);
        return [.. plan.Files.Select(f => f.Name)];
    }
}

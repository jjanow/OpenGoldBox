using System.Text;
using System.Text.Json;
using GoldBox.Characters;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Dkk;
using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Cok;
using GoldBox.Data.Module.Dkk;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Pod;
using GoldBox.Data.Por;

namespace GoldBox.Client.Play;

/// <summary>A character of a Champions saved game, as Death Knights' Add lists it.</summary>
public sealed record DkkChampion(string Name, string Note, byte[] Record, byte[]? Items, byte[]? Effects, SavedHitPoints? WideHp);

/// <summary>
/// Where Death Knights of Krynn finds Champions of Krynn's files (its Champions directory in the program): the Client's own
/// Champions saves and roster below <paramref name="SavesRoot"/>, the imported Champions modules' saves
/// (<see cref="AddRosters.ModuleSaves"/>, newest first) and Champions' game folder.
/// </summary>
public sealed record DkkChampions(string SavesRoot, string? CokGameDir, IReadOnlyList<string> CokModuleSaves)
{
    private string CokSaves => ModuleShell.Of(GameProfiles.Cok).SavesFolder(SavesRoot);

    /// <summary>Champions' roster in the Client (<c>NAME.WHO</c>, <see cref="CokMenuHooks.RosterFolder"/>).</summary>
    public string RosterFolder => Path.Combine(CokSaves, "characters");

    /// <summary>
    /// Load > Champions' slot <paramref name="letter"/> (<c>tpov_005a:1ef0</c>, DS:C468 = 0): the Client's own Champions save, its
    /// original files rebuilt (<see cref="CokEngineSave.ToOriginalFiles"/>), then an imported module's, else <c>SAVGAMx.DAT</c> of the
    /// game folder; null when none is there.
    /// </summary>
    public (byte[] Savgam, Func<string, byte[]?> Read, EngineSaveDocument? Doc)? Save(char letter)
    {
        foreach (var folder in (IEnumerable<string>)[CokSaves, .. CokModuleSaves])
        {
            var path = Path.Combine(folder, PorEngineSave.FileName(letter));
            if (!File.Exists(path))
                continue;
            try
            {
                var doc = PorEngineSave.Read(path);
                if (CokEngineSave.IsCok(doc))
                {
                    var files = CokEngineSave.ToOriginalFiles(doc, letter);
                    return (files[0].Bytes, PodSecretLoad.Reader(files), doc);
                }
            }
            catch (Exception x) when (x is IOException or FormatException or JsonException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine($"champions save {path}: {x.Message}"); // the next folder's
            }
        }
        if (CokGameDir is null || !Directory.Exists(CokGameDir))
            return null;
        var read = PodSecretLoad.FolderReader(CokGameDir);
        return read($"SAVGAM{char.ToUpperInvariant(letter)}.DAT") is { Length: CokSaveGame.Size } dat ? (dat, read, null) : null;
    }

    /// <summary>
    /// Loads slot <paramref name="letter"/>'s party into a new Death Knights game (<see cref="DkkCokLoad"/>); null when there is no
    /// such save.
    /// </summary>
    public IReadOnlyList<EclCharacter>? Load(char letter, EclVm vm, EclParty party, ref bool recalcMissing) =>
        Save(letter) is { } s ? DkkCokLoad.Load(vm, party, s.Savgam, s.Read, ref recalcMissing, s.Doc) : null;

    /// <summary>
    /// The members of the Champions saves in slots A..J, for Add (ours, as Pools of Darkness' Add lists Silver Blades': the program
    /// lists roster files only): NPCs and names in the party left out, the note says the slot.
    /// </summary>
    public List<DkkChampion> SaveMembers(IEnumerable<string> partyNames)
    {
        var party = partyNames.Select(n => n.TrimEnd()).ToHashSet(StringComparer.Ordinal);
        var list = new List<DkkChampion>();
        for (char slot = 'A'; slot <= 'J'; slot++)
        {
            if (Save(slot) is not { } save)
                continue;
            foreach (var stem in new CokSaveGame(save.Savgam).PartyFileStems)
            {
                if (save.Read(stem + CokSaveGame.RecordExtension) is not { Length: DkkCokImport.CokSize } who || DkkCokImport.LoadDrops(who))
                    continue;
                var name = Encoding.Latin1.GetString(who, 1, Math.Min((int)who[0], 15)).TrimEnd();
                if (!party.Contains(name))
                    list.Add(new DkkChampion(name, "from saved game " + slot, who, save.Read(stem + CokSaveGame.ItemExtension),
                        save.Read(stem + CokSaveGame.EffectExtension), SavedHitPoints.Of(save.Doc, name)));
            }
        }
        return list;
    }

    /// <summary>The import's recalculations from Death Knights' own tables: the running module's when it is Death Knights', else the
    /// game folder's; null when neither has them.</summary>
    public static Action<EclCharacter>? Recalculations(IGameContent? running, string? dkkDir)
    {
        try
        {
            if (running is GameModule m && m.Game == GameProfiles.Dkk
                && DkkCharacterFiles.RecalculationsOf(DkkFight.Kit(m)) is { } own)
                return own;
            return dkkDir is not null && Directory.Exists(dkkDir)
                ? DkkCharacterFiles.RecalculationsOf(DkkFight.Kit(new DkkGameDirectory(dkkDir))) : null;
        }
        catch (Exception e) when (e is IOException or FormatException or JsonException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}

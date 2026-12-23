using GoldBox.Characters;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Dqk;
using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Dkk;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Pod;
using GoldBox.Data.Por;

namespace GoldBox.Client.Play;

/// <summary>
/// Where The Dark Queen of Krynn finds Death Knights' characters (its Death Knights directory in the program): the Client's own Death Knights saves and roster below
/// <paramref name="SavesRoot"/>, the imported Death Knights modules' saves (<see cref="AddRosters.ModuleSaves"/>, newest first) and Death Knights' game folder.
/// </summary>
public sealed record DqkDeathKnights(string SavesRoot, string? DkkGameDir, IReadOnlyList<string> DkkModuleSaves)
{
    private string DkkSaves => ModuleShell.Of(GameProfiles.Dkk).SavesFolder(SavesRoot);

    /// <summary>Death Knights' roster in the Client (<c>NAME.PC</c>).</summary>
    public string RosterFolder => Path.Combine(DkkSaves, "characters");

    /// <summary>The party of Death Knights' save <paramref name="letter"/>: the player's own, then a module's, then the game folder's; null when there is none.</summary>
    public IReadOnlyList<PodAddCharacter>? Party(char letter)
    {
        foreach (var folder in (IEnumerable<string>)[DkkSaves, .. DkkModuleSaves])
        {
            var path = Path.Combine(folder, PorEngineSave.FileName(letter));
            if (File.Exists(path) && Read(path, () => PorEngineSave.Read(path) is { } doc && DkkEngineSave.IsDkk(doc) ? doc : null) is { } save
                && Read(path, () => DkkEngineSave.ToOriginalFiles(save, letter)) is { } files)
                return Members(files[0].Bytes, PodSecretLoad.Reader(files), letter, save);
        }
        if (DkkGameDir is null || !Directory.Exists(DkkGameDir))
            return null;
        var read = PodSecretLoad.FolderReader(DkkGameDir);
        return read(DkkSaveGame.FileName(letter)) is { Length: DkkSaveGame.Size } pty ? Members(pty, read, letter, null) : null;
    }

    private static List<PodAddCharacter> Members(byte[] pty, Func<string, byte[]?> read, char letter, EngineSaveDocument? save)
    {
        var list = new List<PodAddCharacter>();
        foreach (var stem in new DkkSaveGame(pty).PartyFileStems)
            if (read(stem + DkkSaveGame.RecordExtension) is { Length: DkkRecord.CharacterSize } record)
                list.Add(Character(record, read(stem + DkkSaveGame.CasterExtension), read(stem + DkkSaveGame.ItemExtension),
                    read(stem + DkkSaveGame.EffectExtension), "from saved game " + letter, save));
        return list;
    }

    private static PodAddCharacter Character(byte[] record, byte[]? caster, byte[]? items, byte[]? effects, string note, EngineSaveDocument? save)
    {
        var name = EclCharacter.NameOf(record);
        return new PodAddCharacter(name, note, DqkCharacterLoad.DeathKnights, DkkRecord.Join(record, caster), items ?? [], effects ?? [], SavedHitPoints.Of(save, name));
    }

    /// <summary>For Add: the roster, then the members of the saves in slots A..J (ours, as Death Knights' Add lists Champions': the program lists roster files only);
    /// NPCs and names in the party left out.</summary>
    public IReadOnlyList<PodAddCharacter> Characters(IEnumerable<string> partyNames)
    {
        var party = partyNames.Select(n => n.TrimEnd()).ToHashSet(StringComparer.Ordinal);
        var list = new List<PodAddCharacter>();
        if (Directory.Exists(RosterFolder))
            foreach (var (file, _) in DkkRosterFiles.List(RosterFolder, party))
                if (Read(file, () => DkkRosterFiles.Read(RosterFolder, file) is { } f ? Character(f.Record, f.Caster, f.Items, f.Effects, "", null) : null) is { } c)
                    list.Add(c);
        for (char slot = 'A'; slot <= 'J'; slot++)
            list.AddRange((Party(slot) ?? []).Where(c => c.Record[DkkSaveGame.NpcByte] < 0x80 && !party.Contains(c.Name.TrimEnd())));
        return list;
    }

    /// <summary>The manager's characters her Add takes: her own and Death Knights'.</summary>
    public static IReadOnlyList<PodAddCharacter> Manager(CharacterLibrary library, IEnumerable<string> names) =>
        [.. new AddRosters { Library = library }.Manager(DqkCharacterCodec.FormatId, DkkCharacterCodec.FormatId, "from Death Knights", names)
            .Select(c => new PodAddCharacter(c.Name, c.Note, c.Format == DqkCharacterCodec.FormatId ? DqkCharacterLoad.Own : DqkCharacterLoad.DeathKnights,
                c.Native.Record, [.. c.Native.Items.SelectMany(i => i)], [.. c.Native.Effects.SelectMany(e => e)], c.WideHp,
                c.Moved))];

    /// <summary>The import's recalculations for the character manager: the running game's when it is hers, else her game folder's; null when neither is there.</summary>
    public static Action<EclCharacter>? Recalculations(IGameContent? running, string? dqkDir) =>
        Read("The Dark Queen of Krynn", () => running?.Game == GameProfiles.Dqk ? running
                : dqkDir is not null && Directory.Exists(dqkDir) ? new DqkGameDirectory(dqkDir) : null) is { } content
            && Read("The Dark Queen of Krynn", () => PodProgram.RecalcFor(content)) is { } recalc ? DqkDkkImport.Recalculations(recalc) : null;

    private static T? Read<T>(string what, Func<T?> read) where T : class
    {
        try
        {
            return read();
        }
        catch (Exception e) when (e is IOException or FormatException or InvalidDataException or System.Text.Json.JsonException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"{what}: {e.Message}");
            return null;
        }
    }
}

using System.Text.Json;
using System.Text.Json.Nodes;
using GoldBox.Data.Module;
using GoldBox.Data.Por;

namespace GoldBox.Characters;

/// <summary>The codecs the manager knows, by format id.</summary>
public static class CharacterFormats
{
    public static IReadOnlyList<ICharacterCodec> All { get; } = [new PorCharacterCodec(), new CotabCharacterCodec()];

    public static ICharacterCodec Get(string format) =>
        All.FirstOrDefault(c => c.Format == format) ?? throw new FormatException(
            $"unknown character format '{format}' (known: {string.Join(", ", All.Select(c => c.Format))})");

    /// <summary>The codec whose creature record is <paramref name="length"/> bytes, or null.</summary>
    public static ICharacterCodec? ByRecordSize(int length) => length switch
    {
        PorCharacterCodec.RecordSize => Get(PorCharacterCodec.FormatId),
        CotabCharacterCodec.RecordSize => Get(CotabCharacterCodec.FormatId),
        _ => null,
    };
}

/// <summary>
/// Reads characters from any file the manager accepts (docs/character-format.md "Import"): a canonical character or
/// party file, a game's character record (PoR <c>.SAV</c> / <c>.CHA</c> with its <c>.ITM</c> / <c>.SPC</c>; Curse
/// <c>.SAV</c> / <c>.GUY</c> with <c>.SWG</c> / <c>.FX</c>), a whole original save game of either (<c>SAVGAMx.DAT</c>:
/// its party), the Client's engine saves and party-menu roster files.
/// </summary>
public static class CharacterImport
{
    public static List<CharacterDocument> Read(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"{path}: no such file");
        var name = Path.GetFileName(path);
        if (path.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            return ReadJson(path);
        long size = new FileInfo(path).Length;
        if (size == PorSaveGame.Size && name.StartsWith("SAVGAM", StringComparison.OrdinalIgnoreCase))
            return [.. PorCharacterFiles.ReadSaveGameParty(path).Select(n => Decode(PorCharacterCodec.FormatId, n))];
        if (size == CotabCharacterFiles.SaveGameSize && name.StartsWith("SAVGAM", StringComparison.OrdinalIgnoreCase))
            return [.. CotabCharacterFiles.ReadSaveGameParty(path).Select(n => Decode(CotabCharacterCodec.FormatId, n))];
        if (CharacterFormats.ByRecordSize((int)size) is { Format: PorCharacterCodec.FormatId })
            return [Decode(PorCharacterCodec.FormatId, PorCharacterFiles.Read(path))];
        if (CharacterFormats.ByRecordSize((int)size) is { Format: CotabCharacterCodec.FormatId })
            return [Decode(CotabCharacterCodec.FormatId, CotabCharacterFiles.Read(path))];
        throw new FormatException($"{path}: not a character file the manager knows ({size} bytes)");
    }

    private static CharacterDocument Decode(string format, NativeCharacter n) => CharacterFormats.Get(format).Decode(n);

    private static List<CharacterDocument> ReadJson(string path)
    {
        var node = JsonNode.Parse(File.ReadAllText(path)) as JsonObject
            ?? throw new FormatException($"{path}: not a JSON object");
        var format = node["format"]?.GetValue<string>();
        if (format == CharacterDocument.CurrentFormat)
            return [CharacterLibrary.Read(path)];
        if (format == PartyDocument.CurrentFormat)
            return CharacterLibrary.ReadParty(path).Members;
        if (node.ContainsKey("party") && node.ContainsKey("module"))
            return [.. PorCharacterFiles.ReadEngineSaveParty(path).Select(n => Decode(PorCharacterCodec.FormatId, n))];
        if (node.ContainsKey("raw"))
            return [Decode(PorCharacterCodec.FormatId,
                PorCharacterFiles.FromSaved(JsonSerializer.Deserialize<SavedCharacter>(node, ModuleJson.Options)!))];
        throw new FormatException($"{path}: not a character, party, engine save or roster file");
    }
}

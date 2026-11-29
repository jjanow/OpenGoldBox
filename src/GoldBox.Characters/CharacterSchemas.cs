using GoldBox.Data.Module;

namespace GoldBox.Characters;

/// <summary>JSON schemas of the character manager's files (docs/character-format.md), generated from the types as the
/// module schemas are (<see cref="ModuleSchemas.Generate"/>), kept in <c>src/GoldBox.Characters/Schemas/</c> and checked
/// by a test; <c>goldbox-chars schemas DIR</c> writes them again after a change.</summary>
public static class CharacterSchemas
{
    public static readonly IReadOnlyList<(string File, Type Type)> Documents =
    [
        ("character.schema.json", typeof(CharacterDocument)),
        ("party.schema.json", typeof(PartyDocument)),
    ];

    public static void WriteAll(string folder)
    {
        Directory.CreateDirectory(folder);
        foreach (var (file, type) in Documents)
            File.WriteAllText(Path.Combine(folder, file), ModuleSchemas.Generate(type));
    }
}

using System.Text;
using GoldBox.Core.Ecl;
using GoldBox.Data.Module.Cotab;

namespace GoldBox.Characters;

/// <summary>
/// The three sources of Curse's Add (<c>tpov_00a7:3648</c>, the mode byte DS:759E; docs/re/cotab-start-menu.md section 4
/// "Add"): the list <c>tpov_00a1:0465</c> → <c>:008b</c> builds for each and LoadChar <c>tpov_00a1:22a0</c> in that
/// mode. The conversions are the character manager's (<see cref="CotabPorImport"/>, <see cref="CotabHillsfarImport"/>)
/// with the original bugs fixed as everywhere in the game (docs/re/original-bugs.md).
/// </summary>
public static class CotabAddSources
{
    /// <summary>DS:759E.</summary>
    public enum Mode { Curse = 0, Pool = 1, Hillsfar = 2 }

    /// <summary>One list row: the file, the character's name and the row as shown.</summary>
    public sealed record Entry(string File, string Name, string Shown);

    // DS:0508 (name offset by mode), DS:050B (the NPC byte's offset, words), DS:0511 (the file size, words)
    private static readonly int[] NameAt = [0, 0, 4], NpcAt = [0xF7, 0x84, 0x13], FileSize = [0x1A6, 0x11D, 0xBC];

    /// <summary>The search patterns of a mode in the program's order (<c>tpov_00a1:044d</c>–<c>045f</c>): Pool lists
    /// every <c>*.cha</c>, then every <c>*.sav</c>.</summary>
    public static IReadOnlyList<string> Extensions(Mode mode) => mode switch
    {
        Mode.Pool => [".cha", ".sav"],
        Mode.Hillsfar => [".hil"],
        _ => [".guy"],
    };

    /// <summary>
    /// <c>tpov_00a1:008b</c> for each pattern of <paramref name="mode"/> in <paramref name="folder"/> (the program's
    /// save folder): files of exactly the mode's size; the name read at the mode's offset (a 16-byte Pascal string, a
    /// C string for Hillsfar); left out when the NPC byte is above 0x7F (not tested for Hillsfar) or the name padded to
    /// 15 equals a party member's. The row is the name padded to 15, then for a file whose name has <c>.SAV</c> at its
    /// 9th character <paramref name="savedGameNote"/> (<c>tpov_00a1:007a</c>) and the file name's 7th character;
    /// 40 characters at most. Files come by name (DOSBox-X: the folder's order).
    /// </summary>
    public static List<Entry> List(string folder, Mode mode, IEnumerable<string> partyNames, string savedGameNote)
    {
        var list = new List<Entry>();
        if (!Directory.Exists(folder))
            return list;
        var members = partyNames.Select(Pad15).ToHashSet(StringComparer.Ordinal);
        int m = (int)mode;
        foreach (var ext in Extensions(mode))
            foreach (var f in Directory.EnumerateFiles(folder)
                         .Where(f => Path.GetExtension(f).Equals(ext, StringComparison.OrdinalIgnoreCase))
                         .OrderBy(f => Path.GetFileName(f).ToUpperInvariant(), StringComparer.Ordinal))
            {
                if (new FileInfo(f).Length != FileSize[m])
                    continue;
                var b = File.ReadAllBytes(f);
                string name = mode == Mode.Hillsfar
                    ? CotabHillsfarImport.Name(b)
                    : Encoding.Latin1.GetString(b, NameAt[m] + 1, Math.Min((int)b[NameAt[m]], 15));
                int npc = mode == Mode.Hillsfar ? 0 : b[NpcAt[m]];
                if (npc >= 0x80 || members.Contains(Pad15(name)))
                    continue;
                string file = Path.GetFileName(f).ToUpperInvariant();
                string note = file.Length >= 12 && file.Substring(8, 4) == ".SAV" ? savedGameNote + file[6] : "";
                string shown = Pad15(name) + note;
                list.Add(new Entry(f, name, shown.Length > 40 ? shown[..40] : shown));
            }
        return list;
    }

    private static string Pad15(string name) => (name.Length > 15 ? name[..15] : name).PadRight(15);

    /// <summary>
    /// LoadChar in Pool mode: the PoR record converted (<c>tpov_00a1:14b3</c>,
    /// <see cref="CotabPorImport.ConvertRecord"/>), then the side files named after the converted character's cleaned
    /// name (<c>NAME.swg</c>, <c>NAME.fx</c>) and PoR's effects of the kept set
    /// (<see cref="CotabPorImport.KeptEffects"/>), then the load recalculation through
    /// <see cref="CotabSaveGame.LoadChar"/>. Fixed as in the character manager: the Strength slip, and the PoR effects
    /// are the picked file's own (<c>STEM.SPC</c>), so a saved-game member keeps its racial abilities
    /// (the program looks for <c>NAME.spc</c>).
    /// </summary>
    public static EclCharacter LoadPool(string file, CotabProgram prog, EclVm vm, ref bool recalcMissing)
    {
        return LoadPool(PorCharacterFiles.Read(file), prog, vm, ref recalcMissing, Path.GetDirectoryName(Path.GetFullPath(file))!);
    }

    /// <summary>The same for a PoR character held elsewhere (the Client's PoR roster and saves, the character manager):
    /// <paramref name="dir"/> is the folder of the side files <c>NAME.swg</c> / <c>NAME.fx</c>, null for none.</summary>
    public static EclCharacter LoadPool(NativeCharacter por, CotabProgram prog, EclVm vm, ref bool recalcMissing, string? dir = null)
    {
        var record = CotabPorImport.ConvertRecord(por.Record, prog, fixStrength: true);
        string clean = CotabCharacterFiles.Stem(Encoding.Latin1.GetString(record, 1, Math.Min((int)record[0], 15)));
        byte[]? items = dir is not null && PorCharacterFiles.Find(dir, clean + ".swg") is { } swg ? File.ReadAllBytes(swg) : null;
        var effects = new List<byte>();
        if (dir is not null && PorCharacterFiles.Find(dir, clean + ".fx") is { } fx)
            effects.AddRange(File.ReadAllBytes(fx));
        foreach (var e in por.Effects.Where(e => CotabPorImport.KeptEffects.Contains(e[0])))
            effects.AddRange(e);
        foreach (var e in CotabPorImport.KnightEffects(record, effects.Chunk(9)))
            effects.AddRange(e);
        return CotabSaveGame.LoadChar(vm, record, items, [.. effects], ref recalcMissing);
    }

    /// <summary>
    /// LoadChar in Hillsfar mode (<see cref="CotabHillsfarImport.FromFolder"/>: the merge into a <c>.GUY</c> or
    /// <c>.CHA</c> of the same stored name, or a new character; its side files and the load recalculation), as a
    /// record of the game. A <see cref="FileNotFoundException"/> is the program's wait for a disk (a stored name
    /// matched but the file named like the <c>.HIL</c> is missing).
    /// </summary>
    public static EclCharacter LoadHillsfar(string file, CotabProgram prog)
    {
        var n = CotabHillsfarImport.FromFolder(file, prog).Character;
        var c = new EclCharacter([.. n.Record], GoldBox.Core.Ecl.Profiles.EclProfiles.Cotab13.RecordSize);
        foreach (var i in n.Items)
            c.Items.Add([.. i]);
        foreach (var e in n.Effects)
            c.Effects.Add([.. e]);
        foreach (int o in (int[])[0x14D, 0x14F, 0xF2, 0xF4, 0x18D, 0x18F, 0x189, 0x18B])
            c.Record.AsSpan(o, 2).Clear();
        return c;
    }
}

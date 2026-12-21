using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Module.Pod;
using GoldBox.Data.Module.Sotsb;

namespace GoldBox.Data.Pod;

/// <summary>
/// Load Saved Game > SECRET, PoD <c>tpov_006e:203e</c> with DS:AE83 = 0 (read s187 lane S from the instructions,
/// docs/re/pod-characters.md section 2): the slot's file is the SotSB directory DS:92D4 + "savgam" + letter + ".dat"
/// (CS:1FE3, the member extension ".sav" CS:1FDE). Of SotSB's <c>SAVGAMx.DAT</c> only the member count at 0x1414 and
/// the stems after it are read (<c>:241b</c>–<c>:245e</c>); SotSB's globals, position and modes are not, nor the map
/// and wall-set reloads (<c>:2768</c>, <c>:27b4</c> skip for DS:AE83 = 0). DS:8811 := 0 (<c>:2352</c>: 1 only for a
/// Pools load), DS:8810 := 1 and global byte 0x1F (the party size) := 0 (<c>:24b4</c>–<c>:24bd</c>); then per stem
/// (count 1..n, string[40] stride 0x29): DS:92D4 + stem + ".sav" tested (root:55e; missing: skipped, <c>:2555</c>), a
/// 0x1FE record, <c>tpov_006e:10ba</c> (the SotSB import, <see cref="PodSotsbImport.Import"/> with its <c>.stf</c> /
/// <c>.sfx</c>; the flag argument picks only the disk prompt's text, <c>:1198</c>), an NPC (0x147 ≥ 0x80) freed and not
/// joined (<c>:25a3</c>–<c>:268b</c>), else the join <c>tpov_006e:1ea6</c> (<see cref="PodJoin.Join"/>). After all:
/// <c>tpov_006e:09f2</c> per member (the roster erase: the host's, <see cref="IPodRoster.Erase"/>), current := the
/// list head (<c>:275a</c>), DS:880C := 0 (<c>:2818</c>). The game is not a loaded one: Begin starts it as a new game
/// with this party (DS:8811 = 0). The program appends to the list without freeing it; its start menu offers Load only
/// with no current character, so the list is empty there.
/// </summary>
public static class PodSecretLoad
{
    /// <summary>The members PoD reads from <paramref name="savgam"/> (a SotSB <c>SAVGAMx.DAT</c>), their files by
    /// <paramref name="read"/> (name → bytes, any case; null = absent), joined into <paramref name="g"/>'s party.
    /// Returns the members joined. More than 8 stems (a broken file: the program reads past its stem buffer) are cut to 8.
    /// <paramref name="save"/>: the Client's SotSB engine save the files were rebuilt from, whose <c>hitPoints</c> (HP above
    /// 255; the rebuilt records hold 255) go back on the converted members (wide HP, docs/re/wide-hp.md section 6).</summary>
    public static IReadOnlyList<EclCharacter> Load(PodGame g, byte[] savgam, Func<string, byte[]?> read,
        Module.EngineSaveDocument? save = null)
    {
        var sg = new SotsbSaveGame(savgam);
        var m = g.Memory;
        var globals = m.PodGlobals;
        var party = m.Party ??= new EclParty();
        globals[PodJoin.PartySizeGlobal] = 0; // :24bd
        var recalcs = g.Recalc?.ImportRecalcs(g.PartyModifier);
        var joined = new List<EclCharacter>();
        foreach (var stem in sg.PartyFileStems)
        {
            if (read(stem + SotsbSaveGame.RecordExtension) is not { } who)
                continue; // root:55e: the file is not there
            var c = PodSotsbImport.Import(who, read(stem + SotsbSaveGame.ItemExtension), read(stem + SotsbSaveGame.EffectExtension), recalcs);
            if (PodSotsbImport.LoadDrops(c))
                continue; // :25a3: an NPC freed, not joined
            var e = new EclCharacter(c.Record, PodSaveGame.RecordSize);
            e.Items.AddRange(c.Items);
            e.Effects.AddRange(c.Effects);
            Module.SavedHitPoints.Of(save, e.Name)?.RestoreAfterSotsbImport(e);
            PodJoin.Join(party, e, globals, g.Recalc is { } r ? r.Class : null);
            joined.Add(e);
        }
        party.CurrentIndex = party.Members.Count > 0 ? 0 : -1; // :275a: current := the list head
        m.GameMode = 0;                                         // :2818: DS:880C := 0
        g.SecretLoaded();                                       // :2352: DS:8811 := 0 (the host's start menu copy)
        return joined;
    }

    /// <summary>A reader over <paramref name="files"/> (name → bytes, any case).</summary>
    public static Func<string, byte[]?> Reader(IEnumerable<(string Name, byte[] Bytes)> files)
    {
        var map = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, bytes) in files)
            map.TryAdd(name, bytes);
        return name => map.GetValueOrDefault(name);
    }

    /// <summary>A reader over the files in <paramref name="dir"/> (any case).</summary>
    public static Func<string, byte[]?> FolderReader(string dir) => name =>
        Directory.Exists(dir) && Directory.EnumerateFiles(dir)
            .FirstOrDefault(f => string.Equals(Path.GetFileName(f), name, StringComparison.OrdinalIgnoreCase)) is { } f
            ? File.ReadAllBytes(f) : null;
}

namespace GoldBox.Data.Pod;

/// <summary>
/// PoD v1.10's save and load menus around the file writer and reader (<see cref="Module.Pod.PodSaveGame"/>), read
/// s186 lane C from the instructions:
/// <list type="bullet">
/// <item>The save <c>tpov_006e:2989</c>(trim, slot Z): with slot Z set, slot 'Z' and DS:AE83 := 2 (PROGRAM 1's restart,
/// <see cref="PodGameFlow"/>); else <c>tpov_0108:00cb(9)</c> and the menu <c>tpov_0108:1009</c>(DS:294F "save which
/// game: ", DS:2EBF "A B C D E F G H I J"): a word 0..9 is the slot 'A' + word; an extended key ends the save when it
/// is Escape (DS:AAE6 set), any other asks again. DS:AE83 := 1 (the Pools folder DS:93D4). There is no overwrite
/// question. Then the drive check <c>:0450</c> and the "Put save disk in X:" loop (disk swaps, rule (b): not copied),
/// the room test (0x407 bytes for a new file plus the characters' <c>:2823</c> against the drive's free space; short:
/// DS:2059 "can't save.  disk is full." and nothing written; the Client shows it when the write fails), CS:2932
/// "Saving...Please Wait" on row 24 (disk time, rule (b)), the writer.</item>
/// <item>The load <c>tpov_006e:203e</c>(slot Z): the text window cleared; with slot Z set, 'Z' and DS:AE83 := 2; else
/// <c>tpov_0108:00cb(2)</c> and the menu (DS:28FD "load from where? ", DS:2E1B "Pools Secret Exit"): 0 Pools (DS:AE83
/// := 1, <c>savgam?.pty</c> in DS:93D4), 1 Secret (DS:AE83 := 0, Silver Blades' <c>savgam?.dat</c> in DS:92D4), 2 or
/// Escape (DS:AAE6 set) leaves. Then the drive check, the slots A..J whose file exists are put in the menu's word table
/// DS:AB0E in order (none: the load ends, no message), the menu (DS:2926 "load which game: ", DS:2EBF) of those
/// letters: Escape leaves, a letter whose file is there loads it (else the menu again); CS:2021 "Loading...Please
/// Wait" (disk time, not copied), the reader.</item>
/// </list>
/// Original bug fixed (docs/re/original-bugs.md "PoD load menu stray key"): any other extended key at "load from where?"
/// goes on with the folder of the last load or Add, or none; here it asks again.
/// </summary>
public static class PodSaveMenus
{
    /// <summary>The slot letters of DS:2EBF.</summary>
    public const string Slots = "ABCDEFGHIJ";

    /// <summary>The load's sources: DS:AE83 after the source menu (1 PoD's own saves, 0 Silver Blades').</summary>
    public const byte Pools = 1, Secret = 0;

    private const int Rounds = 64; // a scripted player out of answers: the menu given up

    private static string Text(PodGame g, string key, string fallback) =>
        g.Content.ModuleTexts()?.GetValueOrDefault(key) is { Length: > 0 } t ? t : fallback;

    private static string[] SlotWords(PodGame g)
    {
        var w = Text(g, "Msg.SaveSlots", "A B C D E F G H I J").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return w.Length == Slots.Length ? w : [.. Slots.Select(c => c.ToString())];
    }

    /// <summary>PoD <c>tpov_006e:2989</c>'s slot menu: the slot letter, or null when Escape ended the save.</summary>
    public static char? SaveSlot(PodGame g)
    {
        var words = SlotWords(g);
        string prompt = Text(g, "PodSave.SaveWhich", "save which game: ");
        for (int round = 0; round < Rounds; round++)
        {
            var (a, ext) = g.Player.KeyMenu(prompt, words);
            if (!ext && a is >= 0 and < 10)
                return Slots[a];
            if (ext && a == 0x1B)
                return null;
        }
        return null;
    }

    /// <summary>
    /// PoD <c>tpov_006e:203e</c>'s menus: the source (<see cref="Pools"/> or <see cref="Secret"/>) and the slot picked
    /// among those whose save <paramref name="exists"/>(source, letter); null when the load ends (Exit, Escape, no save).
    /// <paramref name="words"/>: another game's own source, its predecessor and Exit in place of the module's text.
    /// <paramref name="pools"/>: the engine's save list in place of the slot menu for PoD's own saves.
    /// </summary>
    public static (byte Source, char Letter)? LoadSlot(PodGame g, Func<byte, char, bool> exists, Func<char?>? pools = null,
        string[]? words = null)
    {
        var p = g.Player;
        p.ClearText(); // 047F:0F07(1, 1, 0x26, 0x16)
        var sources = words ?? Text(g, "PodStart.AddSources", "Pools Secret Exit").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (sources.Length != 3)
            sources = ["Pools", "Secret", "Exit"];
        string from = Text(g, "PodSave.LoadFrom", "load from where? ");
        byte? source = null;
        for (int round = 0; round < Rounds && source is null; round++)
        {
            var (a, ext) = p.KeyMenu(from, sources);
            if (ext ? a == 0x1B : a == 2)
                return null;
            if (!ext && a is 0 or 1)
                source = a == 0 ? Pools : Secret;
            // another extended key: asked again (the fix)
        }
        if (source is not { } src)
            return null;
        return (src == Pools && pools is not null ? pools() : PickSlot(g, c => exists(src, c))) is { } letter ? (src, letter) : null;
    }

    /// <summary>The camp's LOAD: the slot menu over this game's own saves (no "load from where?"); null when given up.</summary>
    public static char? LoadPools(PodGame g, Func<char, bool> exists) => PickSlot(g, exists);

    private static char? PickSlot(PodGame g, Func<char, bool> exists)
    {
        var p = g.Player;
        var shown = Slots.Where(exists).ToList();
        if (shown.Count == 0)
            return null;
        var words = SlotWords(g);
        var offered = shown.Select(c => words[Slots.IndexOf(c)]).ToList();
        string which = Text(g, "PodSave.LoadWhich", "load which game: ");
        for (int round = 0; round < Rounds; round++)
        {
            var (a, ext) = p.KeyMenu(which, offered);
            if (ext && a == 0x1B)
                return null;
            if (!ext && a >= 0 && a < shown.Count && exists(shown[a]))
                return shown[a];
        }
        return null;
    }
}

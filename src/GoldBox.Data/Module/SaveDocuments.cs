using System.Text.Json.Nodes;

namespace GoldBox.Data.Module;

// The engine save (docs/module-format.md section 15): one JSON file per saved game. byte[] properties are base64.
// Raw is authoritative, as in the module's records (section 11): the VM regions and the record bytes are what a load uses;
// `clock` and the records' `fields` are read-only views for tools and people.

/// <summary>The module a save was made with (section 15): the manifest's id and version, and its content hash.</summary>
public sealed record SaveModuleRef
{
    public required string Id { get; init; }
    public string? Version { get; init; }
    /// <summary><see cref="ModuleContentHash"/> of the module chain the save was made with (null: not known, e.g. a game folder).</summary>
    public string? ContentHash { get; init; }
}

/// <summary>
/// One VM memory region the VM profile marks as saved (section 5.1 <c>Regions</c>): its name, first address, cell width and
/// cells. 16-bit cells are little-endian words (2 bytes per address); 8-bit cells one byte per address.
/// </summary>
public sealed record SavedRegion
{
    public required string Name { get; init; }
    public int Start { get; init; }
    public int CellBits { get; init; }
    public required byte[] Cells { get; init; }
}

/// <summary>The party's square (PoR: DS:6AAD–6AB1, read by scripts at $C04B–$C04F).</summary>
public sealed record SavedPosition
{
    public int X { get; init; }
    public int Y { get; init; }
    /// <summary>8-way code: 0 N, 2 E, 4 S, 6 W.</summary>
    public int Facing { get; init; }
    /// <summary>Wall type ahead on the party's square ($C04E).</summary>
    public int WallAhead { get; init; }
    /// <summary>Event byte of the party's square ($C04F).</summary>
    public int EventByte { get; init; }
}

/// <summary>
/// The current script: its key and the bank it was loaded from. Under a profile that saves the script bytes (PoR)
/// the bytes are the <c>script</c> memory region, and they win over the module's copy on load (a script may have
/// changed itself); <see cref="MatchesModule"/> only records whether they equalled the module's copy when the save
/// was written.
/// </summary>
public sealed record SavedScript
{
    public required KeyRef Key { get; init; }
    /// <summary>The bank (PoR: the disk) the script was loaded from.</summary>
    public int Disk { get; init; }
    /// <summary>Whether the saved bytes equalled the module's script then (null: not checked). Informational.</summary>
    public bool? MatchesModule { get; init; }
}

/// <summary>A read-only view of the clock cells (PoR $49C6–$49CC); the memory region is what a load uses.</summary>
public sealed record SaveClock
{
    public int Year { get; init; }
    public int Month { get; init; }
    public int Day { get; init; }
    public int Hour { get; init; }
    public int Minute { get; init; }
}

/// <summary>One party member: the character record, its item and effect records (section 11 shapes).</summary>
public sealed record SavedCharacter
{
    /// <summary>The file stem the member was stored under in the original save (PoR <c>CHRDATA1</c>), kept for the round trip.</summary>
    public string? Stem { get; init; }
    public JsonObject? Fields { get; init; }
    public required byte[] Raw { get; init; }
    /// <summary>The item records in inventory order; null = no item file (PoR writes none for an empty list).</summary>
    public List<RecordDocument>? Items { get; init; }
    /// <summary>The effect records in list order; null = no effect file.</summary>
    public List<RecordDocument>? Effects { get; init; }
    /// <summary>Bytes after the last whole item record of the file (none in the shipped saves; the game's load ignores them).</summary>
    public byte[]? ItemsTrailing { get; init; }
    /// <summary>Bytes after the last whole effect record of the file.</summary>
    public byte[]? EffectsTrailing { get; init; }
    /// <summary>
    /// Wide hit points (backlog step 20, docs/re/wide-hp.md section 3 point 7): written only when current, maximum or
    /// rolled HP is above 255 (the record byte then holds 255), so every save with HP up to 255 stays as it was; applied
    /// after <see cref="Raw"/> on load. Null = the record bytes are the HP.
    /// </summary>
    public SavedHitPoints? HitPoints { get; init; }
}

/// <summary>A member's HP values with no cap (<see cref="SavedCharacter.HitPoints"/>).</summary>
public sealed record SavedHitPoints
{
    public int Current { get; init; }
    public int Max { get; init; }
    public int Rolled { get; init; }
    /// <summary>
    /// The record's drain byte when it is above 255, else null (the byte is the value): the HP lost to level drains
    /// (<see cref="Core.Ecl.EclCharacter.DrainedHp"/>), in PoD and Death Knights the maximum before a drain
    /// (<see cref="Core.Ecl.EclCharacter.HpMaxBeforeDrain"/>).
    /// </summary>
    public int? Drain { get; init; }

    /// <summary>The values of <paramref name="c"/> when any is above 255, else null (nothing written).</summary>
    public static SavedHitPoints? Of(Core.Ecl.EclCharacter c) =>
        c.HasWideHp ? new() { Current = c.Hp, Max = c.HpMax, Rolled = c.HpRolled, Drain = WideDrain(c.DrainedHp) } : null;

    private static int? WideDrain(int drain) => drain > 255 ? drain : null;

    /// <summary>
    /// The export report's lines for a character whose HP a one-byte original format cannot hold: one per field above
    /// 255, "<c>NAME: HP 300 written as 255</c>" (max HP, rolled HP the same way; decided s220: never silent).
    /// </summary>
    public static List<string> Cuts(string name, int current, int max, int rolled, int drain = 0)
    {
        var lines = new List<string>();
        foreach (var (label, v) in new[] { ("HP", current), ("max HP", max), ("rolled HP", rolled), ("drained HP", drain) })
            if (v > 255)
                lines.Add($"{name}: {label} {v} written as 255");
        return lines;
    }

    /// <summary>The cut lines of every member of an engine save written to the original files
    /// (<c>ToOriginalFiles</c>: the record bytes hold 255).</summary>
    public static List<string> Cuts(EngineSaveDocument save) =>
        [.. (save.Party ?? []).Where(m => m.HitPoints is not null)
            .SelectMany(m => Cuts(Core.Ecl.EclCharacter.NameOf(m.Raw), m.HitPoints!.Current, m.HitPoints.Max, m.HitPoints.Rolled, m.HitPoints.Drain ?? 0))];

    /// <summary>
    /// A save built from the original files (Curse, SotSB, CoK, PoD: the record bytes hold 255) with each member's HP
    /// above 255 added as <c>hitPoints</c>; the save is returned unchanged when nobody has any (byte-identical JSON).
    /// Members are matched by party position, by name when the names there differ.
    /// </summary>
    public static EngineSaveDocument Attach(EngineSaveDocument save, IEnumerable<Core.Ecl.EclCharacter>? members)
    {
        if (save.Party is not { } party || members is null)
            return save;
        var list = members.ToList();
        if (!list.Any(m => m.HasWideHp))
            return save;
        var copy = party.ToList();
        for (int i = 0; i < copy.Count; i++)
            if (Match(list, i, copy[i]) is { } m && Of(m) is { } wide)
                copy[i] = copy[i] with { HitPoints = wide };
        return save with { Party = copy };
    }

    /// <summary>After a save's original files were loaded into <paramref name="members"/>: each entry's <c>hitPoints</c>
    /// back on its member (the loaded record holds 255).</summary>
    public static void Restore(EngineSaveDocument save, IEnumerable<Core.Ecl.EclCharacter>? members)
    {
        if (save.Party is not { } party || members is null || !party.Any(m => m.HitPoints is not null))
            return;
        var list = members.ToList();
        for (int i = 0; i < party.Count; i++)
            if (party[i].HitPoints is not null && Match(list, i, party[i]) is { } m)
                Apply(party[i], m);
    }

    private static Core.Ecl.EclCharacter? Match(List<Core.Ecl.EclCharacter> members, int i, SavedCharacter saved)
    {
        string name = Core.Ecl.EclCharacter.NameOf(saved.Raw);
        return i < members.Count && members[i].Name == name ? members[i] : members.FirstOrDefault(m => m.Name == name);
    }

    /// <summary>The <c>hitPoints</c> of the member named <paramref name="name"/> in <paramref name="save"/> (trailing blanks
    /// ignored), null when there is none (an original file, nobody above 255).</summary>
    public static SavedHitPoints? Of(EngineSaveDocument? save, string name) =>
        save?.Party?.FirstOrDefault(m => m.HitPoints is not null
            && Core.Ecl.EclCharacter.NameOf(m.Raw).TrimEnd() == name.TrimEnd())?.HitPoints;

    /// <summary>Applies a saved entry's wide HP (if any) to the character built from its raw bytes.</summary>
    public static void Apply(SavedCharacter m, Core.Ecl.EclCharacter c) => m.HitPoints?.ApplyTo(c);

    /// <summary>The values when any is above 255 (what a one-byte record cannot hold), else null.</summary>
    public static SavedHitPoints? Wide(int current, int max, int rolled, int drain = 0) =>
        current > 255 || max > 255 || rolled > 255 || drain > 255
            ? new() { Current = current, Max = max, Rolled = rolled, Drain = WideDrain(drain) } : null;

    /// <summary>
    /// After a one-byte record was loaded (the game's own loader, an import conversion): each field above 255 here that
    /// arrived as the cut 255 gets its whole value back; a field the loader changed is left as the loader made it.
    /// </summary>
    public void RestoreCuts(Core.Ecl.EclCharacter c)
    {
        if (Max > 255 && c.HpMax == 255)
            c.HpMax = Max;
        if (Rolled > 255 && c.HpRolled == 255)
            c.HpRolled = Rolled;
        if (Current > 255 && c.Hp == 255)
            c.Hp = Current;
        if (Drain is > 255 and { } drain && c.DrainedHp == 255)
            c.DrainedHp = drain;
    }

    /// <summary>Current, maximum and rolled HP for an import that works on them whole (<c>PodSotsbImport</c>). The drain
    /// value stays behind: the next game's record has no such counter (SotSB 0xF1 is not among the import's moves).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public (int Current, int Max, int Rolled) Whole => (Current, Max, Rolled);

    /// <summary>For Death Knights' import of a Champions character: Champions' drain counter is not the old maximum
    /// Death Knights keeps there.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public SavedHitPoints WithoutDrain => this with { Drain = null };

    /// <summary>Sets the character's HP to these values (max and rolled first, then current).</summary>
    public void ApplyTo(Core.Ecl.EclCharacter c)
    {
        c.HpMax = Max;
        c.HpRolled = Rolled;
        c.Hp = Current;
        if (Drain is { } drain)
            c.DrainedHp = drain;
    }
}

/// <summary>
/// What PoR's <c>SAVGAMx.DAT</c> holds besides the VM regions and the position (save-format.md): the bytes an engine
/// save keeps so the original file can be written again byte for byte.
/// </summary>
public sealed record PorSaveLayout
{
    /// <summary>The save slot letter A..J the files were (or would be) named after.</summary>
    public string? Slot { get; init; }
    /// <summary>Byte 0: the current disk (DS:5376), kept apart from the VM cell $6E12.</summary>
    public int Disk { get; init; }
    /// <summary>Byte 12806: the location type (DS:49FA, the view mode).</summary>
    public int LocationType { get; init; }
    /// <summary>Byte 12807: the interface state when saved (2 = camp).</summary>
    public int InterfaceState { get; init; }
    /// <summary>Byte 12808: the party size as written (normally the party's count).</summary>
    public int PartySize { get; init; }
    /// <summary>
    /// Bytes 12809–13136: the eight string[40] file-stem slots as written, leftover memory included (the program
    /// writes uninitialised bytes after each stem and in the unused slots). Null = zeros.
    /// </summary>
    public byte[]? NameSlots { get; init; }
}

/// <summary>One of Curse's three wall-set slots (DS:722E + 4(k−1)): the WALLDEF id (−1 = empty) and the symbol slot.</summary>
public sealed record CotabWallSetSlot
{
    public int Id { get; init; }
    public int Slot { get; init; }
}

/// <summary>
/// What Curse's <c>SAVGAMx.DAT</c> holds besides the VM regions and the position (docs/re/cotab-character-format.md
/// "Save game"): the bytes an engine save keeps so the original file can be written again byte for byte.
/// </summary>
public sealed record CotabSaveLayout
{
    /// <summary>The save slot letter A..J the files were (or would be) named after.</summary>
    public string? Slot { get; init; }
    /// <summary>Byte 0: DS:5C08, the disk digit, kept apart from cell $7F12 (the disk the loader makes current).</summary>
    public int Disk { get; init; }
    /// <summary>Byte 12806: DS:4FD4, the previous game mode.</summary>
    public int PreviousMode { get; init; }
    /// <summary>Byte 12807: DS:4FD3, the game mode when saved.</summary>
    public int Mode { get; init; }
    /// <summary>Bytes 12808–12819: the three wall-set slots in order.</summary>
    public required List<CotabWallSetSlot> WallSets { get; init; }
    /// <summary>Byte 12820: the party size as written.</summary>
    public int PartySize { get; init; }
    /// <summary>Bytes 12821–13148: the eight string[40] stem slots as written, stack leftovers included. Null = zeros.</summary>
    public byte[]? NameSlots { get; init; }
    /// <summary>Gateway to the Savage Frontier's vault (<c>vault.x</c>, one per slot: seven money dwords, then 63-byte items); null for
    /// Curse, and for a save whose slot has no vault file (the vault is then empty).</summary>
    public SotsbVaultDocument? Vault { get; init; }
}

/// <summary>
/// What Secret of the Silver Blades' <c>SAVGAMx.DAT</c> holds besides the VM regions and the position (docs/re/sotsb-save.md):
/// Curse's layout without the script area, kept so the original file can be written again byte for byte.
/// </summary>
public sealed record SotsbSaveLayout
{
    /// <summary>The save slot letter A..J the files were (or would be) named after.</summary>
    public string? Slot { get; init; }
    /// <summary>Byte 0: DS:7420, the disk digit, kept apart from cell $7F12 (the disk the loader makes current).</summary>
    public int Disk { get; init; }
    /// <summary>Byte 5126: DS:67E8, the previous game mode.</summary>
    public int PreviousMode { get; init; }
    /// <summary>Byte 5127: DS:67E7, the game mode when saved.</summary>
    public int Mode { get; init; }
    /// <summary>Bytes 5128–5139: the three wall-set slots in order (DS:89DC + 4(k−1)).</summary>
    public required List<CotabWallSetSlot> WallSets { get; init; }
    /// <summary>Byte 5140: the party size as written.</summary>
    public int PartySize { get; init; }
    /// <summary>Bytes 5141–5468: the eight string[40] stem slots as written, stack leftovers included. Null = zeros.</summary>
    public byte[]? NameSlots { get; init; }
    /// <summary>The vault (<c>vault.dat</c>, which the program keeps once for all saves). Null: a save written before the vault
    /// was part of it (s235), or an original save with no such file; a load then takes the <c>vault.dat</c> it finds.</summary>
    public SotsbVaultDocument? Vault { get; init; }
}

/// <summary>Secret of the Silver Blades' vault file: seven money dwords (copper to jewelry), then 67-byte item records, a
/// bundle followed by its pieces.</summary>
public sealed record SotsbVaultDocument
{
    public required List<uint> Money { get; init; }
    public required List<RecordDocument> Items { get; init; }
    /// <summary>Bytes after the last whole record.</summary>
    public byte[]? ItemsTrailing { get; init; }
}

/// <summary>
/// What Pools of Darkness' <c>SAVGAMx.PTY</c> holds besides the global area and the position (docs/re/pod-save.md), kept so
/// the original files can be written again byte for byte, and the slot's vault (<c>VAULTx.DAT</c>, one per slot).
/// </summary>
public sealed record PodSaveLayout
{
    /// <summary>The save slot letter (A..J, or Z for the automatic save) the files were (or would be) named after.</summary>
    public string? Slot { get; init; }
    /// <summary>Byte 1029: DS:880D, the previous game mode.</summary>
    public int PreviousMode { get; init; }
    /// <summary>Byte 1030: DS:880C, the game mode.</summary>
    public int Mode { get; init; }
    /// <summary>Bytes 1031–1032: DS:A9F8, the loaded wall-set block.</summary>
    public int WallSetBlock { get; init; }
    /// <summary>Bytes 1033–1034: DS:A9FA, the wall-set loader's second argument: the wall slot, always 0 (LOADFILES passes 0; settled, docs/re/pod-ecl.md section 6).</summary>
    public int WallSetArgument { get; init; }
    /// <summary>Byte 1035: the member count as written.</summary>
    public int PartySize { get; init; }
    /// <summary>Bytes 1036–1363: the eight string[40] stem slots as written, stack leftovers included. Null = zeros.</summary>
    public byte[]? NameSlots { get; init; }
    /// <summary>The slot's vault; null when the save has no vault file.</summary>
    public PodVaultDocument? Vault { get; init; }
}

/// <summary>A PoD vault file (<c>VAULTx.DAT</c>): three money dwords, then 63-byte items in list order.</summary>
public sealed record PodVaultDocument
{
    public uint Platinum { get; init; }
    public uint Gems { get; init; }
    public uint Jewelry { get; init; }
    public required List<RecordDocument> Items { get; init; }
    /// <summary>Bytes after the last whole item (none in the shipped vault; the reader ignores them).</summary>
    public byte[]? ItemsTrailing { get; init; }
}

/// <summary>
/// What Death Knights of Krynn's <c>SAVGAMx.PTY</c> holds besides the VM regions and the position (docs/re/dkk-save.md), kept so the
/// original files can be written again byte for byte, and the slot's vault.
/// </summary>
public sealed record DkkSaveLayout
{
    /// <summary>The save slot letter A..J the files were (or would be) named after.</summary>
    public string? Slot { get; init; }
    /// <summary>Byte 0: DS:98A2, the disk, kept apart from cell $7F12 (the disk the loader makes current).</summary>
    public int Disk { get; init; }
    /// <summary>Byte 0xA06: DS:8C4F, the previous game mode.</summary>
    public int PreviousMode { get; init; }
    /// <summary>Byte 0xA07: DS:8C4E, the game mode when saved.</summary>
    public int Mode { get; init; }
    /// <summary>Bytes 0xA08-0xA17: the four wall-set slots in order (DS:C078 + 4k).</summary>
    public required List<CotabWallSetSlot> WallSets { get; init; }
    /// <summary>Byte 0xA18: the member count as written.</summary>
    public int PartySize { get; init; }
    /// <summary>Bytes 0xA19-0xB60: the eight string[40] stem slots as written, stack leftovers included. Null = zeros.</summary>
    public byte[]? NameSlots { get; init; }
    /// <summary>The slot's vault; null when the save has no vault file.</summary>
    public DkkVaultDocument? Vault { get; init; }
}

/// <summary>A Death Knights vault file (<c>VAULTx.DAT</c>): three money dwords, then 63-byte items in list order.</summary>
public sealed record DkkVaultDocument
{
    public uint Steel { get; init; }
    public uint Gems { get; init; }
    public uint Jewelry { get; init; }
    public required List<RecordDocument> Items { get; init; }
    /// <summary>Bytes after the last whole item (none in the shipped vault; the reader ignores them).</summary>
    public byte[]? ItemsTrailing { get; init; }
}

/// <summary>
/// An engine save (docs/module-format.md section 15): the module it belongs to, the VM profile, the saved VM regions, the
/// position, the current script and the party. <see cref="Por"/> holds the rest of PoR's original layout, <see cref="Cotab"/> Curse's.
/// </summary>
public sealed record EngineSaveDocument
{
    /// <summary>The save format this code writes; it reads any 0.x.</summary>
    public const string CurrentFormatVersion = "0.1";

    public required string FormatVersion { get; init; }
    public required SaveModuleRef Module { get; init; }
    /// <summary>The VM profile the memory belongs to (section 5.1); a load refuses another.</summary>
    public required string Vm { get; init; }
    public required List<SavedRegion> Memory { get; init; }
    public required SavedPosition Position { get; init; }
    public required SavedScript Script { get; init; }
    /// <summary>The party in order; null when the original's party files could not be read (the game then runs without one).</summary>
    public List<SavedCharacter>? Party { get; init; }
    public SaveClock? Clock { get; init; }
    public PorSaveLayout? Por { get; init; }
    /// <summary>The rest of Curse's original layout (VM profile <c>ecl-cotab-1.3</c>) or of Gateway to the Savage Frontier's, which is the
    /// same (<c>ecl-gtsf-1.2</c>); null for other games.</summary>
    public CotabSaveLayout? Cotab { get; init; }
    /// <summary>The rest of SotSB's original layout (VM profile <c>ecl-sotsb-1.3</c>); null for other games.</summary>
    public SotsbSaveLayout? Sotsb { get; init; }
    /// <summary>The rest of PoD's original layout and its vault (VM profile <c>ecl-pod-1.10</c>); null for other games.</summary>
    public PodSaveLayout? Pod { get; init; }
    /// <summary>The rest of Champions of Krynn's original layout (VM profile <c>ecl-cok-1.2</c>): SotSB's layout and offsets
    /// (docs/re/cok-save.md; CoK's data-segment addresses differ, see <c>CokSaveGame</c>); null for other games.</summary>
    public SotsbSaveLayout? Cok { get; init; }
    /// <summary>The rest of Death Knights of Krynn's original layout and its vault (VM profile <c>ecl-dkk-1.10</c>); null for other games.</summary>
    public DkkSaveLayout? Dkk { get; init; }
    /// <summary>The rest of The Dark Queen of Krynn's original layout and its vault (VM profile <c>ecl-dqk-1.1</c>); null for other games.</summary>
    public Dqk.DqkSaveLayout? Dqk { get; init; }
    /// <summary>Where the save was converted from (an original <c>SAVGAMx.DAT</c>), if it was.</summary>
    public SourceRef? Source { get; init; }
    /// <summary>
    /// The QoL features' own state (phase 6: automap, stored spells, save notes…), one section per feature by name
    /// (<see cref="QolSaveSections"/>); null = none. Never written to the original game's files.
    /// </summary>
    public SortedDictionary<string, JsonNode?>? Qol { get; init; }
}

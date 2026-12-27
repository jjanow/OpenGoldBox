using GoldBox.Characters;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;
using GoldBox.Data.Module.Cotab;
using GoldBox.Data.Module.Sotsb;
using GoldBox.Data.Por;

namespace GoldBox.Client.Play;

/// <summary>
/// The hall's ADD CHARACTER on the shell's flow (<see cref="ShellAdd"/>) for PoR, Curse and SotSB: each game's sources
/// (its roster, the roster of the game before it, Curse's Hillsfar, the character manager), its program's load of a
/// character from each, and its join test. PoD's is <c>PodStartMenuHost</c>'s.
/// </summary>
public sealed partial class PartyMenuFlow
{
    /// <summary>The other games' rosters and the character manager (null: the game's own roster only).</summary>
    public AddRosters? AddFrom { get; init; }

    private IEnumerable<string> PartyNames => Party.Members.Select(m => m.Name);

    /// <summary>The module takes characters from other games and modules (<c>features.characterImport</c>, step 18c); false:
    /// Add offers the game's own roster only.</summary>
    public bool CharacterImport { get; init; } = true;

    private void RunAdd(IReadOnlyList<AddSource> sources, Func<EclCharacter, AddOutcome> join, Action<string>? say = null) =>
        ShellAdd.Run(Ui, new AddRules { Sources = ShellAdd.Allowed(sources, CharacterImport), Join = join, Say = say ?? AddMessage });

    /// <summary>The programs' refusals at their own pause; the shell's notes long enough to read (<see cref="ShellTiming.ShellNote"/>).</summary>
    private void AddMessage(string text)
    {
        if (text is ShellAdd.Nobody or ShellAdd.PartyFull)
            AddNote(text);
        else
            RowMessage(text);
    }

    private void AddNote(string text) =>
        ask(new DelayRequest(ShellTiming.ShellNote) { BottomLine = (text, TextWindow.ScriptColour) });

    /// <summary>The character manager's source: <paramref name="own"/>'s characters and the ones
    /// <paramref name="imports"/> brings, each loaded by <paramref name="load"/>.</summary>
    private IReadOnlyList<AddSource> ManagerSource(string own, string? imports, string from, Func<RosterCharacter, EclCharacter> load) =>
        AddFrom is { Library: not null } a
            ? [new AddSource(ShellAdd.Manager, () => [.. a.Manager(own, imports, from, PartyNames)
                .Select(c => new AddRow(c.Name, c.Note, () => Wide(load(c), c), Imported: c.Format != own))])]
            : [];

    /// <summary>HP above 255 the manager's record could only hold as 255, back whole on the loaded character.</summary>
    private static EclCharacter Wide(EclCharacter loaded, RosterCharacter c)
    {
        // Champions' drain counter is not the old maximum Death Knights keeps
        bool champion = c.Format == CokCharacterCodec.FormatId && loaded.Layout?.Has(CreatureField.HpHighest) == true;
        (champion ? c.WideHp?.WithoutDrain : c.WideHp)?.RestoreCuts(loaded);
        return loaded;
    }

    private static List<AddRow> Rows(IEnumerable<RosterCharacter> list, Func<RosterCharacter, EclCharacter> load) =>
        [.. list.Select(c => new AddRow(c.Name, c.Note, () => load(c)))];

    private static byte[] Joined(IReadOnlyList<byte[]> records) => [.. records.SelectMany(r => r)];

    // ---- Pool of Radiance ------------------------------------------------------------------------------------------

    /// <summary>
    /// PoR's Add (0x1C9EC): the roster's names not in the party; a pick joins when the party rules allow
    /// (<see cref="PartyMenu.TryAdd"/>). The roster's list file then drops the members' lines, as the program's does.
    /// </summary>
    public void Add() => RunAdd(
        [
            new AddSource(ShellAdd.Pool, () => [.. roster.Entries(Party).Where(n => !n.StartsWith('*'))
                .Select(n => new AddRow(n, "", () => roster.Load(n)))]),
            .. ManagerSource(PorCharacterCodec.FormatId, null, "", c => PorCharacterFiles.ToEcl(c.Native)),
        ],
        c =>
        {
            if (PorKnights.Refuses(Party.Members, c) is { } why)
                return new AddOutcome(false, why switch
                {
                    AddRefusal.SecondOfKind => "A PALADIN WON'T JOIN EVIL COMPANY",
                    AddRefusal.TooMany => "THREE RANGERS ARE ENOUGH",
                    _ => "THE PALADIN WON'T TRAVEL WITH EVIL",
                }, false);
            var (joined, pcs) = PartyMenu.TryAdd(Party, c, LevelStatsOf);
            if (joined)
                roster.WriteEntries(roster.Entries(Party));
            return new AddOutcome(joined, null, PartyMenu.AddFull(Party, pcs));
        },
        AddNote); // the paladin and ranger refusals are the shell's own, not the program's

    // ---- Curse of the Azure Bonds ----------------------------------------------------------------------------------

    /// <summary>
    /// Curse's Add (<c>tpov_00a7:3648</c>; DS:759E = 0, 1, 2): its roster, Pool's characters (the files in Curse's roster
    /// folder and the Client's own PoR roster and saves), Hillsfar's files (<see cref="CotabAddSources"/>), the manager.
    /// Each pick goes through LoadChar, then the join test (<see cref="CotabStartMenu.AddTest"/>) and the join
    /// <c>tpov_00a1:360a</c> ($7F3E + 1). Pool's and Hillsfar's conversions read Curse's program tables
    /// (<see cref="CotabMenuHooks.Program"/>).
    /// </summary>
    private void CotabAdd()
    {
        var hooks = Cotab!;
        var g = CotabGame();
        bool missing = false;
        List<AddRow> Files(CotabAddSources.Mode mode, Func<string, EclCharacter?> load) =>
            [.. CotabAddSources.List(hooks.RosterFolder, mode, PartyNames, CT("AddSavedGame") ?? "from saved game ")
                .Select(e => new AddRow(e.Name, e.Shown.Length > 15 ? e.Shown[15..] : "", () => load(e.File)))];
        CotabProgram Program(string source) => hooks.Program ?? throw new AddRefusedException(texts.NotBuilt(source));
        EclCharacter Pool(RosterCharacter c) => CotabAddSources.LoadPool(c.Native, Program("POOL"), g.Vm, ref missing);
        List<AddRow> Own() => Files(CotabAddSources.Mode.Curse, f =>
            CotabRosterFiles.Read(hooks.RosterFolder, Path.GetFileNameWithoutExtension(f)) is { } files
                ? CotabSaveGame.LoadChar(g.Vm, files.Record, files.Items, files.Effects, ref missing)
                : null);
        RunAdd(
            hooks.Gtsf
            ? [
                // Gateway's tpov_00b6:39bf: its own roster, no other game's
                new AddSource(ShellAdd.Gateway, Own),
                .. ManagerSource(GtsfCharacterCodec.FormatId, null, "",
                    c => CotabSaveGame.LoadChar(g.Vm, c.Native.Record, Joined(c.Native.Items), Joined(c.Native.Effects), ref missing)),
            ]
            : [
                new AddSource(ShellAdd.Curse, Own),
                new AddSource(ShellAdd.Pool, () =>
                [
                    .. Files(CotabAddSources.Mode.Pool, f => Readable(f, () => CotabAddSources.LoadPool(f, Program("POOL"), g.Vm, ref missing))),
                    .. Rows(AddFrom?.Pool(PartyNames) ?? [], Pool),
                ]),
                new AddSource(ShellAdd.Hillsfar, () => Files(CotabAddSources.Mode.Hillsfar,
                    f => Readable(f, () => CotabAddSources.LoadHillsfar(f, Program("HILLSFAR"))))),
                .. ManagerSource(CotabCharacterCodec.FormatId, PorCharacterCodec.FormatId, "from Pool",
                    c => c.Format == PorCharacterCodec.FormatId ? Pool(c)
                        : CotabSaveGame.LoadChar(g.Vm, c.Native.Record, Joined(c.Native.Items), Joined(c.Native.Effects), ref missing)),
            ],
            c =>
            {
                ushort size = g.Memory.Read(g.Vm.Profile.Cells.PartySize);
                var (joins, why, name, pcs) = CotabStartMenu.AddTest(Party, c, size);
                if (joins)
                {
                    CotabSaveGame.Join(Party, c);
                    g.Memory.Write(g.Vm.Profile.Cells.PartySize, ++size);
                }
                return new AddOutcome(joins, why switch
                {
                    AddRefusal.SecondOfKind => CT("AddPaladinEvil"),
                    AddRefusal.TooMany => CT("AddRangers"),
                    AddRefusal.Conflict => name + CT("AddNoEvil"),
                    _ => null,
                }, pcs >= 6 || size >= 8);
            });
        if (missing)
            g.Vm.Diagnostics.Add("add: LoadChar's recalculations not wired (Curse's program needed: --cotab DIR)");
    }

    /// <summary>
    /// A conversion of the file <paramref name="file"/>, its failures told to the player. A missing merge file (the
    /// program's open root:5eb7 asks for it without end: original-bugs.md "Add: a missing merge file never lets go") is
    /// named once; the file is the one the merge opens, the .HIL's stem with .guy / .cha (DOSBox-X s125).
    /// </summary>
    private EclCharacter Readable(string file, Func<EclCharacter> load)
    {
        try
        {
            return load();
        }
        catch (FileNotFoundException e)
        {
            string line = ((CT("CouldntFind") ?? "COULDN'T FIND ") + (e.FileName ?? Path.GetFileName(file))
                + (CT("CouldntFindEnd") ?? ".")).ToUpperInvariant();
            throw new AddRefusedException(line.Length > 40 ? line[..40] : line);
        }
        catch (Exception e) when (e is IOException or FormatException)
        {
            Console.Error.WriteLine($"add {Path.GetFileName(file)}: {e.Message}");
            throw new AddRefusedException("CANNOT READ " + Path.GetFileName(file).ToUpperInvariant());
        }
    }

    // ---- Secret of the Silver Blades -------------------------------------------------------------------------------

    /// <summary>
    /// SotSB's Add (<c>tpov_00ef:34d7</c>; DS:8DBA = 1, 0): its roster's <c>*.who</c>, Curse's <c>*.guy</c> (in SotSB's
    /// roster folder and in the Client's Curse roster) through the import <c>tpov_00f8:13c3</c>
    /// (<see cref="SotsbSaveGame.LoadCurseChar"/>: no items), the manager. Each pick goes through LoadChar
    /// <c>tpov_00f8:1ceb</c>, then the join test (<see cref="SotsbStartMenu.AddTest"/>) and the join <c>tpov_00f8:2676</c>.
    /// </summary>
    private void SotsbAdd()
    {
        var hooks = Sotsb!;
        var g = SotsbGame();
        bool missing = false;
        EclCharacter Curse(byte[] record, byte[]? effects) => SotsbSaveGame.LoadCurseChar(g.Vm, record,
            hooks.ProgramDs ?? throw new AddRefusedException("CURSE " + SotsbNeedsProgram), effects, ref missing);
        List<AddRow> Files(string folder, SotsbAddSources.Mode mode) =>
            [.. SotsbRosterFiles.List(folder, mode, PartyNames).Select(e => new AddRow(e.Shown.TrimEnd(), "", () =>
                SotsbRosterFiles.Read(folder, e.File) is not { } f ? null
                : mode == SotsbAddSources.Mode.Curse ? Curse(f.Record, f.Effects)
                : SotsbSaveGame.LoadChar(g.Vm, f.Record, f.Items, f.Effects, ref missing)))];
        RunAdd(
            [
                new AddSource(ShellAdd.Secret, () => Files(hooks.RosterFolder, SotsbAddSources.Mode.Secret)),
                new AddSource(ShellAdd.Curse, () =>
                [
                    .. Files(hooks.RosterFolder, SotsbAddSources.Mode.Curse),
                    .. AddFrom?.CotabRoster is { } curse ? Files(curse, SotsbAddSources.Mode.Curse) : [],
                ]),
                .. ManagerSource(SotsbCharacterCodec.FormatId, CotabCharacterCodec.FormatId, "from Curse",
                    c => c.Format == CotabCharacterCodec.FormatId ? Curse(c.Native.Record, null)
                        : SotsbSaveGame.LoadChar(g.Vm, c.Native.Record, Joined(c.Native.Items), Joined(c.Native.Effects), ref missing)),
            ],
            c =>
            {
                var (joins, why, name) = SotsbStartMenu.AddTest(Party.Members, c, Party.Members.Count);
                if (joins)
                    SotsbSaveGame.Join(g.Vm, Party, c, ref missing);
                return new AddOutcome(joins, why switch
                {
                    AddRefusal.SecondOfKind => ST("AddPaladinEvil"),
                    AddRefusal.TooMany => ST("AddRangers"),
                    AddRefusal.Conflict => name + ST("AddNoEvil"),
                    _ => null,
                }, Party.Members.Count(m => m.Record[0xFF] < 0x80) >= 6 || Party.Members.Count >= 8);
            });
    }
}

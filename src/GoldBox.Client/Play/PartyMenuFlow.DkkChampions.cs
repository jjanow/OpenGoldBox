using GoldBox.Characters;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Cok;
using GoldBox.Data.Module.Dkk;
using GoldBox.Data.Por;

namespace GoldBox.Client.Play;

/// <summary>
/// Champions of Krynn's characters in Death Knights' start menu (docs/re/dkk-cok-import.md): what Add <c>tpov_0061:343c</c> and Load
/// <c>tpov_005a:1ef0</c> do when "load from where?" (DS:3337) is answered with Champions.
/// </summary>
public sealed partial class PartyMenuFlow
{
    internal const string LoadQuestion = "LOAD FROM WHERE?";

    private const string NotRecalculated =
        "dkk: a recalculation is not attached (tpov_00cf:0e46 / tpov_00c5:16d8 / tpov_00e5:050b)";

    /// <summary>Set: the Krynn menu (<see cref="Cok"/>) is Death Knights', and this is where Champions' files are.</summary>
    public DkkChampions? Champions { get; init; }

    /// <summary>
    /// Add's sources beside Death Knights' own roster: Champions' roster (the list <c>tpov_005a:0342</c>: <c>*.WHO</c> of 409 bytes, NPC byte
    /// 0xE7) and, ours, the members of its saved games; then the character manager's Death Knights and Champions characters. A
    /// Champions character goes through the import <c>:10d7</c> with the steps attached to <paramref name="g"/>'s machine.
    /// </summary>
    internal IReadOnlyList<AddSource> DkkChampionSources(PorGame g)
    {
        EclCharacter Import(byte[] record, byte[]? items, byte[]? effects, SavedHitPoints? wide)
        {
            var steps = DkkCokImport.Recalculations(g.Vm);
            if (steps is null)
                Console.Error.WriteLine(NotRecalculated);
            var c = DkkCokImport.Import(record, items, effects, steps);
            wide?.WithoutDrain.RestoreCuts(c);
            return c;
        }
        var sources = new List<AddSource>();
        if (Champions is { } champions)
            sources.Add(new AddSource(ShellAdd.Krynn, () =>
            [
                .. SotsbRosterFiles.List(champions.RosterFolder, ".WHO", CokSaveGame.RecordFileSize, DkkCokImport.CokNpcByte, PartyNames)
                    .Select(e => new AddRow(e.Shown.TrimEnd(), "", () => SotsbRosterFiles.Read(champions.RosterFolder, e.File) is { } f
                        ? Import(f.Record, f.Items, f.Effects, null) : null, true)),
                .. champions.SaveMembers(PartyNames)
                    .Select(c => new AddRow(c.Name, c.Note, () => Import(c.Record, c.Items, c.Effects, c.WideHp), true)),
            ]));
        return
        [
            .. sources,
            .. ManagerSource(DkkCharacterCodec.FormatId, CokCharacterCodec.FormatId, "from Champions", c =>
            {
                if (c.Format == CokCharacterCodec.FormatId)
                    return Import(c.Native.Record, Joined(c.Native.Items), Joined(c.Native.Effects), null);
                var (record, caster) = DkkRecord.Split(c.Native.Record);
                bool missing = false;
                return DkkSaveGame.LoadChar(g.Vm, record, caster, Joined(c.Native.Items), Joined(c.Native.Effects),
                    x => CokAbilities.Recalculate(0, x), ref missing);
            }),
        ];
    }

    /// <summary>
    /// L <c>tpov_005a:1ef0</c>: "load from where?", then the own slot list (<see cref="CokLoad"/>) or the slots of Champions' saves,
    /// whose party starts a new game (<see cref="DkkChampions.Load"/>). A module that takes no other game's characters does not ask.
    /// </summary>
    internal void DkkLoad(CokMenuHooks hooks)
    {
        if (Champions is not { } champions || !CharacterImport || hooks.NewGame is not { } newGame)
        {
            CokLoad(hooks);
            return;
        }
        switch (Ui.PickPage(LoadQuestion, [ShellAdd.DeathKnights, ShellAdd.Krynn]))
        {
            case 0:
                CokLoad(hooks);
                return;
            case not 1:
                return;
        }
        var slots = "ABCDEFGHIJ".Where(l => champions.Save(l) is not null).ToList();
        if (slots.Count == 0)
        {
            _notice = texts.NoSaves;
            return;
        }
        if (ask(new ChoiceRequest(null, [.. slots.Select(s => s.ToString())], false, slots.Count) { MenuPrompt = texts.LoadWhich }) is not int k
            || k < 0 || k >= slots.Count)
            return;
        var loaded = new EclParty();
        var g = newGame(loaded);
        bool missing = false;
        try
        {
            if (champions.Load(slots[k], g.Vm, loaded, ref missing) is null)
                throw new FileNotFoundException("the save is gone");
        }
        catch (Exception e) when (e is FormatException or IOException or UnauthorizedAccessException or ArgumentException
                                      or IndexOutOfRangeException)
        {
            Console.Error.WriteLine($"load champions {slots[k]}: {e.Message}");
            _notice = texts.CouldNotLoad(slots[k]);
            return; // the menu's party and game stay
        }
        if (missing)
            Console.Error.WriteLine(NotRecalculated);
        _cokGame = g;
        Party.Members.Clear();
        Party.Members.AddRange(loaded.Members);
        Party.CurrentIndex = Party.Members.Count > 0 ? 0 : -1;
        g.Memory.Party = Party;
        GameMemory = g.Memory;
    }
}

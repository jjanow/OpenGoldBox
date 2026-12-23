using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;
using GoldBox.Data.Cok;
using GoldBox.Data.Cotab;
using GoldBox.Data.Dqk;

namespace GoldBox.Data.Pod;

// The Dark Queen of Krynn's start menu (0x47B9F, docs/re/dqk-party.md sections 1, 4 and 9) on Pools' host: her segment and her training in place of Pools'
// program, the knight's next order in place of the class change, her creation, and characters from Death Knights.
public sealed partial class PodStartMenuHost
{
    private byte[]? _dqkDs;

    /// <summary>The data segment the commands read: Pools' program's, or Dark Queen's (<see cref="DqkRules.SegmentOf"/>); null: neither is there.</summary>
    private byte[]? Ds => _g.IsDqk ? _dqkDs ??= DqkRules.SegmentOf(_g.Content) : _program?.Program.Ds.ToArray();

    /// <summary>The training of this game's hall: Dark Queen's teaches the classes of game byte 0x30 (0x3F512).</summary>
    private PodTraining? TrainingOf() => Ds is not { } ds ? null
        : _g.IsDqk ? new PodTraining(ds, PodTables.Dqk) { Hall = () => Globals[PodStartMenu.TrainGlobal] } : new PodTraining(ds);

    private static readonly IReadOnlyList<string> DqkHallWords =
        [.. ShellHall.Words.Select((w, i) => i == (int)HallEntry.ChangeClass ? "KNIGHT CHANGE ORDER" : w)];

    /// <summary>"Game not saved. Load anyway?": her menu offers Load with a party too (0x47B9F, entry 8).</summary>
    private bool DqkMayLoad(bool saved) => !HasParty || saved || YesNo("Game not saved. Load anyway? ", 1);

    /// <summary>0x487F2: what the knight asks for and whether he may; CHANGE gives him the next order (<see cref="PodTraining.Advance"/>).</summary>
    private void DqkKnight()
    {
        if (Party.Current is not { } c || _g.Recalc is not { } recalc || TrainingOf() is not { } training)
            return;
        var standing = training.Knight(c.Record);
        if (standing == CokTraining.Knighthood.None)
            return;
        bool crown = c.Record[DqkRecord.KnightOrder] == 1;
        string order = crown ? T("PartyMsg.KnightSword", "Sword") : T("PartyMsg.KnightRose", "Rose");
        string knight = T("PartyMsg.KnightOfThe", "Knight of the ").TrimEnd() + " " + order.Trim();
        P.Print($"{c.NameInText} {T("PartyMsg.KnightPetitions", "seeks to become a").Trim()} {knight}.", true);
        P.PrintReturn();
        if (standing != CokTraining.Knighthood.Qualifies)
        {
            P.Print(c.NameInText + " " + (standing == CokTraining.Knighthood.TooLow ? T("PartyMsg.KnightInexperienced", "needs more experience.")
                : T("PartyMsg.KnightNotQualified", "lacks the abilities.")).Trim(), false);
            P.WaitKey();
            return;
        }
        P.Print($"{c.NameInText} {T("PartyMsg.KnightMayBecome", "can become a").Trim()} {knight}.", false);
        if (P.KeyMenu(null, ["Change", "Exit"]) is (0, false))
            training.Advance(c, recalc.Class);
    }

    /// <summary>0x3D455: the shell's creation on <see cref="DqkCharacterCreation"/>; the character goes to the roster (0x35507).</summary>
    private void DqkCreate()
    {
        if (Ds is not { } ds || _g.Recalc is not { } recalc)
        {
            P.Refused("CREATE");
            return;
        }
        var cc = new DqkCharacterCreation(ds, n => _g.Rng.Next((ushort)n), recalc);
        string Nm(string key, int i) => T(key + i, i.ToString());
        IReadOnlyList<int> classes = [], alignments = [], deities = [];
        ShellCreate.Run(P, new CreateRules
        {
            Races = [.. Enumerable.Range(0, DqkCharacterCreation.RaceCount).Select(i => Nm(CotabTextCatalog.RaceKey, i))],
            PickRace = cc.PickRace,
            Genders = [Nm(CotabTextCatalog.GenderKey, 0), Nm(CotabTextCatalog.GenderKey, 1)],
            PickGender = cc.PickGender,
            Classes = () => [.. (classes = cc.ClassChoices()).Select(k => Nm(CotabTextCatalog.ClassKey, k))],
            PickClass = i => cc.PickClass(classes[i]),
            Alignments = () => [.. (alignments = cc.AlignmentChoices()).Select(k => Nm(CotabTextCatalog.AlignmentKey, k))],
            PickAlignment = i => cc.PickAlignment(alignments[i]),
            DeityAfterAlignment = true, // 0x3DB70: the gods of his alignment
            Deities = () => [.. (deities = cc.DeityChoices()).Select(k => Nm(CokTextCatalog.DeityKey, k))],
            PickDeity = i => cc.PickDeity(deities[i]),
            Roll = cc.Roll,
            Character = () => cc.Character,
            Sheet = c =>
            {
                var copy = new EclCharacter([.. c.Record], c.Record.Length, c.Layout); // the page's stat pass writes
                copy.CopyHpFrom(c);
                return PageSheet(copy);
            },
            NameAccepted = DqkCharacterCreation.NameAccepted,
            SetName = cc.SetName,
            Icon = c => PodHostScreens.IconEditor(_g, c),
            IconDone = _ => cc.Keep(),
            Save = () =>
            {
                cc.Finish(Templates());
                _files.Roster.Write(cc.Character);
            },
        });
    }

    /// <summary>0x3F173: readied items come off before Modify, all but the cursed ones.</summary>
    private void DqkTakeOff(EclCharacter c)
    {
        foreach (var item in c.Items.Where(i => i[0x34] != 0 && i[0x36] == 0))
        {
            item[0x34] = 0;
            if (item[0x3E] > 0x7F)
                PodHostScreens.DqkItemTakenOff(_g, c, item);
        }
        _g.Recalc!.Stat(c, _g.PartyModifier);
    }

    /// <summary>Her Add (0x4800C): this game's roster, Death Knights' characters, the manager's; each is recalculated as it comes (0x352F8).</summary>
    private void DqkAdd()
    {
        IEnumerable<string> names = Party.Members.Select(m => m.Name);
        AddRow Row(PodAddCharacter c) => new(c.Name, c.Note, () => DqkCharacterLoad.Load(_g, c), Imported: c.Mode != 1);
        List<AddSource> sources =
        [
            new(DarkQueen, () => [.. DqkCharacterLoad.Roster(_files.Roster, names).Select(Row)]),
        ];
        if (_files.DeathKnights is { } dkk)
            sources.Add(new(ShellAdd.DeathKnights, () => [.. dkk(names).Select(Row)]));
        if (_files.Manager is { } manager)
            sources.Add(new(ShellAdd.Manager, () => [.. manager(names).Select(Row)]));
        AddFrom(sources);
    }

    private const string DarkQueen = "THE DARK QUEEN OF KRYNN";
}

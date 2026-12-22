using GoldBox.Core.Shell;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Client.Play;

/// <summary>SotSB's Create <c>tpov_00ef:07c6</c> and Modify <c>tpov_00ef:2653</c> on the start menu
/// (docs/re/sotsb-start-menu.md "Create", "Modify"), on the program's data segment (the game folder's, or a module's
/// rebuilt one: <see cref="SotsbMenuHooks.ProgramDs"/>).</summary>
public sealed partial class PartyMenuFlow
{
    /// <summary>The bottom line when the data segment is missing (a module imported before rules/startMenu.json).</summary>
    private const string SotsbNeedsTables = "NEEDS THE GAME FOLDER OR A NEWER IMPORT";

    private ushort SotsbPartyMove() => SotsbGame().Memory.Read(FightRules.CotabPartyMoveCell);

    /// <summary>
    /// Create (<see cref="SotsbCharacterCreation"/>): the lists of the list routine <c>tpov_016b:13ee</c> (rows 2..22,
    /// the label "Pick Race" … on top, the rows with a two-space lead, the word "Select"; E or Escape leaves without a
    /// character): race (1..6), gender, class (DS:4DFF), alignment (DS:4FAB); the roll with Train to the experience's
    /// levels, the page and "Reroll stats?" until N; the name (asked again while empty), the icon defaults
    /// <c>:39e7</c>, the icon editor <c>:3dfc</c> (Curse's words and labels on DOSBox-X; its code not diffed against
    /// Curse's: the icon, display), then "Save
    /// NAME?": anything but N writes the roster (<c>tpov_00f8:0da0</c>). The character never joins the party.
    /// </summary>
    private void SotsbCreate()
    {
        var hooks = Sotsb!;
        if (hooks.ProgramDs is not { } ds || hooks.Recalc is not { } recalc)
        {
            _notice = SotsbEntry(SotsbMenuEntry.Create).Split(' ')[0] + " " + SotsbNeedsTables;
            return;
        }
        var cc = new SotsbCharacterCreation(ds, n => Random.Next((ushort)n), recalc, SotsbPartyMove());
        string Name(int table, int size, int i) =>
            SotsbCharacterCreation.Name(ds, table, size, i) ?? i.ToString(System.Globalization.CultureInfo.InvariantCulture);
        IReadOnlyList<int> classes = [], alignments = [];
        ShellCreate.Run(Ui, new CreateRules
        {
            Races = [.. SotsbCharacterCreation.RaceCodes.Select(r => Name(SotsbCharacterCreation.RaceNames, 9, r))],
            PickRace = i => cc.PickRace(SotsbCharacterCreation.RaceCodes[i]),
            Genders = [Name(SotsbCharacterCreation.GenderNames, 7, 0), Name(SotsbCharacterCreation.GenderNames, 7, 1)],
            PickGender = cc.PickGender,
            Classes = () => [.. (classes = [.. cc.ClassChoices()]).Select(k => Name(SotsbCharacterCreation.ClassNames, 27, k))],
            PickClass = i => cc.PickClass(classes[i]),
            Alignments = () => [.. (alignments = [.. cc.AlignmentChoices()]).Select(a => Name(SotsbCharacterCreation.AlignmentNames, 17, a))],
            PickAlignment = i => cc.PickAlignment(alignments[i]),
            Roll = cc.Roll,
            Character = () => cc.Character,
            Sheet = c => Sheet(c),
            SetName = name => cc.Name(name.ToUpperInvariant()),
            IconDone = _ => cc.Keep(),
            Save = () => SotsbWriteRoster(cc.Character),
        });
    }

    /// <summary>
    /// Modify (<see cref="SotsbModify"/>) on the current character after the gate <c>tpov_0100:40c8</c>: refused with
    /// the name and <c>PartyMsg.CantModify</c> unless its experience is still Create's and it never changed class; else
    /// the page with "Modify: Add Subtract Keep Exit": Up / Down the field (the six abilities, the name, the hit points),
    /// Add / Subtract (Right / Left) the value, Keep, Exit. On the name field (<see cref="SotsbModifyName"/>) the
    /// keyboard edits the name in place as the program does; the pad and the mouse get the text box. Nothing is
    /// written to the roster: the party's record changes. True when the program's routine ran (its refusal included):
    /// the Amiga start menu then steps to the next member (h0:1800a).
    /// </summary>
    private bool SotsbModifyEntry()
    {
        if (!SotsbPickCharacter() || Party.Current is not { } c)
            return false;
        var hooks = Sotsb!;
        if (hooks.ProgramDs is not { } ds || hooks.Recalc is not { } recalc)
        {
            _notice = SotsbEntry(SotsbMenuEntry.Modify).Split(' ')[0] + " " + SotsbNeedsTables;
            return false;
        }
        if (!SotsbModify.Allowed(c.Record))
        {
            _notice = c.NameInText + (ST("CantModify") ?? texts.CantModify(""));
            return true;
        }
        var m = new SotsbModify(c, ds, recalc, SotsbPartyMove());
        ShellModify.Run(Ui, c, new ModifyRules
        {
            Field = () => m.Field switch
            {
                SotsbModify.NameField => ShellSheetPage.NameField,
                SotsbModify.HpField => ShellSheetPage.HpField,
                var f => f,
            },
            Press = key =>
            {
                // off the name first: its keys would be typed into it
                if (key is ModifyKey.Keep && m.Field == SotsbModify.NameField)
                    m.Key(SotsbModify.KeyEnter, false);
                switch (key)
                {
                    case ModifyKey.Up: m.Key(SotsbModify.KeyUp, true); break;
                    case ModifyKey.Down: m.Key(SotsbModify.KeyDown, true); break;
                    case ModifyKey.Left: m.Key(SotsbModify.KeySubtract, false); break;
                    case ModifyKey.Right: m.Key(SotsbModify.KeyAdd, false); break;
                    case ModifyKey.Keep: m.Key(SotsbModify.KeyKeep, false); break;
                    case ModifyKey.Exit: m.Key(0, false); break; // Escape
                }
                return m.Done;
            },
            Sheet = () => Sheet(c),
            SetName = name => m.SetName(name.ToUpperInvariant()),
        });
        return true;
    }
}

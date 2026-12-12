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
        string? select = ST("PickSelect");
        if (Pick([.. SotsbCharacterCreation.RaceCodes.Select(r => Name(SotsbCharacterCreation.RaceNames, 9, r))], "PickRace",
                ST("PickRace"), select) is not { } race)
            return;
        cc.PickRace(SotsbCharacterCreation.RaceCodes[race]);
        if (Pick([Name(SotsbCharacterCreation.GenderNames, 7, 0), Name(SotsbCharacterCreation.GenderNames, 7, 1)], "PickGender",
                ST("PickGender"), select) is not { } gender)
            return;
        cc.PickGender(gender);
        var classes = cc.ClassChoices();
        if (Pick([.. classes.Select(k => Name(SotsbCharacterCreation.ClassNames, 27, k))], "PickClass", ST("PickClass"), select)
            is not { } cls)
            return;
        cc.PickClass(classes[cls]);
        var aligns = cc.AlignmentChoices();
        if (Pick([.. aligns.Select(a => Name(SotsbCharacterCreation.AlignmentNames, 17, a))], "PickAlignment",
                ST("PickAlignment"), select) is not { } al)
            return;
        cc.PickAlignment(aligns[al]);
        while (true)
        {
            cc.Roll();
            Highlight.Index = 0; // Yes lit (DOSBox-X s156)
            // tpov_016b:1885: N takes the character, any other answer rolls again
            if (ask(new SheetRequest(cc.Character, texts.YesNo) { Prompt = ST("Reroll") ?? "REROLL STATS? " }) is not 0)
                break;
        }
        // DOS (root:5b48) asks again while the name is empty. The Amiga's prompt h0:d626 (read s170) keeps the name as
        // typed but asks again while its roster stem (h0:1714a) is empty, so a name of only spaces or the filter's
        // characters ("...", "?") is refused; Escape there (h0:1ce04 = 0) ends the creation with nothing made (h0:f7fc
        // → h0:f84e).
        bool amigaName = Sotsb!.AmigaKeys();
        string name;
        while (true)
        {
            object? typed = ask(new TextRequest(ST("CharacterName") ?? texts.CharacterName, false, EclCharacter.MaxNameLength)
                { EscapeGivesUp = amigaName });
            if (amigaName && typed is null)
                return;
            name = AmigaView.CreationName(typed as string ?? "", false);
            if (amigaName ? GoldBox.Data.Module.Sotsb.SotsbSaveGame.AmigaRosterStem(name).Length > 0 : name.Length > 0)
                break;
        }
        cc.Name(name);
        EditIcon(cc.Character);
        cc.Keep();
        // tpov_016b:1885(1, …): Yes lit (DOSBox-X s156), the question in colour 13
        Highlight.Index = 0;
        if (ask(new ChoiceRequest(null, texts.YesNo, false, 1)
            {
                MenuPrompt = (ST("SaveCharacter") ?? "SAVE ") + cc.Character.Name + (ST("SaveCharacterEnd") ?? "? "),
                MenuPromptColour = AmigaView.YesNoPrompt(13),
            }) is not 0)
            return;
        SotsbWriteRoster(cc.Character);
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
            _notice = c.Name + (ST("CantModify") ?? texts.CantModify(""));
            return true;
        }
        var m = new SotsbModify(c, ds, recalc, SotsbPartyMove());
        SotsbNameVisited = false;
        var words = (ST("SotsbModifyWords") ?? "Add Subtract Keep Exit").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        while (!m.Done)
        {
            if (m.Field == SotsbModify.NameField)
            {
                SotsbNameField = SotsbNameVisited = true;
                SotsbModifyName(m, c, words);
                SotsbNameField = false;
                continue;
            }
            // the sheet's field numbers are PoR's (hit points 6)
            int shown = m.Field == SotsbModify.HpField ? CharacterModify.HpField : m.Field;
            var a = ask(new ModifyRequest(c, shown, words) { Prompt = ST("ModifyPrompt") ?? texts.ModifyPrompt });
            if (a is int target and >= 0 and <= CharacterModify.HpField)
            {
                // a click on another field: Down until the cursor is there
                int want = target == CharacterModify.HpField ? SotsbModify.HpField : target;
                for (int n = 0; m.Field != want && n < 8; n++)
                    m.Key(SotsbModify.KeyDown, true);
                continue;
            }
            // a key on Constitution redraws the hit points' line, which draws the name in green (DOSBox-X)
            if (m.Field == 4 && a is ModifyKey.Left or ModifyKey.Right)
                SotsbNameVisited = true;
            switch (a)
            {
                case ModifyKey.Up:
                    m.Key(SotsbModify.KeyUp, true);
                    break;
                case ModifyKey.Down:
                    m.Key(SotsbModify.KeyDown, true);
                    break;
                case ModifyKey.Left:
                    m.Key(SotsbModify.KeySubtract, false);
                    break;
                case ModifyKey.Right:
                    m.Key(SotsbModify.KeyAdd, false);
                    break;
                case ModifyKey.Keep:
                    m.Key(SotsbModify.KeyKeep, false);
                    break;
                case ModifyKey.Exit:
                    m.Key(SotsbModify.KeyExit, false);
                    break;
                case ModifyKey.Other:
                    m.Key(SotsbModify.KeyEnter, false);
                    break;
            }
        }
        return true;
    }

    /// <summary>
    /// One answer on Modify's name field. The program reads raw keys there (no menu; the menu line stays): each key goes
    /// through <see cref="SotsbModify.NameKey"/> (the digits 1..9 and '\\' are keypad keys) to
    /// <see cref="SotsbModify.Key"/>: S / A move the cursor (wrapping), Backspace and Delete remove a character,
    /// printable keys type over the cursor (15 at most), Return and Down the next field, Up the previous, Escape puts
    /// the old values back, K keeps (typed into the name first). The pad's A and a click on the name ask the whole name
    /// with the text box (Escape there leaves the name as it was); the pad's and the mouse's words are taken without
    /// typing: Keep and Exit end the routine, Add / Subtract move the cursor.
    /// </summary>
    private void SotsbModifyName(SotsbModify m, EclCharacter c, string[] words)
    {
        var a = ask(new ModifyRequest(c, -1, words) { Prompt = ST("ModifyPrompt") ?? texts.ModifyPrompt, NameCursor = m.NameCursor });
        switch (a)
        {
            case ModifyNameKey k:
            {
                var (key, ext) = m.NameKey(k.Ascii, k.Scan);
                m.Key(key, ext);
                break;
            }
            case ModifyNameEdit:
                if (ask(new TextRequest(ST("CharacterName") ?? texts.CharacterName, false, EclCharacter.MaxNameLength)) is string typed
                    && typed.Length > 0)
                    m.SetName(AmigaView.CreationName(typed, false));
                break;
            case ModifyKey.Up:
                m.Key(SotsbModify.KeyUp, true);
                break;
            case ModifyKey.Down:
                m.Key(SotsbModify.KeyDown, true);
                break;
            case ModifyKey.Left:
                m.Key(SotsbModify.KeySubtract, false);
                break;
            case ModifyKey.Right:
                m.Key(SotsbModify.KeyAdd, false);
                break;
            case ModifyKey.Keep:
                // off the name first, so K is not typed into it
                m.Key(SotsbModify.KeyEnter, false);
                m.Key(SotsbModify.KeyKeep, false);
                break;
            case ModifyKey.Exit:
                m.Key(0, false); // Escape
                break;
            case int target and >= 0 and <= CharacterModify.HpField:
            {
                int want = target == CharacterModify.HpField ? SotsbModify.HpField : target;
                for (int n = 0; m.Field != want && n < 8; n++)
                    m.Key(SotsbModify.KeyDown, true);
                break;
            }
        }
    }
}

using GoldBox.Core.Shell;
using GoldBox.Core.Game;

namespace GoldBox.Client.Play;

/// <summary>CoK's Create <c>tpov_00a4:06dd</c> and Modify <c>:28fa</c> on the start menu (docs/re/cok-party.md "Create";
/// docs/plan/lanes/s221-P4-handoff.md), on the game folder's program data segment (<see cref="CokMenuHooks.Program"/>).</summary>
public sealed partial class PartyMenuFlow
{
    /// <summary>
    /// Create (<see cref="CokCharacterCreation"/>): race (7), gender, class (DS:3A50), the deity for a class with a
    /// cleric level (CoK's own step), alignment (DS:3C45 under the deity's mask); the roll with Train until nothing is
    /// left, "reroll" until N; the name; the icon; the icon colours <c>:3c61</c> (<see cref="CokCharacterCreation.Keep"/>);
    /// then "Save NAME?": a knight's gear <c>:5534</c> and the roster writer <c>tpov_009e:0bed</c>. The character never
    /// joins the party.
    /// </summary>
    private void CokCreate()
    {
        if (Cok!.Program?.Invoke() is not { } t || Cok.RosterFolder is not { } folder)
        {
            _notice = "CREATE " + SotsbNeedsProgram;
            return;
        }
        var ds = t.Ds;
        var cc = new CokCharacterCreation(ds, n => Random.Next((ushort)n), t.Recalc, t.Training) { ItemTemplate = Cok.ItemTemplate };
        var at = t.Recalc.Tables;
        string Name(int table, int size, int i) =>
            CokCharacterCreation.Name(ds, table, size, i) ?? i.ToString(System.Globalization.CultureInfo.InvariantCulture);
        IReadOnlyList<int> classes = [], deities = [], alignments = [];
        ShellCreate.Run(Ui, new CreateRules
        {
            Races = [.. Enumerable.Range(0, CokCharacterCreation.RaceCount).Select(r => Name(at.RaceNames, 16, r))],
            PickRace = cc.PickRace,
            Genders = [Name(at.GenderNames, 7, 0), Name(at.GenderNames, 7, 1)],
            PickGender = cc.PickGender,
            Classes = () => [.. (classes = [.. cc.ClassChoices()]).Select(k => Name(at.ClassNames, 27, k))],
            PickClass = i => cc.PickClass(classes[i]),
            Deities = () => !cc.AsksDeity ? []
                : [.. (deities = [.. cc.DeityChoices()]).Select(d => cc.DeityName(d) ?? d.ToString(System.Globalization.CultureInfo.InvariantCulture))],
            PickDeity = i => cc.PickDeity(deities[i]),
            Alignments = () => [.. (alignments = [.. cc.AlignmentChoices()]).Select(a => Name(at.AlignmentNames, 17, a))],
            PickAlignment = i => cc.PickAlignment(alignments[i]),
            Roll = cc.Roll,
            Character = () => cc.Character,
            Sheet = c => Sheet(c),
            SetName = name => cc.SetName(name.ToUpperInvariant()),
            IconDone = _ => cc.Keep(),
            Save = () =>
            {
                cc.Save();
                WriteWho(folder, KT, cc.Character);
            },
        });
    }

    /// <summary>
    /// Modify (<see cref="CokCharacterModify"/>) on the character picked (<c>tpov_00a8:36cc</c>): refused with the name
    /// and <c>PartyMsg.CantModify</c> unless its experience is still Create's and it never changed class; else the page
    /// with the six abilities, the name and the hit points: Up / Down the field, Add / Subtract (Right / Left) the
    /// value, Keep, Exit. The keyboard's name edit goes through the program's keys; the pad and the mouse get the text
    /// box. The party's record changes; nothing is written to the roster.
    /// </summary>
    private bool CokModifyEntry()
    {
        if (!SotsbPickCharacter() || Party.Current is not { } c)
            return false;
        if (Cok!.Program?.Invoke() is not { } t)
        {
            _notice = "MODIFY " + SotsbNeedsProgram;
            return false;
        }
        if (!CokCharacterModify.Allowed(c.Record))
        {
            _notice = c.NameInText + (KT("CantModify") ?? texts.CantModify(""));
            return true;
        }
        var m = new CokCharacterModify(c, t.Ds, t.Recalc, t.Training);
        ShellModify.Run(Ui, c, new ModifyRules
        {
            Field = () => m.Field switch
            {
                CokCharacterModify.NameField => ShellSheetPage.NameField,
                CokCharacterModify.HpField => ShellSheetPage.HpField,
                var f => f,
            },
            Press = key =>
            {
                // off the name first: its keys would be typed into it
                if (m.Field == CokCharacterModify.NameField && (key is ModifyKey.Keep || (IsDkk && key is ModifyKey.Exit)))
                    m.Key(CokCharacterModify.KeyDown, true);
                switch (key)
                {
                    case ModifyKey.Up: m.Key(CokCharacterModify.KeyUp, true); break;
                    case ModifyKey.Down: m.Key(CokCharacterModify.KeyDown, true); break;
                    case ModifyKey.Left: m.Key(CokCharacterModify.KeySubtract, false); break;
                    case ModifyKey.Right: m.Key(CokCharacterModify.KeyAdd, false); break;
                    case ModifyKey.Keep: m.Key(CokCharacterModify.KeyKeep, false); break;
                    case ModifyKey.Exit: m.Key(0, false); break; // Escape
                }
                return m.Done;
            },
            Sheet = () => Sheet(c),
            SetName = name => m.SetName(name.ToUpperInvariant()),
        });
        return true;
    }

    /// <summary>CoK's sheet names from its program's tables (<see cref="CokCharacterCreation.Name"/>), or null off CoK
    /// or without them.</summary>
    private SheetNames? CokSheetNames() => Cok?.Program?.Invoke() is { } t ? CokNames(t.Ds, t.Recalc.Tables) : null;

    /// <summary>The race, gender, class and alignment names of CoK's data segment <paramref name="ds"/>.</summary>
    internal static SheetNames CokNames(byte[] ds, KrynnTables? tables = null)
    {
        var at = tables ?? KrynnTables.Cok;
        Func<int, string?> from(int table, int size) => k => CokCharacterCreation.Name(ds, table, size, k)?.ToUpperInvariant();
        return new SheetNames(from(at.RaceNames, 16), from(at.GenderNames, 7),
            from(at.ClassNames, 27), from(at.AlignmentNames, 17));
    }
}

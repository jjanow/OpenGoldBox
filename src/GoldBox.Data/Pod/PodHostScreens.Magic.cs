using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;

namespace GoldBox.Data.Pod;

public static partial class PodHostScreens
{
    /// <summary>The Order menu's words DS:2EE8 (<see cref="PodCampOrder"/>: Select, Place, Exit; read s186), the fallback
    /// without the program's texts.</summary>
    public static readonly string[] OrderWords = ["Select", "Place", "Exit"];

    /// <summary>GAME.OVR offset of <c>tpov_006b</c> (the camp's Magic menu).</summary>
    public const int Unit006b = 0xDCC8;

    /// <summary>A text of <c>tpov_006b</c> by its code offset (<see cref="PodCampSpells"/> constants: CS:04DA and the
    /// others) from the program <see cref="AttachItems"/> saw; "[offset]" without it.</summary>
    public static string MagicText(int at) =>
        CastProgram is { } prog && Cs(prog, Unit006b, at) is { Length: > 0 } s ? s.Trim() : $"[{at:X4}]";

    /// <summary>The same text from the module's keys, for a game without the program's; our words where the module has none (Pools').</summary>
    public static string MagicText(PodGame g, int at) => CastProgram is not null ? MagicText(at) : Text(g, at switch
    {
        PodCampSpells.CastNoneText => "Msg.NoSpellsMemorised",
        PodCampSpells.MemorizeNoneText => "Msg.CannotMemorise",
        PodCampSpells.ScribeNoneText => "Msg.NoCopyableScrolls",
        PodCampSpells.ScribeKnownText => "Msg.AlreadyKnow",
        PodCampSpells.ScribeMarkedText => "Msg.AlreadyScribing",
        PodCampSpells.ScribeLevelText => "Msg.CannotScribe",
        PodCampSpells.DisplayNoneText => "Msg.NoSpellEffects",
        _ => "",
    }, at switch
    {
        PodCampSpells.CastNoneText => "has no spells ready",
        PodCampSpells.MemorizeNoneText => "can't memorize any spells",
        PodCampSpells.ScribeNoneText => "has no scrolls to copy",
        PodCampSpells.ScribeKnownText => "You already know that spell.",
        PodCampSpells.ScribeMarkedText => "You are already scribing that spell.",
        PodCampSpells.ScribeLevelText => "You can't scribe that spell.",
        PodCampSpells.DisplayNoneText => "No spell effects",
        _ => MagicText(at),
    });

    /// <summary>The spell's casting class (DS:6518 + 16 · id, byte 0) and level (byte 1) from the kit's table.</summary>
    private static int SpellClass(PodGame g, int id) => g.Kit?.Spells[id].CastClass ?? 0;

    /// <summary>
    /// The shell's Magic (<see cref="ShellMagic"/>, backlog step 18b merge step 4) on Pools of Darkness: PoD's commands
    /// (<see cref="PodCampSpells"/>: Cast <c>tpov_006b:04f2</c>, Memorize <c>:0920</c>, Scribe <c>:0b69</c>, Display
    /// <c>:0ee9</c>, each behind the check <c>tpov_006b:03be</c>), Rest for preparation, REST left out where the rest
    /// encounter is certain, the member keys <c>tpov_00aa:2f7b</c>. True: the rest ended the camp.
    /// </summary>
    public static bool Magic(PodGame g, PodCampRest rest, ICampRestUi restUi)
    {
        var (magic, spells) = CampSpells(g);
        return ShellMagic.Run(g.Player, new MagicRules
        {
            Cast = spells.RunCast,
            Memorize = spells.RunMemorize,
            Scribe = spells.RunScribe,
            Display = spells.RunDisplay,
            Rest = () => magic.RestForPreparation(rest, restUi),
            RestOffered = spells.RestOffered,
            MemberKey = c => MemberKey(g, c),
        });
    }

    private static (PodCampMagic Magic, PodCampSpells Spells) CampSpells(PodGame g)
    {
        var m = g.Memory;
        SpellNames ??= g.Content.ModuleSpellNames(); // without the game folder: the module's names (s185 lane J)
        var magic = new PodCampMagic(id => SpellClass(g, id), g.SpellLevel) { Readable = ReadableFor(g) };
        return (magic, new PodCampSpells(m, magic, new MagicUi(g))
        {
            Check = a => m.Party?.Current is { } c && MagicCheck(g, c, a),
        });
    }

    /// <summary>The adventure menu's CAST: the camp's Cast (<c>tpov_006b:04f2</c>) for a member whose status is 0.</summary>
    public static void Cast(PodGame g)
    {
        if (g.Memory.Party?.Current is { } c && c[CreatureField.Status] == 0)
            CampSpells(g).Spells.RunCast();
    }

    /// <summary><see cref="PodCampCheck.Allowed"/>, and why not (Pools and the Dark Queen, 0x44D61, have the same words).</summary>
    private static bool MagicCheck(PodGame g, EclCharacter c, int activity)
    {
        if (PodCampCheck.Allowed(g.Memory, c, activity, out var why))
            return true;
        g.Player.Print($"{c.NameInText} " + (why == PodCampCheck.Refusal.NoMagicHere
            ? Text(g, "Msg.NoMagicHere", "cannot cast spells in this area")
            : Text(g, "Msg.NoCondition", "is in no condition to").Trim() + " " + (activity switch
            {
                1 => Text(g, "Msg.CondCast", "cast any spells"),
                2 => Text(g, "Msg.CondMemorise", "memorize spells"),
                _ => Text(g, "Msg.CondScribe", "scribe any scrolls"),
            }).Trim()), true);
        g.Player.WaitKey();
        return false;
    }

    /// <summary>
    /// Alter's Order (PoD <c>tpov_006b:1445</c>, <see cref="PodCampOrder"/>, read s186): each pass the word table
    /// DS:AB0E emptied, slot 0 := word 1 (Place) while moving else word 0 (Select), slot 1 := word 2 (Exit), the lit
    /// entry DS:AAE5 kept from the last pass (1 at first), then the menu <c>tpov_0108:1009</c>(DS:29CA "party order",
    /// DS:2EE8 Select Place Exit, 1, 1). Select / Place toggles moving: on, the member message <c>tpov_00ec:1b08</c>
    /// (member, DS:20FD, 10, 0: the window cleared, the name at row 0x12, the text at row 0x13 in colour 10, no wait);
    /// off, the clear <c>tpov_00ec:1bef</c>. Up / Down (the Client's member keys too) move the current member while
    /// moving, else go to the member keys <c>tpov_00aa:2f7b</c> (the portrait <c>tpov_00ec:0987</c> off and on around
    /// them); the party list is drawn again after a move.
    /// </summary>
    public static void Order(PodGame g)
    {
        if (g.Memory.Party is not { } party)
            return;
        var p = g.Player;
        var words = Words(g, "PodCamp.Order", OrderWords);
        string prompt = Text(g, "PodCamp.OrderPrompt", "party order ");
        byte lit = 1;
        PodCampOrder.Run(party, moving =>
        {
            p.SetMenuLit(lit);
            var answer = MemberPick(p, words, [moving ? 1 : 0, 2], prompt);
            lit = p.LastMenuLit() ?? lit;
            return answer;
        },
        memberMessage: (c, _) =>
        {
            p.ClearText();
            p.PrintAt(1, 0x12, c.Name, NameColour(g, c));
            p.PrintAt(1, 0x13, Text(g, "Msg.HasBeenSelected", "has been selected"), 10);
        },
        clearMessage: p.ClearText,
        hotKey: code => MemberKey(g, code));
    }

    /// <summary>The slots left, a line a class: its name, then levels 1 to 9 three columns apart (0x44EEB, <c>tpov_006b:05c9</c>).</summary>
    public static void ShowSlots(PodGame g, IReadOnlyList<PodSlotRow> rows)
    {
        g.Player.ClearText();
        for (int i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            string heading = r.Class switch
            {
                0 => Text(g, "Msg.ClericSpells", "Cleric :"),
                1 => Text(g, "Msg.DruidSpells", "Druid :"),
                2 => Text(g, "Msg.MageSpells", "Magic-User :"),
                DqkCamp.DeityClass => Text(g, "Msg.CokSpecialSpells", "Special :"),
                _ => Text(g, "Msg.CokBonusSpells", "Bonus :"),
            };
            g.Player.PrintAt(1, 0x12 + i, (heading.Trim().PadLeft(12) + " " + string.Concat(r.Cells.Select(c => c.PadRight(3)))).TrimEnd(), 10);
        }
        g.Player.WaitKey();
        g.Player.ClearText();
    }

    /// <summary>The magic screens on the player (the spell names DS:53CD + 0x23·id, <see cref="SpellName"/>).</summary>
    private sealed class MagicUi(PodGame g) : IPodMagicUi
    {
        /// <summary>DS:AB3A as Scribe's menu left it (the scroll of the picked row).</summary>
        public byte[]? Scroll { get; private set; }

        /// <summary>PoD <c>tpov_00aa:30f3</c>(mode, action, var index, var more): the rows <c>tpov_00bb:09de</c>(mode)
        /// (or the scroll lists), none → 0; else the shell's spell list (<see cref="ShellMagic.ChooseSpell"/>, the action's
        /// word: 0 show, 1 cast, 2 memorize, 3 scribe, 4 learn, 5 keep): the row's spell, or 0 when the player left.</summary>
        public (int Spell, bool More) List(int mode, int action, ref int index)
        {
            if (g.Memory.Party?.Current is not { } c || g.Kit is not { } kit)
                return (0, false);
            var rows = mode is 3 or 6 && g.IsDqk ? DqkScrolls(g, mode, c)
                : mode is 3 or 6
                ? PodScrollLists.Build(mode, c, g.SpellLevel, PodScrolls.Readable, _ => 0, (who, id) => who.HasEffect(id),
                    who => FightSpells.PodClassLevel(who, 0))
                : PodSpellLists.Build(mode, c, kit.Spells, id => FightSpells.PodCanCast(kit.Spells[id].CastClass, c, false, g.IsDqk && g.Memory.GameMode == 5));
            if (rows.Count == 0)
                return (0, false);
            var picked = ShellMagic.ChooseSpell(g.Player, rows, SpellName, (ShellMagic.ListAction)Math.Clamp(action, 0, 5));
            index = picked ?? Math.Max(index, 0); // the list was shown: no longer a new list (tpov_00bb:0123's index)
            if (action == 3)
                Scroll = picked is int r ? rows[r].Scroll : null;
            return (picked is int k && action != 0 ? rows[k].Spell : 0, true);
        }

        public void ClearWindow() => g.Player.ClearText();
        public void Cast(int spell) => CampCastSpell(g, spell); // PoD tpov_00bb:121c(spell, 0, 1, var)
        public void MemberMessage(EclCharacter c, int text)
        {
            g.Player.Print($"{c.NameInText} {MagicText(g, text)}", true);
            g.Player.WaitKey();
        }
        public void Message(int text)
        {
            g.Player.Print(MagicText(g, text), true);
            g.Player.WaitKey();
        }
        public bool AskNo() => !YesNo(g.Player, null, 0, YesNoWords(g)); // tpov_006b:0bb1 / :0e06: DS:5362, Yes lit
        public void Redraw() { }
        public void SlotTable(IReadOnlyList<PodSlotRow> rows) => ShowSlots(g, rows);
        /// <summary>PoD <c>tpov_006b:0ee9</c>'s list on the shell's DISPLAY (<see cref="ShellMagic.Display"/>): the members'
        /// names as headings, each named effect's line (its id: the names of CS:0EB5's set are not read: display text, presentation, s193), the none line.</summary>
        public void DisplayList(IReadOnlyList<PodDisplayEntry> entries)
        {
            var members = g.Memory.Party?.Members ?? [];
            var rows = new List<string>();
            var headings = new HashSet<int>();
            foreach (var e in entries)
            {
                if (e.Heading)
                    headings.Add(rows.Count);
                rows.Add(e.Kind switch
                {
                    PodDisplayKind.Name when e.Member >= 0 && e.Member < members.Count => members[e.Member].Name,
                    PodDisplayKind.Effect => "  EFFECT " + e.Effect.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    PodDisplayKind.None => "  " + Text(g, "Msg.NoSpellEffects", "NO SPELL EFFECTS"),
                    _ => "",
                });
            }
            ShellMagic.Display(g.Player, "DISPLAY", rows, headings);
        }
    }
}

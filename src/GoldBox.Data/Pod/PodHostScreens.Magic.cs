using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Data.Pod;

public static partial class PodHostScreens
{
    /// <summary>The camp Magic menu's words (<see cref="PodCampSpells"/>: Cast 0, Memorize 1, Scribe 2, Display 3, Rest 4,
    /// Exit 5): the catalogue's <c>PodCamp.Magic</c> (DS:32CE), else these. PoD's menu widget takes a capital as a word's
    /// hotkey, so all-capital words fell apart into single letters ("CAST ME", s185 lane H).</summary>
    public static readonly string[] MagicWords = ["Cast", "Memorize", "Scribe", "Display", "Rest", "Exit"];

    /// <summary>The Order menu's words DS:2EE8 (<see cref="PodCampOrder"/>: Select, Place, Exit; read s186), the fallback
    /// without the program's texts.</summary>
    public static readonly string[] OrderWords = ["Select", "Place", "Exit"];

    /// <summary>GAME.OVR offset of <c>tpov_006b</c> (the camp's Magic menu).</summary>
    public const int Unit006b = 0xDCC8;

    /// <summary>A text of <c>tpov_006b</c> by its code offset (<see cref="PodCampSpells"/> constants: CS:04DA and the
    /// others) from the program <see cref="AttachItems"/> saw; "[offset]" without it.</summary>
    public static string MagicText(int at) =>
        CastProgram is { } prog && Cs(prog, Unit006b, at) is { Length: > 0 } s ? s.Trim() : $"[{at:X4}]";

    /// <summary>The spell's casting class (DS:6518 + 16 · id, byte 0) and level (byte 1) from the kit's table.</summary>
    private static int SpellClass(PodGame g, int id) => g.Kit?.Spells[id].CastClass ?? 0;

    /// <summary>Lane G2's camp magic (PoD <c>tpov_006b:10ac</c>, <see cref="PodCampSpells"/>) on the game: the check
    /// <c>tpov_006b:03be</c>, the lists <c>tpov_00bb:09de</c> and the scroll lists, Rest for preparation.</summary>
    public static bool Magic(PodGame g, PodCampRest rest, ICampRestUi restUi)
    {
        var p = g.Player;
        var m = g.Memory;
        SpellNames ??= g.Content.ModuleSpellNames(); // without the game folder: the module's names (s185 lane J)
        var magic = new PodCampMagic(id => SpellClass(g, id), g.SpellLevel) { Readable = PodScrolls.Readable };
        var spells = new PodCampSpells(m, magic, new MagicUi(g))
        {
            Check = a => m.Party?.Current is { } c && PodCampCheck.Allowed(m, c, a, out _),
            OnRest = () => magic.RestForPreparation(rest, restUi),
            OnHotKey = c => MemberKey(g, c), // tpov_00aa:2f7b
        };
        var words = Words(g, "PodCamp.Magic", MagicWords);
        return spells.Run(offered => MemberPick(p, words, offered));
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

    /// <summary>The magic screens on the player (the spell names DS:53CD + 0x23·id, <see cref="SpellName"/>).</summary>
    private sealed class MagicUi(PodGame g) : IPodMagicUi
    {
        /// <summary>DS:AB3A as Scribe's menu left it (the scroll of the picked row).</summary>
        public byte[]? Scroll { get; private set; }

        /// <summary>PoD <c>tpov_00aa:30f3</c>(mode, action, var index, var more): the rows <c>tpov_00bb:09de</c>(mode)
        /// (or the scroll lists), none → 0; else the menu PoD <c>tpov_00bb:0123</c> (<see cref="PodSpellMenu"/>) on
        /// them.</summary>
        public (int Spell, bool More) List(int mode, int action, ref int index)
        {
            if (g.Memory.Party?.Current is not { } c || g.Kit is not { } kit)
                return (0, false);
            var rows = mode is 3 or 6
                ? PodScrollLists.Build(mode, c, g.SpellLevel, PodScrolls.Readable, _ => 0, (who, id) => who.HasEffect(id),
                    who => FightSpells.PodClassLevel(who, 0))
                : PodSpellLists.Build(mode, c, kit.Spells, id => FightSpells.PodCanCast(kit.Spells[id].CastClass, c, false, false));
            if (rows.Count == 0)
                return (0, false);
            var calls = new SpellMenuCalls(g.Player, rows);
            short i = (short)index;
            byte spell = PodSpellMenu.Run(calls, action, ref i);
            index = i;
            if (action == 3)
                Scroll = calls.ScrollPicked;
            return (spell, true);
        }

        public void ClearWindow() => g.Player.ClearText();
        public void Cast(int spell) => CampCastSpell(g, spell); // PoD tpov_00bb:121c(spell, 0, 1, var)
        public void MemberMessage(EclCharacter c, int text)
        {
            g.Player.Print($"{c.Name} {MagicText(text)}", true);
            g.Player.WaitKey();
        }
        public void Message(int text)
        {
            g.Player.Print(MagicText(text), true);
            g.Player.WaitKey();
        }
        public bool AskNo() => !YesNo(g.Player, null, 0, YesNoWords(g)); // tpov_006b:0bb1 / :0e06: DS:5362, Yes lit
        public void Redraw() { }
        public void SlotTable(IReadOnlyList<PodSlotRow> rows)
        {
            g.Player.ClearText();
            foreach (var r in rows)
                g.Player.Print(string.Join(' ', r.Cells), false);
            g.Player.WaitKey();
        }
        public void DisplayList(IReadOnlyList<PodDisplayEntry> entries) => g.Player.WaitKey();
    }

    /// <summary>
    /// <see cref="PodSpellMenu"/>'s calls on the player: the list DS:832E is the rows with a heading node before each row
    /// that starts a level (<see cref="CampSpellRow.HeadingLevel"/>), DS:83BF + k / DS:844C + 4k the k-th row's spell
    /// and scroll; the list window <c>tpov_0108:1d45</c> a vertical menu of the spell rows (" *" pending, " (n)" a
    /// count) and Exit: a row answers 0 with its node, Exit 0x1B.
    /// </summary>
    public sealed class SpellMenuCalls : IPodSpellMenuCalls
    {
        private readonly IPodPlayer p;
        private readonly IReadOnlyList<CampSpellRow> rows;
        private readonly List<int> nodeOf = [];
        private readonly List<bool> labels = [];

        public SpellMenuCalls(IPodPlayer player, IReadOnlyList<CampSpellRow> rows)
        {
            p = player;
            this.rows = rows;
            foreach (var r in rows)
            {
                if (r.HeadingLevel is not null)
                    labels.Add(true);
                nodeOf.Add(labels.Count);
                labels.Add(false);
            }
        }

        public byte Lit { set => p.SetMenuLit(value); }
        public byte Ae88 => 0;
        public IReadOnlyList<bool> Labels => labels;
        public byte Spell(int k) => k < rows.Count ? (byte)rows[k].Spell : (byte)0; // past the rows: stale bytes, rule (b)
        public uint Item(int k) => 0;
        public uint Ab3a { set { } }
        /// <summary>The scroll of the row picked (DS:AB3A's item), null with none.</summary>
        public byte[]? ScrollPicked { get; private set; }
        public void ListInit(byte n) { }
        public void Release() { }

        public byte List(string prompt, string words, byte left, byte top, byte right, byte bottom, bool exit, byte last,
            ref byte redraw, ref short index, ref int picked)
        {
            var items = rows.Select(r => $"{SpellName(r.Spell)}{(r.Count > 1 ? $" ({r.Count})" : "")}{(r.Pending ? " *" : "")}").ToList();
            if (exit)
                items.Add("EXIT");
            p.SetListWindow(new PodListWindowSpec(words, left, top, right, bottom, false)); // tpov_0108:1d45's own window
            int i = p.Menu(prompt.Length > 0 ? prompt : null, items, true);
            redraw = 0;
            if (i < 0 || i >= rows.Count)
            {
                ScrollPicked = null;
                return 0x1B;
            }
            index = (short)i;
            picked = nodeOf[i];
            ScrollPicked = rows[i].Scroll;
            return 0;
        }
    }
}

using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Data.Pod;

public static partial class PodHostScreens
{
    /// <summary>The camp Magic menu's words (<see cref="PodCampSpells"/>: Cast 0, Memorize 1, Scribe 2, Display 3, Rest 4, Exit 5).</summary>
    public static readonly string[] MagicWords = ["CAST", "MEMORIZE", "SCRIBE", "DISPLAY", "REST", "EXIT"];

    /// <summary>The Order menu's words (<see cref="PodCampOrder"/>: 0 / 1 toggle moving, 2 Exit).</summary>
    public static readonly string[] OrderWords = ["SELECT", "MOVE", "EXIT"];

    /// <summary>The spell's casting class (DS:6518 + 16 · id, byte 0) and level (byte 1) from the kit's table.</summary>
    private static int SpellClass(PodGame g, int id) => g.Kit?.Spells[id].CastClass ?? 0;

    /// <summary>Lane G2's camp magic (PoD <c>tpov_006b:10ac</c>, <see cref="PodCampSpells"/>) on the game: the check
    /// <c>tpov_006b:03be</c>, the lists <c>tpov_00bb:09de</c> and the scroll lists, Rest for preparation.</summary>
    public static bool Magic(PodGame g, PodCampRest rest, ICampRestUi restUi)
    {
        var p = g.Player;
        var m = g.Memory;
        var magic = new PodCampMagic(id => SpellClass(g, id), g.SpellLevel) { Readable = PodScrolls.Readable };
        var spells = new PodCampSpells(m, magic, new MagicUi(g))
        {
            Check = a => m.Party?.Current is { } c && PodCampCheck.Allowed(m, c, a, out _),
            OnRest = () => magic.RestForPreparation(rest, restUi),
        };
        return spells.Run(offered => (Pick(p, MagicWords, offered), false));
    }

    /// <summary>Alter's Order (PoD <c>tpov_006b:1445</c>, lane G2's <see cref="PodCampOrder"/>): plain words 0 / 1 toggle
    /// moving; while moving the menu offers Up / Down as the extended keys 0x48 / 0x50.</summary>
    public static void Order(PodGame g)
    {
        if (g.Memory.Party is not { } party)
            return;
        var p = g.Player;
        PodCampOrder.Run(party, moving =>
        {
            if (!moving)
                return (Pick(p, OrderWords, [0, 1, 2]), false);
            int i = p.Menu(null, ["UP", "DOWN", "DONE"], false);
            return i switch { 0 => (0x48, true), 1 => (0x50, true), _ => (0, false) };
        });
    }

    /// <summary>The magic screens on the player (the list window as a vertical menu; spell names not read [?]: the id).</summary>
    private sealed class MagicUi(PodGame g) : IPodMagicUi
    {
        public (int Spell, bool More) List(int mode, int action, ref int index)
        {
            if (g.Memory.Party?.Current is not { } c || g.Kit is not { } kit)
                return (0, false);
            var rows = mode is 3 or 6
                ? PodScrollLists.Build(mode, c, g.SpellLevel, PodScrolls.Readable, _ => 0, (who, id) => who.HasEffect(id),
                    who => FightSpells.PodClassLevel(who, 0))
                : PodSpellLists.Build(mode, c, kit.Spells, id => FightSpells.PodCanCast(kit.Spells[id].CastClass, c, false, false));
            var spells = rows.Where(r => r.HeadingLevel is null).ToList();
            if (spells.Count == 0)
                return (0, false);
            var items = spells.Select(r => $"SPELL {r.Spell}{(r.Pending ? " *" : "")}").ToList();
            items.Add("EXIT");
            int i = g.Player.Menu(null, items, true);
            index = i;
            return (i < spells.Count ? spells[i].Spell : 0, true);
        }

        public void ClearWindow() => g.Player.ClearText();
        public void Cast(int spell) => g.Player.Refused("CAST"); // tpov_00bb:121c's camp branch (lane E2)
        public void MemberMessage(EclCharacter c, int text)
        {
            g.Player.Print($"{c.Name} [{text:X4}]", true); // the message texts by code offset are not in the catalogue [?]
            g.Player.WaitKey();
        }
        public void Message(int text)
        {
            g.Player.Print($"[{text:X4}]", true);
            g.Player.WaitKey();
        }
        public bool AskNo() => g.Player.Menu(null, ["YES", "NO"], false) == 1;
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
}

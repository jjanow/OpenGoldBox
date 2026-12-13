using System.Text;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Data.Pod;

/// <summary>
/// Lane H3's item routines and pages on the host (s176 lane W3, docs/re/pod-explore.md section 6a): item names PoD
/// <c>tpov_00ec:0484</c> (<see cref="PodItemNames"/>) for every list, the View page PoD <c>tpov_00aa:0c9d</c> with the
/// character page PoD <c>tpov_00aa:0041</c> (<see cref="PodCharacterPage"/>, shown through <see cref="IPodPlayer.Page"/>),
/// the Items page's Ready PoD <c>tpov_00aa:1845</c> with its item handler PoD <c>tpov_00aa:1675</c>
/// (<see cref="PodReady"/>) and Use PoD <c>tpov_00aa:1e0a</c> (<see cref="PodUse"/>, the scroll helpers
/// <see cref="PodScroll"/>). The cast an item makes (PoD <c>tpov_00bb:121c</c>'s branch outside a fight) is not ported:
/// refused [?].
/// </summary>
public static partial class PodHostScreens
{
    /// <summary>GAME.OVR file offsets of the code segments whose strings the pages draw: <c>tpov_00aa</c>, <c>tpov_00ec</c>.</summary>
    public const int Unit00aa = 0x23891, Unit00ec = 0x33E9E;

    /// <summary>The CS strings of <c>tpov_00aa</c> the Items page shows: Ready's refusals (<see cref="PodReady.Message"/>:
    /// cursed, wrong class, already using + the name, hands full), Use's "uses" words and the failed read.</summary>
    public const int CsCursed = 0x1808, CsWrongClass = 0x1815, CsAlreadyUsing = 0x1821, CsHandsFull = 0x1830,
        CsUses = 0x1DF1, CsOops = 0x1E04;

    /// <summary>The item hooks of this file (a hook already set stays): PoD's item names on every list, the View page.</summary>
    public static void AttachItems(PodHooks hooks, PodProgram? program)
    {
        if (program is null)
            return;
        var ds = program.Program.Ds.ToArray();
        ItemName = it => PodItemNames.Compose(it, w => PodItemNames.Word(a => ds[a & 0xFFFF], w), detect: false);
        hooks.View ??= g => View(g, program);
    }

    /// <summary>A Pascal string of an overlay code segment (<paramref name="unit"/>: its file offset), or "" without GAME.OVR.</summary>
    internal static string Cs(PodProgram program, int unit, int at) =>
        program.Program.Overlay is { } o && unit + at < o.Length ? Encoding.Latin1.GetString(o, unit + at + 1, o[unit + at]) : "";

    /// <summary>PoD <c>tpov_00aa:0041</c>'s draw list for <paramref name="c"/> (empty without the recalculations or GAME.OVR).</summary>
    public static IReadOnlyList<PodCharacterPage.Draw> PageDraws(PodGame g, PodProgram program, EclCharacter c)
    {
        if (g.Recalc is not { } recalc || program.Program.Overlay is null)
            return [];
        return PodCharacterPage.Page(c, at => PodTownScreens.Text(recalc.D, at & 0xFFFF), at => Cs(program, Unit00aa, at),
            Cs(program, Unit00ec, 0xBA8), Cs(program, Unit00ec, 0xB1F), Cs(program, Unit00ec, 0x1C1F), g.Memory.GameMode,
            x =>
            {
                recalc.Stat(x, g.PartyModifier);
                return recalc.Equipment(x.Record);
            }, x => recalc.Movement(x.Record, x.Items, x.Effects, 0), ItemName);
    }

    /// <summary>
    /// The View page PoD <c>tpov_00aa:0c9d</c> on the current member: the character page and the menu of
    /// <see cref="PodTownScreens.ViewEntries"/> (words DS:2D50); Items = the Items page (<see cref="ItemsPage"/>), Exit
    /// leaves; Spells, Trade, Deposit, Drop, Lay and Cure are not driven here (refused [?]).
    /// </summary>
    public static void View(PodGame g, PodProgram program)
    {
        var p = g.Player;
        if (g.Memory.Party?.Current is not { } who)
            return;
        var words = PodTownScreens.Words(a => program.Program.Ds[a & 0xFFFF], PodTownScreens.ViewWords);
        try
        {
            while (true)
            {
                p.Page(PageDraws(g, program, who));
                var entries = PodTownScreens.ViewEntries(who, g.Memory.GameMode);
                int i = p.Menu(null, entries.Select(k => k < words.Length ? words[k] : k.ToString()).ToList(), false);
                int code = entries[Math.Clamp(i, 0, entries.Count - 1)];
                if (code == PodTownScreens.ViewExit)
                    break;
                if (code == PodTownScreens.ViewItems)
                    ItemsPage(g, who, inShop: g.Memory.GameMode == 1, program);
                else
                    p.Refused(words[code]);
            }
        }
        finally
        {
            p.Page([]);
        }
    }

    /// <summary>The Items page's Ready (entry 0): PoD <c>tpov_00aa:1845</c> after a stat pass (the equipment slots),
    /// its refusal line, the stat pass again.</summary>
    private static void ReadyEntry(PodGame g, EclCharacter who, byte[] item, PodProgram? program)
    {
        if (g.Recalc is not { } recalc)
        {
            g.Player.Refused("READY");
            return;
        }
        recalc.Stat(who, g.PartyModifier);
        var result = PodReady.Ready(who, item, recalc.Equipment(who.Record), (t, b) => recalc.D(PodRecalc.ItemTable + t * 16 + b),
            g.Memory.GameMode, (readied, it) => PodReady.Handler(who, readied, it, recalc.D, new HandlerCalls(g, recalc, who)));
        if (result.Message != PodReady.Message.None)
        {
            string line = result.Message switch
            {
                PodReady.Message.Cursed => Say(program, CsCursed, "It's Cursed!"),
                PodReady.Message.WrongClass => Say(program, CsWrongClass, "Wrong Class"),
                PodReady.Message.AlreadyUsing => Say(program, CsAlreadyUsing, "already using ")
                    + (result.InTheWay is { } w ? ItemName(w) : ""),
                _ => Say(program, CsHandsFull, "Your hands are full!"),
            };
            g.Player.Print(line, true);
            g.Player.WaitKey();
        }
        recalc.Stat(who, g.PartyModifier);
    }

    private static string Say(PodProgram? program, int at, string fallback) =>
        program is not null && Cs(program, Unit00aa, at) is { Length: > 0 } s ? s : fallback;

    private sealed class HandlerCalls(PodGame g, PodRecalc recalc, EclCharacter who) : IPodItemHandlerCalls
    {
        public void ItemEffect(byte[] record, byte[] item, bool removed)
        {
            g.Effects.ItemFlag = 1; // DS:AE80
            g.Effects.PodRun(item[0x3D], who, item, removed); // PoD tpov_00e2:00bd
        }
        public void Strength(EclCharacter c) => recalc.Abilities(c, 0); // PoD tpov_00e2:186e(0)
        public void RemoveEffect(EclCharacter c, byte id) => recalc.RemoveEffect(c, id);
    }

    /// <summary>The Items page's Use (entry 1): a readied item (else the line), then PoD <c>tpov_00aa:1e0a</c>.</summary>
    private static void UseEntry(PodGame g, EclCharacter who, byte[] item, PodProgram? program)
    {
        if (g.Recalc is not { } recalc)
        {
            g.Player.Refused("USE");
            return;
        }
        if (item[0x34] == 0)
        {
            g.Player.Print(Text(g, "CombatMsg.MustBeReadied", "must be readied"), true); // the box's text not read [?]
            g.Player.WaitKey();
            return;
        }
        PodUse.Use(who, item, false, g.Memory.GameMode, recalc.D, new UseCalls(g, program), out _);
        recalc.Stat(who, g.PartyModifier);
    }

    private sealed class UseCalls(PodGame g, PodProgram? program) : IPodUseCalls
    {
        public bool IsScroll(byte[] item) => PodScroll.IsScroll(item);

        /// <summary>PoD <c>tpov_00aa:30f3</c>(2, 1): the scroll's spells as a list (names from the program), 0 for none.</summary>
        public byte PickScrollSpell(byte[] item)
        {
            var spells = Enumerable.Range(0x3C, 3).Select(k => item[k] & 0x7F).Where(s => s != 0).ToList();
            if (spells.Count == 0)
                return 0;
            var names = program?.SpellNames();
            var rows = spells.Select(s => names is not null && s - 1 < names.Count ? names[s - 1] : $"SPELL {s}").ToList();
            rows.Add(Text(g, "Pick.Exit", "Exit").Trim());
            int i = g.Player.Menu(Text(g, "CombatMsg.CastWhichSpell", "Cast"), rows, true);
            return i < spells.Count ? (byte)spells[i] : (byte)0;
        }

        public void FightRedraw() { }

        public void ItemMessage(EclCharacter user, byte[] item, bool inFight)
        {
            g.Player.Print(user.Name + Say(program, CsUses, " uses ") + ItemName(item), true);
            g.Player.WaitKey();
        }

        public bool Cast(byte spell, byte ai)
        {
            g.Player.Refused("CAST"); // PoD tpov_00bb:121c outside a fight: not ported [?]
            return false;
        }

        public byte D100() => (byte)(g.Rng.Next(100) + 1);

        public void Oops(EclCharacter user)
        {
            g.Player.Print(user.Name + Say(program, CsOops, " oops"), true);
            g.Player.WaitKey();
        }

        public bool FightAfterCast(EclCharacter user) => true;
        public void SpendScroll(EclCharacter user, byte[] item, byte spell) => PodScroll.Spend(user, item, spell);
        public void RemoveItem(EclCharacter user, byte[] item) => user.Items.Remove(item);
    }
}

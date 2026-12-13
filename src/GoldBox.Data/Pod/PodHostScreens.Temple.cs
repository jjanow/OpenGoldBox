using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Data.Pod;

/// <summary>
/// Lane H2's town screens on the host (s176 lane W2, docs/re/pod-explore.md section 6a, pod-town.md sections 7–10): the
/// temple (<see cref="PodTemple"/>), the treasure screen (<see cref="PodTreasureMaker.TakeItem"/>, <see cref="PodMoney.Take"/>),
/// the Items page entries (<see cref="PodItems"/>: Halve, Join, Sell, Id) and the shop's Take, Pool, Share and Appraise
/// (<see cref="PodMoney"/>, <see cref="PodItems.Appraise"/>). The screens' drawing is the Client's; the menus are the
/// player's.
/// </summary>
public static partial class PodHostScreens
{
    /// <summary>The temple's words (PoD <c>tpov_004c:0b3c</c>, DS:316D): Heal 0, View 1, Repair 2, Exit 3.</summary>
    public static readonly string[] TempleWords = ["HEAL", "VIEW", "REPAIR", "EXIT"];

    /// <summary>The Items page's entries (PoD <c>tpov_00aa:1067</c>): the ones wired here are Halve, Join, Sell (in a shop), Id
    /// (in a shop), Ready, Use, Trade; Drop is not ported [?].</summary>
    public static readonly string[] ItemsWords = ["READY", "USE", "TRADE", "DROP", "HALVE", "JOIN", "SELL", "ID", "EXIT"];

    /// <summary>The town hooks of this file (a hook already set stays): the temple and the treasure screen.</summary>
    public static void AttachTemple(PodHooks hooks, PodProgram? program)
    {
        hooks.Temple ??= g => Temple(g, program);
        hooks.Treasure ??= Treasure;
    }

    private static string[] Words(PodGame g, string key, string[] fallback)
    {
        var w = Text(g, key, "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return w.Length == fallback.Length ? w : fallback;
    }

    private static bool YesNo(PodGame g, string question)
    {
        g.Player.Print(question, true);
        var words = Text(g, "CombatMsg.YesNo", "Yes No").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return g.Player.Menu(null, words, false) == 0;
    }

    private static int Dice(PodGame g, int sides, int count)
    {
        int t = 0;
        for (int i = 0; i < count; i++)
            t += g.Rng.Next((ushort)sides) + 1;
        return (byte)t;
    }

    // ---- Temple ----------------------------------------------------------------------------------------------------

    /// <summary>
    /// The temple PoD <c>tpov_004c:0b3c</c> (COMBAT with $0014 = 1): DS:880C := 1, the pool cleared, the menu Heal View
    /// Repair Exit on the current member; Heal's list (<c>:062e</c>, eleven spell names, DS:08CC..) runs
    /// <see cref="PodTemple.Run"/>, Repair <see cref="PodTemple.Repair"/>. Free. The calls out: the heal
    /// <see cref="PodTemple.HealRoutine"/>, Restoration <see cref="PodRestoration.Restore(EclCharacter, PodTraining, PodRecalc)"/>;
    /// the recalculation <c>tpov_00e2:186e</c> (<see cref="PodRecalc.Abilities(EclCharacter, byte)"/>), Raise Dead /
    /// Resurrection and Remove Curse <c>tpov_00bb:3336</c> through <see cref="TempleRoutine"/>.
    /// </summary>
    public static void Temple(PodGame g, PodProgram? program = null)
    {
        var p = g.Player;
        var m = g.Memory;
        byte mode = m.GameMode;
        m.GameMode = 1;
        Array.Clear(g.Vm.PodTreasureMoney);
        var training = program is not null ? new PodTraining(program.Program.Ds) : null;
        var temple = new PodTemple
        {
            Dice = (sides, count) => Dice(g, sides, count),
            HealHp = (c, n) => PodTemple.HealRoutine(c, 0, n, m.GameMode),
            CastSpell = (c, spell) =>
            {
                if (spell == 0x66 && training is not null && g.Recalc is { } r)
                    PodRestoration.Restore(c, training, r);
                else if (spell != 0x66)
                    TempleRoutine(g, c, spell); // 0x4B Raise Dead, 0x69 Resurrection (PodHostScreens.TempleSpells.cs)
            },
            RemoveCurseRoutine = c => TempleRoutine(g, c, RemoveCurseSpell),
            Recalc = (c, k) => g.Recalc?.Abilities(c, (byte)k),
            RemoveEffect = (c, id, locked) => TempleRemoveEffect(g, c, id, locked),
            Ask = (c, t) => YesNo(g, c.Name + " " + TempleText(t)),
            Say = (c, t) =>
            {
                p.Print(c.Name + " " + TempleText(t), true);
                p.WaitKey();
            },
        };
        var words = Words(g, "PodTemple.Menu", TempleWords);
        var spellNames = program?.SpellNames();
        while (true)
        {
            int code = Pick(p, words, [0, 1, 2, 3]);
            if (code == 3)
                break;
            if (m.Party?.Current is not { } who)
                continue;
            switch (code)
            {
                case 0:
                {
                    var rows = PodTemple.RowSpells.Select(s => spellNames is not null && s - 1 < spellNames.Count ? spellNames[s - 1] : $"SPELL {s}").ToList();
                    rows.Add(Text(g, "Pick.Exit", "Exit").Trim());
                    p.Print($"{who.Name} {who[CreatureField.Hp]}/{who[CreatureField.HpMax]}", true);
                    int row = p.Menu(null, rows, true);
                    if (row < PodTemple.RowSpells.Length)
                        temple.Run((PodTemple.Cure)row, who);
                    break;
                }
                case 1:
                    if (g.Hooks.View is { } v)
                        v(g);
                    else
                        p.Refused("VIEW");
                    break;
                case 2:
                    temple.Repair(m.Party.Members);
                    break;
            }
        }
        m.GameMode = mode;
        p.ClearText();
    }

    /// <summary>The temple's lines: their DS strings are not in the catalogue yet [?], so the text's name stands in.</summary>
    private static string TempleText(PodTemple.Text t) => t.ToString().ToUpperInvariant();

    // ---- Treasure --------------------------------------------------------------------------------------------------

    /// <summary>
    /// The treasure screen (COMBAT after TREASURE; PoD <c>tpov_004f:0f77</c>'s Take): the words Money Items Exit
    /// (<c>Menu.LootTake</c>); Items lists the treasure and takes the picked one (<see cref="PodTreasureMaker.TakeItem"/>:
    /// the copy step, refused = it stays) until the list is empty or Exit; Money takes platinum (<see cref="PodMoney.Take"/>,
    /// the amount asked; the money screen <c>tpov_00b5:0b93</c> itself not ported: platinum only [?]).
    /// </summary>
    public static void Treasure(PodGame g)
    {
        var p = g.Player;
        var vm = g.Vm;
        var words = Text(g, "Menu.LootTake", "Money Items Exit").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length != 3)
            words = ["MONEY", "ITEMS", "EXIT"];
        while (vm.PodTreasureItems.Count > 0 || vm.PodTreasureMoney.Any(x => x != 0))
        {
            int code = p.Menu(null, words, false);
            if (code == 2 || g.Memory.Party?.Current is not { } who)
                break;
            if (code == 0)
            {
                p.Print(Text(g, "Msg.TakePrompt", "Take: "), true);
                uint n = (uint)Math.Max(0, p.InputNumber());
                if (!PodMoney.Take(who, vm.PodTreasureMoney, 0, Math.Min(n, vm.PodTreasureMoney[0]), PodShop.Allowance(who)))
                    p.Refused(Text(g, "Msg.Overloaded", "OVERLOADED"));
                continue;
            }
            while (vm.PodTreasureItems.Count > 0)
            {
                var rows = vm.PodTreasureItems.Select(ItemName).ToList();
                rows.Add(Text(g, "Pick.Exit", "Exit").Trim());
                int i = p.Menu(Text(g, "Msg.TakePrompt", "Take: "), rows, true);
                if (i >= vm.PodTreasureItems.Count)
                    break;
                var item = vm.PodTreasureItems[i];
                if (!PodTreasureMaker.TakeItem(who, vm.PodTreasureItems, item))
                    break;
            }
        }
        p.ClearText();
    }

    // ---- Items page ------------------------------------------------------------------------------------------------

    /// <summary>
    /// The Items page (PoD <c>tpov_00aa:1067</c>) of <paramref name="who"/>: the items listed, then the entry on the picked
    /// one: Halve (<see cref="PodItems.Halve"/>), Join (<see cref="PodItems.Join"/>), and in a shop Sell
    /// (<see cref="PodItems.Sell"/>, the question default Yes) and Id (<see cref="PodItems.Identify"/>, 20 platinum);
    /// Ready and Use (lane H3's, <c>PodHostScreens.Items.cs</c>); Trade (<see cref="PodViewScreens.TradeItem"/>); Drop
    /// refused (not ported). The page's recount follows each change (<see cref="PodShop.Recount"/>).
    /// </summary>
    public static void ItemsPage(PodGame g, EclCharacter who, bool inShop, PodProgram? program = null)
    {
        var p = g.Player;
        var pool = g.Vm.PodTreasureMoney;
        while (who.Items.Count > 0)
        {
            var rows = who.Items.Select(ItemName).ToList();
            rows.Add(Text(g, "Pick.Exit", "Exit").Trim());
            int i = p.Menu(Text(g, "CombatMsg.ItemsTitle", "Items"), rows, true);
            if (i >= who.Items.Count)
                return;
            var item = who.Items[i];
            int[] offered = inShop ? [0, 1, 2, 3, 4, 5, 6, 7, 8] : [0, 1, 2, 3, 4, 5, 8];
            int code = Pick(p, ItemsWords, offered);
            switch (code)
            {
                case 4:
                    if (!PodItems.Halve(who, item))
                        p.Refused(Text(g, "CombatMsg.CannotHalve", "CANNOT HALVE"));
                    break;
                case 5:
                    PodItems.Join(who, item);
                    break;
                case 6:
                {
                    ushort price = PodItems.SellPrice(item);
                    if (!YesNo(g, Text(g, "Msg.IllGiveYou", "I'll give you ") + price + " " + Text(g, "PartyMsg.Coin0", "Platinum")))
                        break;
                    if (PodItems.Sell(who, pool, item, PodShop.Allowance(who)))
                    {
                        p.Print(Text(g, "Msg.MoneyToPool", "OVERLOADED"), true);
                        p.WaitKey();
                    }
                    break;
                }
                case 7:
                    if (!YesNo(g, Text(g, "Msg.IdentifyDeal", "Is It a Deal? ")))
                        break;
                    if (PodItems.Identify(who, pool, item) == PodItems.IdResult.NotEnoughMoney)
                        p.Refused(Text(g, "Msg.IdentifyNoMoney", "Not Enough Money"));
                    break;
                case 8:
                    return;
                case 0:
                    ReadyEntry(g, who, item, program); // PodHostScreens.Items.cs (lane W3)
                    break;
                case 1:
                    UseEntry(g, who, item, program);
                    break;
                case 2:
                    TradeEntry(g, who, item, program); // PodHostScreens.Items.cs
                    break;
                default:
                    p.Refused(ItemsWords[code]);
                    break;
            }
            PodShop.Recount(who);
        }
    }

    // ---- The shop's money entries ----------------------------------------------------------------------------------

    /// <summary>
    /// The shop's entries 1–5 (PoD <c>tpov_0052:071e</c>'s menu): View = the Items page in the shop (<see cref="ItemsPage"/>),
    /// Take = platinum from the pool (<see cref="PodMoney.Take"/>), Pool (<see cref="PodMoney.Pool"/>), Share
    /// (<see cref="PodMoney.Share"/>), Appraise (<see cref="PodItems.Appraise"/>: Gems / Jewelry, Keep or Sell).
    /// </summary>
    public static void ShopEntry(PodGame g, int code)
    {
        var p = g.Player;
        var pool = g.Vm.PodTreasureMoney;
        if (g.Memory.Party is not { Current: { } who } party)
            return;
        switch (code)
        {
            case 1:
                ItemsPage(g, who, inShop: true);
                break;
            case 2:
                p.Print(Text(g, "Msg.TakePrompt", "Take: "), true);
                uint n = (uint)Math.Max(0, p.InputNumber());
                if (!PodMoney.Take(who, pool, 0, Math.Min(n, pool[0]), PodShop.Allowance(who)))
                    p.Refused(Text(g, "Msg.Overloaded", "OVERLOADED"));
                break;
            case 3:
                PodMoney.Pool(party.Members, pool);
                break;
            case 4:
                PodMoney.Share(party.Members, pool, PodShop.Allowance);
                break;
            case 5:
            {
                var kinds = new[] { Text(g, "Msg.CoinGems", "Gems").Trim(), Text(g, "Msg.CoinJewelry", "Jewelry").Trim(), Text(g, "Pick.Exit", "Exit").Trim() };
                while (true)
                {
                    int k = p.Menu(Text(g, "Msg.AppraisePrompt", "Appraise : "), kinds, false);
                    if (k == 2)
                        break;
                    var value = PodItems.Appraise(who, pool, k == 1, () => g.Rng.Next(100) + 1, r => g.Rng.Next(r),
                        (v, canKeep) =>
                        {
                            p.Print(Text(g, "Msg.LooksLike", "It looks like ") + v, true);
                            var sk = Text(g, "Menu.SellKeep", "Sell Keep").Split(' ', StringSplitOptions.RemoveEmptyEntries);
                            return p.Menu(null, sk, false) == 1;
                        }, PodShop.Allowance(who), out bool toPool);
                    if (value is null)
                        break;
                    if (toPool)
                    {
                        p.Print(Text(g, "Msg.MoneyToPool", "OVERLOADED"), true);
                        p.WaitKey();
                    }
                }
                break;
            }
        }
    }
}

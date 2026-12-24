using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;
using GoldBox.Data.Dqk;
using GoldBox.Data.Module.Pod;

namespace GoldBox.Data.Pod;

/// <summary>
/// The Dark Queen of Krynn's side of the town, camp and item screens: she runs Pools' screens on her own rules
/// (<see cref="DqkCamp"/>, <see cref="DqkItems"/>, <see cref="DqkBundles"/>; docs/re/dqk-party.md). Every call here is made for a Dark Queen
/// game only.
/// </summary>
public static partial class PodHostScreens
{
    /// <summary>Her hooks without a Pools program: the shops' stock, and the View and Items pages in and out of a fight.</summary>
    private static void AttachDqk(PodHooks hooks)
    {
        hooks.ShopStock ??= (g, set) => g.IsDqk ? DqkItems.Stock(set) : [];
        hooks.View ??= g =>
        {
            if (g.IsDqk)
                View(g, null);
            else
                g.Player.Refused("VIEW");
        };
        hooks.Cast ??= g =>
        {
            if (g.IsDqk)
                Cast(g);
            else
                g.Player.Refused("CAST");
        };
        hooks.FightView ??= (g, c) => g.IsDqk && FightView(g, null, c);
        hooks.FightUse ??= (g, c) => g.IsDqk && FightItems(g, null, c);
    }

    /// <summary>The item table's slot byte of a type: 12 is a cleric's scroll.</summary>
    private static int DqkItemClass(PodGame g, int type) => g.Recalc?.D(PodRecalc.ItemTable + type * 16) ?? 0;

    private static List<CampSpellRow> DqkScrolls(PodGame g, int mode, EclCharacter c, byte[]? one = null) =>
        DqkCamp.Scrolls(mode, c, one, id => SpellClass(g, id), g.SpellLevel, type => DqkItemClass(g, type), (who, id) => who.HasEffect(id),
            g.Memory.GameMode == 5);

    /// <summary>What a camp routine asks of an item: her bundles are readable too.</summary>
    private static Func<byte[], bool> ReadableFor(PodGame g) => g.IsDqk ? DqkBundles.Readable : PodScrolls.Readable;

    /// <summary>Id on a bundle is refused (0x4C6A2): its scrolls have to be taken apart first.</summary>
    private static bool DqkRefusesId(PodGame g, byte[] item)
    {
        if (!g.IsDqk || !DqkBundles.IsBundle(item))
            return false;
        MessageRow(g, Text(g, "Msg.DqkBundleFirst", "Halve the bundle first"));
        return true;
    }

    /// <summary>0x4BAD9: a shop sells no more bundles of scrolls.</summary>
    private static bool DqkRefusesBuy(PodGame g, byte[] item) => g.IsDqk && DqkBundles.IsBundle(item);

    /// <summary>0x5E0A6: the vault holds 50 items, a bundle's scrolls counted; else her message.</summary>
    private static bool DqkVaultTakes(PodGame g, EclCharacter who, byte[] item)
    {
        if (!g.IsDqk || DqkItems.FitsVault(g.Vm.PodTreasureItems, who, item))
            return true;
        MessageRow(g, DqkBundles.IsBundle(item) ? Text(g, "CombatMsg.DqkVaultBundle", "The vault has no room for the bundle")
            : Text(g, "CombatMsg.DqkVaultFull", "The vault is full"));
        return false;
    }

    /// <summary>0x4BAE5 from the treasure pile or the vault: a bundle comes with its scrolls, and counted items join their like.</summary>
    private static bool DqkTake(PodGame g, EclCharacter who, byte[] item)
    {
        if (!PodShop.Copy(who, item, PodShop.Recount, (c, it) => PodItems.Join(c, it)))
            return false;
        who.Items.AddRange(DqkItems.Copies(g.Vm.PodTreasureItems, item).Skip(1));
        PodShop.Recount(who);
        return true;
    }

    /// <summary>0x5E2A7 case 0 on a readied item with effect 0x8C: spell 140, the reader himself turns to stone (0x59A29).</summary>
    private static void DqkTurnsToStone(PodGame g, EclCharacter who)
    {
        if (g.Memory.GameMode == 5 && LastFight is { } f)
        {
            f.PodItemCast(who, DqkItems.StatueSpell, false, item: true);
            return;
        }
        PodRecordView r = who.PoolsRecord;
        if (r[0x1ED] is 6 or 7 or 8)
            return;
        r[0x1ED] = 7;
        r[0x1EE] = 0;
        who.Hp = 0;
    }

    /// <summary>The vault's file (0x4C1F0): VAULTx.DAT's money and 50 places; Pools' for a Pools game.</summary>
    private static (uint[] Money, List<byte[]> Items, byte[]? Tail) ReadVault(PodGame g, byte[] bytes)
    {
        if (g.IsDqk)
        {
            var v = DqkVault.Read(bytes);
            return ([v.Steel, v.Gems, v.Jewelry], [.. v.Items], v.Filler);
        }
        var (money, items, tail) = PodVault.Read(bytes);
        return ([.. money.Take(3).Select(x => (uint)x)], [.. items], tail);
    }

    private static byte[] WriteVault(PodGame g, uint[] money, List<byte[]> items, byte[]? tail) => g.IsDqk
        ? new DqkVault(money[0], money[1], money[2], items, tail).Write()
        : PodVault.Write(money, items, tail);

    private static string DqkRefusal(PodGame g, PodReady.Message m) => m switch
    {
        PodReady.Message.KenderOnly => Text(g, "CombatMsg.CokKenderOnly", "Kender Only"),
        PodReady.Message.ThiefLevel => Text(g, "CombatMsg.DkkThiefLevel", "Thief Level Too Low"),
        _ => Text(g, "CombatMsg.CokWrongOrder", "Wrong Magical Order"),
    };
}

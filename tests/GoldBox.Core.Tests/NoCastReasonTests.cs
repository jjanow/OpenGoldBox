using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>The fight's Cast says why memorised spells are missing (<see cref="FightSpells.NoCastWhy"/>): a human mage in body
/// armour, a mind too weak. Each game's own castable test decides.</summary>
public class NoCastReasonTests
{
    public static TheoryData<string> Games => ["cotab", "sotsb", "cok", "dkk", "pod"];

    private static (CreatureLayout Layout, FightSpells Spells, byte Human) Of(string game, BaseItemTable? items = null)
    {
        byte mage = game is "cotab" or "pod" ? (byte)2 : (byte)3;
        var entry = new byte[SpellTable.EntrySize];
        entry[0] = mage;
        var table = new SpellTable(Enumerable.Range(1, 30).ToDictionary(i => i, _ => SpellInfo.From(entry)));
        var fx = new EffectHandlers(_ => 0) { Cotab = true, Sotsb = game is "sotsb" or "pod" };
        var spells = new FightSpells(table, fx, _ => 0)
        {
            Cotab = true, Pod = game == "pod", Cok = game is "cok" or "dkk", Dkk = game == "dkk", ArmourItems = items,
        };
        var layout = game switch
        {
            "cotab" => CreatureLayout.Cotab, "sotsb" => CreatureLayout.Sotsb, "cok" => CreatureLayout.Cok,
            "dkk" => CreatureLayout.Dkk, _ => CreatureLayout.Pod,
        };
        return (layout, spells, game switch { "cotab" => 7, "pod" => 5, _ => 6 });
    }

    [Theory]
    [MemberData(nameof(Games))]
    public void A_human_mage_in_armour_is_told_so(string game)
    {
        var (layout, spells, human) = Of(game);
        var c = new EclCharacter(new byte[layout.RecordSize], layout.RecordSize, layout);
        c[CreatureField.Race] = human;
        c[CreatureField.Abilities + 1] = c[CreatureField.Abilities + 2] = 16;
        c[CreatureField.Levels + 5] = 7;
        c[CreatureField.SpellsMemorised + 1] = 20;
        c[CreatureField.SpellsMemorised + 2] = 21;
        Assert.Equal(NoCastReason.None, spells.NoCastWhy(c, out int listed));
        Assert.Equal(2, listed);

        c[CreatureField.ReadiedPointers + 8] = 1; // body armour readied
        Assert.Equal(NoCastReason.Armour, spells.NoCastWhy(c, out listed));
        Assert.Equal(0, listed);

        c[CreatureField.ReadiedPointers + 8] = 0;
        c[CreatureField.Abilities + 1] = 3;
        Assert.Equal(NoCastReason.Mind, spells.NoCastWhy(c, out listed));
        Assert.Equal(0, listed);
    }

    /// <summary>A real fight's records have no equipment pointers of ours (a loaded save has the old program's): the readied
    /// item counts, and the record is left as it was.</summary>
    [Theory]
    [MemberData(nameof(Games))]
    public void In_a_real_fight_the_readied_item_counts(string game)
    {
        var items = new BaseItemTable(new byte[BaseItemTable.EntrySize * BaseItemTable.Count]);
        items.Set(5, BaseItemTable.Slot, 2);
        var (layout, spells, human) = Of(game, items);
        var c = new EclCharacter(new byte[layout.RecordSize], layout.RecordSize, layout);
        c[CreatureField.Race] = human;
        c[CreatureField.Abilities + 1] = c[CreatureField.Abilities + 2] = 16;
        c[CreatureField.Levels + 5] = 7;
        c[CreatureField.SpellsMemorised + 1] = 20;
        var plate = new byte[67];
        plate[0x2E] = 5;
        c.Items.Add(plate);
        c[CreatureField.ReadiedPointers + 8] = 9; // the old program's pointer, still there after the armour came off
        Assert.Equal(NoCastReason.None, spells.NoCastWhy(c, out int listed));
        Assert.Equal(1, listed);
        Assert.Equal(9, c[CreatureField.ReadiedPointers + 8]);

        plate[CombatRules.ItemEquipped] = 1;
        c[CreatureField.ReadiedPointers + 8] = 0;
        Assert.Equal(NoCastReason.Armour, spells.NoCastWhy(c, out listed));
        Assert.Equal(0, listed);
        Assert.Single(spells.CotabCastList(c, false)); // in camp he casts
        Assert.Equal(0, c[CreatureField.ReadiedPointers + 8]);
    }
}

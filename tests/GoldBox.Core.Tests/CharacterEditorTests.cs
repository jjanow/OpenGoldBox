using GoldBox.Characters;

namespace GoldBox.Core.Tests;

/// <summary>The character editor (<see cref="CharacterEditor"/>, <c>goldbox-chars edit</c>; docs/character-format.md §10).</summary>
public class CharacterEditorTests
{
    private static readonly PorCharacterCodec Por = new();

    private static CharacterDocument Hero()
    {
        var r = PorCharacterCodec.Template();
        r[0] = 4;
        "ALDO"u8.CopyTo(r.AsSpan(1));
        r[0x2F] = 2;
        r[0x98] = 3;
        r[0x2E] = 7;
        r[0x10] = 16;
        r[0x32] = r[0x11B] = 20;
        r[0xC7] = 2;
        var item = new byte[63];
        item[0x2E] = 9;
        item[0x39] = 5;
        item[0x35] = 4;
        var effect = new byte[9];
        effect[0] = 12;
        return Por.Decode(new NativeCharacter(r, [item, (byte[])item.Clone()], [effect]));
    }

    [Fact]
    public void Edits_change_only_their_fields_within_the_records_ranges_and_mark_the_character()
    {
        var c = Hero();
        var (e, changes) = CharacterEditor.Apply(c, ["str=18", "strExc=100", "level.fighter=7", "hp=25", "hpMax=25", "xp=60000",
            "spell+=3", "item.1.plus=2", "item.2.identified=yes", "item-=1", "effect.1.minutes=30", "money.gold=500"]);
        Assert.True(e.Edited);
        Assert.False(c.Edited);
        Assert.Equal(18, e.Abilities.Str);
        Assert.Equal(100, e.Abilities.StrExc);
        Assert.Equal(7, e.Classes.Single(x => x.Class == "fighter").Level);
        Assert.Contains(3, e.Spells!.Known);
        Assert.Single(e.Items);
        Assert.Equal(0, e.Items[0].HiddenMask);                     // the second item, now first, identified
        Assert.Equal(0, e.Items[0].Plus);                           // item 1 (plus 2) was then removed
        Assert.Equal(30, e.Effects[0].Minutes);
        Assert.Equal(500, e.Money["gold"]);
        Assert.Equal(12, changes.Count);

        // The record written back: only the edited bytes change.
        var before = Por.Encode(c);
        var after = Por.Encode(e);
        Assert.Equal(18, after.Record[0x10]);
        Assert.Equal(7, after.Record[0x98]);
        Assert.Equal(before.Record[0x11], after.Record[0x11]);
        Assert.Single(after.Items);

        Assert.Throws<ArgumentException>(() => CharacterEditor.Apply(c, ["str=26"]));
        Assert.Throws<ArgumentException>(() => CharacterEditor.Apply(c, ["level.cleric=2"]));   // no such class
        Assert.Throws<ArgumentException>(() => CharacterEditor.Apply(c, ["hp=-1"]));
        // Wide HP (docs/re/wide-hp.md): no cap in the engine's document; the export writes 255 and reports it.
        var (wide, _) = CharacterEditor.Apply(c, ["hpMax=300", "hp=300"]);
        Assert.Equal((300, 300), (wide.HitPoints.Max, wide.HitPoints.Current));
        Assert.Equal(255, Por.Encode(wide).Record[0x11B]);
        Assert.Equal([$"{wide.Name}: HP 300 written as 255", $"{wide.Name}: max HP 300 written as 255"],
            CharacterExport.HpCuts(wide));
        Assert.Throws<ArgumentException>(() => CharacterEditor.Apply(c, ["item-=3"]));
        Assert.Throws<ArgumentException>(() => CharacterEditor.Apply(c, ["nonsense=1"]));
        var (same, none) = CharacterEditor.Apply(c, ["str=16"]);
        Assert.Empty(none);
        Assert.False(same.Edited);

        // The rules check warns about an edited character (RulesCheck "edited").
        Assert.True(e.Edited);
    }

    [Fact]
    public void The_tool_previews_then_stores_an_edit_with_its_history()
    {
        var dir = CharacterManagerTests.TempDir();
        var lib = new CharacterLibrary(dir);
        var c = lib.Put(Hero(), "import");
        var o = new StringWriter();
        Assert.Equal(0, new CharacterCli(o, o).Run(["--library", dir, "edit", "ALDO", "str=17", "spells=all"]));
        Assert.Contains("preview only", o.ToString());
        Assert.False(lib.Get(c.Id)!.Edited);
        o = new StringWriter();
        Assert.Equal(0, new CharacterCli(o, o).Run(["--library", dir, "edit", "ALDO", "str=17", "spells=all", "--apply"]));
        var stored = lib.Get(c.Id)!;
        Assert.True(stored.Edited);
        Assert.Equal(17, stored.Abilities.Str);
        Assert.Equal(PorCharacterCodec.SpellCount, stored.Spells!.Known.Count);
        Assert.Equal("edit", stored.History[^1].Event);
        Assert.Contains("str: 16 -> 17", stored.History[^1].Note);
        o = new StringWriter();
        Assert.Equal(1, new CharacterCli(o, o).Run(["--library", dir, "edit", "ALDO", "con=99", "--apply"]));
        Assert.Contains("1..25", o.ToString());
    }

    [Fact]
    public void A_curse_edit_sets_both_ability_sets_and_only_those_bytes()
    {
        var codec = new CotabCharacterCodec();
        var r = CotabCharacterCodec.Template();
        r[0] = 4;
        "CARA"u8.CopyTo(r.AsSpan(1));
        r[0x10] = r[0x11] = 14;
        var c = codec.Decode(new NativeCharacter(r, [], []));
        var (e, _) = CharacterEditor.Apply(c, ["str=17"]);
        Assert.Equal(17, e.Abilities.Str);
        Assert.Equal(17, e.Abilities.Original!.Str);
        var before = codec.Encode(c).Record;
        var after = codec.Encode(e).Record;
        var changed = Enumerable.Range(0, before.Length).Where(i => before[i] != after[i]).ToList();
        Assert.Equal([0x10, 0x11], changed);
        Assert.Equal(17, after[0x10]);
        Assert.Equal(17, after[0x11]);
        Assert.Throws<ArgumentException>(() => CharacterEditor.Apply(c, ["spell+=101"]));
        Assert.Equal(100, CharacterEditor.LimitsOf(e).SpellCount);
    }

    /// <summary>"Not identified" on an item with no mask of its own gives the mask PoR's item generator gives that
    /// type: 6, or 4 for the armours 50-58 (item-format.md "Per-type generator"); an item's own mask is kept.</summary>
    [Fact]
    public void Not_identified_takes_the_generators_mask_for_the_type()
    {
        var c = Hero();   // two type-9 items with mask 4
        var (e, _) = CharacterEditor.Apply(c, ["item.1.identified=yes"]);
        Assert.Equal(0, e.Items[0].HiddenMask);
        (e, _) = CharacterEditor.Apply(e, ["item.1.identified=no", "item.2.identified=no"]);
        Assert.Equal(6, e.Items[0].HiddenMask);   // type 9: words 0x2F and 0x30 hidden
        Assert.Equal(4, e.Items[1].HiddenMask);   // its own mask kept
        var armour = c with { Items = [c.Items[0] with { Type = 58, HiddenMask = 0 }] };
        (e, _) = CharacterEditor.Apply(armour, ["item.1.identified=no"]);
        Assert.Equal(4, e.Items[0].HiddenMask);   // plate mail: only the plus word hidden
        // the port of the generator (TreasureMaker, GAME.OVR 0x25C99) agrees for every type
        for (int t = 0; t < 128; t++)
            Assert.Equal(new GoldBox.Core.Game.TreasureMaker(null).Make((byte)t, _ => 0)[0x35], ItemIdentification.UnidentifiedMask(t));
    }

    /// <summary>Silver Blades: a scroll bundle's count is kept to the scrolls that follow it, whatever is removed.</summary>
    [Fact]
    public void A_scroll_bundle_keeps_its_count_to_its_scrolls()
    {
        static CharacterItem Item(int type, int count, int value) =>
            new() { Table = SotsbCharacterCodec.TableId, Type = type, Count = count, Value = value };
        var c = new SotsbCharacterCodec().Decode(new NativeCharacter(SotsbCharacterCodec.Template(), [], [])) with
        {
            Items = [Item(1, 0, 1), Item(0x49, 2, 2), Item(0x27, 0, 3), Item(0x27, 0, 4), Item(5, 0, 5)],
        };
        static string List(CharacterDocument d) => string.Join(' ', d.Items.Select(i => $"{i.Value}:{i.Count}"));
        CharacterDocument Remove(CharacterDocument d, int n) => CharacterEditor.Apply(d, [$"item-={n}"]).Character;
        Assert.Equal("2:2 3:0 4:0 5:0", List(Remove(c, 1)));
        Assert.Equal("1:0 5:0", List(Remove(c, 2)));
        Assert.Equal("1:0 2:1 4:0 5:0", List(Remove(c, 3)));
        Assert.Equal("1:0 2:1 3:0 5:0", List(Remove(c, 4)));
        Assert.Equal("1:0 5:0", List(Remove(Remove(c, 3), 3)));
        Assert.Equal("1:0 2:2 3:0 4:0", List(Remove(c, 5)));
        Assert.Throws<ArgumentException>(() => CharacterEditor.Apply(c, ["item.2.count=1"]));
    }

    /// <summary>Silver Blades and Pools characters learn every spell their own record holds, not PoR's 56.</summary>
    [Fact]
    public void Silver_Blades_and_Pools_have_their_own_spell_and_money_limits()
    {
        var sotsb = new SotsbCharacterCodec().Decode(new NativeCharacter(SotsbCharacterCodec.Template(), [], []));
        var pod = new PodCharacterCodec().Decode(new NativeCharacter(PodCharacterCodec.Template(), [], []));
        Assert.Equal(SotsbCharacterCodec.SpellCount, CharacterEditor.Apply(sotsb, ["spells=all"]).Character.Spells.Known.Count);
        Assert.Equal(PodCharacterCodec.SpellCount, CharacterEditor.Apply(pod, ["spells=all"]).Character.Spells.Known.Count);
        Assert.Throws<ArgumentException>(() => CharacterEditor.Apply(sotsb, [$"spell+={SotsbCharacterCodec.SpellCount + 1}"]));
        Assert.Equal(PodCharacterCodec.MoneyKinds, CharacterEditor.LimitsOf(pod).MoneyKinds);
    }
}

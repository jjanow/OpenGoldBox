using System.Reflection;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// The Dark Queen of Krynn's effect handlers with fixed rolls (<see cref="DqkEffects"/>). What is expected comes from the constants of
/// DQK.EXE v1.1, each test naming the routine (file offset) it was read from. This is a reading, not a run of the program: the
/// comparison with the program itself is tools/scripts/dqk_effects_oracle.py.
/// </summary>
public sealed class DqkEffectRuleTests
{
    private const int Side = 0x66, Status = 0x64, InPlay = 0x18B, Ac = 0x18E, TypeC7 = 0xC7, TypeC8 = 0xC8, Str = 0x79, Cha = 0x83, Level = 0x91;

    /// <summary>Answers both interfaces from <see cref="Table"/>: a missing answer is the default; every call is written down.</summary>
    public class Fake : DispatchProxy
    {
        public Table World = null!;

        protected override object? Invoke(MethodInfo? m, object?[]? args)
        {
            string name = m!.Name.Replace("get_", "");
            var a = args ?? [];
            World.Log.Add(name + "(" + string.Join(",", a.Select(World.Name)) + ")");
            return name switch
            {
                "Dice" or "Dice2" => World.Rolls.Count > 0 ? World.Rolls.Dequeue() : throw new InvalidOperationException($"no roll for {World.Log[^1]}"),
                "Random" => World.Rolls.Count > 0 ? World.Rolls.Dequeue() : (byte)0,
                "Save" => World.Saves.Count > 0 && World.Saves.Dequeue(),
                "FindEffect" => ((EclCharacter)a[0]!).Effects.FirstOrDefault(e => e[0] == (byte)a[1]!),
                "HasCombat" or "Pick" or "PlainFloor" or "Heal" => true,
                "StandUp" => true,
                "Near" => World.Near,
                "Targets" => World.Near.Skip(1).ToList(),
                "Everybody" => World.Near.OfType<EclCharacter>().ToList(),
                "SideCount" => World.Fighters,
                "Distance" => World.Range,
                "Index" => (byte)1,
                "Combatant" => World.Held,
                "SpellLevel" => (byte)5,
                "SpellClass" => (byte)2,
                "MoonPhase" => (int)World.Moon,
                "LevelXp" => (byte)a[1]! * 1000 + 10 - (byte)a[2]!,
                "SpellOffensive" => World.Offensive,
                _ => m.ReturnType == typeof(void) || !m.ReturnType.IsValueType ? null : Activator.CreateInstance(m.ReturnType),
            };
        }
    }

    public sealed class Table
    {
        public readonly List<string> Log = [];
        public readonly Queue<byte> Rolls = [];
        public readonly Queue<bool> Saves = [];
        public readonly EclCharacter Carrier = Creature("C", 1), Foe = Creature("F", 0), Friend = Creature("A", 1);
        public List<EclCharacter?> Near;
        public byte Fighters = 3;
        public EclCharacter? Held;
        public byte Range = 1, Offensive, Moon;
        public readonly PodEffects Cells;
        public readonly DqkEffects Unit;
        private readonly Dictionary<EclCharacter, PodCombat> _combat = [];

        public Table()
        {
            Near = [Carrier, Foe];
            var calls = DispatchProxy.Create<IPodEffectCalls, Fake>();
            var more = DispatchProxy.Create<IDqkEffectCalls, Fake>();
            ((Fake)(object)calls).World = ((Fake)(object)more).World = this;
            Cells = new PodEffects(calls)
            {
                Mode = 5, Current = Foe,
                CombatOf = c => _combat.TryGetValue(c, out var r) ? r : _combat[c] = new PodCombat(new byte[0x20]) { Target = c == Carrier ? Foe : Carrier },
            };
            Unit = new DqkEffects(Cells, more);
        }

        public string Name(object? o) => o switch
        {
            EclCharacter c => c == Carrier ? "C" : c == Foe ? "F" : "A",
            byte[] => "node",
            PodText t => t.Key,
            null => "nil",
            _ => Convert.ToInt32(o).ToString(),
        };

        public byte[] Run(byte id, byte param = 0, bool removed = false)
        {
            var node = new byte[9];
            (node[0], node[3], node[4]) = (id, param, 1);
            Assert.True(Unit.Run(id, Carrier, node, removed));
            return node;
        }

        public Table Roll(params byte[] rolls)
        {
            foreach (byte b in rolls)
                Rolls.Enqueue(b);
            return this;
        }

        public Table Save(params bool[] saves)
        {
            foreach (bool b in saves)
                Saves.Enqueue(b);
            return this;
        }

        public void Did(string call) => Assert.Contains(call, Log);
        public void DidNot(string start) => Assert.DoesNotContain(Log, l => l.StartsWith(start, StringComparison.Ordinal));
        public int At(string call) => Log.IndexOf(call);
    }

    private static EclCharacter Creature(string name, byte side)
    {
        var c = new EclCharacter(new byte[0x19E], 0x19E, CreatureLayout.Dqk) { Name = name };
        c.HpMax = 90;
        c.Hp = 40;
        c.Record[Side] = side;
        c.Record[InPlay] = 1;
        return c;
    }

    // ---- breaths -------------------------------------------------------------------------------------------------

    /// <summary>0x54A51 with its table 0x54AAD: id → element, cone width and length (0x54AC5 fire, 0x54B07 cold, 0x54B5D, 0x54B7F);
    /// three charges in round 0; category 3; half on a save (reduction 2); 83 rolls 24d10 + 12, the others give the maximum.</summary>
    [Theory]
    [InlineData(83, 0x21, 3, 9, 112)]
    [InlineData(84, 0x21, 3, 9, 90)]
    [InlineData(85, 0x22, 3, 7, 90)]
    [InlineData(96, 0x20, 1, 6, 90)]
    [InlineData(180, 0x60, 1, 8, 90)]
    public void Cone_breaths(byte id, byte element, int width, int length, int damage)
    {
        var t = new Table().Save(true);
        if (id == 83)
            t.Roll(100);
        var node = t.Run(id);
        t.Did($"Cone(C,{width},{length})");
        t.Did("Save(F,3,0)");
        t.Did($"Damage(F,{damage},2,1)");
        t.Did("EndActions(C)");
        if (id == 83)
            t.Did("Dice2(24,10)");
        Assert.Equal(element, t.Cells.ElementMask);
        Assert.Equal(2, node[3]);
        Assert.Equal(0, t.Cells.MultiTarget);
    }

    /// <summary>0x54A51: no breath without a charge after round 0, nor over one of its own side.</summary>
    [Fact]
    public void No_breath_without_a_charge_or_over_a_friend()
    {
        var t = new Table();
        t.Cells.CellAE8D = 1;
        t.Run(84, param: 0);
        t.DidNot("Damage(");
        t = new Table();
        t.Near = [t.Carrier, t.Foe, t.Friend];
        Assert.Equal(3, t.Run(84)[3]);
        t.DidNot("Damage(");
        t.DidNot("EndActions(");
    }

    /// <summary>0x54A51, Baldric's 202: one in two 4 x 5, else the cold cone 3 x 7 of 0x54B07; both paralyse for 10 (param 12), category 3.</summary>
    [Theory]
    [InlineData(1, 4, 5)]
    [InlineData(0, 3, 7)]
    public void Baldrics_breath_paralyses(byte random, int width, int length)
    {
        var t = new Table().Roll(random).Save(false);
        t.Run(202);
        t.Did($"Cone(C,{width},{length})");
        t.Did("Save(F,3,0)");
        t.Did("AddEffectText(F,52,10,12,0,1,0,dqk:877e)");
        t.DidNot("Damage(");
    }

    /// <summary>0x5466F: aim as spell 0x82, cone 0xFF x 3, element 0x20, the maximum, half on a save; its own side is hit too.</summary>
    [Theory]
    [InlineData(90)]
    [InlineData(204)]
    public void Cloud_breaths(byte id)
    {
        var t = new Table().Save(false, true);
        t.Near = [t.Carrier, t.Foe, t.Friend];
        Assert.Equal(2, t.Run(id)[3]);
        t.Did("Pick(130)");
        t.Did("Cone(C,255,3)");
        t.Did("Damage(F,90,2,0)");
        t.Did("Damage(A,90,2,1)");
        Assert.Equal(0x20, t.Cells.ElementMask);
    }

    /// <summary>0x52472 (198): 4d4, no halving, cone 1 x 13; a charge every sixth round only.</summary>
    [Fact]
    public void The_disintegrating_ray_shoots_once_in_six_rounds()
    {
        var t = new Table().Save(true).Roll(9);
        t.Cells.CellAE8D = 6;
        Assert.Equal(0, t.Run(198)[3]);
        t.Did("Cone(C,1,13)");
        t.Did("Dice2(4,4)");
        t.Did("Damage(F,9,0,1)");
        t = new Table();
        t.Cells.CellAE8D = 7;
        t.Run(198);
        t.DidNot("Cone(");
    }

    /// <summary>0x520EB (203): cone 2 x 6, category 1, status 7; a charge is spent and never comes back.</summary>
    [Fact]
    public void The_gorgons_breath_turns_to_stone()
    {
        var t = new Table().Save(false);
        Assert.Equal(3, t.Run(203, param: 4)[3]);
        t.Did("Cone(C,2,6)");
        t.Did("Save(F,1,0)");
        Assert.Contains(t.Log, l => l.StartsWith("CombatLine(F,7,", StringComparison.Ordinal));
    }

    // ---- gazes ---------------------------------------------------------------------------------------------------

    /// <summary>0x4E9E0 (58): category 1, status 7; 126 and 79 keep from it; a mirror (72) sends it back when the gazer has 59.</summary>
    [Fact]
    public void Stone_gaze()
    {
        var t = new Table().Save(false);
        t.Run(58);
        t.Did("Pick(130)");
        t.Did("Save(F,1,0)");
        t.Did("CombatLine(F,7,dqk:8380)");

        foreach (byte safe in new byte[] { 126, 79 })
        {
            t = new Table().Save(false);
            t.Foe.Effects.Add([safe, 0, 0, 0, 0, 0, 0, 0, 0]);
            t.Run(58);
            t.DidNot("CombatLine(");
        }

        t = new Table().Save(false);
        t.Foe.Effects.Add([72, 0, 0, 0, 0, 0, 0, 0, 0]);
        t.Carrier.Effects.Add([59, 0, 0, 0, 0, 0, 0, 0, 0]);
        t.Run(58);
        t.Did("CombatLine(C,7,dqk:8380)");
    }

    /// <summary>0x4EDFB (70): within one square, category 4, confusion for 1d10 + 2.</summary>
    [Fact]
    public void Blank_gaze()
    {
        var t = new Table().Save(false).Roll(6);
        t.Run(70);
        t.Did("Save(F,4,0)");
        t.Did("AddEffectText(F,35,8,1,1,1,0,dqk:8393)");
        t = new Table { Range = 2 };
        t.Run(70);
        t.DidNot("Save(");
    }

    /// <summary>0x4FAA2 (114): category 1, + 3 on the save, aim as spell 10.</summary>
    [Fact]
    public void Hold_gaze()
    {
        var t = new Table().Save(false).Roll(5, 5, 5);
        t.Run(114);
        t.Did("Pick(10)");
        t.Did("Save(F,1,3)");
        Assert.Contains(t.Log, l => l.StartsWith("AddEffectText(F,52,", StringComparison.Ordinal));
    }

    /// <summary>0x52A7C (209): cone 2 x 3, category 0, hold for 2d4 (param 255).</summary>
    [Fact]
    public void Blinding_gaze()
    {
        var t = new Table().Save(false).Roll(5);
        t.Run(209);
        t.Did("Cone(C,2,3)");
        t.Did("Save(F,0,0)");
        t.Did("Dice(2,4)");
        Assert.Contains(t.Log, l => l.StartsWith("AddEffectText(F,52,5,255,", StringComparison.Ordinal));
    }

    // ---- second forms --------------------------------------------------------------------------------------------

    /// <summary>0x5070D (152): only when it fell; 20 hit points; 160, 161, 162 without an end, 163 for 6 with its mark; spells 0xCE.. cleared.</summary>
    [Fact]
    public void The_aurak_goes_mad_when_it_falls()
    {
        var t = new Table();
        t.Run(152);
        t.DidNot("StandUp(");
        t.Carrier.Record[Status] = 6;
        t.Carrier.Record[InPlay] = 0;
        t.Carrier.Record[0xCE] = 9;
        t.Carrier.Record[0xCE + 0x88] = 9;
        t.Run(152);
        t.Did("StandUp(C,20,dqk:843d)");
        t.Did("AddEffect(C,160,0,255,0)");
        t.Did("AddEffect(C,161,0,255,0)");
        t.Did("AddEffect(C,162,0,255,0)");
        t.Did("AddEffect(C,163,6,255,1)");
        t.Did("RemoveEffect(C,152,node)");
        Assert.Equal((0, 1), (t.Carrier.Record[Status], t.Carrier.Record[InPlay]));
        Assert.Equal((0, 0), (t.Carrier.Record[0xCE], t.Carrier.Record[0xCE + 0x88]));
    }

    /// <summary>0x50CF0 (160) and 0x50F52 (163, at its end only).</summary>
    [Fact]
    public void The_last_form()
    {
        var t = new Table();
        t.Carrier.Record[Status] = 6;
        t.Run(160);
        t.Did("StandUp(C,20,dqk:846d)");
        t.Did("AddEffect(C,165,0,255,0)");
        t.Did("AddEffect(C,210,0,255,0)");
        t.Did("AddEffect(C,166,3,255,0)");
        t.Did("AddEffect(C,167,0,255,0)");
        foreach (int old in new[] { 160, 151, 161, 162, 163 })
            t.Did($"RemoveEffect(C,{old},nil)");

        t = new Table();
        t.Run(163);
        t.DidNot("AddEffect(");
        t.Run(163, removed: true);
        t.Did("AddEffect(C,166,3,255,1)");
        t.Did("AddEffect(C,213,0,255,0)");
    }

    /// <summary>0x5100F (166, at its end): 3d6 to both sides, 16d8 with 191; then category 4 or 53.</summary>
    [Theory]
    [InlineData(false, 3, 6)]
    [InlineData(true, 16, 8)]
    public void The_last_form_explodes(bool strong, int dice, int sides)
    {
        var t = new Table().Roll(11, 12).Save(false, true);
        t.Near = [t.Carrier, t.Foe, null, t.Friend];
        if (strong)
            t.Carrier.Effects.Add([191, 0, 0, 0, 0, 0, 0, 0, 0]);
        t.Run(166, removed: true);
        t.Did("CombatLine(C,8,dqk:848b)");
        Assert.Equal(2, t.Log.Count(l => l == $"Dice2({dice},{sides})"));
        t.Did("Damage(F,11,0,0)");
        t.Did("Damage(A,12,0,0)");
        t.Did("AddEffect(F,53,0,255,0)");
        t.DidNot("AddEffect(A,53");
        t.Did("DeathBlasts()");
    }

    /// <summary>0x512D1 (167): the first enemy of the near list, an empty entry does not end the search (0x51330); 2d6 or 8d8 with 191.</summary>
    [Theory]
    [InlineData(false, 2, 6)]
    [InlineData(true, 8, 8)]
    public void The_last_form_zaps(bool strong, int dice, int sides)
    {
        var t = new Table().Roll(7);
        t.Near = [t.Carrier, null, t.Friend, t.Foe];
        if (strong)
            t.Carrier.Effects.Add([191, 0, 0, 0, 0, 0, 0, 0, 0]);
        t.Run(167);
        t.Did($"Dice2({dice},{sides})");
        t.Did("Damage(F,7,0,0)");
        t.Did("EndActions(C)");
    }

    // ---- acid, ice, fire -----------------------------------------------------------------------------------------

    /// <summary>0x50BC8 (156): its own square always, the eight round it one in two, on the map 0..49 x 0..24 only.</summary>
    [Fact]
    public void The_kapaks_acid()
    {
        var t = new Table();
        t.Run(156);
        t.DidNot("AcidPool(");
        t.Carrier.Hp = 0;
        t.Run(156); // at square (0, 0), every one in two lost
        Assert.Equal(["AcidPool(0,0,C)"], t.Log.Where(l => l.StartsWith("AcidPool", StringComparison.Ordinal)));
        t = new Table().Roll(1, 1, 1, 1, 1, 1, 1, 1, 1);
        t.Carrier.Hp = 0;
        t.Run(156);
        Assert.Equal(4, t.Log.Count(l => l.StartsWith("AcidPool", StringComparison.Ordinal)));
    }

    /// <summary>0x52CF3 (212): 3d4 to who struck from beside it with at most 15, no element in the low byte, the mask put back.</summary>
    [Fact]
    public void The_anemones_acid()
    {
        var t = new Table().Roll(8);
        t.Cells.Current = t.Foe;
        (t.Cells.Damage, t.Cells.ElementMask) = (15, 9);
        t.Run(212);
        t.Did("Dice2(3,4)");
        t.Did("Damage(F,8,0,0)");
        Assert.Equal(9, t.Cells.ElementMask);
        t = new Table();
        t.Cells.Damage = 16;
        t.Run(212);
        t.DidNot("Damage(");
    }

    /// <summary>Cold: 134 (0x500A4) doubles, 192 (0x52097) adds a fifth. Fire: 135 (0x500B8) stops it (magic fire heals up to the maximum), 205 (0x52852) takes a fifth and
    /// adds 4 to the save.</summary>
    [Fact]
    public void Ice_and_fire()
    {
        short After(byte id, byte element, short damage, out Table t)
        {
            t = new Table();
            (t.Cells.ElementMask, t.Cells.Damage) = (element, damage);
            t.Run(id);
            return t.Cells.Damage;
        }

        Assert.Equal(46, After(134, 2, 23, out _));
        Assert.Equal(23, After(134, 1, 23, out _));
        Assert.Equal(27, After(192, 2, 23, out _));
        Assert.Equal(23, After(192, 1, 23, out _));
        Assert.Equal(16, After(205, 1, 23, out var disir)); // 23 / 5 x 4
        Assert.Equal(4, disir.Cells.SaveRoll);
        Assert.Equal(23, After(205, 2, 23, out _));
        Assert.Equal(0, After(135, 9, 23, out var fire));
        Assert.Equal(63, fire.Carrier.Hp);
        Assert.Equal(0, After(135, 9, 100, out fire));
        Assert.Equal(90, fire.Carrier.Hp);
        Assert.Equal(0, After(135, 1, 23, out fire));
        Assert.Equal(40, fire.Carrier.Hp);
    }

    /// <summary>50 (0x4E8B2) and 54 (0x4E90E), the guarded element: + 2 on the save and half, none on a save made; the opposite twice unless saved.</summary>
    [Theory]
    [InlineData(50, 2, false, 10, 2)]
    [InlineData(50, 2, true, 0, 2)]
    [InlineData(50, 1, false, 40, 0)]
    [InlineData(50, 1, true, 20, 0)]
    [InlineData(54, 1, false, 10, 2)]
    [InlineData(54, 2, false, 40, 0)]
    public void Fire_shields(byte id, byte element, bool saved, int damage, int save)
    {
        var t = new Table();
        (t.Cells.ElementMask, t.Cells.Damage) = (element, 20);
        t.Cells.SetCell(0xA7E7, saved ? 1 : 0);
        t.Run(id);
        Assert.Equal((damage, save), (t.Cells.Damage, t.Cells.SaveRoll));
    }

    // ---- rot -----------------------------------------------------------------------------------------------------

    /// <summary>0x514B0 (170), 0x5163A (172), 0x52D77 (215).</summary>
    [Fact]
    public void Mummy_rot()
    {
        var t = new Table().Roll(3);
        t.Run(170);
        t.Did("AddEffect(F,215,14400,255,1)");
        t.Did("AddEffect(F,172,43200,127,1)"); // 3 x 32 + 31
        t = new Table();
        t.Foe.Effects.Add([50, 0, 0, 0, 0, 0, 0, 0, 0]);
        t.Run(170);
        t.DidNot("AddEffect(");

        t = new Table();
        t.Carrier.Record[Cha] = 4;
        var node = t.Run(172, param: 127, removed: true);
        Assert.Equal((3, 95), (t.Carrier.Record[Cha], node[3]));
        t.Did("AddEffect(C,172,43200,95,1)");
        t = new Table();
        t.Run(172, param: 63, removed: true);
        t.Did("CombatLine(C,8,dqk:84d8)");

        t = new Table();
        t.Run(215, param: 255, removed: true);
        t.Did("AddEffect(C,215,14400,255,1)");
        t.Did("Heal(C,1,1)");
    }

    /// <summary>0x4E410 (28, Mirror Image): with several targets only a spell whose +0x13 word is 0 (no attack) takes an image.</summary>
    [Theory]
    [InlineData(0, 0, 1, true)]
    [InlineData(1, 0, 1, false)]
    [InlineData(1, 5, 1, false)]
    [InlineData(1, 5, 0, true)]
    public void An_image_is_lost(byte several, byte spell, byte offensive, bool lost)
    {
        var t = new Table { Offensive = offensive }.Roll(2);
        (t.Cells.MultiTarget, t.Cells.Spell, t.Cells.Damage) = (several, spell, 9);
        var node = t.Run(28, param: 0x7F);
        t.Did("Dice(1,4)");
        Assert.Equal(lost ? (0, 0x5F) : (9, 0x7F), (t.Cells.Damage, node[3]));
    }

    // ---- what the second reading changed --------------------------------------------------------------------------

    /// <summary>0x53A68 (32, Dispel Evil): the save is rolled in either case, record 0xC7 bit 1 decides.</summary>
    [Theory]
    [InlineData(1, false, true)]
    [InlineData(1, true, false)]
    [InlineData(0, false, false)]
    public void Dispel_evil_sends_only_the_conjured_away(byte flag, bool saved, bool gone)
    {
        var t = new Table().Save(saved);
        t.Foe.Record[TypeC7] = flag;
        t.Run(32);
        t.Did("Save(F,4,0)");
        if (gone)
        {
            t.Did("CombatLine(F,8,dqk:8686)");
            t.Did("RemoveEffect(C,32,nil)");
        }
        else
            t.Did("Message(F,dqk:8693,10,1)");
    }

    /// <summary>0x5037A (143): the roll is 100 when DS:C2EB, the save category, is 0 (poison).</summary>
    [Theory]
    [InlineData(0, 100)]
    [InlineData(1, 7)]
    [InlineData(4, 7)]
    public void Effect_143_saves_from_poison(byte category, byte roll)
    {
        var t = new Table();
        (t.Cells.SaveType, t.Cells.SaveRoll) = (category, 7);
        t.Run(143);
        Assert.Equal(roll, t.Cells.SaveRoll);
    }

    /// <summary>0x4E74A (43): at the end of its clock too: added again for 60, a point of Strength, at 3 the carrier goes.</summary>
    [Fact]
    public void The_wasting_goes_on_at_each_end_of_its_clock()
    {
        var t = new Table();
        t.Carrier.Record[Str] = 4;
        t.Run(43, param: 9, removed: true);
        t.Did("AddEffect(C,43,60,9,1)");
        Assert.Equal(3, t.Carrier.Record[Str]);
        t.Run(43, param: 9, removed: true);
        t.Did("AddEffect(C,31,0,255,0)");
        Assert.Equal(3, t.Carrier.Record[Str]);
        t = new Table();
        t.Cells.Lock = 1;
        t.Run(43, removed: true);
        t.DidNot("AddEffect(");
    }

    /// <summary>0x4E0CD (15) and 0x4EC86 (62) ask nothing about "removed", 0x4E3DA (25) also blocks the target (DS:AE66).</summary>
    [Fact]
    public void Bleeding_mending_and_invisibility()
    {
        var t = new Table();
        t.Run(15, param: 9, removed: true);
        t.Did("AddEffect(C,26,10,9,1)");
        t.Did("Damage(C,1,0,0)");
        t = new Table();
        t.Run(62, param: 9, removed: true);
        t.Did("AddEffect(C,62,60,9,1)");
        t.Did("Heal(C,1,1)");
        t = new Table();
        t.Cells.AttackRoll = 10;
        t.Run(25);
        Assert.Equal((1, 6), (t.Cells.TargetBlocked, t.Cells.AttackRoll));
        t = new Table();
        t.Foe.Effects.Add([24, 0, 0, 0, 0, 0, 0, 0, 0]);
        t.Run(25);
        Assert.Equal(0, t.Cells.TargetBlocked);
    }

    /// <summary>0x518DD (179) ended without a held creature: its mark is off before it leaves, so its end does not run again.</summary>
    [Fact]
    public void A_hold_on_nobody_ends_once()
    {
        var t = new Table();
        var node = t.Run(179, removed: true);
        Assert.Equal(0, node[4]);
        t.Did("RemoveEffect(C,179,node)");
    }

    /// <summary>0x08856 with DS:00A2.</summary>
    [Fact]
    public void What_a_fall_ends()
    {
        Assert.Equal([3, 3, 11, 21, 23, 27, 30, 31, 35, 52, 77, 106, 107, 111, 178, 118], EffectHandlers.DqkDroppedEffects);
    }

    /// <summary>0x4F361 (100, terror): below level 7 only; 0x5156B (171): + 1 from six of its side on (0x515BF).</summary>
    [Fact]
    public void Terror_and_the_mummies_fear()
    {
        var t = new Table();
        t.Foe.Record[Level] = 6;
        t.Run(100);
        t.Did("AddEffectText(F,120,0,0,1,1,0,dqk:83bc)");
        t = new Table();
        t.Foe.Record[Level] = 7;
        t.Run(100);
        t.DidNot("AddEffectText(");

        t = new Table { Fighters = 6 }.Roll(2);
        t.Run(171);
        t.Did("Save(F,0,1)");
        t = new Table { Fighters = 5 }.Roll(2);
        t.Run(171);
        t.Did("Save(F,0,0)");
        t.Did("AddEffectText(F,52,2,12,0,1,0,dqk:84b9)");
    }

    /// <summary>0x4FFE2 (133): the burst (0x249BF: 1, her set 0x19, on the carrier) stands before the search and its damage; 0x4F145 (88)
    /// and 0x4DE90 (155): a line of their own.</summary>
    [Fact]
    public void Fire_shadow_and_paralysing_hits()
    {
        var t = new Table().Roll(4);
        t.Run(133);
        t.Did("Burst(C,1,23)");
        t.Did("Damage(F,4,0,0)");
        Assert.True(t.At("Burst(C,1,23)") < t.Log.FindIndex(l => l.StartsWith("Near(", StringComparison.Ordinal)));
        foreach (byte id in (byte[])[88, 155])
        {
            t = new Table();
            t.Range = 1;
            t.Run(id);
            t.Did("AddEffectText(F,52,10,12,0,1,0,dqk:830e)");
        }
        t = new Table();
        t.Range = 2;
        t.Run(88);
        t.DidNot("AddEffectText(");
        t = new Table();
        t.Range = 1;
        t.Carrier.Effects.Add([88, 0, 0, 0, 0, 0, 0, 0, 0]); // as in play: its own 88 says "paralyzed" alone
        t.Run(88);
        t.Did("AddEffectText(F,52,10,12,0,1,0,dqk:8304)");
    }

    /// <summary>0x4EBC5 (60, 103, 125): a cursed weapon of -1 passes as 255 in the program, not in play.</summary>
    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 7)]
    public void A_cursed_weapon_is_no_magic_one(bool asProgram, int damage)
    {
        var t = new Table();
        var weapon = new byte[0x3F];
        weapon[0x32] = 0xFF;
        t.Cells.WeaponOf = _ => weapon;
        t.Cells.UnsignedPlus = asProgram;
        t.Cells.Damage = 7;
        t.Cells.Handler(60, t.Carrier, new byte[9], false);
        Assert.Equal(damage, t.Cells.Damage);
    }

    /// <summary>0x545D4 (214) and 0x5459D (200): the lances against record 0xC8 bit 0x80.</summary>
    [Fact]
    public void Dragonlances()
    {
        var t = new Table().Roll(20);
        t.Cells.Current = t.Carrier;
        t.Foe.Record[TypeC8] = 0x80;
        t.Run(214);
        t.Did("Dice2(3,12)");
        Assert.Equal(26, t.Cells.Damage);
        t.Run(200);
        Assert.Equal(40, t.Cells.Damage);
        t = new Table();
        t.Cells.Damage = 5;
        t.Run(200);
        Assert.Equal(5, t.Cells.Damage);
    }

    /// <summary>The level drain 0x4F66D: of two equal levels the one the program's swapped question names; the new experience lies half way
    /// between the level below and the lost one, from 0 for level 2, and is 0 for level 1.</summary>
    [Theory]
    [InlineData(101, 5, 4, 4508)]
    [InlineData(102, 5, 3, 3508)]
    [InlineData(101, 2, 1, 1004)]
    [InlineData(101, 1, 0, 0)]
    public void A_drained_level(byte id, byte level, byte left, int experience)
    {
        var t = new Table();
        t.Cells.ClassTable = [1, 2, 4, 8, 16, 32, 64, 128];
        var r = t.Foe.Record;
        r[0xA5 + 2] = level;
        if (id == 101)
            r[0xA5] = level; // two equal levels: the third class is chosen
        t.Run(id);
        Assert.Equal((left, level), (r[0xA5 + 2], r[0x9E + 2]));
        Assert.Equal(id == 101 ? level : 0, r[0xA5]);
        Assert.Equal(experience, BitConverter.ToInt32(r[0x44..0x48].ToArray()));
        t.Did($"LevelLost(F,4,{(id == 101 ? 2 : 1)},0)");
    }

    /// <summary>0x4F41D: ready spells beyond the slots go; a mage keeps one or two more under his moon.</summary>
    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 2)]
    [InlineData(2, 3)]
    public void A_drain_takes_spells_beyond_the_slots(byte moon, int kept)
    {
        var t = new Table { Moon = moon };
        var r = t.Foe.Record;
        r[0xA5 + 5] = 6; // the mage's level, 0xAA
        r[0x167 + 2 * 9 + 4] = 1;
        for (int i = 0; i < 4; i++)
            r[0xCE + i] = 15;
        t.Run(101);
        Assert.Equal(kept, Enumerable.Range(0, 4).Count(i => r[0xCE + i] != 0));
    }
}

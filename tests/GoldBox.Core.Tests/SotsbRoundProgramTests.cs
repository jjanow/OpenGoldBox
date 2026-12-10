using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// SotSB's round start (<c>tpov_00c9:0000</c>, docs/re/sotsb-party.md §4b) on SotSB's own 439-byte records through
/// <see cref="CreatureLayout.Sotsb"/>: the initiative (<see cref="FightRules.Initiative"/>, Curse's and PoR's step)
/// against the program run under emulation (<c>tools/scripts/sotsb_round_oracle.py</c>, private fixture
/// <c>sotsb/program-v1.30/round.json</c>), and on the game's pregenerated characters (<c>CHRDATA1–6.SAV</c>).
/// </summary>
public class SotsbRoundProgramTests
{
    private const int Rec = 0x1B7;
    private static readonly string? File_ = Find();

    private static readonly string? Movement_ = Find("round-movement.json");

    private static readonly string? Squares_ = Find("round-squares.json");

    private static readonly string? Order_ = Find("round-order.json");

    private static string? Find(string name = "round.json")
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "sotsb", "program-v1.30", name);
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture sotsb/program-v1.30/round.json";
        }
    }

    public sealed class MovementFactAttribute : FactAttribute
    {
        public MovementFactAttribute()
        {
            if (File_ is null || Movement_ is null)
                Skip = "needs the private fixtures sotsb/program-v1.30/round.json and round-movement.json";
        }
    }

    public sealed class OrderFactAttribute : FactAttribute
    {
        public OrderFactAttribute()
        {
            if (Order_ is null)
                Skip = "needs the private fixture sotsb/program-v1.30/round-order.json";
        }
    }

    public sealed class SquaresFactAttribute : FactAttribute
    {
        public SquaresFactAttribute()
        {
            if (Squares_ is null)
                Skip = "needs the private fixture sotsb/program-v1.30/round-squares.json";
        }
    }

    /// <summary>A <c>--squares</c> case's map as the oracle set it up: the made-up terrain entries from terrain 1
    /// (DS:1AA2) running on into the icon cells (DS:1B12), the slots (slot 0's size byte = the count), the slot grid
    /// and the arena; the creature in slot <c>me</c> (0 = none).</summary>
    private static CombatMap SquaresMap(JsonElement k, EclCharacter c)
    {
        var poked = Convert.FromHexString(k.GetProperty("tables").GetString()!);
        var terrain = new byte[PorTerrainEntries * CombatTables.TerrainEntrySize];
        poked.AsSpan(0, Math.Min(poked.Length, terrain.Length - 4)).CopyTo(terrain.AsSpan(4));
        var tables = new CombatTables(terrain, poked.AsSpan(0x70, 64).ToArray(), new byte[16], new byte[16], new byte[4],
            new byte[8], new byte[8], new byte[60]);
        var map = new CombatMap(tables);
        int count = k.GetProperty("count").GetInt32();
        map.SlotCount = count;
        var slot0 = k.GetProperty("slot0");
        map.SetSlotPosition(0, slot0[0].GetInt32(), slot0[1].GetInt32());
        int i = 1;
        foreach (var sl in k.GetProperty("slots").EnumerateArray())
        {
            map.SetSlotPosition(i, sl[0].GetInt32(), sl[1].GetInt32());
            map.SetSlotSize(i, sl[2].GetInt32());
            i++;
        }
        if (k.GetProperty("me").GetInt32() is > 0 and var me)
            map.SetSlotCreature(me, c);
        byte b = (byte)k.GetProperty("base").GetInt32();
        for (int y = 0; y < CombatArena.Height; y++)
            for (int x = 0; x < CombatArena.Width; x++)
                map.Arena[x, y] = b;
        foreach (var cell in k.GetProperty("cells").EnumerateArray())
        {
            map.Arena[cell[0].GetInt32(), cell[1].GetInt32()] = (byte)cell[2].GetInt32();
            map.SetSlotAt(cell[0].GetInt32(), cell[1].GetInt32(), cell[3].GetInt32());
        }
        return map;
    }

    private const int PorTerrainEntries = 66;

    /// <summary>The square scan <c>tpov_018b:0c80</c> called on its own by the oracle with four separate out bytes and
    /// a direction 0–8 (<c>sotsb_round_oracle.py --squares</c>): <see cref="CombatMap.ScanSotsb"/> gives the same slot,
    /// terrain and both flags on every case.</summary>
    [SquaresFact]
    public void The_square_scan_matches_tpov_018b_0c80()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Squares_!));
        var fails = new List<string>();
        int n = 0, stinking = 0, cloudkill = 0, slots = 0, off = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var c = new EclCharacter(Convert.FromHexString(k.GetProperty("record").GetString()!), Rec, CreatureLayout.Sotsb);
            var map = SquaresMap(k, c);
            byte slot = 0xEE, terrain = 0xEE, st = 0xEE, ck = 0xEE;
            map.ScanSotsb(c, k.GetProperty("dir").GetInt32(), ref slot, ref terrain, ref st, ref ck);
            var prog = k.GetProperty("scan").EnumerateArray().Select(v => (byte)v.GetInt32()).ToArray();
            stinking += prog[2];
            cloudkill += prog[3];
            slots += prog[0] != 0 ? 1 : 0;
            off += prog[1] == 0 ? 1 : 0;
            if (slot != prog[0] || terrain != prog[1] || st != prog[2] || ck != prog[3])
                fails.Add($"case {n}: {slot} {terrain} {st} {ck}, program {string.Join(" ", prog)}");
        }
        Assert.True(n >= 1000 && stinking > 100 && cloudkill > 100 && slots > 50 && off > 100,
            $"{n} cases, {stinking} stinking, {cloudkill} cloudkill, {slots} slots, {off} terrain 0");
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(25)));
    }

    private static EclMemory Memory(ushort mask)
    {
        var m = new EclMemory(profile: EclProfiles.Sotsb13);
        EncounterHost.WriteCell(m, FightRules.SurpriseCell, mask); // [DS:67CA] + 0x596 = $7ECB
        return m;
    }

    [Fact]
    public void The_fight_fields_sit_where_the_round_start_damage_and_attacks_read_them()
    {
        var l = CreatureLayout.Sotsb;
        Assert.Equal(0x17, l.Offset(FightRules.Dex));
        Assert.Equal(0x1A7, l.Offset(FightRules.InPlay));
        Assert.Equal(0x1A8, l.Offset(FightRules.Hostile));
        Assert.Equal(0xE6, l.Offset(FightRules.SweepLevel));
        Assert.Equal(0xE7, l.Offset(FightRules.Size));
        Assert.Equal(0x122, l.Offset(FightRules.BaseAttacksSecondary));
        Assert.Equal(0x1AE, l.Offset(CreatureField.Attacks + 1));
        Assert.Equal(0x1AF, l.Offset(FightRules.DamageDice + 1));
        Assert.Equal(0x1B1, l.Offset(FightRules.DamageSides + 1));
        Assert.Equal(0x1B3, l.Offset(FightRules.DamageBonus + 1));
        Assert.Equal(0x1AC, l.Offset(FightRules.AcRear));
        Assert.Equal(0x117, l.Offset(FightRules.ThiefLevel));
        Assert.Equal(0x165, l.Offset(CreatureField.ReadiedPointers));
        Assert.Equal(0x19B, l.Offset(CreatureField.Encumbrance));
        Assert.Equal(0xED, l.Offset(CreatureField.MovementBase));
    }

    [OracleFact]
    public void Initiative_and_the_record_bytes_match_tpov_00c9_0000()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var fails = new List<string>();
        int n = 0, surprised = 0, inPlay = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var c = new EclCharacter(Convert.FromHexString(k.GetProperty("record").GetString()!), Rec, CreatureLayout.Sotsb);
            var mask = (ushort)k.GetProperty("mask").GetInt32();
            var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
            var after = Convert.FromHexString(k.GetProperty("combat_after").GetString()!);
            byte round = (byte)k.GetProperty("round").GetInt32();
            sbyte init = FightRules.Initiative(c, Memory(mask), rng.Next);
            if (c[FightRules.InPlay] != 0)
                inPlay++;
            if (c[FightRules.InPlay] != 0 && (byte)(((sbyte)c[FightRules.Hostile] + 1) & mask) != 0)
                surprised++;
            if ((byte)init != after[CombatRecord.Initiative])
                fails.Add($"case {n}: initiative {init}, program {(sbyte)after[CombatRecord.Initiative]}");
            if (rng.Seed != k.GetProperty("seed_after").GetUInt32())
                fails.Add($"case {n}: seed");
            // The other bytes the round start takes from the record (no items, no effects; the trigger returns).
            if (after[CombatRecord.SweepBudget] != c[FightRules.SweepLevel])
                fails.Add($"case {n}: sweep budget");
            var changed = k.GetProperty("record_changed");
            byte Changed(int off) => changed.TryGetProperty(off.ToString("X"), out var v) ? (byte)v.GetInt32() : c[CreatureField.Attacks + (off - 0x1AD)];
            if (Changed(0x1AD) != FightRules.AttacksFromRate(c[FightRules.BaseAttacksPrimary], round))
                fails.Add($"case {n}: attacks left phase 1");
            if (Changed(0x1AE) != FightRules.AttacksFromRate(c[FightRules.BaseAttacksSecondary], round))
                fails.Add($"case {n}: attacks phase 2");
        }
        Assert.True(n >= 400 && surprised > 20 && inPlay > 200, $"{n} cases, {surprised} surprised, {inPlay} in play");
        Assert.True(fails.Count == 0, string.Join("\n", fails.Take(20)));
    }

    /// <summary>The six pregenerated characters (439 bytes each): in play, party side, Dex 17–18. Their initiative is
    /// 1d6 + 1 or + 2; with the party's surprise bit (mask 1) it is that − 6 (below 0 becomes 0); the monsters' bit (2)
    /// leaves them alone. As monsters (hostile 1) the monsters' bit takes them down instead. Out of play: 0, no draw.</summary>
    [SotsbFact]
    public void The_pregenerated_characters_roll_initiative_through_the_SotSB_layout()
    {
        var dir = SotsbData.Dir!;
        int n = 0;
        for (int i = 1; i <= 6; i++)
        {
            var path = Directory.EnumerateFiles(dir).FirstOrDefault(f =>
                Path.GetFileName(f).Equals($"CHRDATA{i}.SAV", StringComparison.OrdinalIgnoreCase));
            if (path is null)
                continue;
            var bytes = File.ReadAllBytes(path);
            Assert.Equal(Rec, bytes.Length);
            var c = new EclCharacter(bytes, Rec, CreatureLayout.ForSize(bytes.Length));
            Assert.Same(CreatureLayout.Sotsb, c.Layout);
            n++;
            Assert.NotEqual(0, c[FightRules.InPlay]);
            Assert.Equal(0, c[FightRules.Hostile]);
            byte dex = c[FightRules.Dex];
            Assert.InRange(dex, 17, 18);
            int adj = FightRules.DexAdjust(dex);
            for (uint seed = 1; seed <= 64; seed++)
            {
                var r = new TurboPascalRandom(seed);
                int d6 = FightRules.Dice(new TurboPascalRandom(seed).Next, 1, 6);
                int surprised = d6 + adj - 6 < 0 ? 0 : d6 + adj - 6;
                Assert.Equal(d6 + adj, FightRules.Initiative(c, Memory(0), r.Next));
                Assert.Equal(1, r.Draws);
                Assert.Equal(surprised, FightRules.Initiative(c, Memory(1), new TurboPascalRandom(seed).Next));
                Assert.Equal(d6 + adj, FightRules.Initiative(c, Memory(2), new TurboPascalRandom(seed).Next));
                c[FightRules.Hostile] = 1;
                Assert.Equal(d6 + adj, FightRules.Initiative(c, Memory(1), new TurboPascalRandom(seed).Next));
                Assert.Equal(surprised, FightRules.Initiative(c, Memory(2), new TurboPascalRandom(seed).Next));
                c[FightRules.Hostile] = 0;
            }
            c[FightRules.InPlay] = 0;
            var none = new TurboPascalRandom(1);
            Assert.Equal(0, FightRules.Initiative(c, Memory(0), none.Next));
            Assert.Equal(0, none.Draws);
        }
        Assert.Equal(6, n);
    }

    /// <summary>The whole round start (<see cref="FightRules.BeginRoundSotsb"/>) against the program on the case sets:
    /// the 400 plain ones and the 600 movement ones (<c>sotsb_round_oracle.py --movement</c>: items with the table's
    /// class byte, the effects 0x27 / 0x2A / 0x4A, Str in the table), the square scan's answer given; and, when the
    /// fixture is there, the 1000 <c>--squares</c> ones, where the program runs the scan <c>tpov_018b:0c80</c> on a
    /// made-up map and the engine runs <see cref="CombatMap.CastBlockedSotsb"/> on the same map. Every combat-record byte the routine writes (+0–6,
    /// +8), the record bytes it changes (0x1AD, 0x1AE, 0x1B6), the movement DS:87D7 and the generator. Cases whose
    /// strength code is undefined (the program reads a stray stack byte, <see cref="Carrying.StrengthCode"/>) are left
    /// out of the movement and counted.</summary>
    [MovementFact]
    public void The_whole_round_start_matches_tpov_00c9_0000()
    {
        var fails = new List<string>();
        int n = 0, undefinedStr = 0, armour = 0, effects = 0, capped = 0, blocked = 0, squaresBlocked = 0, aliased = 0;
        foreach (var path in new[] { File_!, Movement_!, Squares_ }.OfType<string>())
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
            {
                n++;
                var bytes = Convert.FromHexString(k.GetProperty("record").GetString()!);
                var c = new EclCharacter(bytes, Rec, CreatureLayout.Sotsb);
                var table = new byte[BaseItemTable.EntrySize * BaseItemTable.Count];
                if (k.TryGetProperty("classes", out var cls))
                    foreach (var t in cls.EnumerateObject())
                        table[int.Parse(t.Name) * BaseItemTable.EntrySize] = (byte)t.Value.GetInt32();
                var items = new BaseItemTable(table);
                if (k.TryGetProperty("items", out var its))
                    foreach (var it in its.EnumerateArray())
                    {
                        var b = Convert.FromHexString(it.GetString()!);
                        c.Items.Add(b);
                        if (b[0x34] != 0 && items[b[0x2E], BaseItemTable.Slot] == 2)
                            armour++;
                    }
                if (k.TryGetProperty("effects", out var efs))
                    foreach (var e in efs.EnumerateArray())
                    {
                        c.Effects.Add([(byte)e.GetInt32(), 0, 0, 0, 0, 0, 0, 0, 0]);
                        if (e.GetInt32() is 0x27 or 0x2A or 0x4A)
                            effects++;
                    }
                var memory = Memory((ushort)k.GetProperty("mask").GetInt32());
                memory.Write(FightRules.CotabPartyMoveCell, (ushort)k.GetProperty("party_move").GetInt32());
                var fight = new FightState { RoundCounter = (byte)k.GetProperty("round").GetInt32() };
                var rec = new CombatRecord();
                Convert.FromHexString(k.GetProperty("combat").GetString()!).CopyTo(rec.Bytes, 0);
                var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
                if (k.TryGetProperty("tables", out _))
                {
                    // --squares: the scan runs in the program; the engine runs it on the same map
                    var map = SquaresMap(k, c);
                    if (map.CastBlockedSotsb(c))
                        squaresBlocked++;
                    byte sl = 0, te = 0, st = 0, ck = 0;
                    map.ScanSotsb(c, CombatTables.Center, ref sl, ref te, ref st, ref ck);
                    if ((st != 0) != map.CastBlockedSotsb(c))
                        aliased++; // the shared slot / terrain byte changed the answer
                    FightRules.BeginRoundSotsb(c, rec, fight, items, memory, rng.Next, NoFightEffects.Instance, map);
                }
                else
                {
                    bool castBlocked = k.GetProperty("square").GetInt32() != 0;
                    if (castBlocked)
                        blocked++;
                    FightRules.BeginRoundSotsb(c, rec, fight, items, memory, rng.Next, NoFightEffects.Instance, castBlocked);
                }

                var after = Convert.FromHexString(k.GetProperty("combat_after").GetString()!);
                bool strDefined = Carrying.StrengthCode(c) is not null;
                if (!strDefined && path != Squares_)
                    undefinedStr++;
                foreach (int off in new[] { 0, 1, 2, 3, 4, 5, 8 })
                    if (rec[off] != after[off])
                        fails.Add($"{Path.GetFileName(path)} case {n}: combat +{off} = {rec[off]}, program {after[off]}");
                if (rng.Seed != k.GetProperty("seed_after").GetUInt32())
                    fails.Add($"{Path.GetFileName(path)} case {n}: seed");
                var changed = k.GetProperty("record_changed");
                byte Prog(int off) => changed.TryGetProperty(off.ToString("X"), out var v) ? (byte)v.GetInt32() : bytes[off];
                foreach (int off in new[] { 0x1AD, 0x1AE })
                    if (c.Record[off] != Prog(off))
                        fails.Add($"{Path.GetFileName(path)} case {n}: record 0x{off:X} = {c.Record[off]}, program {Prog(off)}");
                if (!strDefined)
                    continue;
                if (c.Word(CreatureField.Encumbrance) > 0x200 + Carrying.StrengthAllowance(c) && (short)c.Word(CreatureField.Encumbrance) > 0)
                    capped++;
                if (c.Record[0x1B6] != Prog(0x1B6))
                    fails.Add($"{Path.GetFileName(path)} case {n}: movement 0x1B6 = {c.Record[0x1B6]}, program {Prog(0x1B6)}");
                if (rec[CombatRecord.Movement] != after[CombatRecord.Movement] || rec[CombatRecord.Movement] != k.GetProperty("ds87d7").GetInt32())
                    fails.Add($"{Path.GetFileName(path)} case {n}: +6 = {rec[CombatRecord.Movement]}, program {after[CombatRecord.Movement]}");
            }
        }
        Assert.True(Squares_ is null || squaresBlocked > 100 && aliased > 0,
            $"{squaresBlocked} --squares cases cast blocked, {aliased} where the shared out byte matters");
        Assert.True(n >= 1000 && undefinedStr < 450 && armour > 150 && effects > 150 && capped > 100 && blocked > 100,
            $"{n} cases, {undefinedStr} undefined Str, {armour} armour, {effects} movement effects, {capped} capped, {blocked} cast blocked");
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(25)));
    }

    /// <summary>The fight loop's turn order <c>tpov_0089:0741</c> (<see cref="FightRules.TurnOrderSotsb"/>) against the
    /// program (<c>sotsb_round_oracle.py --order</c>): the creatures in each of the 72 slots and the generator after.</summary>
    [OrderFact]
    public void The_turn_order_matches_tpov_0089_0741()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Order_!));
        var fails = new List<string>();
        int n = 0, dropped = 0, ties = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var inits = k.GetProperty("initiatives").EnumerateArray().Select(v => (sbyte)v.GetInt32()).ToList();
            var list = inits.Select(_ => new EclCharacter(new byte[Rec], Rec, CreatureLayout.Sotsb)).ToList();
            var init = new Dictionary<EclCharacter, sbyte>(ReferenceEqualityComparer.Instance);
            for (int i = 0; i < list.Count; i++)
                init[list[i]] = inits[i];
            var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
            var order = FightRules.TurnOrderSotsb(list, c => init[c], rng.Next);
            var slots = k.GetProperty("slots").EnumerateArray().Select(v => v.GetInt32()).ToList();
            // The turns run up to the first empty slot.
            var want = slots.TakeWhile(v => v >= 0).ToList();
            var got = order.Select(c => list.FindIndex(x => ReferenceEquals(x, c))).ToList();
            if (!want.SequenceEqual(got))
                fails.Add($"case {n}: order {string.Join(",", got)} != {string.Join(",", want)}");
            if (rng.Seed != k.GetProperty("seed_after").GetUInt32())
                fails.Add($"case {n}: seed");
            if (slots.Count(v => v >= 0) < inits.Count)
                dropped++;
            if (k.GetProperty("seed").GetUInt32() != k.GetProperty("seed_after").GetUInt32())
                ties++;
        }
        Assert.True(n >= 600 && dropped > 30 && ties > 300, $"{n} cases, {dropped} with creatures dropped, {ties} with draws");
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(25)));
    }

    /// <summary>SotSB's missile cue <c>tpov_00c9:2872</c> by its own item types (docs/re/sound.md §9).</summary>
    [Fact]
    public void The_missile_cue_follows_SotSBs_item_types()
    {
        foreach (byte t in new byte[] { 0x42, 5, 7, 0x0C, 0x1E })
            Assert.Equal(Sound.SoundCue.MissileIn, Fight.SotsbMissileCue(t));
        foreach (byte t in new byte[] { 2, 3, 6, 0, 9, 0x49 })
            Assert.Equal(Sound.SoundCue.Miss, Fight.SotsbMissileCue(t));
        foreach (byte t in new byte[] { 0x1C, 0x1D })
            Assert.Equal(Sound.SoundCue.MissileOut, Fight.SotsbMissileCue(t));
    }
}

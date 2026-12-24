using System.IO.Compression;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dqk;

namespace GoldBox.Core.Tests;

/// <summary>Her fight maps, the start of a fight, the squares of the fallen, and the computer's choices with items and spells, against the
/// program run under emulation (<c>tools/scripts/dqk_map_ai_oracle.py</c>, private fixture <c>dqk/program-v1.1/map-ai.json.gz</c>).</summary>
public sealed partial class DqkFightProgramTests
{
    private static readonly Lazy<Dictionary<string, List<JsonElement>>> MapCases = new(() =>
    {
        using var zip = new GZipStream(File.OpenRead(Path.Combine(Path.GetDirectoryName(Fixture!)!, "map-ai.json.gz")), CompressionMode.Decompress);
        return JsonDocument.Parse(zip).RootElement.GetProperty("cases").EnumerateArray()
            .GroupBy(k => k.GetProperty("kind").GetString()!).ToDictionary(g => g.Key, g => g.ToList());
    });

    /// <summary>Every case of a kind: <paramref name="one"/> answers the first difference, or null.</summary>
    private static void EachMap(string kind, Func<JsonElement, string?> one)
    {
        var bad = new List<string>();
        var all = MapCases.Value[kind];
        for (int i = 0; i < all.Count; i++)
        {
            string? d;
            try
            {
                d = one(all[i]);
            }
            catch (Exception e)
            {
                d = e.GetType().Name + " " + e.Message + e.StackTrace?.Split('\n')[0];
            }
            if (d is not null)
                bad.Add($"case {i}: {d}");
        }
        Assert.True(all.Count >= 100, $"{all.Count} {kind} cases");
        Assert.True(bad.Count == 0, $"{bad.Count} of {all.Count} differ:\n" + string.Join("\n", bad.Take(40)));
    }

    private static string? Differ(string what, string program, string ours) => program == ours ? null : $"{what}: program {program}, ours {ours}";
    private static string Raw(JsonElement k, string name) => k.GetProperty(name).GetRawText();
    private static string? Draws(JsonElement k, uint seed) => k.GetProperty("end").GetUInt32() == seed ? null : "other draws";

    private static byte[] Ground(string packed)
    {
        using var z = new ZLibStream(new MemoryStream(Convert.FromBase64String(packed)), CompressionMode.Decompress);
        var b = new byte[CombatArena.Width * CombatArena.Height];
        z.ReadExactly(b);
        return b;
    }

    private static string? SameGround(string packed, CombatArena a)
    {
        var want = Ground(packed);
        var off = Enumerable.Range(0, want.Length).Where(i => want[i] != a.Bytes[CombatArena.HeaderSize + i])
            .Select(i => $"({i % 50},{i / 50}) {want[i]:X2}/{a.Bytes[CombatArena.HeaderSize + i]:X2}").ToList();
        return off.Count == 0 ? null : $"{off.Count} squares: {string.Join(" ", off.Take(6))}";
    }

    private static readonly Lazy<DqkFiles> Files = new(() => new DqkFiles(DqkData.Dir!));

    [OracleFact]
    public void Dungeon_fight_maps_2C397() => EachMap("dungeon", k =>
    {
        var a = new CombatArena();
        ArenaBuilder.BuildDungeonPod(a, Files.Value.Map(k.GetProperty("map").GetInt32())!.ToAreaMap(), k.GetProperty("x").GetInt32(), k.GetProperty("y").GetInt32(), dqk: true);
        return SameGround(k.GetProperty("out").GetString()!, a) is { } d ? $"map {Raw(k, "map")} at {Raw(k, "x")},{Raw(k, "y")}: {d}" : null;
    });

    [OracleFact]
    public void Wilderness_fight_maps_2CB2B() => EachMap("wild", k =>
    {
        uint seed = k.GetProperty("seed").GetUInt32();
        ushort Next(ushort n)
        {
            seed = unchecked(seed * 1103515245 + 12345);
            return (ushort)((seed >> 16) % n);
        }
        var a = new CombatArena();
        ArenaBuilder.BuildOutdoorPod(a, Kit.Value.Tables, k.GetProperty("river").GetInt32() != 0, Next, dqk: true, k.GetProperty("ground").GetByte());
        return SameGround(k.GetProperty("out").GetString()!, a) ?? Draws(k, seed);
    });

    /// <summary>The scene with the recalculation running, as this oracle's side does.</summary>
    private static Scene Living(JsonElement k)
    {
        var s = new Scene(k);
        Dress(s);
        Kit.Value.PodRecalc!.UnderWater = () => s.Fight.DqkUnderWater; // the game wires it: DqkFightTests.Water_slows_with_the_recalculation_the_shell_gives
        s.Fight.Recalculate = c => Kit.Value.PodRecalc!.Stat(c, (sbyte)s.Fight.Memory.PodGlobals[0x1B]);
        ((EffectHandlers)s.Fight.Effects).Recalculate = s.Fight.Recalculate;
        return s;
    }

    private static string Bodies(Scene s) => J(s.Map.Bodies.Select(b => b is null ? "[-1]" : J(s.All.IndexOf(b.Creature), b.X, b.Y, b.Terrain)));

    private static string Slots(Scene s) =>
        J(Enumerable.Range(1, s.All.Count).Select(n => J(s.Map.SlotPosition(n).X, s.Map.SlotPosition(n).Y, s.Map.SlotSize(n))));

    /// <summary>0x2DAC7. Where she gives a friend who follows the party a morale of the party's size (original-bugs.md "PoD friendly creatures'
    /// morale") the port gives 100.</summary>
    [OracleFact]
    public void Start_of_a_fight_2DAC7() => EachMap("start", k =>
    {
        var s = Living(k);
        var f = s.Fight;
        foreach (var c in s.All)
            for (int n = 0; n < CombatRecord.Size; n++)
                f.Record(c)[n] = 0;
        var triggers = new List<string>();
        ((EffectHandlers)f.Effects).TriggerObserver = (n, c) => triggers.Add(J(n, s.All.IndexOf(c)));
        f.State.QuickMagic = true;
        int size = f.Memory.PodGlobals[FightPlacement.PodPartySizeByte];
        FightPlacement.Start(f, s.Map, new FightStartArea
        {
            ViewMode = FightPlacement.PodDungeonArena(f.Memory) ? 1 : 0,
            PartyX = s.Int("x"), PartyY = s.Int("y"), PartyFacing = s.Int("facing"), Map = Files.Value.Map(s.Int("map"))!.ToAreaMap(), PodSides = s.Int("sides"),
        });
        var left = f.List.ToList();
        string Slot(int n) => J(s.Map.SlotCreature(n) is { } c ? s.All.IndexOf(c) : -1, s.Map.SlotPosition(n).X, s.Map.SlotPosition(n).Y, s.Map.SlotSize(n));
        int Morale(EclCharacter c) => c[CombatRules.Npc] == FightPlacement.PodNotPartyMorale + 0x80 ? size + 0x80 : c[CombatRules.Npc];
        return SameGround(k.GetProperty("out").GetString()!, s.Map.Arena)
            ?? Differ("left", Raw(k, "left"), J([.. left.Select(c => s.All.IndexOf(c))]))
            ?? Differ("slots", Raw(k, "slots"), J(Enumerable.Range(1, s.Map.SlotCount - 1).Select(Slot)))
            ?? Differ("bodies", Raw(k, "bodies"), Bodies(s))
            ?? Differ("triggers", Raw(k, "triggers"), J(triggers))
            ?? Differ("records", Raw(k, "combs2"), J(left.Select(c => $"\"{Hers(f.Record(c))}\"")))
            ?? Differ("after", Raw(k, "after"), J(left.Select(c => $"[{Morale(c)},{c[FightRules.InPlay]},{J([.. c.Effects.Select(e => (int)e[0])])}]")))
            ?? Differ("state", Raw(k, "state"), J(f.State.HostileHpPercent, f.State.QuickMagic ? 1 : 0, f.State.RoundCounter, f.State.RoundLimit,
                (byte)s.Map.Arena.ViewX, (byte)s.Map.Arena.ViewY))
            ?? Draws(k, s.Seed);
    });

    /// <summary>Our combat record as her 0x18 bytes. Her last one is written 1 at the start and read
    /// nowhere in the program, so ours has none.</summary>
    private static string Hers(CombatRecord r)
    {
        var b = new byte[0x18];
        for (int n = 0; n < 0x18; n++)
            if (n != 4 && n is < 0xB or > 0xE && (n < 4 ? n : n - 1) is var at && at < CombatRecord.Size)
                b[n] = r[at];
        b[0x17] = 1;
        return Convert.ToHexStringLower(b);
    }

    [OracleFact]
    public void Falls_and_placings_2B075_2B3DD() => EachMap("squares", k =>
    {
        var s = Living(k);
        if (k.TryGetProperty("cloud", out var cloud))
        {
            var cl = new CotabCloud { Caster = s.Me, X = cloud[0].GetInt32(), Y = cloud[1].GetInt32() };
            for (int n = 1; n <= 9; n++)
                (cl.Under[n], cl.Used[n]) = (cloud[2][n - 1].GetByte(), cloud[3][n - 1].GetByte() != 0);
            s.Map.PodClouds.Add(cl);
        }
        s.Map.State = s.Fight.State;
        var steps = k.GetProperty("steps").EnumerateArray().ToList();
        for (int n = 0; n < steps.Count; n++)
        {
            var c = s.All[steps[n][0].GetInt32()];
            var want = k.GetProperty("out")[n];
            bool ok = true;
            if (steps[n].GetArrayLength() == 1)
                s.Map.PodSquares.Down(c);
            else
                ok = s.Map.PodSquares.Place(steps[n][3].GetInt32() != 0, steps[n][2].GetByte(), steps[n][1].GetByte(), c);
            var r = s.Fight.Record(c);
            string? d = Differ("answer", want[0].GetRawText(), ok ? "1" : "0") ?? SameGround(want[1].GetString()!, s.Map.Arena)
                ?? Differ("slots", want[2].GetRawText(), Slots(s)) ?? Differ("bodies", want[3].GetRawText(), Bodies(s))
                ?? Differ("record", want[4].GetRawText(), J(r[3], r[6], r[7]));
            if (d is not null)
                return $"step {n} {steps[n].GetRawText()}: {d}";
        }
        return null;
    });

    /// <summary>The keys of the computer's turn. Hers for quick magic is 0xCC; ours comes as Pools' 0x32 (the shell's own key).</summary>
    [OracleFact]
    public void Keys_of_the_computers_turn_2EE60() => EachMap("keys", k =>
    {
        var s = new Scene(k);
        int key = s.Int("key");
        Kit.Value.AiKey = () => (byte)(key == 0xCC ? 0x32 : key);
        try
        {
            s = new Scene(k); // the kit hands the key to the fight it makes
            var ai = Ai(s);
            ai.QuickMagic = s.Int("magic") != 0;
            bool done = ai.Keys(s.Me);
            return Differ("keys", Raw(k, "out"), $"[{(done ? 1 : 0)},{(ai.QuickMagic ? 1 : 0)},{s.Fight.Record(s.Me)[3]},{J([.. s.All.Select(c => (int)c[CreatureField.AutoCombat])])}]");
        }
        finally
        {
            Kit.Value.AiKey = null;
        }
    });

    private static string Stats(EclCharacter c) =>
        J([c.Record[0xCA], .. Enumerable.Range(0x18D, 3).Select(n => (int)c.Record[n]), .. Enumerable.Range(0x190, 10).Select(n => (int)c.Record[n])]);

    private static Func<EclCharacter, string> Carried(Scene s)
    {
        var own = s.All.ToDictionary(c => c, c => c.Items.ToList());
        return c => J(c.Items.Select(i => J(own[c].FindIndex(o => ReferenceEquals(o, i)), i[0x34], i[0x39])));
    }

    [OracleFact]
    public void Readying_2F1A6() => EachMap("ready", k =>
    {
        var s = Living(k);
        var carried = Carried(s);
        foreach (var c in s.All)
            s.Fight.RecalculateStats(c);
        int target = s.Int("target");
        Ai(s).Ready(s.Me, target < 0 ? null : s.All[target]);
        return Differ($"water {Raw(k, "water")}", Raw(k, "out"), $"[{carried(s.Me)},{Stats(s.Me)}]") ?? Draws(k, s.Seed);
    });

    /// <summary>The kit's calls, but the cast answers from the case.</summary>
    private sealed class AskedCalls(PodAiCalls kit, byte answer) : PodAiCalls(kit.Fight, kit.Aim)
    {
        public readonly List<int> Asked = [];
        public override byte ClassLevel(EclCharacter c, byte cls) => kit.ClassLevel(c, cls);
        public override sbyte AreaWorth(EclCharacter c, byte spell) => kit.AreaWorth(c, spell);
        public override byte Global(int n) => kit.Global(n);
        public override byte CastAi(EclCharacter c, byte spell)
        {
            Asked.Add(spell);
            return answer;
        }
    }

    [OracleFact]
    public void Choice_of_a_spell_2E116() => EachMap("choose", k =>
    {
        var s = Living(k);
        var calls = new AskedCalls(Ai(s).Calls, (byte)s.Int("cast"));
        var ai = new PodAi(s.Fight, calls, Kit.Value.AiSteps, Kit.Value.Spells) { QuickMagic = s.Int("magic") != 0 };
        bool done = ai.CastChoice(s.Me);
        return Differ("cast", Raw(k, "out"), $"[{(done ? 1 : 0)},{J([.. calls.Asked])}]") ?? Draws(k, s.Seed);
    });

    [OracleFact]
    public void Whole_turns_with_items_and_spells_2DE10() => EachMap("arms", k =>
    {
        var s = Living(k);
        var carried = Carried(s);
        foreach (var c in s.All)
            s.Fight.RecalculateStats(c);
        var spells = k.GetProperty("recs2").EnumerateArray().Select(r => Scene.Sparse(r.GetString()!, DqkRecord.Size)).ToList();
        for (int i = 0; i < s.All.Count; i++)
            spells[i].AsSpan(0xCE, 0x89).CopyTo(s.All[i].Record.AsSpan(0xCE));
        s.Me[CombatRules.Npc] = spells[0][0x9B];
        s.Me[CreatureField.AutoCombat] = 1;
        var order = s.Fight.PodOrder;
        foreach (int i in s.Ints("order"))
            order.Add(s.All[i]);
        Ai(s).Turn(s.Me);
        return Differ("out", Raw(k, "out"), J(s.All.Select(c => J(c[FightRules.Status], c[FightRules.InPlay], c.Hp))))
            ?? Differ("items", Raw(k, "items2"), J(s.All.Select(carried)))
            ?? Differ("stats", Raw(k, "stats"), Stats(s.Me))
            ?? Differ("records", Raw(k, "combs2"), J(s.All.Select(c => s.Fight.Record(c)).Select(r => J(r[0], r[3], r[6], r[7], r[8], r[9], r[0xF], r[0x12], r[0x14]))))
            ?? Differ("squares", Raw(k, "squares"), Slots(s))
            ?? Differ("aim", Raw(k, "aim"), $"{Index(s, s.Fight.Record(s.Me).Other)}")
            ?? Differ("order", Raw(k, "order2"), J([.. order.Select(c => s.All.IndexOf(c))]))
            ?? Differ("slot", Raw(k, "slot"), $"{s.Fight.PodSlot}")
            ?? Draws(k, s.Seed);
    });
}

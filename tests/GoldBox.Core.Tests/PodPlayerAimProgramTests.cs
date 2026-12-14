using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using static GoldBox.Core.Tests.PodCombatAiProgramTests;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's player aim family of unit <c>tpov_00a1</c> (<see cref="PodAimRules"/>, docs/re/pod-combat-ai.md section 11)
/// against the program run under emulation: <c>tools/scripts/pod_player_aim_oracle.py</c>, private fixtures
/// <c>pod/program-v1.10/player-aim-*.json</c> (made-up records; the program's answers).
/// </summary>
public class PodPlayerAimProgramTests
{
    private static JsonElement Load(string name) => JsonDocument.Parse(File.ReadAllText(Find(name)!)).RootElement;

    /// <summary>PoD <c>tpov_00a1:2720</c>, the backstab test: the answer and the trapped calls (class level 6, distance,
    /// direction) in order.</summary>
    [FixtureFact("player-aim-backstab.json")]
    public void The_backstab_test_matches_pod_tpov_00a1_2720()
    {
        var bad = new List<string>();
        int n = 0;
        foreach (var k in Load("player-aim-backstab.json").GetProperty("cases").EnumerateArray())
        {
            var cr = k.GetProperty("creatures").EnumerateArray().ToList();
            var all = new List<EclCharacter>();
            var combats = new List<CombatRecord>();
            var weapons = new List<byte?>();
            foreach (var c in cr)
            {
                var rec = new byte[0x1FE];
                foreach (var f in c.GetProperty("fields").EnumerateObject())
                    rec[Convert.ToInt32(f.Name, 16)] = (byte)f.Value.GetInt32();
                all.Add(new EclCharacter(rec, 0x1FE, CreatureLayout.Pod));
                // The oracle's bytes are PoD's raw record; a fight holds ours (PodCombatRecord.Load maps them).
                var comb = new CombatRecord();
                PodCombatRecord.Load(comb, c.GetProperty("combat").EnumerateArray().Select(b => (byte)b.GetInt32()).ToArray());
                combats.Add(comb);
                var w = c.GetProperty("weapon");
                weapons.Add(w.ValueKind == JsonValueKind.Null ? null : (byte)w.GetInt32());
            }
            var log = new List<string>();
            bool got = PodAimRules.IsBackstab(all[0], all[1], combats[1],
                a => { log.Add($"level {all.IndexOf(a)} 6"); return (byte)k.GetProperty("level").GetInt32(); },
                weapons[0],
                () => { log.Add("distance 0 1"); return (byte)k.GetProperty("distance").GetInt32(); },
                () => { log.Add("direction 0 1"); return (byte)k.GetProperty("direction").GetInt32(); });
            var want = WantLog(k);
            if (got != (k.GetProperty("result").GetInt32() != 0) || !want.SequenceEqual(log))
                bad.Add($"case {n}: want {k.GetProperty("result")} [{string.Join("; ", want)}], got {got} [{string.Join("; ", log)}]");
            n++;
        }
        Assert.True(bad.Count == 0, string.Join('\n', bad.Take(10)));
    }

    private sealed class NoTriggers : IFightEffects
    {
        public void Trigger(int trigger, EclCharacter c, FightState fight) { }
        public void Removed(EclCharacter c, byte[] effect) { }
    }

    /// <summary>The aim's host from a case: every call logged as the oracle logs it, the rules answered from the case.</summary>
    private sealed class Host(JsonElement k, List<EclCharacter> all, CombatMap map) : IPodAimHost
    {
        public List<string> Log { get; } = [];
        private int _key;
        private int Who(EclCharacter? c) => c is null ? -1 : all.IndexOf(c);
        private int Int(string name) => k.GetProperty(name).GetInt32();

        public PodAimKey Menu(IReadOnlyList<byte> entries)
        {
            var keys = k.GetProperty("keys");
            var key = _key < keys.GetArrayLength()
                ? new PodAimKey((byte)keys[_key][0].GetInt32(), keys[_key][1].GetInt32() != 0)
                : new PodAimKey(0x1B, true);
            _key++;
            Log.Add($"menu {string.Join(' ', entries)} key {key.Key} {(key.Extended ? 1 : 0)}".Replace("menu  key", "menu key"));
            return key;
        }
        public void View(int x, int y) => Log.Add($"view {x & 0xFF} {y & 0xFF}");
        public void Draw(int x, int y, int mode, int dir) => Log.Add($"draw {x & 0xFF} {y & 0xFF} {mode} {dir}");
        public void Panel(EclCharacter c) => Log.Add($"panel {Who(c)} 3 1");
        public void Show(EclCharacter c) => Log.Add($"show {Who(c)} 1");
        public void Flight(int fx, int fy, int tx, int ty) => Log.Add($"flight {fx & 0xFF} {fy & 0xFF} {tx & 0xFF} {ty & 0xFF} 1 0");
        public void ClearText(int a, int b, int c, int d) => Log.Add($"clear {a} {b} {c} {d}");
        public void PrintRange(int distance) => Log.Add($"print {distance}");
        public byte WeaponRange(EclCharacter c) =>
            (byte)k.GetProperty("item_ranges").GetProperty(k.GetProperty("creatures")[Who(c)].GetProperty("weapon").GetInt32().ToString()).GetInt32();
        public bool HasWeapon(EclCharacter c) => k.GetProperty("creatures")[Who(c)].GetProperty("weapon").ValueKind != JsonValueKind.Null;
        public bool Ranged(EclCharacter c) { Log.Add($"ranged {Who(c)}"); return Int("ranged") != 0; }
        public bool Ammo(EclCharacter c, out object? item)
        {
            Log.Add($"ammo {Who(c)}");
            var a = k.GetProperty("ammo");
            item = a[0].GetInt32() != 0 ? a[1].GetInt32() : null;
            return item is not null;
        }
        public bool Throwable(EclCharacter c) { Log.Add($"throw {Who(c)}"); return Int("throw") != 0; }
        public int EnemiesNear(EclCharacter c) { Log.Add($"near {Who(c)} 1 0"); return Int("near"); }
        public int Distance(EclCharacter a, EclCharacter b) { Log.Add($"dist {Who(a)} {Who(b)}"); return Int("dist"); }
        public bool AskAttackAlly() { Log.Add("ask"); return Int("yes") != 0; }
        public void AllyAttacked() { }
        public void PrepareAttack(EclCharacter c, EclCharacter? target) => Log.Add($"prep {Who(c)} {Who(target)}");
        public bool Attack(EclCharacter c, EclCharacter? target, object? ammo, bool done)
        {
            Log.Add($"attack {Who(c)} {Who(target)} 0 {(ammo is int i ? i : 0)} {(done ? 1 : 0)}");
            return Int("attack_done") != 0;
        }
    }

    /// <summary>PoD <c>tpov_00a1:3713</c>, the player's Aim with its nested list PoD <c>tpov_00a1:3586</c>, step PoD <c>tpov_00a1:3344</c>, menu
    /// PoD <c>tpov_00a1:2abb</c>, walk PoD <c>tpov_00a1:2de8</c> and attack PoD <c>tpov_00a1:2ca5</c> (<see cref="PodAim.PlayerAimRun"/>): done, the result, DS:AAE5,
    /// DS:AB0D and every host call in order. Cases where the program offers or makes an attack on no creature (an
    /// original bug, fixed) are counted and left out.</summary>
    [FixtureFact("player-aim-aim.json")]
    public void The_player_aim_matches_pod_tpov_00a1_3713()
    {
        var bad = new List<string>();
        int n = 0, skipped = 0, done = 0;
        foreach (var k in Load("player-aim-aim.json").GetProperty("cases").EnumerateArray())
        {
            n++;
            bool flagged = k.GetProperty("flags").GetArrayLength() > 0;
            if (flagged)
                skipped++;
            var a = k.GetProperty("arena");
            var terrain = new byte[66 * CombatTables.TerrainEntrySize];
            Convert.FromHexString(a.GetProperty("terrain").GetString()!).CopyTo(terrain, 0);
            var tables = new CombatTables(terrain, new byte[64], new byte[16], new byte[16], new byte[4], new byte[8], new byte[8],
                new byte[60]);
            var map = new CombatMap(tables) { PodIconCells = PodIcons };
            byte ground = (byte)a.GetProperty("ground").GetInt32();
            for (int x = 0; x < CombatArena.Width; x++)
                for (int y = 0; y < CombatArena.Height; y++)
                    map.Arena[x, y] = ground;
            foreach (var sq in a.GetProperty("squares").EnumerateArray())
                map.Arena[sq[0].GetInt32(), sq[1].GetInt32()] = (byte)sq[2].GetInt32();
            map.Arena.Bytes[2] = (byte)a.GetProperty("view")[0].GetInt32();
            map.Arena.Bytes[3] = (byte)a.GetProperty("view")[1].GetInt32();
            var memory = new EclMemory(profile: EclProfiles.Pod110) { Party = new EclParty { CurrentIndex = 0 } };
            var all = new List<EclCharacter>();
            var creatures = k.GetProperty("creatures").EnumerateArray().ToList();
            for (int i = 0; i < creatures.Count; i++)
            {
                var cr = creatures[i];
                var rec = new byte[0x1FE];
                foreach (var f in cr.GetProperty("fields").EnumerateObject())
                    rec[Convert.ToInt32(f.Name, 16)] = (byte)f.Value.GetInt32();
                var c = new EclCharacter(rec, 0x1FE, CreatureLayout.Pod);
                all.Add(c);
                memory.Party.Members.Add(c);
                map.SetSlotCreature(i + 1, c);
                map.SetSlotPosition(i + 1, cr.GetProperty("x").GetInt32(), cr.GetProperty("y").GetInt32());
                map.SetSlotSize(i + 1, cr.GetProperty("size").GetInt32());
            }
            map.SlotCount = creatures.Count;
            map.Rebuild();
            foreach (var b in k.GetProperty("bodies").EnumerateArray())
                map.Bodies.Add(new CombatMap.Body(all[b[0].GetInt32()], b[1].GetInt32(), b[2].GetInt32(), 0));
            var fight = new Fight(memory, new EncounterState(), new BaseItemTable(new byte[16 * 128]), new TurboPascalRandom(0).Next,
                new EndActionsController(), map, new NoTriggers()) { Program = FightProgram.Cotab };
            for (int i = 0; i < all.Count; i++)
            {
                int t = creatures[i].GetProperty("target").GetInt32();
                fight.Record(all[i]).Other = t >= 0 ? all[t] : null;
            }
            var me = all[k.GetProperty("who").GetInt32()];
            fight.State.Current = me;
            var aim = new PodAim(fight, new SpellTable(new Dictionary<int, SpellInfo>(), 0x7F));
            var host = new Host(k, all, map);
            bool got = aim.PlayerAimRun(host, me, (byte)k.GetProperty("range").GetInt32(), (byte)k.GetProperty("attack").GetInt32(),
                k.GetProperty("squares").GetInt32() != 0, k.GetProperty("creatures_ok").GetInt32() != 0, out var res);
            var want = WantLog(k);
            var r = k.GetProperty("result");
            string wantEnd = $"{k.GetProperty("done").GetInt32()} [{r[0].GetInt32()} {r[1].GetInt32()} {r[2].GetInt32()}] " +
                $"{k.GetProperty("state").GetInt32()} {k.GetProperty("ab0d").GetInt32()}";
            string gotEnd = $"{(got ? 1 : 0)} [{all.IndexOf(res.Creature!)} {res.X & 0xFF} {res.Y & 0xFF}] {aim.AimState} " +
                $"{aim.AimCursorFlag ?? 0xCC}";
            done += got ? 1 : 0;
            if (flagged)
            {
                // the program attacks a nil creature here (original-bugs.md): the port makes no attack on nothing
                if (host.Log.Any(l => l.StartsWith("prep ") && l.EndsWith(" -1") || l.StartsWith("attack ") && l.Split(' ')[2] == "-1"))
                    bad.Add($"case {n}: an attack on no creature");
                continue;
            }
            if (wantEnd != gotEnd || !want.SequenceEqual(host.Log))
            {
                int at = 0;
                while (at < want.Count && at < host.Log.Count && want[at] == host.Log[at])
                    at++;
                bad.Add($"case {n}: want {wantEnd}, got {gotEnd}; log from {at}: want [{string.Join("; ", want.Skip(at).Take(4))}] " +
                        $"got [{string.Join("; ", host.Log.Skip(at).Take(4))}]");
            }
        }
        Assert.True(bad.Count == 0, $"{bad.Count} of {n}:\n" + string.Join('\n', bad.Take(8)));
        Assert.True(n - skipped >= 600 && done > 150, $"{n} cases, {skipped} left out, {done} done");
    }

    private static byte[] PodIcons => Convert.FromHexString(
        JsonDocument.Parse(File.ReadAllText(Find("combat-ai-slots.json")!)).RootElement.GetProperty("icon_cells").GetString()!);

    private sealed class CastHost(JsonElement k, List<EclCharacter> all) : IPodCastHost
    {
        public List<string> Log { get; } = [];
        private int _d2;
        public byte ChooseSpell() { Log.Add("menu"); return (byte)k.GetProperty("menu").GetInt32(); }
        public void CannotCastHere() => Log.Add("cannot");
        public void PlayerCastScreen(EclCharacter c)
        {
            Log.Add("screen 204");
            Log.Add($"panel {all.IndexOf(c)} 3 1");
            Log.Add($"show {all.IndexOf(c)} 1 1");
        }
        public void CastNow(int spell, byte flag) => Log.Add($"now {spell} {flag} 1");
        public bool AfterCast(EclCharacter c) { Log.Add($"after {all.IndexOf(c)}"); return k.GetProperty("after").GetInt32() != 0; }
        public void Begins(EclCharacter c) => Log.Add($"begins {all.IndexOf(c)} 10 1");
        public int RollD2()
        {
            Log.Add("d2 1 2");
            var q = k.GetProperty("d2");
            return _d2 < q.GetArrayLength() ? q[_d2++].GetInt32() : 2;
        }
    }

    /// <summary>PoD <c>tpov_00a1:24cd</c>, the fight's Cast (<see cref="PodCast.Cast"/>): done, the turn order and its
    /// index after, the caster's combat +0 and +3, and every host call in order.</summary>
    [FixtureFact("player-aim-cast.json")]
    public void The_cast_matches_pod_tpov_00a1_24cd()
    {
        var bad = new List<string>();
        int n = 0;
        foreach (var k in Load("player-aim-cast.json").GetProperty("cases").EnumerateArray())
        {
            n++;
            var memory = new EclMemory(profile: EclProfiles.Pod110) { Party = new EclParty { CurrentIndex = 0 } };
            var all = new List<EclCharacter>();
            var crs = k.GetProperty("creatures").EnumerateArray().ToList();
            foreach (var _ in crs)
            {
                var c = new EclCharacter(new byte[0x1FE], 0x1FE, CreatureLayout.Pod);
                all.Add(c);
                memory.Party.Members.Add(c);
            }
            var fight = new Fight(memory, new EncounterState(), new BaseItemTable(new byte[16 * 128]), new TurboPascalRandom(0).Next,
                new EndActionsController(), new CombatMap(new CombatTables(new byte[66 * CombatTables.TerrainEntrySize], new byte[64],
                    new byte[16], new byte[16], new byte[4], new byte[8], new byte[8], new byte[60])), new NoTriggers())
                { Program = FightProgram.Cotab };
            for (int i = 0; i < all.Count; i++)
            {
                fight.Record(all[i])[CombatRecord.SpellCast] = (byte)crs[i].GetProperty("spell").GetInt32();
                fight.Record(all[i]).InitiativeValue = (sbyte)crs[i].GetProperty("init").GetInt32();
            }
            var me = all[k.GetProperty("who").GetInt32()];
            fight.State.Current = me;
            var rows = new Dictionary<int, SpellInfo>();
            foreach (var sp in k.GetProperty("spells").EnumerateObject())
                rows[int.Parse(sp.Name)] = SpellInfo.From(Convert.FromHexString(sp.Value.GetString()!));
            var order = k.GetProperty("order").EnumerateArray().Select(v => (EclCharacter?)all[v.GetInt32()]).ToList();
            order.Add(null);
            int at = k.GetProperty("at").GetInt32();
            var host = new CastHost(k, all);
            bool got = PodCast.Cast(host, fight, new SpellTable(rows, 0x7F), k.GetProperty("spell").GetInt32(),
                (byte)k.GetProperty("flag").GetInt32(), order, ref at);
            string want = $"{k.GetProperty("done").GetInt32()} [{string.Join(' ', k.GetProperty("order_after").EnumerateArray().Select(v => v.GetInt32()))}] " +
                $"{k.GetProperty("at_after").GetInt32()} {k.GetProperty("spell_after").GetInt32()} {k.GetProperty("init_after").GetInt32()}";
            var rec = fight.Record(me);
            string have = $"{(got ? 1 : 0)} [{string.Join(' ', order.Select(c => c is null ? -1 : all.IndexOf(c)))}] {at & 0xFF} " +
                $"{rec[CombatRecord.SpellCast]} {rec[CombatRecord.Initiative]}";
            var wantLog = WantLog(k);
            if (want != have || !wantLog.SequenceEqual(host.Log))
                bad.Add($"case {n}: want {want} [{string.Join("; ", wantLog)}], got {have} [{string.Join("; ", host.Log)}]");
        }
        Assert.True(bad.Count == 0, $"{bad.Count} of {n}:\n" + string.Join('\n', bad.Take(8)));
    }

    private sealed class MissileHost(JsonElement k) : IPodMissileHost
    {
        public List<string> Log { get; } = [];
        public byte Direction(EclCharacter from, EclCharacter to) { Log.Add("dir 0 1"); return (byte)k.GetProperty("dir").GetInt32(); }
        public void DirectedPicture(byte set, byte dir) => Log.Add($"turned {dir} {set}");
        public void Picture(byte n) => Log.Add($"picture {n}");
        public void Frame(byte a, byte b, byte c, byte d) => Log.Add($"frame {a} {b} {c} {d}");
        public void Sound(bool arrow) => Log.Add($"sound {(arrow ? 12 : 9)}"); // DS:3E02 = 12, DS:3DFC = 9 in v1.10
        public void Fly(int fx, int fy, int tx, int ty, byte frames, byte delay) =>
            Log.Add($"fly {fx & 0xFF} {fy & 0xFF} {tx & 0xFF} {ty & 0xFF} {frames} {delay}");
    }

    /// <summary>PoD <c>tpov_00a1:27fa</c>, a missile's flight (<see cref="PodAimRules.Missile"/>): every picture, sound and
    /// flight call in order.</summary>
    [FixtureFact("player-aim-missile.json")]
    public void The_missile_flight_matches_pod_tpov_00a1_27fa()
    {
        var bad = new List<string>();
        int n = 0;
        foreach (var k in Load("player-aim-missile.json").GetProperty("cases").EnumerateArray())
        {
            n++;
            var sq = k.GetProperty("squares").EnumerateArray().Select(v => (v[0].GetInt32(), v[1].GetInt32())).ToList();
            var a = new EclCharacter(new byte[0x1FE], 0x1FE, CreatureLayout.Pod);
            var d = new EclCharacter(new byte[0x1FE], 0x1FE, CreatureLayout.Pod);
            var host = new MissileHost(k);
            PodAimRules.Missile(host, a, d, (byte)k.GetProperty("type").GetInt32(), c => ReferenceEquals(c, a) ? sq[0] : sq[1]);
            var want = WantLog(k);
            if (!want.SequenceEqual(host.Log))
                bad.Add($"case {n}: want [{string.Join("; ", want)}], got [{string.Join("; ", host.Log)}]");
        }
        Assert.True(bad.Count == 0, $"{bad.Count} of {n}:\n" + string.Join('\n', bad.Take(8)));
    }

    private sealed class RayHost(JsonElement k, List<EclCharacter> all, Fight fight) : IPodRayHost
    {
        public List<string> Log { get; } = [];
        private readonly Dictionary<string, int> _at = [];
        private int Who(EclCharacter? c) => c is null ? -1 : all.IndexOf(c);
        private int Next(string what)
        {
            var q = k.GetProperty(what);
            int at = _at.GetValueOrDefault(what);
            _at[what] = at + 1;
            return q[Math.Min(at, q.GetArrayLength() - 1)].GetInt32();
        }
        public bool Search(EclCharacter c, bool newTarget)
        {
            Log.Add($"search {Who(c)} 255 0 {(newTarget ? 1 : 0)} 0");
            int t = Next("targets");
            if (t >= 0)
                fight.Record(c).Other = all[t];
            return t >= 0;
        }
        public int Distance(EclCharacter c, EclCharacter? target) { Log.Add($"dist {Who(c)} {Who(target)}"); return Next("dist"); }
        public void Message(EclCharacter c, int ray) => Log.Add($"msg {Who(c)} 10 1");
        public void Picture(byte n) => Log.Add($"picture {n}");
        public void Fly(int fx, int fy, int tx, int ty, byte frames, byte delay) =>
            Log.Add($"fly {fx & 0xFF} {fy & 0xFF} {tx & 0xFF} {ty & 0xFF} {frames} {delay}");
        public bool Save(EclCharacter t, byte type, byte modifier) { Log.Add($"save {Who(t)} {type} {modifier}"); return Next("save") != 0; }
        public void Afflict(EclCharacter t, byte status, int ray) => Log.Add($"status {Who(t)} {status}");
        public int Dice(byte n, byte sides) { Log.Add($"dice {n} {sides}"); return k.GetProperty("dice").GetInt32(); }
        public void Damage(EclCharacter t, int damage) => Log.Add($"damage {Who(t)} {damage & 0xFF} 0 0");
        public void Cast(int spell, ref byte done) => Log.Add($"cast {spell} 1 1 {done}");
        public void Element(byte mask) { }
        public void Spell(byte spell) { }
    }

    /// <summary>PoD <c>tpov_00a1:4c33</c>, the eye rays with PoD <c>tpov_00a1:4aee</c> and PoD <c>tpov_00a1:4a85</c> (<see cref="PodRays.Rays"/>):
    /// every call in order (the sight walk PoD <c>tpov_0130:03ec</c> on the case's arena decides the cast's flag),
    /// DS:A7D2, DS:A7D5 and the creature's target after.</summary>
    [FixtureFact("player-aim-rays.json")]
    public void The_eye_rays_match_pod_tpov_00a1_4c33()
    {
        var bad = new List<string>();
        int n = 0;
        foreach (var k in Load("player-aim-rays.json").GetProperty("cases").EnumerateArray())
        {
            n++;
            var a = k.GetProperty("arena");
            var terrain = new byte[66 * CombatTables.TerrainEntrySize];
            Convert.FromHexString(a.GetProperty("terrain").GetString()!).CopyTo(terrain, 0);
            var map = new CombatMap(new CombatTables(terrain, new byte[64], new byte[16], new byte[16], new byte[4], new byte[8],
                new byte[8], new byte[60])) { PodIconCells = PodIcons };
            byte ground = (byte)a.GetProperty("ground").GetInt32();
            for (int x = 0; x < CombatArena.Width; x++)
                for (int y = 0; y < CombatArena.Height; y++)
                    map.Arena[x, y] = ground;
            foreach (var sq in a.GetProperty("squares").EnumerateArray())
                map.Arena[sq[0].GetInt32(), sq[1].GetInt32()] = (byte)sq[2].GetInt32();
            var memory = new EclMemory(profile: EclProfiles.Pod110) { Party = new EclParty { CurrentIndex = 0 } };
            var all = new List<EclCharacter>();
            int i = 0;
            foreach (var sq in k.GetProperty("squares").EnumerateArray())
            {
                i++;
                var c = new EclCharacter(new byte[0x1FE], 0x1FE, CreatureLayout.Pod);
                all.Add(c);
                memory.Party.Members.Add(c);
                map.SetSlotCreature(i, c);
                map.SetSlotPosition(i, sq[0].GetInt32(), sq[1].GetInt32());
                map.SetSlotSize(i, 1);
            }
            map.SlotCount = i;
            map.Rebuild();
            var fight = new Fight(memory, new EncounterState(), new BaseItemTable(new byte[16 * 128]), new TurboPascalRandom(0).Next,
                new EndActionsController(), map, new NoTriggers()) { Program = FightProgram.Cotab };
            var host = new RayHost(k, all, fight);
            var globals = PodRays.Rays(host, fight, map, all[0]);
            var want = WantLog(k);
            string wantEnd = $"{k.GetProperty("a7d2").GetInt32()} {k.GetProperty("a7d5").GetInt32()} {k.GetProperty("target").GetInt32()}";
            string gotEnd = $"{globals.A7D2} {globals.A7D5 ?? 0xCC} {all.IndexOf(fight.Record(all[0]).Other!)}";
            if (wantEnd != gotEnd || !want.SequenceEqual(host.Log))
            {
                int at = 0;
                while (at < want.Count && at < host.Log.Count && want[at] == host.Log[at])
                    at++;
                bad.Add($"case {n}: want {wantEnd}, got {gotEnd}; from {at}: want [{string.Join("; ", want.Skip(at).Take(4))}] " +
                        $"got [{string.Join("; ", host.Log.Skip(at).Take(4))}]");
            }
        }
        Assert.True(bad.Count == 0, $"{bad.Count} of {n}:\n" + string.Join('\n', bad.Take(8)));
    }

    private sealed class AltXHost(List<EclCharacter> all) : IPodAltXHost
    {
        public List<string> Log { get; } = [];
        public void Message() => Log.Add("msg");
        public void AfterAction(EclCharacter c) => Log.Add($"after {all.IndexOf(c)}");
        public void Draw(int x, int y, int mode, int dir) => Log.Add($"draw {x & 0xFF} {y & 0xFF} {mode} {dir}");
    }

    /// <summary>PoD <c>tpov_00a1:3d7e</c>, Alt-X in a fight (<see cref="PodAimRules.AltX"/>): the answer, every creature's
    /// in play, status and slot size after, the calls in order. Cases with an enemy that has no slot (the program then
    /// writes the slot count, not copied: decided s51) are left out.</summary>
    [FixtureFact("player-aim-altx.json")]
    public void Alt_x_matches_pod_tpov_00a1_3d7e()
    {
        var bad = new List<string>();
        int n = 0, skipped = 0;
        foreach (var k in Load("player-aim-altx.json").GetProperty("cases").EnumerateArray())
        {
            n++;
            var crs = k.GetProperty("creatures").EnumerateArray().ToList();
            if (crs.Any(c => c.GetProperty("side").GetInt32() == 1 && !c.GetProperty("slot").GetBoolean()))
            {
                skipped++;
                continue;
            }
            var map = new CombatMap(new CombatTables(new byte[66 * CombatTables.TerrainEntrySize], new byte[64], new byte[16],
                new byte[16], new byte[4], new byte[8], new byte[8], new byte[60])) { PodIconCells = PodIcons };
            map.Arena.Bytes[2] = (byte)k.GetProperty("view")[0].GetInt32();
            map.Arena.Bytes[3] = (byte)k.GetProperty("view")[1].GetInt32();
            var memory = new EclMemory(profile: EclProfiles.Pod110) { Party = new EclParty { CurrentIndex = 0 } };
            var all = new List<EclCharacter>();
            for (int i = 0; i < crs.Count; i++)
            {
                var rec = new byte[0x1FE];
                rec[PodFightRecord.Side] = (byte)crs[i].GetProperty("side").GetInt32();
                rec[PodFightRecord.InPlay] = 1;
                var c = new EclCharacter(rec, 0x1FE, CreatureLayout.Pod);
                all.Add(c);
                memory.Party.Members.Add(c);
                if (crs[i].GetProperty("slot").GetBoolean())
                    map.SetSlotCreature(i + 1, c);
                map.SetSlotPosition(i + 1, crs[i].GetProperty("x").GetInt32(), crs[i].GetProperty("y").GetInt32());
                map.SetSlotSize(i + 1, 1);
            }
            map.SlotCount = crs.Count;
            var fight = new Fight(memory, new EncounterState(), new BaseItemTable(new byte[16 * 128]), new TurboPascalRandom(0).Next,
                new EndActionsController(), map, new NoTriggers()) { Program = FightProgram.Cotab };
            var host = new AltXHost(all);
            bool got = PodAimRules.AltX(host, fight, map, k.GetProperty("right").GetBoolean());
            string want = $"{k.GetProperty("result").GetInt32()} " +
                string.Join(' ', k.GetProperty("after").EnumerateArray().Select(v => $"{v[0]}/{v[1]}/{v[2]}"));
            string have = $"{(got ? 1 : 0)} " + string.Join(' ', all.Select((c, i) =>
                $"{c.Record[PodFightRecord.InPlay]}/{c.Record[PodFightRules.Status]}/{map.SlotSize(i + 1)}"));
            if (want != have || !WantLog(k).SequenceEqual(host.Log))
                bad.Add($"case {n}: want {want} [{string.Join("; ", WantLog(k))}], got {have} [{string.Join("; ", host.Log)}]");
        }
        Assert.True(bad.Count == 0, $"{bad.Count} of {n}:\n" + string.Join('\n', bad.Take(8)));
        Assert.True(n - skipped > 200, $"{n} cases, {skipped} left out");
    }
}

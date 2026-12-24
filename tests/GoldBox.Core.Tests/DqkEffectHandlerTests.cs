using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Nodes;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Dqk;

namespace GoldBox.Core.Tests;

/// <summary>
/// The Dark Queen of Krynn's effect handlers (ids 1 to 215 but 91, 117 and 124) against the program: tools/scripts/dqk_effects_oracle.py runs
/// each routine of the handler table on made-up creatures and writes down every call out of the unit with its arguments and its answer; here
/// ours gets the same creatures and the same answers, and has to make the same calls in the same order and leave the same cells, records,
/// combat records, items and lists. The program's slips stay in (<see cref="DqkEffects.Faithful"/>).
/// <para><c>EffectHandlers.MirrorAsProgram</c> and <c>DqkAuraksAsProgram</c> are switches of the layer above (Pools' shared Mirror Image and the class
/// lists); the handlers are called here by their number, so neither is asked.</para>
/// </summary>
public sealed class DqkEffectHandlerTests
{
    private const string Fixture = "tests/fixtures-private/dqk/program-v1.1/effects.json.gz";
    private const int Creatures = 5, NewItem = 9;

    private static readonly string? Path_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            string p = Path.Combine(d.FullName, Fixture);
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (Path_ is null)
                Skip = $"needs {Fixture} (tools/scripts/dqk_effects_oracle.py)";
        }
    }

    /// <summary>Ids the oracle leaves out: routines of the spell and the combat unit (DqkRayHandlerTests).</summary>
    private static readonly int[] Elsewhere = [91, 117, 124];

    // ---- the form of a case --------------------------------------------------------------------------------------

    /// <summary>What all cases share: the texts, the spell rows (22 bytes each), the class bits and the item types.</summary>
    private sealed record Shared(Dictionary<string, string> Strings, byte[] Spells, byte[] ClassBits, byte[] Types)
    {
        public static Shared From(JsonNode root) => new(
            root["strings"]!.AsObject().ToDictionary(p => p.Key, p => p.Value!.GetValue<string>()),
            Convert.FromHexString(root["spells"]!.GetValue<string>()), Convert.FromHexString(root["classBits"]!.GetValue<string>()),
            Convert.FromHexString(root["types"]!.GetValue<string>()));

        public byte Spell(int spell, int field) => 22 * spell + field is var i && i < Spells.Length ? Spells[i] : (byte)0;
    }

    /// <summary>The oracle's CELLS, in its order.</summary>
    private static readonly string[] Cells =
    [
        "B2E7", "B181", "BEBD", "B182", "B184", "AE55", "B7F4", "BEC5", "AE66", "AE4C", "BCDF", "B2EF", "B1C6", "AE61", "C2DE", "C280", "AE57", "B2EA",
        "B7F2", "B7F3", "B7F5", "B7FB", "B257", "C6F2", "C6F3", "C2EB",
    ];

    /// <summary>The oracle's ITEM_FIELDS (her + 0x28, 2A, 2B, 30, 31, 32, 34, 37, 38) in Pools' 63-byte form.</summary>
    private static readonly int[] ItemFields = [0x2E, 0x30, 0x31, 0x32, 0x33, 0x34, 0x36, 0x3D, 0x3E];

    /// <summary>Her combat record's + 0, 1, 2, 3, 7, 0x11 in Pools' form.</summary>
    private static readonly int[] FightFields = [0, 1, 2, 3, 5, 0x0F];

    private sealed class Mismatch(string what) : Exception(what);

    /// <summary>A case set up for ours, answering both interfaces from the program's log.</summary>
    private sealed class Replay : IPodEffectCalls, IDqkEffectCalls
    {
        private readonly Shared _shared;
        private readonly JsonNode _case;
        private readonly JsonArray _log;
        private readonly Dictionary<string, int> _in = [];
        private readonly byte[] _found = new byte[9];
        private readonly byte[]?[] _hand = new byte[]?[Creatures];
        private readonly Dictionary<string, List<string>> _blasts = [];
        private List<EclCharacter?> _targets = [];
        private int _at;

        public int Id { get; }
        public EclCharacter[] C { get; } = new EclCharacter[Creatures];
        public PodCombat[] Fight { get; } = new PodCombat[Creatures];
        public byte[][] Pool { get; }
        public byte[] Node { get; }
        public PodEffects Fx { get; }
        public DqkEffects Unit { get; }

        public Replay(Shared shared, JsonNode k)
        {
            (_shared, _case, _log) = (shared, k, k["log"]!.AsArray());
            Id = Int(k["id"]);
            for (int i = 0; i < Cells.Length; i++)
                _in[Cells[i]] = Int(k["cells"]![i]);
            Pool = k["pool"]!.AsArray().Select(p => Item(p!.AsArray())).ToArray();
            var creatures = k["creatures"]!.AsArray();
            for (int i = 0; i < Creatures; i++)
            {
                var record = new byte[DqkRecord.Size];
                foreach (var (at, v) in creatures[i]!["rec"]!.AsObject())
                    record[int.Parse(at)] = (byte)Int(v);
                C[i] = new EclCharacter(record, DqkRecord.Size, CreatureLayout.Dqk) { Name = DqkRecord.Name(record) };
                foreach (var item in creatures[i]!["items"]!.AsArray())
                    C[i].Items.Add(Pool[Int(item)]);
                _hand[i] = creatures[i]!["hand"] is { } hand ? Pool[Int(hand)] : null;
                var fight = new byte[PodCombatRecord.Size];
                for (int b = 0; b < 4; b++)
                    fight[b] = (byte)Int(creatures[i]!["fight"]![b]);
                (fight[5], fight[6]) = (9, 3); // her + 7 and + 8
                Fight[i] = new PodCombat(fight);
            }
            for (int i = 0; i < Creatures; i++)
                Fight[i].Target = creatures[i]!["other"] is { } other ? C[Int(other)] : null;
            if (Id == 127) // its node is the item
            {
                Node = new byte[0x3F];
                Node[0x3D] = (byte)Int(k["effect"]);
            }
            else
            {
                Node = new byte[9];
                for (int i = 0; i < 5; i++)
                    Node[i] = (byte)Int(k["node"]![i]);
            }
            Fx = new PodEffects(this)
            {
                Current = C[Int(k["current"])], CombatOf = c => Fight[Slot(c)], WeaponOf = c => _hand[Slot(c)], ItemsOf = c => c.Items,
                ItemTable = shared.Types[7..], ClassTable = shared.ClassBits, Party = () => C,
                SaveRoll = In("B2E7"), PendingEffect = In("B181"), ElementMask = In("BEBD"), Lock = In("B184"), Damage = (short)_in["AE55"], AttackRoll = In("BEC5"),
                TargetBlocked = In("AE66"), CellAE8D = In("AE4C"), CellAED7 = In("B2EF"), Morale = In("C2DE"), MultiTarget = In("C280"), Mode = In("AE57"),
                Spell = In("B2EA"), SaveType = In("C2EB"), UnsignedPlus = true,
            };
            Fx.SetCell(0xA7D6, In("B7F4"));
            Fx.SetCell(0xA7D4, In("B1C6"));
            Fx.SetCell(0xA7D3, In("AE61"));
            Fx.SetCell(0xA7E7, In("B182"));
            Unit = new DqkEffects(Fx, this) { Faithful = true, HitsMade = In("BCDF"), AttackPhase = In("B2EF") };
        }

        private byte In(string cell) => (byte)_in[cell];

        private static byte[] Item(JsonArray fields)
        {
            var item = new byte[0x3F];
            for (int f = 0; f < ItemFields.Length; f++)
                item[ItemFields[f]] = (byte)Int(fields[f]);
            return item;
        }

        /// <summary>As EffectHandlers.PodRun sends an id: hers to her unit, Pools' to Pools', the emptied ones and the flags nowhere.</summary>
        public void Run()
        {
            byte id = (byte)Id;
            bool removed = Int(_case["removed"]) != 0;
            if (EffectHandlers.DqkFlags.Contains(id) || EffectHandlers.DqkEmptied.Contains(id))
                return;
            if (id > 127 || DqkEffects.Changed.Contains(id))
            {
                if (!Unit.Run(id, C[0], Node, removed))
                    throw new Mismatch("no routine");
                return;
            }
            Fx.Handler(id, C[0], Node, removed);
            if (Fx.Diagnostics.Count > 0)
                throw new Mismatch(string.Join("; ", Fx.Diagnostics));
        }

        // ---- the calls
        private int Slot(EclCharacter c) => Array.IndexOf(C, c) is >= 0 and var i ? i : throw new Mismatch("a creature from nowhere");
        private string Who(EclCharacter? c) => c is null ? "nil" : "c" + Slot(c);
        private string Thing(byte[]? b) => b is null ? "nil" : ReferenceEquals(b, Node) ? "node" : ReferenceEquals(b, _found) ? "found"
            : Array.FindIndex(Pool, p => ReferenceEquals(p, b)) is >= 0 and var i ? "i" + i : "?";

        /// <summary>The next call of the program is this one with these arguments; its log entry.</summary>
        private JsonArray Next(string name, params object?[] args)
        {
            string got = name + "(" + string.Join(", ", args.Select(a => a switch
            {
                EclCharacter c => Who(c), byte[] b => Thing(b), PodText t => "'" + Text(t) + "'", null => "nil", string s => s, _ => Convert.ToInt32(a).ToString(),
            })) + ")";
            if (_at >= _log.Count)
                throw new Mismatch($"call {_at}: the program makes no more, ours {got}");
            var entry = _log[_at++]!.AsArray();
            int text = Array.FindIndex(args, a => a is PodText);
            string want = entry[0]!.GetValue<string>() + "(" + string.Join(", ", entry.Skip(1).Take(args.Length).Select((a, i) =>
                i == text ? "'" + a!.GetValue<string>() + "'" : a is JsonValue v && v.TryGetValue(out string? s) ? s : a?.ToJsonString() ?? "nil")) + ")";
            if (want != got)
                throw new Mismatch($"call {_at - 1}: the program {want}, ours {got}");
            return entry;
        }

        private int Ask(string name, params object?[] args) => Int(Next(name, args)[1 + args.Length]);

        /// <summary>A line as the program puts it together: the pieces up to and after their %s (DqkTextCatalog does the same for play).</summary>
        private string Text(PodText t) => string.Concat(t.Key.Split('+').Select(Piece));

        private string Piece(string p)
        {
            if (p.StartsWith('='))
                return p[1..];
            bool hers = p.StartsWith("dqk:", StringComparison.Ordinal), tail = p.EndsWith(".1", StringComparison.Ordinal);
            var (place, skip) = hers ? (p.Substring(4, 4), 0)
                : DqkTextCatalog.PodHandlerLines.TryGetValue(p, out var x) ? (x.Place.ToString("x4"), x.Skip) : throw new Mismatch("no place for the line " + p);
            string s = _shared.Strings.TryGetValue(place, out var line) ? line[skip..] : throw new Mismatch("the fixture has no line " + place);
            int hole = s.IndexOf("%s", StringComparison.Ordinal);
            return tail ? s[(hole + 2)..] : hole < 0 ? s : s[..hole];
        }

        private List<EclCharacter?> Found(JsonNode? list) => list!.AsArray().Select(i => (EclCharacter?)C[Int(i)]).ToList();

        // Pools' interface
        public byte Dice(byte count, byte sides) => (byte)Ask("dice", count, sides);
        public byte Dice2(byte count, byte sides)
        {
            Fx.SetCell(0xA7D6, count); // 0x0868E writes DS:B7F4
            return (byte)Ask("dice2", count, sides);
        }
        public bool Save(EclCharacter c, byte type, byte modifier) => Ask("save", c, type, modifier) != 0;
        public void RemoveEffect(EclCharacter c, byte id, byte[]? node) => Next("remove", c, id, node);
        public void AddEffect(EclCharacter c, byte id, ushort duration, byte param, byte removal) => Next("add", c, id, duration, param, removal);
        public void AddEffectText(EclCharacter c, byte id, ushort duration, byte param, byte removal, byte a, byte b, PodText text) =>
            Next("give", c, id, duration, param, removal, a, b, text);
        public void Damage(EclCharacter c, ushort damage, byte reduction, byte saved)
        {
            var after = Next("damage", c, damage, reduction, saved)[5]!; // what the emulated one did to the creature
            Fx.Damage = (short)Int(after[0]);
            c.Hp = Int(after[1]);
            c.Record[0x18B] = (byte)Int(after[2]);
            c.Record[0x64] = (byte)Int(after[3]);
        }
        public void CallHandler(byte id, EclCharacter c, byte[]? node, byte removed) => Next("call", id, c, node, removed);
        public bool Heal(EclCharacter c, byte amount, byte flag) => Ask("heal", c, amount, flag) != 0;
        public void CombatLine(EclCharacter c, byte a, PodText text) => Next("line", c, a, text);
        public byte[]? FindEffect(EclCharacter c, byte id)
        {
            var entry = Next("has", c, id);
            Array.Clear(_found);
            (_found[0], _found[3]) = (id, (byte)Int(entry[4]));
            return Int(entry[3]) != 0 ? _found : null;
        }
        public byte[]? FindAmmo(EclCharacter c) => Next("ammo", c)[2]!.GetValue<string>() is var i && i == "nil" ? null : Pool[int.Parse(i[1..])];
        public void Recalc(EclCharacter c) => Next("recalc", c);
        public void EndActions(EclCharacter c) => Next("end", c);
        public void CountTeams() => Next("teams");
        public void Message(EclCharacter c, PodText text, byte row, byte pause) => Next("message", c, text, row, pause);
        public void EffectMessage(EclCharacter c, byte flag, PodText text) => Next("effect", c, flag, text);
        public void HealedMessage(EclCharacter c) => Next("healed", c);
        public void Panel(EclCharacter c) => Next("panel", c);
        public void Status(EclCharacter c, byte isCurrent) => Next("status", c, isCurrent);
        public void ForgetSpell(EclCharacter c, byte spell) => Next("forget", c, spell);
        public byte Distance(EclCharacter a, EclCharacter b) => (byte)Ask("distance", a, b);
        public byte StrengthBonus(EclCharacter c) => (byte)Ask("strength", c);
        public byte Roll1276(EclCharacter c, byte n) => (byte)Ask("level", c, n);
        public void WindowText(byte a, byte b, byte d, byte e, byte f, byte g, byte h, PodText text) => Next("window", a, b, d, e, f, g, h, text);
        public void RemoveItem(EclCharacter c, byte[] item)
        {
            Next("drop", c, item);
            c.Items.Remove(item);
        }
        public void AddItem(EclCharacter c, byte[] item)
        {
            Next("take", c, "[" + string.Join(",", ItemFields.Select(f => item[f])) + "]");
            item.CopyTo(Pool[NewItem], 0); // 0x0B08A puts a copy at the end of the list
            c.Items.Add(Pool[NewItem]);
        }
        public void ReadyItem(byte[] item) => Next("ready", item);
        public int LevelXp(EclCharacter c, byte level, byte cls) => Ask("xp", c, level, cls);
        public void LevelLost(EclCharacter c, byte classByte, byte classes, byte z) => Next("lost", c, classByte, classes, z);
        public void ClassRecalc(EclCharacter c) => Next("class", c);
        public byte MapX(EclCharacter c) => c == C[0] ? (byte)Int(_case["square"]![0]) : throw new Mismatch("only the carrier's square is known");
        public byte MapY(EclCharacter c) => c == C[0] ? (byte)Int(_case["square"]![1]) : throw new Mismatch("only the carrier's square is known");
        public void Delay() { } // answered, not written down, as every picture and wait
        public void ClearMessages() { }
        public void IconFlash(byte n) { }
        public void Ray(ushort x1, ushort y1, ushort x2, ushort y2, byte a, byte b) { }
        // of Pools' own routines that no id of hers runs
        public byte Side(EclCharacter c) => throw new Mismatch("Side: Pools' gazes are not hers");
        public byte MapIcon(EclCharacter c) => throw new Mismatch("MapIcon: Pools' 77 and 107 are not hers");
        public void DrawIcon(byte x, byte y, ushort a, byte b, byte icon) => throw new Mismatch("DrawIcon: Pools' 77 and 107 are not hers");
        EclCharacter? IPodEffectCalls.Pick(byte a, byte b, bool intoB16C) => throw new Mismatch("Pick: Pools' gazes are not hers");

        // hers
        public bool HasCombat(EclCharacter c) => true;
        public IReadOnlyList<EclCharacter?> Near(EclCharacter c, byte range, byte size) => Found(Next("near", c, range, size)[4]);
        public bool StandUp(EclCharacter c, byte hp, PodText text) => Ask("stand", c, hp, text) != 0;
        public void LeaveMap(EclCharacter c) => Next("leave", c);
        public void DeathBlasts() => Next("blasts");
        public void AcidPool(int x, int y, EclCharacter c) => Next("acid", x, y, c);
        public bool PlainFloor(int x, int y) =>
            _case["floor"]!.AsArray().Any(f => Int(f) == (x - Int(_case["square"]![0]) + 1) * 10 + y - Int(_case["square"]![1]) + 1);
        public byte Random(byte n) => (byte)Ask("random", n);
        public byte Index(EclCharacter c) => (byte)Ask("index", c);
        public EclCharacter? Combatant(byte index) => index is >= 1 and <= Creatures ? C[index - 1] : null;
        public byte MovementCount(EclCharacter c) => (byte)Ask("movement", c);
        public void Attack(EclCharacter c, EclCharacter target) => target.Record[0x18B] = (byte)Ask("attack", c, target);
        public void LoseWeapon(EclCharacter owner, byte[] weapon) // 0x508AA: unreadied, copied to the pool, off the list, the hand empty
        {
            Next("ready", weapon);
            Next("drop", owner, weapon);
            owner.Items.Remove(weapon);
            _hand[Slot(owner)] = null;
        }
        public bool Pick(byte spell)
        {
            var entry = Next("pick", spell);
            _targets = Found(entry[3]);
            return Int(entry[2]) != 0;
        }
        public void Cone(EclCharacter c, byte width, byte length) => _targets = Found(Next("cone", c, width, length)[4]);
        public IReadOnlyList<EclCharacter?> Targets => _targets;
        public void Fly(EclCharacter c) { }
        /// <summary>0x249BF is answered without a log entry in the first run; one that has it is compared.</summary>
        public void Burst(EclCharacter c, byte rings, byte set)
        {
            if (_log.Any(e => e![0]!.GetValue<string>() == "burst") || _case["bursts"] is not null)
                Next("burst", MapX(c), MapY(c), rings, (byte)(set + 2), (byte)12); // her sets are 2 higher
        }
        public sbyte StrengthToHit(EclCharacter c) => (sbyte)Ask("hit", c);
        public sbyte MissileToHit(EclCharacter c) => (sbyte)Ask("missile", c);
        public byte SpellClass(byte spell) => _shared.Spell(spell, 0);
        public byte SpellLevel(byte spell) => _shared.Spell(spell, 2);
        public byte SpellSave(byte spell) => _shared.Spell(spell, 0x0A);
        public byte SpellOffensive(byte spell) => (byte)(_shared.Spell(spell, 0x13) | _shared.Spell(spell, 0x14));
        public byte SideCount(int side) => In(side == 0 ? "B7F2" : "B7F3");
        public IReadOnlyList<EclCharacter> Everybody => C;
        public bool CountingPlayer => In("B7F5") != 0;
        public bool Resting => In("B7FB") != 0;
        public int MoonPhase(EclCharacter c) => Int(_case["moon"]![c.Record[0x19D]]);
        public bool InDeathBlast => (In("B257") | In("C6F2") | In("C6F3")) != 0;
        public void QueueDeathBlast(byte effect, EclCharacter c) =>
            (_blasts.TryGetValue(effect.ToString(), out var l) ? l : _blasts[effect.ToString()] = []).Add(Who(c));

        // ---- what is left behind
        /// <summary>Every difference between what the program left and what ours did.</summary>
        public IEnumerable<string> Differences()
        {
            if (_at < _log.Count)
                yield return $"call {_at}: the program {_log[_at]!.ToJsonString()}, ours none";
            for (int i = 0; i < Cells.Length; i++)
                if (Int(_case["after"]![i]) is var want && Cell(Cells[i]) is var got && want != got)
                    yield return $"DS:{Cells[i]} {_in[Cells[i]]}: the program {want}, ours {got}";
            if (_case["third"]!.GetValue<string>() is var third && third != Who(Fx.Other))
                yield return $"DS:BCE3: the program {third}, ours {Who(Fx.Other)}";
            if (_case["nodeAfter"] is JsonArray node)
                for (int i = 0; i < node.Count; i++)
                    if (Int(node[i]) != Node[i])
                        yield return $"effect record + {i}: the program {Int(node[i])}, ours {Node[i]}";
            for (int i = 0; i < Creatures; i++)
            {
                var was = _case["creatures"]![i]!["rec"]!.AsObject();
                var now = _case["out"]![i]!;
                for (int at = 0x10; at < DqkRecord.Size; at++)
                {
                    int want = Int(now["rec"]![at.ToString()] ?? was[at.ToString()]);
                    if (at is < 0x40 or > 0x43 && want != C[i].Record[at]) // the pointers
                        yield return $"c{i} record 0x{at:X} {Int(was[at.ToString()])}: the program {want}, ours {C[i].Record[at]}";
                }
                string items = string.Join(",", now["items"]!.AsArray().Select(x => x!.GetValue<string>())), mine = string.Join(",", C[i].Items.Select(Thing));
                if (items != mine)
                    yield return $"c{i} items: the program {items}, ours {mine}";
                string hand = now["hand"]?.GetValue<string>() ?? "nil";
                if (hand != Thing(_hand[i]))
                    yield return $"c{i} hand: the program {hand}, ours {Thing(_hand[i])}";
                for (int f = 0; f < FightFields.Length; f++)
                    if (Int(now["fight"]![f]) != Fight[i][FightFields[f]])
                        yield return $"c{i} combat record + {FightFields[f]} (Pools' form): the program {Int(now["fight"]![f])}, ours {Fight[i][FightFields[f]]}";
                string other = now["other"]?.GetValue<string>() ?? "nil";
                if (other != Who(Fight[i].Target))
                    yield return $"c{i} opponent: the program {other}, ours {Who(Fight[i].Target)}";
            }
            for (int i = 0; i < Pool.Length; i++)
                for (int f = 0; f < ItemFields.Length; f++)
                    if (Int(_case["poolAfter"]![i]![f]) != Pool[i][ItemFields[f]])
                        yield return $"i{i} + 0x{ItemFields[f]:X} (Pools' form): the program {Int(_case["poolAfter"]![i]![f])}, ours {Pool[i][ItemFields[f]]}";
            string lists = string.Join(";", _case["blasts"]!.AsObject().Select(b => b.Key + ":" + string.Join(",", b.Value!.AsArray().Select(x => x?.GetValue<string>() ?? "nil"))));
            string queued = string.Join(";", _blasts.Select(b => b.Key + ":" + string.Join(",", b.Value)));
            if (lists != queued)
                yield return $"waiting blasts: the program {lists}, ours {queued}";
        }

        private int Cell(string name) => name switch
        {
            "B2E7" => Fx.SaveRoll, "B181" => Fx.PendingEffect, "BEBD" => Fx.ElementMask, "B182" => Fx.Cell(0xA7E7), "B184" => Fx.Lock, "AE55" => (ushort)Fx.Damage,
            "B7F4" => Fx.Cell(0xA7D6), "BEC5" => Fx.AttackRoll, "AE66" => Fx.TargetBlocked, "AE4C" => Fx.CellAE8D, "BCDF" => Unit.HitsMade, "B2EF" => Unit.AttackPhase,
            "B1C6" => Fx.Cell(0xA7D4), "AE61" => Fx.Cell(0xA7D3), "C2DE" => Fx.Morale, "C280" => Fx.MultiTarget, "AE57" => Fx.Mode, "B2EA" => Fx.Spell, "C2EB" => Fx.SaveType,
            _ => _in[name], // ours can't change it
        };
    }

    private static int Int(JsonNode? n) => n is null ? 0 : n.GetValue<int>();

    /// <summary>What differs in a case; nothing: ours did what the program did.</summary>
    private static List<string> Compare(Shared shared, JsonNode k)
    {
        try
        {
            var r = new Replay(shared, k);
            r.Run();
            return r.Differences().ToList();
        }
        catch (Mismatch m)
        {
            return [m.Message];
        }
        catch (Exception e) when (e is NullReferenceException or InvalidOperationException or IndexOutOfRangeException)
        {
            return ["ours failed: " + e.GetType().Name + " " + e.StackTrace?.Split('\n')[0].Trim()];
        }
    }

    // ---- the program's run ---------------------------------------------------------------------------------------

    /// <summary>NOT PROVED: some cases of these differ (3 has none), each followed to a fault of the script.</summary>
    private static readonly int[] Waiting = [3, 23, 70, 77, 86, 101, 102, 107, 129, 131, 136, 147, 186, 201, 206, 212];

    /// <summary>Every case of the oracle. Set DQK_EFFECTS_REPORT to a file to get all differences instead of the first lines.</summary>
    [OracleFact]
    public void Every_handler_does_what_the_program_does()
    {
        using var file = new GZipStream(File.OpenRead(Path_!), CompressionMode.Decompress);
        var root = JsonNode.Parse(file)!;
        Assert.Equal(Cells, root["cells"]!.AsArray().Select(c => c!.GetValue<string>()));
        var shared = Shared.From(root);
        var run = new SortedDictionary<int, int>();
        var wrong = new SortedDictionary<int, List<string>>();
        int n = 0;
        foreach (var k in root["cases"]!.AsArray())
        {
            int id = Int(k!["id"]);
            run[id] = run.GetValueOrDefault(id) + 1;
            if (Compare(shared, k) is { Count: > 0 } d)
                (wrong.TryGetValue(id, out var l) ? l : wrong[id] = []).Add($"{id} case {n}: " + string.Join(" | ", d.Take(6)));
            n++;
        }
        if (Environment.GetEnvironmentVariable("DQK_EFFECTS_REPORT") is { Length: > 0 } report)
            File.WriteAllLines(report, run.Select(p => $"{p.Key}: {p.Value} cases, {(wrong.TryGetValue(p.Key, out var w) ? w.Count : 0)} differ").Concat(wrong.SelectMany(w => w.Value)));
        // these wait for a new run of the script (docs/plan/lanes/s239-E.md): any other id must match in every case, and one of these that has begun to
        // match, or has got its cases, has to leave the list
        var settled = Waiting.Where(id => run.ContainsKey(id) && !wrong.ContainsKey(id)).ToList();
        Assert.True(settled.Count == 0, "no longer waiting: " + string.Join(" ", settled));
        foreach (int id in Waiting)
            wrong.Remove(id);
        Assert.True(wrong.Count == 0, $"{wrong.Count} ids of {run.Count} differ: {string.Join(" ", wrong.Select(w => $"{w.Key}({w.Value.Count}/{run[w.Key]})"))}\n" +
            string.Join("\n", wrong.Select(w => w.Value[0]).Take(12)));
        // every id of the table was run: one the oracle dropped would else pass unseen
        var missing = Enumerable.Range(1, EffectHandlers.DqkLastEffect).Except(Elsewhere).Except(run.Keys).Except([128, 144, 157]).Except(Waiting); // no entry in the handler table
        Assert.True(!missing.Any(), "no case of ids " + string.Join(" ", missing));
    }

    // ---- the harness itself, on cases made by hand ----------------------------------------------------------------

    /// <summary>A case in the oracle's form in which nothing happens: five creatures, c0 against c1, c1 the current one.</summary>
    private static JsonObject Blank(int id)
    {
        var k = new JsonObject
        {
            ["id"] = id, ["removed"] = 0, ["node"] = new JsonArray(id, 0, 0, 1, 1), ["cells"] = Numbers(new int[Cells.Length]), ["moon"] = Numbers([0, 0, 0, 0]),
            ["square"] = Numbers([20, 10]), ["floor"] = Numbers([11, 12]), ["current"] = 1, ["log"] = new JsonArray(), ["third"] = "nil",
        };
        k["cells"]![Array.IndexOf(Cells, "AE57")] = 5;
        var (creatures, after) = (new JsonArray(), new JsonArray());
        for (int i = 0; i < Creatures; i++)
        {
            creatures.Add(new JsonObject
            {
                ["rec"] = new JsonObject { ["127"] = 10, ["137"] = 40, ["395"] = 1, ["408"] = 20 }, ["items"] = new JsonArray(), ["hand"] = null,
                ["fight"] = Numbers([0, 0, 0, 0]), ["other"] = i == 0 ? 1 : 0,
            });
            after.Add(new JsonObject
            {
                ["rec"] = new JsonObject(), ["items"] = new JsonArray(), ["hand"] = null, ["fight"] = Numbers([0, 0, 0, 0, 9, 0]), ["other"] = i == 0 ? "c1" : "c0",
            });
        }
        k["creatures"] = creatures;
        k["out"] = after;
        k["pool"] = new JsonArray([.. Enumerable.Range(0, 12).Select(_ => (JsonNode)Numbers([1, 0, 1, 0, 0, 0, 0, 0, 0]))]);
        k["poolAfter"] = k["pool"]!.DeepClone();
        k["after"] = k["cells"]!.DeepClone();
        k["nodeAfter"] = k["node"]!.DeepClone();
        k["blasts"] = new JsonObject();
        return k;
    }

    private static JsonArray Numbers(int[] v) => new([.. v.Select(x => (JsonNode)x)]);

    private static void Log(JsonObject k, string entries) => k["log"] = JsonNode.Parse("[" + entries + "]");

    private static readonly Shared Made = new(new() { ["84ad"] = "is Ill", ["8447"] = "lets go", ["84e7"] = "takes %s" }, new byte[22 * 141], new byte[8], new byte[16 * 128]);

    /// <summary>0x4DFC2 (1, Pools' routine): morale + 5, attack roll + 1.</summary>
    private static JsonObject Bless()
    {
        var k = Blank(1);
        k["after"]![Array.IndexOf(Cells, "C2DE")] = 5;
        k["after"]![Array.IndexOf(Cells, "BEC5")] = 1;
        return k;
    }

    /// <summary>0x514B0 (170), with a 3 on the die: 0x7F = 3 x 32 + 31.</summary>
    private static JsonObject Rot()
    {
        var k = Blank(170);
        Log(k, """
            ["has","c1",50,0,2],["has","c1",215,0,4],["add","c1",215,14400,255,1,0],["dice",1,6,3],["add","c1",172,43200,127,1,0],["message","c1","is Ill",10,1,0]
            """);
        k["third"] = "c1";
        return k;
    }

    /// <summary>0x507D9 (153): c1 holds i0 and has i1 as well; the die is above its Dexterity 10 - 3.</summary>
    private static JsonObject Stuck()
    {
        var k = Blank(153);
        k["creatures"]![1]!["items"] = Numbers([0, 1]);
        k["creatures"]![1]!["hand"] = 0;
        k["out"]![1]!["items"] = new JsonArray("i1");
        Log(k, """
            ["ammo","c1","nil"],["dice",1,20,7],["distance","c1","c0",1],["message","c1","lets go",10,1,0],["ready","i0",0],["drop","c1","i0"],["panel","c1",0]
            """);
        return k;
    }

    /// <summary>0x51765 (176): the name inside the line, 178 run at once.</summary>
    private static JsonObject Seized()
    {
        var k = Blank(176);
        int hits = Array.IndexOf(Cells, "BCDF");
        k["cells"]![hits] = 2;
        k["after"]![hits] = 2;
        foreach (var (at, letter) in ((int, char)[])[(0x68, 'N'), (0x69, '1')])
            k["creatures"]![1]!["rec"]![at.ToString()] = (int)letter;
        Log(k, """
            ["has","c1",178,0,0],["has","c1",177,0,0],["has","c1",150,0,0],["message","c0","takes N1",12,1,0],["index","c1",2],["add","c1",178,0,2,0,0],
            ["call",178,"c1","nil",0,0],["dice",2,4,5],["add","c1",177,0,5,0,0],["index","c1",2],["add","c0",179,0,2,1,0]
            """);
        return k;
    }

    public static TheoryData<string> Made_cases => new("Bless", "Rot", "Stuck", "Seized");

    private static JsonObject Case(string name) => name switch { "Bless" => Bless(), "Rot" => Rot(), "Stuck" => Stuck(), _ => Seized() };

    /// <summary>The harness, not the program: cases written from the listings of the four routines run through without a difference.</summary>
    [Theory]
    [MemberData(nameof(Made_cases))]
    public void The_harness_passes_a_case_made_by_hand(string name) => Assert.Empty(Compare(Made, Case(name)));

    /// <summary>The harness sees each kind of difference: the case is changed in one place and has to fail there.</summary>
    [Theory]
    [InlineData("Rot", "log/3/3", "4", "call 4")] // another answer: another param
    [InlineData("Rot", "log/2/3", "14401", "call 2")]
    [InlineData("Rot", "log/5/2", "\"is Well\"", "is Well")]
    [InlineData("Rot", "log/5/1", "\"c2\"", "call 5")]
    [InlineData("Rot", "third", "\"nil\"", "DS:BCE3")]
    [InlineData("Bless", "after/14", "6", "DS:C2DE")]
    [InlineData("Bless", "after/18", "1", "DS:B7F2")]
    [InlineData("Bless", "out/3/rec/152", "7", "c3 record 0x98")]
    [InlineData("Bless", "nodeAfter/3", "0", "effect record + 3")]
    [InlineData("Bless", "out/2/fight/4", "0", "c2 combat record")]
    [InlineData("Bless", "out/2/other", "null", "c2 opponent")]
    [InlineData("Bless", "blasts/154", "[\"c0\"]", "waiting blasts")]
    [InlineData("Stuck", "log/4/1", "\"i1\"", "call 4")]
    [InlineData("Stuck", "out/1/items", "[\"i0\",\"i1\"]", "c1 items")]
    [InlineData("Stuck", "out/1/hand", "\"i0\"", "c1 hand")]
    [InlineData("Stuck", "poolAfter/1/3", "9", "i1 + 0x32")]
    public void The_harness_sees_a_difference(string name, string path, string value, string says)
    {
        var k = Case(name);
        JsonNode at = k;
        var steps = path.Split('/');
        foreach (string s in steps[..^1])
            at = at is JsonArray a ? a[int.Parse(s)]! : at[s]!;
        if (at is JsonArray list)
            list[int.Parse(steps[^1])] = JsonNode.Parse(value);
        else
            at[steps[^1]] = JsonNode.Parse(value);
        Assert.Contains(Compare(Made, k), d => d.Contains(says, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_harness_counts_the_calls(bool more)
    {
        var k = Rot();
        if (more)
            k["log"]!.AsArray().Add(JsonNode.Parse("""["end","c0",0]"""));
        else
            k["log"]!.AsArray().RemoveAt(5);
        Assert.Contains(Compare(Made, k), d => d.Contains(more ? "ours none" : "makes no more", StringComparison.Ordinal));
    }
}

using System.Buffers.Binary;
using System.Text;
using System.Text.Json.Nodes;

namespace GoldBox.Data.Module.Por;

/// <summary>How a field's bytes read.</summary>
public enum FieldType
{
    U8,
    S8,
    U16,
    U32,
    /// <summary>Stored as 60 − value in a byte (THAC0, AC; character-format.md "Conventions").</summary>
    Sixty,
    /// <summary>Pascal string: length byte + characters, field size = capacity + 1.</summary>
    PString,
    /// <summary>C string: characters up to a 0, field size = capacity + 1.</summary>
    CString,
    /// <summary>A byte array (field size = length).</summary>
    Bytes,
}

/// <summary>One named field of a fixed-size record. The name is a dotted JSON path.</summary>
public sealed record FieldSpec(string Name, int Offset, FieldType Type, int Size = 1);

/// <summary>
/// A table-driven decoder of a fixed-size record into a nested JSON object (dotted names become nested objects), and
/// the encoder back over a copy of the raw bytes. Fields not in the table (stale pointers, unknown bytes) are kept
/// only in the raw bytes. Encode(Decode(raw), raw) == raw for every PoR record (tested).
/// </summary>
public sealed class RecordFieldCodec(int recordSize, IReadOnlyList<FieldSpec> fields)
{
    public int RecordSize { get; } = recordSize;
    public IReadOnlyList<FieldSpec> Fields { get; } = fields;

    public JsonObject Decode(ReadOnlySpan<byte> r)
    {
        if (r.Length != RecordSize)
            throw new ArgumentException($"record is {r.Length} bytes, expected {RecordSize}");
        var root = new JsonObject();
        foreach (var f in Fields)
        {
            var span = r.Slice(f.Offset, Size(f));
            JsonNode node = f.Type switch
            {
                FieldType.U8 => JsonValue.Create((int)span[0]),
                FieldType.S8 => JsonValue.Create((int)(sbyte)span[0]),
                FieldType.U16 => JsonValue.Create((int)BinaryPrimitives.ReadUInt16LittleEndian(span)),
                FieldType.U32 => JsonValue.Create((long)BinaryPrimitives.ReadUInt32LittleEndian(span)),
                FieldType.Sixty => JsonValue.Create(60 - span[0]),
                FieldType.PString => JsonValue.Create(Latin1(span[1..(1 + Math.Min(span[0], span.Length - 1))])),
                FieldType.CString => JsonValue.Create(Latin1(CText(span))),
                FieldType.Bytes => new JsonArray([.. span.ToArray().Select(b => (JsonNode)JsonValue.Create((int)b))]),
                _ => throw new InvalidOperationException(),
            };
            Put(root, f.Name, node);
        }
        return root;
    }

    /// <summary>Writes the fields present in <paramref name="fields"/> over a copy of <paramref name="raw"/>.</summary>
    public byte[] Encode(JsonObject fields, ReadOnlySpan<byte> raw)
    {
        var r = raw.ToArray();
        foreach (var f in Fields)
        {
            if (Get(fields, f.Name) is not { } node)
                continue;
            var span = r.AsSpan(f.Offset, Size(f));
            switch (f.Type)
            {
                case FieldType.U8:
                case FieldType.S8:
                    span[0] = (byte)node.GetValue<int>();
                    break;
                case FieldType.U16:
                    BinaryPrimitives.WriteUInt16LittleEndian(span, (ushort)node.GetValue<int>());
                    break;
                case FieldType.U32:
                    BinaryPrimitives.WriteUInt32LittleEndian(span, (uint)node.GetValue<long>());
                    break;
                case FieldType.Sixty:
                    span[0] = (byte)(60 - node.GetValue<int>());
                    break;
                case FieldType.PString:
                {
                    var s = Encoding.Latin1.GetBytes(node.GetValue<string>());
                    int n = Math.Min(s.Length, span.Length - 1);
                    // Only rewrite when the text changed: the padding after the text is kept from raw. A length byte
                    // past the capacity (SotSB's MON1ITM holds unused records with leftover bytes) decodes clamped;
                    // the same text back keeps the raw bytes.
                    int held = Math.Min(span[0], span.Length - 1);
                    bool same = span[0] == n && span.Slice(1, n).SequenceEqual(s.AsSpan(0, n))
                                || held == s.Length && span.Slice(1, held).SequenceEqual(s);
                    if (!same)
                    {
                        span.Clear();
                        span[0] = (byte)n;
                        s.AsSpan(0, n).CopyTo(span[1..]);
                    }
                    break;
                }
                case FieldType.CString:
                {
                    var s = Encoding.Latin1.GetBytes(node.GetValue<string>());
                    s = s[..Math.Min(s.Length, span.Length - 1)];
                    if (!CText(span).SequenceEqual(s)) // an unchanged text keeps the bytes after its 0
                    {
                        span.Clear();
                        s.CopyTo(span);
                    }
                    break;
                }
                case FieldType.Bytes:
                {
                    var a = node.AsArray();
                    for (int i = 0; i < span.Length && i < a.Count; i++)
                        span[i] = (byte)a[i]!.GetValue<int>();
                    break;
                }
            }
        }
        return r;
    }

    private static int Size(FieldSpec f) => f.Type switch
    {
        FieldType.U16 => 2,
        FieldType.U32 => 4,
        FieldType.PString or FieldType.CString or FieldType.Bytes => f.Size,
        _ => 1,
    };

    /// <summary>The text of a C string field: at most its capacity.</summary>
    private static ReadOnlySpan<byte> CText(ReadOnlySpan<byte> field)
    {
        int end = field[..^1].IndexOf((byte)0);
        return end < 0 ? field[..^1] : field[..end];
    }

    private static string Latin1(ReadOnlySpan<byte> b) => Encoding.Latin1.GetString(b);

    private static void Put(JsonObject root, string path, JsonNode value)
    {
        var parts = path.Split('.');
        var o = root;
        for (int i = 0; i < parts.Length - 1; i++)
        {
            if (o[parts[i]] is not JsonObject child)
            {
                child = new JsonObject();
                o[parts[i]] = child;
            }
            o = child;
        }
        o[parts[^1]] = value;
    }

    private static JsonNode? Get(JsonObject root, string path)
    {
        JsonNode? n = root;
        foreach (var p in path.Split('.'))
        {
            if (n is not JsonObject o || !o.TryGetPropertyValue(p, out n))
                return null;
        }
        return n;
    }
}

/// <summary>The PoR record layouts as field tables (docs/re/character-format.md, docs/re/item-format.md).</summary>
public static partial class PorRecordFields
{
    private static FieldSpec U8(string n, int o) => new(n, o, FieldType.U8);
    private static FieldSpec S8(string n, int o) => new(n, o, FieldType.S8);

    /// <summary>
    /// The 285-byte creature record (character-format.md "Layout"), keys as <c>gbchar.py</c> writes them. Left out
    /// (raw only): the stale far pointers 0x7F, 0xC8, 0xCC–0xFF, 0x104, 0x108 and the reserved 0x86–0x87.
    /// </summary>
    public static RecordFieldCodec Creature { get; } = new(0x11D,
    [
        new("name", 0x00, FieldType.PString, 16),
        U8("abilities.str", 0x10), U8("abilities.int", 0x11), U8("abilities.wis", 0x12), U8("abilities.dex", 0x13),
        U8("abilities.con", 0x14), U8("abilities.cha", 0x15), U8("abilities.str_exc", 0x16),
        new("spells.memorized", 0x17, FieldType.Bytes, 21),
        U8("spells.camp_hours_code", 0x2C),
        new("thac0_base", 0x2D, FieldType.Sixty),
        U8("race", 0x2E), U8("class", 0x2F),
        new("age", 0x30, FieldType.U16),
        U8("hp.max", 0x32),
        new("spells.known", 0x33, FieldType.Bytes, 56),
        U8("derived.sweep_level", 0x6B),
        U8("size", 0x6C),
        U8("saves.paralyzation_poison_death", 0x6D), U8("saves.petrification_polymorph", 0x6E),
        U8("saves.rod_staff_wand", 0x6F), U8("saves.breath_weapon", 0x70), U8("saves.spell", 0x71),
        U8("movement_base", 0x72),
        U8("level_highest", 0x73),
        U8("drain.levels", 0x74), U8("drain.hp", 0x75),
        U8("monster.undead_turn_index", 0x76),
        U8("thief_skills.pick_pockets", 0x77), U8("thief_skills.open_locks", 0x78),
        U8("thief_skills.find_remove_traps", 0x79), U8("thief_skills.move_silently", 0x7A),
        U8("thief_skills.hide_in_shadows", 0x7B), U8("thief_skills.hear_noise", 0x7C),
        U8("thief_skills.climb_walls", 0x7D), U8("thief_skills.read_languages", 0x7E),
        U8("reserved.0x83", 0x83),
        U8("npc.raw", 0x84),
        U8("npc.share_raw", 0x85),
        new("money.copper", 0x88, FieldType.U16), new("money.silver", 0x8A, FieldType.U16),
        new("money.electrum", 0x8C, FieldType.U16), new("money.gold", 0x8E, FieldType.U16),
        new("money.platinum", 0x90, FieldType.U16), new("money.gems", 0x92, FieldType.U16),
        new("money.jewelry", 0x94, FieldType.U16),
        S8("levels.cleric", 0x96), S8("levels.druid", 0x97), S8("levels.fighter", 0x98), S8("levels.paladin", 0x99),
        S8("levels.ranger", 0x9A), S8("levels.magic-user", 0x9B), S8("levels.thief", 0x9C), S8("levels.monk", 0x9D),
        U8("gender", 0x9E),
        U8("monster.creature_type", 0x9F),
        U8("alignment", 0xA0),
        U8("attacks.primary.attacks_x2", 0xA1), U8("attacks.secondary.attacks_x2", 0xA2),
        U8("attacks.primary.dice", 0xA3), U8("attacks.secondary.dice", 0xA4),
        U8("attacks.primary.sides", 0xA5), U8("attacks.secondary.sides", 0xA6),
        S8("attacks.primary.bonus", 0xA7), S8("attacks.secondary.bonus", 0xA8),
        new("ac_base", 0xA9, FieldType.Sixty),
        U8("attacks.str_bonus_allowed", 0xAA),
        U8("byte_0xAB", 0xAB),
        new("xp", 0xAC, FieldType.U32),
        U8("item_usability_mask", 0xB0),
        U8("hp.rolled", 0xB1),
        new("spells.slots", 0xB2, FieldType.Bytes, 6),
        new("monster.xp_base", 0xB8, FieldType.U16),
        U8("monster.xp_per_rolled_hp", 0xBA),
        U8("portrait.head", 0xBB), U8("portrait.body", 0xBC),
        U8("icon.head", 0xBD), U8("icon.body", 0xBE), U8("icon.order", 0xBF), U8("icon.size", 0xC0),
        new("icon.colors", 0xC1, FieldType.Bytes, 6),
        U8("item_count", 0xC7),
        U8("derived.hands_used", 0x100), S8("derived.save_bonus", 0x101),
        new("derived.encumbrance", 0x102, FieldType.U16),
        U8("combat.status", 0x10C), U8("combat.in_play", 0x10D), U8("combat.hostile", 0x10E),
        U8("combat.autocombat", 0x10F),
        new("derived.thac0", 0x110, FieldType.Sixty), new("derived.ac", 0x111, FieldType.Sixty),
        new("derived.ac_rear", 0x112, FieldType.Sixty),
        U8("derived.attacks.primary.attacks_x2", 0x113), U8("derived.attacks.secondary.attacks_x2", 0x114),
        U8("derived.attacks.primary.dice", 0x115), U8("derived.attacks.secondary.dice", 0x116),
        U8("derived.attacks.primary.sides", 0x117), U8("derived.attacks.secondary.sides", 0x118),
        S8("derived.attacks.primary.bonus", 0x119), S8("derived.attacks.secondary.bonus", 0x11A),
        U8("hp.current", 0x11B),
        U8("derived.movement", 0x11C),
    ]);

    /// <summary>
    /// Curse of the Azure Bonds' 422-byte creature record (cotab-character-format.md "Layout"), with PoR's keys
    /// (<see cref="Creature"/>) wherever the meaning is shared; Curse's abilities are pairs, PoR's key holding the current
    /// byte and <c>abilities.base.*</c> the permanent one. Left out (raw only): the stale far pointers 0xF2, 0x14D,
    /// 0x151–0x184, 0x189, 0x18D and the reserved 0xF9–0xFA.
    /// </summary>
    public static RecordFieldCodec CotabCreature { get; } = new(0x1A6,
    [
        new("name", 0x00, FieldType.PString, 16),
        U8("abilities.base.str", 0x10), U8("abilities.str", 0x11), U8("abilities.base.int", 0x12), U8("abilities.int", 0x13),
        U8("abilities.base.wis", 0x14), U8("abilities.wis", 0x15), U8("abilities.base.dex", 0x16), U8("abilities.dex", 0x17),
        U8("abilities.base.con", 0x18), U8("abilities.con", 0x19), U8("abilities.base.cha", 0x1A), U8("abilities.cha", 0x1B),
        U8("abilities.str_exc", 0x1C), U8("abilities.base.str_exc", 0x1D),
        new("spells.memorized", 0x1E, FieldType.Bytes, 84),
        S8("spells.camp_hours_code", 0x72),
        new("thac0_base", 0x73, FieldType.Sixty),
        U8("race", 0x74), U8("class", 0x75),
        new("age", 0x76, FieldType.U16),
        U8("hp.max", 0x78),
        new("spells.known", 0x79, FieldType.Bytes, 100),
        U8("derived.sweep_level", 0xDD),
        U8("size", 0xDE),
        U8("saves.paralyzation_poison_death", 0xDF), U8("saves.petrification_polymorph", 0xE0),
        U8("saves.rod_staff_wand", 0xE1), U8("saves.breath_weapon", 0xE2), U8("saves.spell", 0xE3),
        U8("movement_base", 0xE4),
        U8("level_highest", 0xE5),
        U8("level_at_change", 0xE6),
        U8("drain.levels", 0xE7), U8("drain.hp", 0xE8),
        S8("monster.undead_turn_index", 0xE9),
        U8("thief_skills.pick_pockets", 0xEA), U8("thief_skills.open_locks", 0xEB),
        U8("thief_skills.find_remove_traps", 0xEC), U8("thief_skills.move_silently", 0xED),
        U8("thief_skills.hide_in_shadows", 0xEE), U8("thief_skills.hear_noise", 0xEF),
        U8("thief_skills.climb_walls", 0xF0), U8("thief_skills.read_languages", 0xF1),
        U8("reserved.0x83", 0xF6),
        U8("npc.raw", 0xF7),
        U8("npc.share_raw", 0xF8),
        new("money.copper", 0xFB, FieldType.U16), new("money.silver", 0xFD, FieldType.U16),
        new("money.electrum", 0xFF, FieldType.U16), new("money.gold", 0x101, FieldType.U16),
        new("money.platinum", 0x103, FieldType.U16), new("money.gems", 0x105, FieldType.U16),
        new("money.jewelry", 0x107, FieldType.U16),
        S8("levels.cleric", 0x109), S8("levels.druid", 0x10A), S8("levels.fighter", 0x10B), S8("levels.paladin", 0x10C),
        S8("levels.ranger", 0x10D), S8("levels.magic-user", 0x10E), S8("levels.thief", 0x10F), S8("levels.monk", 0x110),
        S8("levels_old.cleric", 0x111), S8("levels_old.druid", 0x112), S8("levels_old.fighter", 0x113),
        S8("levels_old.paladin", 0x114), S8("levels_old.ranger", 0x115), S8("levels_old.magic-user", 0x116),
        S8("levels_old.thief", 0x117), S8("levels_old.monk", 0x118),
        U8("gender", 0x119),
        U8("monster.creature_type", 0x11A),
        U8("alignment", 0x11B),
        U8("attacks.primary.attacks_x2", 0x11C), U8("attacks.secondary.attacks_x2", 0x11D),
        U8("attacks.primary.dice", 0x11E), U8("attacks.secondary.dice", 0x11F),
        U8("attacks.primary.sides", 0x120), U8("attacks.secondary.sides", 0x121),
        S8("attacks.primary.bonus", 0x122), S8("attacks.secondary.bonus", 0x123),
        new("ac_base", 0x124, FieldType.Sixty),
        U8("attacks.str_bonus_allowed", 0x125),
        U8("byte_0xAB", 0x126),
        new("xp", 0x127, FieldType.U32),
        U8("item_usability_mask", 0x12B),
        U8("hp.rolled", 0x12C),
        new("spells.slots.cleric", 0x12D, FieldType.Bytes, 5), new("spells.slots.druid", 0x132, FieldType.Bytes, 5),
        new("spells.slots.magic-user", 0x137, FieldType.Bytes, 5),
        new("monster.xp_base", 0x13C, FieldType.U16),
        U8("monster.xp_per_rolled_hp", 0x13E),
        U8("portrait.head", 0x13F), U8("portrait.body", 0x140),
        U8("icon.head", 0x141), U8("icon.body", 0x142), U8("icon.order", 0x143), U8("icon.size", 0x144),
        new("icon.colors", 0x145, FieldType.Bytes, 6),
        U8("creature_type_flags", 0x14B),
        U8("item_count", 0x14C),
        U8("derived.hands_used", 0x185), S8("derived.save_bonus", 0x186),
        new("derived.encumbrance", 0x187, FieldType.U16),
        U8("cure_disease_uses", 0x191),
        new("script_flags", 0x192, FieldType.Bytes, 3),
        U8("combat.status", 0x195), U8("combat.in_play", 0x196), S8("combat.hostile", 0x197),
        U8("combat.autocombat", 0x198),
        new("derived.thac0", 0x199, FieldType.Sixty), new("derived.ac", 0x19A, FieldType.Sixty),
        new("derived.ac_rear", 0x19B, FieldType.Sixty),
        U8("derived.attacks.primary.attacks_x2", 0x19C), U8("derived.attacks.secondary.attacks_x2", 0x19D),
        U8("derived.attacks.primary.dice", 0x19E), U8("derived.attacks.secondary.dice", 0x19F),
        U8("derived.attacks.primary.sides", 0x1A0), U8("derived.attacks.secondary.sides", 0x1A1),
        S8("derived.attacks.primary.bonus", 0x1A2), S8("derived.attacks.secondary.bonus", 0x1A3),
        U8("hp.current", 0x1A4),
        U8("derived.movement", 0x1A5),
    ]);

    /// <summary>
    /// Secret of the Silver Blades' 439-byte creature record (docs/re/sotsb-party.md section 1), with Curse's keys
    /// (<see cref="CotabCreature"/>) wherever the program's import of a Curse character (<c>tpov_00f8:13c3</c>) or a read
    /// routine places the field. Seven class levels (no monk). Left out (raw only): the stale far pointers 0xFB, 0x161,
    /// 0x165–0x198, 0x19D, 0x1A1, and the bytes no routine read so far names (kept raw; the engine's routines read the
    /// record bytes themselves, so only a name is missing): 0x69, 0x6D, 0xD5–0xE5 (known spells past id
    /// 100), 0xF2, 0x137–0x138, 0x13E–0x146, 0x14C–0x14D, 0x15D–0x160, 0x1A5.
    /// </summary>
    public static RecordFieldCodec SotsbCreature { get; } = new(0x1B7,
    [
        new("name", 0x00, FieldType.PString, 16),
        U8("abilities.base.str", 0x10), U8("abilities.str", 0x11), U8("abilities.base.int", 0x12), U8("abilities.int", 0x13),
        U8("abilities.base.wis", 0x14), U8("abilities.wis", 0x15), U8("abilities.base.dex", 0x16), U8("abilities.dex", 0x17),
        U8("abilities.base.con", 0x18), U8("abilities.con", 0x19), U8("abilities.base.cha", 0x1A), U8("abilities.cha", 0x1B),
        U8("abilities.str_exc", 0x1C), U8("abilities.base.str_exc", 0x1D),
        new("spells.memorized", 0x1E, FieldType.Bytes, 75),
        new("thac0_base", 0x6A, FieldType.Sixty),
        U8("race", 0x6B), U8("class", 0x6C), U8("cure_disease_uses", 0x6D),
        new("age", 0x6E, FieldType.U16),
        U8("hp.max", 0x70),
        new("spells.known", 0x71, FieldType.Bytes, 100),
        U8("derived.sweep_level", 0xE6),
        U8("size", 0xE7),
        U8("saves.paralyzation_poison_death", 0xE8), U8("saves.petrification_polymorph", 0xE9),
        U8("saves.rod_staff_wand", 0xEA), U8("saves.breath_weapon", 0xEB), U8("saves.spell", 0xEC),
        U8("movement_base", 0xED),
        U8("level_highest", 0xEE),
        U8("level_at_change", 0xEF),
        U8("drain.levels", 0xF0), U8("drain.hp", 0xF1),
        U8("thief_skills.pick_pockets", 0xF3), U8("thief_skills.open_locks", 0xF4),
        U8("thief_skills.find_remove_traps", 0xF5), U8("thief_skills.move_silently", 0xF6),
        U8("thief_skills.hide_in_shadows", 0xF7), U8("thief_skills.hear_noise", 0xF8),
        U8("thief_skills.climb_walls", 0xF9), U8("thief_skills.read_languages", 0xFA),
        U8("npc.raw", 0xFF),
        U8("npc.share_raw", 0x100),
        new("reserved", 0x101, FieldType.Bytes, 2),
        new("money.copper", 0x103, FieldType.U16), new("money.silver", 0x105, FieldType.U16),
        new("money.electrum", 0x107, FieldType.U16), new("money.gold", 0x109, FieldType.U16),
        new("money.platinum", 0x10B, FieldType.U16), new("money.gems", 0x10D, FieldType.U16),
        new("money.jewelry", 0x10F, FieldType.U16),
        S8("levels.cleric", 0x111), S8("levels.druid", 0x112), S8("levels.fighter", 0x113), S8("levels.paladin", 0x114),
        S8("levels.ranger", 0x115), S8("levels.magic-user", 0x116), S8("levels.thief", 0x117),
        S8("levels_old.cleric", 0x118), S8("levels_old.druid", 0x119), S8("levels_old.fighter", 0x11A),
        S8("levels_old.paladin", 0x11B), S8("levels_old.ranger", 0x11C), S8("levels_old.magic-user", 0x11D),
        S8("levels_old.thief", 0x11E),
        U8("gender", 0x11F),
        U8("alignment", 0x120),
        U8("attacks.primary.attacks_x2", 0x121), U8("attacks.secondary.attacks_x2", 0x122),
        U8("attacks.primary.dice", 0x123), U8("attacks.secondary.dice", 0x124),
        U8("attacks.primary.sides", 0x125), U8("attacks.secondary.sides", 0x126),
        S8("attacks.primary.bonus", 0x127), S8("attacks.secondary.bonus", 0x128),
        new("ac_base", 0x129, FieldType.Sixty),
        U8("attacks.str_bonus_allowed", 0x12A),
        U8("byte_0xAB", 0x12B),
        new("xp", 0x12C, FieldType.U32),
        U8("item_usability_mask", 0x130),
        U8("hp.rolled", 0x131),
        new("spells.slots.cleric", 0x132, FieldType.Bytes, 5), new("spells.slots.druid", 0x139, FieldType.Bytes, 5),
        new("spells.slots.magic-user", 0x147, FieldType.Bytes, 5),
        new("monster.xp_base", 0x14E, FieldType.U16),
        U8("monster.xp_per_rolled_hp", 0x150),
        U8("portrait.head", 0x151), U8("portrait.body", 0x152),
        U8("icon.head", 0x153), U8("icon.body", 0x154), U8("icon.order", 0x155), U8("icon.size", 0x156),
        new("icon.colors", 0x157, FieldType.Bytes, 6),
        U8("item_count", 0x160),
        U8("derived.hands_used", 0x199), S8("derived.save_bonus", 0x19A),
        new("derived.encumbrance", 0x19B, FieldType.U16),
        U8("combat.status", 0x1A6), U8("combat.in_play", 0x1A7), S8("combat.hostile", 0x1A8),
        U8("combat.autocombat", 0x1A9),
        new("derived.thac0", 0x1AA, FieldType.Sixty), new("derived.ac", 0x1AB, FieldType.Sixty),
        new("derived.ac_rear", 0x1AC, FieldType.Sixty),
        U8("derived.attacks.primary.attacks_x2", 0x1AD), U8("derived.attacks.secondary.attacks_x2", 0x1AE),
        U8("derived.attacks.primary.dice", 0x1AF), U8("derived.attacks.secondary.dice", 0x1B0),
        U8("derived.attacks.primary.sides", 0x1B1), U8("derived.attacks.secondary.sides", 0x1B2),
        S8("derived.attacks.primary.bonus", 0x1B3), S8("derived.attacks.secondary.bonus", 0x1B4),
        U8("hp.current", 0x1B5),
        U8("derived.movement", 0x1B6),
    ]);

    /// <summary>
    /// Champions of Krynn v1.2's 409-byte creature record (docs/re/cok-records.md section 1), with SotSB's keys
    /// (<see cref="SotsbCreature"/>) where the character sheet (<c>tpov_00a8:00a3</c>), the money and combat panels
    /// (<c>tpov_00a8:0667</c>, <c>:07bb</c>), the abilities (<c>:0b50</c>) or the $7C00 view (docs/re/cok-view.md) read the
    /// field. Krynn's own: the knight order 0x5C, the deity 0x5D, the robe 0x5E, eight class levels (knight last) and the
    /// coin kinds silver, copper, bronze, platinum, steel, gems, jewelry (the sheet's order, DS:12E3). The s218 reads
    /// (docs/re/cok-records.md section 5): the spell-study countdown 0x58 (<c>tpov_009a:0032</c>), the knight's cures
    /// 0x5F (effect 0x6E, <c>tpov_0065:3643</c>), the undead turn index 0xDA, the random byte 0x115, the druid slots 0x121
    /// (the ranger's gain <c>tpov_00f7:02a9</c>), the creature-type flags 0x13F / 0x140 (combat, <c>tpov_0065</c>) and the
    /// magic resistance 0x187 (<c>tpov_00db:04fc</c>). The known-spell bytes are one flag per spell id: 0x62 + id, ids
    /// 1..0x6B (<c>tpov_00f7:0141</c>). Raw only: the far pointers 0xE3, 0x143–0x17A, 0x17F, 0x183, the slot
    /// row 0x126–0x12A (cleared with the other rows, never used) and 0x141 (no instruction of the program names it).
    /// </summary>
    public static RecordFieldCodec CokCreature { get; } = new(0x199,
    [
        new("name", 0x00, FieldType.PString, 16),
        U8("abilities.base.str", 0x10), U8("abilities.str", 0x11), U8("abilities.base.int", 0x12), U8("abilities.int", 0x13),
        U8("abilities.base.wis", 0x14), U8("abilities.wis", 0x15), U8("abilities.base.dex", 0x16), U8("abilities.dex", 0x17),
        U8("abilities.base.con", 0x18), U8("abilities.con", 0x19), U8("abilities.base.cha", 0x1A), U8("abilities.cha", 0x1B),
        U8("abilities.str_exc", 0x1C), U8("abilities.base.str_exc", 0x1D),
        new("spells.memorized", 0x1E, FieldType.Bytes, 58),
        U8("spells.camp_hours_code", 0x58),
        new("thac0_base", 0x59, FieldType.Sixty),
        U8("race", 0x5A), U8("class", 0x5B),
        U8("knight_order", 0x5C), U8("deity", 0x5D), U8("robe", 0x5E), U8("cure_disease_uses", 0x5F),
        new("age", 0x60, FieldType.U16),
        U8("hp.max", 0x62),
        new("spells.known", 0x63, FieldType.Bytes, 0x6B),
        U8("derived.sweep_level", 0xCE),
        U8("size", 0xCF),
        U8("saves.paralyzation_poison_death", 0xD0), U8("saves.petrification_polymorph", 0xD1),
        U8("saves.rod_staff_wand", 0xD2), U8("saves.breath_weapon", 0xD3), U8("saves.spell", 0xD4),
        U8("movement_base", 0xD5),
        U8("level_highest", 0xD6),
        U8("level_at_change", 0xD7),
        U8("drain.levels", 0xD8), U8("drain.hp", 0xD9),
        S8("monster.undead_turn_index", 0xDA),
        U8("thief_skills.pick_pockets", 0xDB), U8("thief_skills.open_locks", 0xDC),
        U8("thief_skills.find_remove_traps", 0xDD), U8("thief_skills.move_silently", 0xDE),
        U8("thief_skills.hide_in_shadows", 0xDF), U8("thief_skills.hear_noise", 0xE0),
        U8("thief_skills.climb_walls", 0xE1), U8("thief_skills.read_languages", 0xE2),
        U8("npc.raw", 0xE7),
        U8("npc.share_raw", 0xE8),
        new("reserved", 0xE9, FieldType.Bytes, 2),
        new("money.silver", 0xEB, FieldType.U16), new("money.copper", 0xED, FieldType.U16),
        new("money.bronze", 0xEF, FieldType.U16), new("money.platinum", 0xF1, FieldType.U16),
        new("money.steel", 0xF3, FieldType.U16), new("money.gems", 0xF5, FieldType.U16),
        new("money.jewelry", 0xF7, FieldType.U16),
        S8("levels.cleric", 0xF9), S8("levels.druid", 0xFA), S8("levels.fighter", 0xFB), S8("levels.paladin", 0xFC),
        S8("levels.ranger", 0xFD), S8("levels.magic-user", 0xFE), S8("levels.thief", 0xFF), S8("levels.knight", 0x100),
        S8("levels_old.cleric", 0x101), S8("levels_old.druid", 0x102), S8("levels_old.fighter", 0x103),
        S8("levels_old.paladin", 0x104), S8("levels_old.ranger", 0x105), S8("levels_old.magic-user", 0x106),
        S8("levels_old.thief", 0x107), S8("levels_old.knight", 0x108),
        U8("gender", 0x109),
        U8("alignment", 0x10A),
        U8("attacks.primary.attacks_x2", 0x10B), U8("attacks.secondary.attacks_x2", 0x10C),
        U8("attacks.primary.dice", 0x10D), U8("attacks.secondary.dice", 0x10E),
        U8("attacks.primary.sides", 0x10F), U8("attacks.secondary.sides", 0x110),
        S8("attacks.primary.bonus", 0x111), S8("attacks.secondary.bonus", 0x112),
        new("ac_base", 0x113, FieldType.Sixty),
        U8("attacks.str_bonus_allowed", 0x114),
        U8("byte_0xAB", 0x115),
        new("xp", 0x116, FieldType.U32),
        U8("item_usability_mask", 0x11A),
        U8("hp.rolled", 0x11B),
        new("spells.slots.cleric", 0x11C, FieldType.Bytes, 5), new("spells.slots.druid", 0x121, FieldType.Bytes, 5),
        new("spells.slots.magic-user", 0x12B, FieldType.Bytes, 5),
        new("monster.xp_base", 0x130, FieldType.U16),
        U8("monster.xp_per_rolled_hp", 0x132),
        U8("portrait.head", 0x133), U8("portrait.body", 0x134),
        U8("icon.head", 0x135), U8("icon.body", 0x136), U8("icon.order", 0x137), U8("icon.size", 0x138),
        new("icon.colors", 0x139, FieldType.Bytes, 6),
        U8("creature_type_flags", 0x13F), U8("creature_type_flags2", 0x140),
        U8("item_count", 0x142),
        U8("derived.hands_used", 0x17B), S8("derived.save_bonus", 0x17C),
        new("derived.encumbrance", 0x17D, FieldType.U16),
        U8("magic_resistance", 0x187),
        U8("combat.status", 0x188), U8("combat.in_play", 0x189), S8("combat.hostile", 0x18A),
        U8("combat.autocombat", 0x18B),
        new("derived.thac0", 0x18C, FieldType.Sixty), new("derived.ac", 0x18D, FieldType.Sixty),
        new("derived.ac_rear", 0x18E, FieldType.Sixty),
        U8("derived.attacks.primary.attacks_x2", 0x18F), U8("derived.attacks.secondary.attacks_x2", 0x190),
        U8("derived.attacks.primary.dice", 0x191), U8("derived.attacks.secondary.dice", 0x192),
        U8("derived.attacks.primary.sides", 0x193), U8("derived.attacks.secondary.sides", 0x194),
        S8("derived.attacks.primary.bonus", 0x195), S8("derived.attacks.secondary.bonus", 0x196),
        U8("hp.current", 0x197),
        U8("derived.movement", 0x198),
    ]);

    /// <summary>
    /// Pools of Darkness' 510-byte creature record (docs/re/pod-records.md section 1), with SotSB's keys
    /// (<see cref="SotsbCreature"/>) wherever the program's import of a Silver Blades character (<c>tpov_006e:10ba</c>)
    /// moves the field, the memorised spells from the cast (<c>tpov_00ec:186d</c>). Keys under <c>gbc.</c> are placed
    /// only by Gold Box Companion's layout (not pinned from the program, <c>[?]</c>). Raw only: the stale far pointers
    /// 0x143, 0x1A7–0x1DE, 0x1E3, 0x1E7, and the bytes nothing names: 0x184–0x185, 0x18B–0x18E, 0x196–0x197, 0x1A4–0x1A5
    /// (the import sets both to 2), 0x13A.
    /// </summary>
    public static RecordFieldCodec PodCreature { get; } = new(0x1FE,
    [
        new("name", 0x00, FieldType.PString, 16),
        U8("abilities.base.str", 0x10), U8("abilities.str", 0x11), U8("abilities.base.int", 0x12), U8("abilities.int", 0x13),
        U8("abilities.base.wis", 0x14), U8("abilities.wis", 0x15), U8("abilities.base.dex", 0x16), U8("abilities.dex", 0x17),
        U8("abilities.base.con", 0x18), U8("abilities.con", 0x19), U8("abilities.base.cha", 0x1A), U8("abilities.cha", 0x1B),
        U8("abilities.str_exc", 0x1C), U8("abilities.base.str_exc", 0x1D),
        new("spells.memorized", 0x1E, FieldType.Bytes, 141),
        U8("spells.camp_hours_code", 0xAB),
        new("thac0_base", 0xAC, FieldType.Sixty),
        U8("race", 0xAD), U8("class", 0xAE), U8("cure_disease_uses", 0xAF),
        new("age", 0xB0, FieldType.U16),
        U8("hp.max", 0xB2),
        new("spells.known", 0xB3, FieldType.Bytes, 0x75),   // spells 1..0x75 (import: SotSB 0x71–0xE5)
        new("gbc.spells.known_tail", 0x128, FieldType.Bytes, 9), // known spells 0x76..0x7E (tpov_0075:21ee writes them; key kept); 0x128 = SotSB's sweep level in the import
        U8("size", 0x131),
        U8("saves.paralyzation_poison_death", 0x132), U8("saves.petrification_polymorph", 0x133),
        U8("saves.rod_staff_wand", 0x134), U8("saves.breath_weapon", 0x135), U8("saves.spell", 0x136),
        U8("movement_base", 0x137),
        U8("level_highest", 0x138),
        U8("level_at_change", 0x139),
        U8("thief_skills.pick_pockets", 0x13B), U8("thief_skills.open_locks", 0x13C),
        U8("thief_skills.find_remove_traps", 0x13D), U8("thief_skills.move_silently", 0x13E),
        U8("thief_skills.hide_in_shadows", 0x13F), U8("thief_skills.hear_noise", 0x140),
        U8("thief_skills.climb_walls", 0x141), U8("thief_skills.read_languages", 0x142),
        U8("npc.raw", 0x147),
        U8("npc.share_raw", 0x148),
        new("reserved", 0x149, FieldType.Bytes, 2),
        new("money.platinum", 0x14B, FieldType.U16), new("money.gems", 0x14D, FieldType.U16),
        new("money.jewelry", 0x14F, FieldType.U16),
        S8("levels.cleric", 0x151), S8("levels.druid", 0x152), S8("levels.fighter", 0x153), S8("levels.paladin", 0x154),
        S8("levels.ranger", 0x155), S8("levels.magic-user", 0x156), S8("levels.thief", 0x157),
        S8("levels_old.cleric", 0x158), S8("levels_old.druid", 0x159), S8("levels_old.fighter", 0x15A),
        S8("levels_old.paladin", 0x15B), S8("levels_old.ranger", 0x15C), S8("levels_old.magic-user", 0x15D),
        S8("levels_old.thief", 0x15E),
        new("gbc.levels_highest", 0x15F, FieldType.Bytes, 7),
        U8("gender", 0x166),
        U8("alignment", 0x167),
        U8("attacks.primary.attacks_x2", 0x168), U8("attacks.secondary.attacks_x2", 0x169),
        U8("attacks.primary.dice", 0x16A), U8("attacks.secondary.dice", 0x16B),
        U8("attacks.primary.sides", 0x16C), U8("attacks.secondary.sides", 0x16D),
        S8("attacks.primary.bonus", 0x16E), S8("attacks.secondary.bonus", 0x16F),
        new("ac_base", 0x170, FieldType.Sixty),
        U8("byte_0xAB", 0x171),
        new("xp", 0x172, FieldType.U32),
        new("gbc.xp_highest", 0x176, FieldType.U32),
        U8("gbc.hp_highest", 0x17A),
        U8("item_usability_mask", 0x17B),
        U8("hp.rolled", 0x17C),
        new("spells.slots.cleric", 0x17D, FieldType.Bytes, 7), new("spells.slots.druid", 0x186, FieldType.Bytes, 5),
        new("spells.slots.magic-user", 0x18F, FieldType.Bytes, 7),
        new("gbc.monster.xp_base", 0x198, FieldType.U16),
        U8("icon.head", 0x19A), U8("icon.body", 0x19B), U8("icon.order", 0x19C), U8("icon.size", 0x19D),
        new("icon.colors", 0x19E, FieldType.Bytes, 6),
        U8("item_count", 0x1A6),
        U8("derived.hands_used", 0x1DF), S8("derived.save_bonus", 0x1E0),
        new("derived.encumbrance", 0x1E1, FieldType.U16),
        U8("gbc.magic_resistance", 0x1EB),
        U8("gbc.able_to_train", 0x1EC),
        U8("combat.status", 0x1ED), U8("combat.in_play", 0x1EE), S8("combat.hostile", 0x1EF),
        U8("combat.autocombat", 0x1F0),
        new("derived.thac0", 0x1F1, FieldType.Sixty), new("derived.ac", 0x1F2, FieldType.Sixty),
        new("derived.ac_rear", 0x1F3, FieldType.Sixty),
        U8("derived.attacks.primary.attacks_x2", 0x1F4), U8("derived.attacks.secondary.attacks_x2", 0x1F5),
        U8("derived.attacks.primary.dice", 0x1F6), U8("derived.attacks.secondary.dice", 0x1F7),
        U8("derived.attacks.primary.sides", 0x1F8), U8("derived.attacks.secondary.sides", 0x1F9),
        S8("derived.attacks.primary.bonus", 0x1FA), S8("derived.attacks.secondary.bonus", 0x1FB),
        U8("hp.current", 0x1FC),
        U8("derived.movement", 0x1FD),
    ]);

    /// <summary>
    /// The Dark Queen of Krynn's 414-byte character record (<see cref="GoldBox.Core.Ecl.CreatureLayout.Dqk"/>, docs/re/dqk-ecl.md
    /// section 2), names as <see cref="PodCreature"/>'s. The run-time pointers (0x00-0x43) are raw only.
    /// </summary>
    public static RecordFieldCodec DqkCreature { get; } = new(0x19E,
    [
        new("xp", 0x044, FieldType.U32),
        new("money.steel", 0x04C, FieldType.U16), new("money.gems", 0x04E, FieldType.U16), new("money.jewelry", 0x050, FieldType.U16),
        new("age", 0x052, FieldType.U16),
        new("gbc.monster.xp_base", 0x054, FieldType.U16),
        new("derived.encumbrance", 0x056, FieldType.U16),
        new("race", 0x058, FieldType.U16), new("class", 0x05A, FieldType.U16), new("undead_turn_index", 0x05C, FieldType.U16),
        new("gender", 0x060, FieldType.U16), new("alignment", 0x062, FieldType.U16),
        new("combat.status", 0x064, FieldType.U16), new("combat.hostile", 0x066, FieldType.U16),
        new("name", 0x068, FieldType.CString, 16),
        U8("abilities.base.str", 0x078), U8("abilities.str", 0x079), U8("abilities.base.int", 0x07A), U8("abilities.int", 0x07B),
        U8("abilities.base.wis", 0x07C), U8("abilities.wis", 0x07D), U8("abilities.base.dex", 0x07E), U8("abilities.dex", 0x07F),
        U8("abilities.base.con", 0x080), U8("abilities.con", 0x081), U8("abilities.base.cha", 0x082), U8("abilities.cha", 0x083),
        U8("abilities.str_exc", 0x084), U8("abilities.base.str_exc", 0x085),
        new("thac0_base", 0x087, FieldType.Sixty),
        U8("cure_disease_uses", 0x088),
        U8("hp.max", 0x089),
        U8("size", 0x08A),
        U8("saves.paralyzation_poison_death", 0x08B), U8("saves.petrification_polymorph", 0x08C),
        U8("saves.rod_staff_wand", 0x08D), U8("saves.breath_weapon", 0x08E), U8("saves.spell", 0x08F),
        U8("movement_base", 0x090),
        U8("level_highest", 0x091), U8("level_at_change", 0x092),
        U8("thief_skills.pick_pockets", 0x093), U8("thief_skills.open_locks", 0x094),
        U8("thief_skills.find_remove_traps", 0x095), U8("thief_skills.move_silently", 0x096),
        U8("thief_skills.hide_in_shadows", 0x097), U8("thief_skills.hear_noise", 0x098),
        U8("thief_skills.climb_walls", 0x099), U8("thief_skills.read_languages", 0x09A),
        U8("npc.raw", 0x09B),
        S8("levels.cleric", 0x0A5), S8("levels.knight", 0x0A6), S8("levels.fighter", 0x0A7), S8("levels.paladin", 0x0A8),
        S8("levels.ranger", 0x0A9), S8("levels.magic-user", 0x0AA), S8("levels.thief", 0x0AB),
        S8("levels_old.cleric", 0x0AC), S8("levels_old.knight", 0x0AD), S8("levels_old.fighter", 0x0AE), S8("levels_old.paladin", 0x0AF),
        S8("levels_old.ranger", 0x0B0), S8("levels_old.magic-user", 0x0B1), S8("levels_old.thief", 0x0B2),
        U8("attacks.primary.attacks_x2", 0x0B3), U8("attacks.secondary.attacks_x2", 0x0B4),
        U8("attacks.primary.dice", 0x0B5), U8("attacks.secondary.dice", 0x0B6),
        U8("attacks.primary.sides", 0x0B7), U8("attacks.secondary.sides", 0x0B8),
        S8("attacks.primary.bonus", 0x0B9), S8("attacks.secondary.bonus", 0x0BA),
        new("ac_base", 0x0BB, FieldType.Sixty),
        U8("npc.monster", 0x0BD),
        U8("gbc.hp_highest", 0x0BE), U8("item_usability_mask", 0x0BF), U8("hp.rolled", 0x0C0),
        U8("icon.body", 0x0C4), U8("icon.order", 0x0C5),
        U8("item_count", 0x0C9), U8("derived.hands_used", 0x0CA), S8("derived.save_bonus", 0x0CB),
        U8("gbc.magic_resistance", 0x0CC), U8("gbc.able_to_train", 0x0CD),
        new("spells.memorized", 0x0CE, FieldType.Bytes, 137),
        new("spells.known_bits", 0x157, FieldType.Bytes, 16), // one bit per spell id
        new("spells.slots.cleric", 0x167, FieldType.Bytes, 7), new("spells.slots.druid", 0x170, FieldType.Bytes, 3),
        new("spells.slots.magic-user", 0x179, FieldType.Bytes, 9),
        U8("combat.in_play", 0x18B), U8("combat.autocombat", 0x18C),
        new("derived.thac0", 0x18D, FieldType.Sixty), new("derived.ac", 0x18E, FieldType.Sixty), new("derived.ac_rear", 0x18F, FieldType.Sixty),
        U8("derived.attacks.primary.attacks_x2", 0x190), U8("derived.attacks.secondary.attacks_x2", 0x191),
        U8("derived.attacks.primary.dice", 0x192), U8("derived.attacks.secondary.dice", 0x193),
        U8("derived.attacks.primary.sides", 0x194), U8("derived.attacks.secondary.sides", 0x195),
        S8("derived.attacks.primary.bonus", 0x196), S8("derived.attacks.secondary.bonus", 0x197),
        U8("hp.current", 0x198), U8("derived.movement", 0x199),
        U8("knight_order", 0x19A), new("deity", 0x19B, FieldType.U16), U8("robe", 0x19D),
    ]);

    /// <summary>
    /// Pools of Darkness' 17-byte item record in the DAX files (<c>MON1ITM</c>, <c>ITEM0</c>): bytes 0x2E–0x3E of the
    /// 63-byte item, no name and no pointer. The monster loader (<c>tpov_006e:1d23</c>) moves the 17 bytes to +0x2E of a
    /// new 63-byte item and clears 0x29–0x2D; the template loader (<c>tpov_0079:0024</c>) copies ITEM0's records 1..254
    /// into one table. Field names as <see cref="Item"/>'s, 0x2E lower (the meanings read for PoD in docs/re/pod-records.md, s215: the value
    /// is the word +0x3A, the props the bytes +0x3C charges, +0x3D power, +0x3E kind).
    /// </summary>
    public static RecordFieldCodec PodItem { get; } = new(17,
    [
        U8("type", 0x00),
        U8("words.2f", 0x01), U8("words.30", 0x02), U8("words.31", 0x03),
        S8("plus", 0x04), S8("save_bonus", 0x05),
        U8("equipped", 0x06), U8("hidden_mask", 0x07), U8("cursed", 0x08),
        new("weight", 0x09, FieldType.U16),
        U8("count", 0x0B),
        new("value", 0x0C, FieldType.U16),
        new("props", 0x0E, FieldType.Bytes, 3),
    ]);

    /// <summary>The 63-byte item record (item-format.md "Item record"); the stale <c>next</c> pointer is raw only.</summary>
    public static RecordFieldCodec Item { get; } = new(63,
    [
        new("name", 0x00, FieldType.PString, 41),
        U8("byte29", 0x29),
        U8("type", 0x2E),
        U8("words.2f", 0x2F), U8("words.30", 0x30), U8("words.31", 0x31),
        S8("plus", 0x32), S8("save_bonus", 0x33),
        U8("equipped", 0x34), U8("hidden_mask", 0x35), U8("cursed", 0x36),
        new("weight", 0x37, FieldType.U16),
        U8("count", 0x39),
        new("value", 0x3A, FieldType.U16),
        new("props", 0x3C, FieldType.Bytes, 3),
    ]);

    /// <summary>The 9-byte effect record (item-format.md "Effect record"); the stale <c>next</c> pointer is raw only.</summary>
    public static RecordFieldCodec Effect { get; } = new(9,
    [
        U8("id", 0),
        new("minutes", 1, FieldType.U16),
        U8("param", 3),
        U8("remove_calls_handler", 4),
    ]);

    /// <summary>One 16-byte entry of the base item table <c>ITEMS</c> (item-format.md "Base item table").</summary>
    public static RecordFieldCodec ItemType { get; } = new(16,
    [
        U8("slot", 0), U8("hands", 1),
        U8("damage_large.dice", 2), U8("damage_large.sides", 3), S8("damage_large.bonus", 4),
        U8("rate_of_fire_x2", 5), U8("ac_code", 6), U8("weapon_kind", 7), U8("byte8", 8),
        U8("damage_small_medium.dice", 9), U8("damage_small_medium.sides", 10), S8("damage_small_medium.bonus", 11),
        U8("range", 12), U8("usable_mask", 13), U8("weapon_flags", 14), U8("byte15", 15),
    ]);
}

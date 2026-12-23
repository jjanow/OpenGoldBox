using System.Text.Json.Nodes;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Client.Play;

/// <summary>
/// WEAPON SETS in play (user s86; docs/qol-plan.md "Melee and missile weapons"; standard since s207, user s193: no
/// switch, the running module may forbid them, <see cref="Allowed"/>), the session's marks
/// (<see cref="Marks"/>) and their engine save section <c>weaponSets</c>:
/// <c>{"members": [{"name": "BRIN", "missile": {"index": 2, "item": "2B00000000"}}]}</c> (per marked role the item's
/// index in the member's pack as saved and its key: type, name words and plus as hex, <see cref="WeaponSetMarks.KeyOf"/>;
/// a role not marked is left out; no section when nothing is marked). The section lives only in the engine save:
/// an export to the DOS files, the roster and the character library carry the record bytes only, so a character
/// moved through them gets the default sets.
/// </summary>
public static class WeaponSetQol
{
    public const string SectionKey = "weaponSets";

    /// <summary>The running module allows weapon sets (<c>features.weaponSets</c>, step 18c); default: allowed.</summary>
    public static Func<bool> Allowed { get; set; } = static () => true;

    public static bool On => Allowed();

    /// <summary>The session's marks (one store: a Load replaces them, a new game clears them).</summary>
    public static WeaponSetMarks Marks { get; } = new();

    /// <summary>The weapon sets with the session's marks, or null where the module forbids them.</summary>
    public static WeaponSets? Current(Action<WeaponSets>? hooks = null)
    {
        if (!On)
            return null;
        var ws = new WeaponSets(Marks);
        hooks?.Invoke(ws);
        return ws;
    }

    // ---- The Items page's marks (camp, party menu, venues and the fight's View / Use) -------------------------------

    /// <summary>Answers of the Items page beyond the program's entries (as ITEM DETAILS' <see cref="PartyQol.DetailsAction"/>):
    /// mark the selected item as the melee weapon or shield (M), as the missile weapon (F), or step its mark (the pad's
    /// L3, a click on the SETS word). Marking costs nothing and readies nothing.</summary>
    public const int MarkMeleeAction = -30, MarkMissileAction = -31, MarkCycleAction = -32;

    /// <summary>The fight's View page: a click on the other set's weapon line (<see cref="Play.PageRequest.SwapRow"/>)
    /// readies that set.</summary>
    public const int SwapSetAction = -33;

    /// <summary>The SETS word on the Items page's heading row 3 (a click steps the selected item's mark).</summary>
    public const int SetsColumn = 24;
    public const string SetsWord = "SETS";

    public static bool IsMarkAction(int action) => action is MarkMeleeAction or MarkMissileAction or MarkCycleAction;

    /// <summary>The mark action of this frame's input on an Items page with the option on: M, F, the pad's L3.</summary>
    public static int? MarkAction(Input.ActionInput input) => !On ? null : input.NewInput switch
    {
        (Input.InputDevice.Keyboard, "M") => MarkMeleeAction,
        (Input.InputDevice.Keyboard, "F") => MarkMissileAction,
        (Input.InputDevice.Gamepad, "LeftStick") => MarkCycleAction,
        _ => null,
    };

    /// <summary>
    /// A mark action on <paramref name="item"/>: M on a weapon that strikes next to an enemy (not ranged, or throwable:
    /// <see cref="WeaponSets.CanStrikeAdjacent"/>) marks it the melee weapon, on a shield (slot 1) the melee set's shield;
    /// F on a ranged weapon (range above 1) marks it the missile weapon; the same mark again clears it (the default set
    /// applies). The step (L3, a click) goes none → melee → missile (thrown weapons) → none, a bow / dart / javelin none
    /// ↔ missile, a shield none ↔ shield. Anything else is left alone.
    /// </summary>
    public static void Apply(EclCharacter c, byte[] item, int action, BaseItemTable types)
    {
        int slot = types[item[0x2E], BaseItemTable.Slot];
        bool shield = slot == 1, ranged = slot == 0 && types[item[0x2E], BaseItemTable.Range] > 1;
        bool weapon = WeaponSets.CanStrikeAdjacent(types, item); // a melee weapon: bows, darts, javelins are not
        var now = Marks.Role(item);
        WeaponRole? next = action switch
        {
            MarkMeleeAction when weapon => now == WeaponRole.Melee ? WeaponRole.None : WeaponRole.Melee,
            MarkMeleeAction when shield => now == WeaponRole.Shield ? WeaponRole.None : WeaponRole.Shield,
            MarkMissileAction when ranged => now == WeaponRole.Missile ? WeaponRole.None : WeaponRole.Missile,
            MarkCycleAction when shield => now == WeaponRole.Shield ? WeaponRole.None : WeaponRole.Shield,
            MarkCycleAction when weapon => now switch
            {
                WeaponRole.None => WeaponRole.Melee,
                WeaponRole.Melee when ranged => WeaponRole.Missile,
                _ => WeaponRole.None,
            },
            MarkCycleAction when ranged => now == WeaponRole.Missile ? WeaponRole.None : WeaponRole.Missile,
            _ => null,
        };
        if (next is { } r)
            Marks.Mark(c, item, r);
    }

    /// <summary>The letter beside an item on the Items page: M the melee weapon, S its shield, F the missile weapon
    /// (B: one weapon in both sets, a thrown one), of the sets in force (marks or the defaults); a blank otherwise or
    /// with the option off. Upper case: the player's mark; lower case: the default set's pick (s211, so a mark on a
    /// member's only weapon, which the default already picks, still shows; <see cref="ItemsPages.Build"/>).</summary>
    public static char MarkLetter(EclCharacter c, byte[] item, BaseItemTable? types)
    {
        if (!On || types is null)
            return ' ';
        var sets = new WeaponSets(Marks).Sets(types, c);
        bool melee = ReferenceEquals(item, sets.Melee), missile = ReferenceEquals(item, sets.Missile);
        char letter = melee && missile ? 'B' : melee ? 'M' : missile ? 'F' : ReferenceEquals(item, sets.Shield) ? 'S' : ' ';
        return letter == ' ' || Marks.Role(item) != WeaponRole.None ? letter : char.ToLowerInvariant(letter);
    }

    /// <summary>The character sheet's second weapon line (rows 19 / 20): the set not in hand, labelled MELEE or FIRE;
    /// null with the option off, one set only, or one weapon in both sets.</summary>
    public static (string Label, byte[] Item)? Spare(EclCharacter c, byte[]? inHand, BaseItemTable? types)
    {
        if (!On || types is null)
            return null;
        var sets = new WeaponSets(Marks).Sets(types, c);
        if (sets.Melee is { } melee && sets.Missile is { } missile && ReferenceEquals(melee, missile))
            return null;
        if (sets.Missile is { } m && !ReferenceEquals(m, inHand))
            return ("FIRE", m);
        if (sets.Melee is { } me && !ReferenceEquals(me, inHand))
            return ("MELEE", me);
        return null;
    }

    /// <summary>Registers the save section; <paramref name="party"/> gives the members at a Save.</summary>
    public static void Register(GoldBox.Data.Module.QolSaveSections qol, Func<IEnumerable<EclCharacter>> party) =>
        qol.Register(SectionKey, () => Write(party()), Read, renamed: Marks.Renamed);

    public static JsonNode? Write(IEnumerable<EclCharacter> party)
    {
        var marks = Marks.Snapshot(party);
        if (marks.Count == 0)
            return null;
        var list = new JsonArray();
        foreach (var m in marks)
        {
            var o = new JsonObject { ["name"] = m.Name };
            void Put(string k, WeaponSetMarks.MarkRef? r)
            {
                if (r is not null)
                    o[k] = new JsonObject { ["index"] = r.Index, ["item"] = r.Key };
            }
            Put("melee", m.Melee);
            Put("shield", m.Shield);
            Put("missile", m.Missile);
            list.Add(o);
        }
        return new JsonObject { ["members"] = list };
    }

    public static void Read(JsonNode? node)
    {
        var marks = new List<WeaponSetMarks.MemberMarks>();
        if (node?["members"] is JsonArray list)
            foreach (var m in list)
            {
                if (m?["name"]?.GetValue<string>() is not { } name)
                    continue;
                WeaponSetMarks.MarkRef? I(string k) =>
                    m[k] is JsonObject o && o["index"] is JsonValue v && v.TryGetValue<int>(out var i) && i >= 0
                    && o["item"] is JsonValue kv && kv.TryGetValue<string>(out var key)
                        ? new WeaponSetMarks.MarkRef(i, key) : null;
                marks.Add(new WeaponSetMarks.MemberMarks(name, I("melee"), I("shield"), I("missile")));
            }
        Marks.Load(marks);
    }
}

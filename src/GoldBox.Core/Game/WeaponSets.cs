using System.Runtime.CompilerServices;
using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// QoL option WEAPON SETS (user, s86; docs/qol-plan.md "Melee and missile weapons"): no Gold Box game has it. Off = the
// original (nothing here runs). Only one set is ever readied in the rules (item byte 0x34, the slots START 0x1758
// rebuilds, hands 0x100 stay legal); "both equipped" is what the player sees. Swaps go through the ported Ready
// 0x2250A (ItemCommands.Ready) with START 0x1758 after each step and 0x1351E after the swap, so every refusal is the
// original's own message and nothing is free that the original does not make free (its in-fight Ready costs nothing).

/// <summary>What a mark makes an item: the melee weapon, the melee set's shield, or the missile weapon.</summary>
public enum WeaponRole : byte { None = 0, Melee = 1, Shield = 2, Missile = 3 }

/// <summary>A character's two sets: the melee weapon (null: none better than its natural attack) and shield, and the
/// missile weapon (null: none).</summary>
public readonly record struct WeaponSet(byte[]? Melee, byte[]? Shield, byte[]? Missile);

/// <summary>
/// The player's marks, kept on the item records themselves (by reference, so SORT ITEMS and a trade keep them; a Join or
/// Halve makes a new record without one). Never written into the record's bytes: the engine save keeps them in its own
/// section (<see cref="Snapshot"/> / <see cref="Load"/>, by member name and item index), exports never see them.
/// </summary>
public sealed class WeaponSetMarks
{
    private ConditionalWeakTable<byte[], StrongBox<WeaponRole>> _roles = new();
    private readonly List<MemberMarks> _pending = [];

    /// <summary>A marked item in the save: its index in the member's pack as saved and its key (<see cref="KeyOf"/>),
    /// so a pack sorted, dropped from or joined since still finds the right item (or none).</summary>
    public sealed record MarkRef(int Index, string Key);

    /// <summary>A member's marks in the save (null = not marked).</summary>
    public sealed record MemberMarks(string Name, MarkRef? Melee, MarkRef? Shield, MarkRef? Missile);

    /// <summary>An item's key: type 0x2E, name words 0x2F–0x31 and plus 0x32, as hex.</summary>
    public static string KeyOf(byte[] item) => Convert.ToHexString(item, 0x2E, 5);

    public WeaponRole Role(byte[] item) => _roles.TryGetValue(item, out var b) ? b.Value : WeaponRole.None;

    /// <summary>Marks <paramref name="item"/> of <paramref name="c"/> with <paramref name="role"/> (None clears it). A
    /// character has at most one item per role: an older mark of that role in its pack is cleared.</summary>
    public void Mark(EclCharacter c, byte[] item, WeaponRole role)
    {
        Settle(c);
        if (role != WeaponRole.None)
            foreach (var other in c.Items)
                if (!ReferenceEquals(other, item) && Role(other) == role)
                    _roles.Remove(other);
        _roles.Remove(item);
        if (role != WeaponRole.None)
            _roles.Add(item, new StrongBox<WeaponRole>(role));
    }

    /// <summary>The item of <paramref name="c"/>'s pack marked <paramref name="role"/>, or null.</summary>
    public byte[]? Marked(EclCharacter c, WeaponRole role)
    {
        Settle(c);
        foreach (var it in c.Items)
            if (Role(it) == role)
                return it;
        return null;
    }

    /// <summary>The marks of the members in <paramref name="party"/> (and those loaded for members not met since), for a
    /// save. Members with no mark are left out.</summary>
    public IReadOnlyList<MemberMarks> Snapshot(IEnumerable<EclCharacter> party)
    {
        var list = new List<MemberMarks>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var c in party)
        {
            Settle(c);
            MarkRef? Index(WeaponRole r)
            {
                for (int i = 0; i < c.Items.Count; i++)
                    if (Role(c.Items[i]) == r)
                        return new MarkRef(i, KeyOf(c.Items[i]));
                return null;
            }
            var m = new MemberMarks(c.Name, Index(WeaponRole.Melee), Index(WeaponRole.Shield), Index(WeaponRole.Missile));
            seen.Add(c.Name);
            if (m.Melee is not null || m.Shield is not null || m.Missile is not null)
                list.Add(m);
        }
        list.AddRange(_pending.Where(p => !seen.Contains(p.Name)));
        return list;
    }

    /// <summary>A save's marks: every earlier mark is dropped; each member's marks are put on its items the first time
    /// the member is looked at (its pack order is the one the save wrote).</summary>
    public void Load(IEnumerable<MemberMarks> marks)
    {
        _roles = new();
        _pending.Clear();
        _pending.AddRange(marks);
    }

    /// <summary>A member's name changed: the marks still waiting for it by the old name follow.</summary>
    public void Renamed(string old, string now)
    {
        for (int i = 0; i < _pending.Count; i++)
            if (_pending[i].Name == old)
                _pending[i] = _pending[i] with { Name = now };
    }

    private void Settle(EclCharacter c)
    {
        int k = _pending.FindIndex(p => p.Name == c.Name);
        if (k < 0)
            return;
        var p = _pending[k];
        _pending.RemoveAt(k);
        // The item at the saved index when its key matches; else the first item of that key with no role yet (the pack
        // was sorted or changed since); else the mark is dropped (the default set applies).
        void Put(MarkRef? m, WeaponRole r)
        {
            if (m is null)
                return;
            byte[]? it = m.Index >= 0 && m.Index < c.Items.Count && KeyOf(c.Items[m.Index]) == m.Key ? c.Items[m.Index] : null;
            it ??= c.Items.FirstOrDefault(i => KeyOf(i) == m.Key && Role(i) == WeaponRole.None);
            if (it is null)
                return;
            _roles.Remove(it);
            _roles.Add(it, new StrongBox<WeaponRole>(r));
        }
        Put(p.Melee, WeaponRole.Melee);
        Put(p.Shield, WeaponRole.Shield);
        Put(p.Missile, WeaponRole.Missile);
    }
}

/// <summary>
/// The weapon sets of the QoL option (null where the option is off): the sets (<see cref="Sets"/>, the marks or, where
/// none, the original's best-weapon worth 0xBE4D as the AI's 0xBF8A picks), FIRE's show rule (<see cref="FireOffered"/>)
/// and the swaps (<see cref="ReadyMissile"/>, <see cref="ReadyMelee"/>, <see cref="Swap"/>).
/// </summary>
public sealed class WeaponSets(WeaponSetMarks marks)
{
    public WeaponSetMarks Marks { get; } = marks;

    /// <summary>The item handler 0x2AEEA Ready runs for kind 0x3E &gt; 0x7F.</summary>
    public Action<EclCharacter, byte[], bool>? ItemHandler { get; set; }
    /// <summary>A Ready refusal's message (START 0x1693, the original's words); the item is the one the message names.</summary>
    public Action<EclCharacter, ItemNotice, byte[]?>? Notice { get; set; }
    /// <summary>The panel is drawn again after a swap in a fight (START 0x1583, as the AI's 0xBF8A).</summary>
    public Action<EclCharacter>? PanelRedrawn { get; set; }

    private static byte Hands(BaseItemTable items, byte[] it) => items[it[0x2E], 1];
    private static bool IsRanged(BaseItemTable items, byte[] it) => items[it[0x2E], BaseItemTable.Range] > 1;

    /// <summary>START 0x39E6 on a given weapon: ranged and flags AND 0x14 = 0x14 (hand axe, club, hammer, spear).</summary>
    public static bool IsThrowable(BaseItemTable items, byte[] it) =>
        IsRanged(items, it) && (items[it[0x2E], BaseItemTable.Flags] & 0x14) == 0x14;

    /// <summary>
    /// START 0x3A2B for <paramref name="weapon"/> as if it were readied: flags bit 4 → the weapon itself; bit 3 with bit 0
    /// → the arrows slot, then bit 7 → the bolts slot (each replaces the pick). Where that slot is empty, an arrows (0x49)
    /// / bolts (0x1C) item in the pack that is not readied is <paramref name="toReady"/> (the swap readies it). True when
    /// ammunition is found or the flags are exactly 0x0A (the sling).
    /// </summary>
    public static bool AmmoFor(BaseItemTable items, EclCharacter c, byte[] weapon, out byte[]? ammo, out byte[]? toReady)
    {
        var eq = FightRules.Equipment(c, items);
        byte flags = items[weapon[0x2E], BaseItemTable.Flags];
        ammo = null;
        toReady = null;
        // The game's arrow and bolt types (PoR / Curse 0x49 / 0x1C; SotSB 0x1E / 0x0C; PoD 0x1E / 0x0C or 0x4A).
        byte[]? Pack(bool arrows) => c.Items.FirstOrDefault(i => (arrows ? i[0x2E] == items.ArrowType : items.IsBolt(i[0x2E], items.BoltType))
                                                               && i[CombatRules.ItemEquipped] == 0);
        if ((flags & 0x10) != 0)
            ammo = weapon;
        if ((flags & 8) != 0)
        {
            if ((flags & 1) != 0)
            {
                ammo = eq[FightRules.SlotArrows];
                toReady = ammo is null ? Pack(true) : null;
                ammo ??= toReady;
            }
            if ((flags & 0x80) != 0)
            {
                ammo = eq[FightRules.SlotBolts];
                toReady = ammo is null ? Pack(false) : null;
                ammo ??= toReady;
            }
        }
        return ammo is not null || flags == 0x0A;
    }

    /// <summary>
    /// <paramref name="c"/>'s sets. Unmarked roles take 0xBF8A's picks over the items the class can use (base byte 13
    /// AND 0xB0): with 0x100 less the readied weapon's and off-hand item's hands, the best ranged weapon (flags bit 3 or
    /// 4, worth above 1), the best melee weapon (flags bit 3 clear, worth above the natural attack 0xA3 × 0xA5 + 2 ×
    /// 0xA7) and the best shield (base slot 1, plus + 1 above 0). A mark wins when its item is still in the pack and is
    /// a weapon (slot 0; a missile one ranged) or, for the shield, slot 1.
    /// </summary>
    public WeaponSet Sets(BaseItemTable items, EclCharacter c)
    {
        var eq = FightRules.Equipment(c, items);
        byte hands = c[CreatureField.HandsUsed];
        if (eq[FightRules.SlotWeapon] is { } w0)
            hands = (byte)(hands - Hands(items, w0));
        if (eq[FightRules.SlotOffHand] is { } o0)
            hands = (byte)(hands - Hands(items, o0));
        byte[]? ranged = null, melee = null, shield = null;
        byte rangedP = 1, shieldP = 0;
        byte meleeP = (byte)(c[CreatureField.BaseDice] * c[CreatureField.BaseSides]);
        if ((sbyte)c[CreatureField.BaseBonus] > 0)
            meleeP = (byte)(meleeP + (sbyte)c[CreatureField.BaseBonus] * 2);
        foreach (var it in c.Items)
        {
            int t = it[0x2E];
            bool usable = (items[t, 13] & c[CreatureField.ItemUsability]) != 0;
            byte flags = items[t, BaseItemTable.Flags];
            if (items[t, BaseItemTable.Slot] == 0 && usable)
            {
                byte p = MonsterAi.WeaponPriority(items, c, it, null, hands);
                if ((flags & 0x18) != 0 && p > rangedP && IsRanged(items, it))
                {
                    ranged = it;
                    rangedP = p;
                }
                if ((flags & 8) == 0 && p > meleeP)
                {
                    melee = it;
                    meleeP = p;
                }
            }
            if (items[t, BaseItemTable.Slot] == 1 && usable)
            {
                byte p = (sbyte)it[CombatRules.ItemPlus] >= 0 ? (byte)((sbyte)it[CombatRules.ItemPlus] + 1) : (byte)0;
                if (p > shieldP)
                {
                    shield = it;
                    shieldP = p;
                }
            }
        }
        if (Marks.Marked(c, WeaponRole.Melee) is { } m && CanStrikeAdjacent(items, m))
            melee = m;
        if (Marks.Marked(c, WeaponRole.Missile) is { } r && items[r[0x2E], BaseItemTable.Slot] == 0 && IsRanged(items, r))
            ranged = r;
        if (Marks.Marked(c, WeaponRole.Shield) is { } s && items[s[0x2E], BaseItemTable.Slot] == 1)
            shield = s;
        return new WeaponSet(melee, shield, ranged);
    }

    /// <summary>A weapon (base slot 0) that strikes next to an enemy: not ranged (range 1 or less), or throwable (Aim's
    /// rule 0x1529B and the move-attack 0xA54C refuse any other ranged weapon there). Only such a weapon can be the
    /// melee set's.</summary>
    public static bool CanStrikeAdjacent(BaseItemTable items, byte[] it) =>
        items[it[0x2E], BaseItemTable.Slot] == 0 && (!IsRanged(items, it) || IsThrowable(items, it));

    /// <summary>The readied weapon is a missile weapon that cannot strike next to an enemy (ranged, not throwable).</summary>
    public static bool MissileInHand(BaseItemTable items, EclCharacter c) =>
        FightRules.HasRangedWeapon(c, items) && !FightRules.HasThrowableWeapon(c, items);

    /// <summary>
    /// FIRE is shown when it can work: a missile weapon that is not the melee weapon itself (a thrown melee weapon needs
    /// no swap: Aim throws it), with ammunition (<see cref="AmmoFor"/>), and no enemy next to the character (START
    /// 0x2FD3 range 1) unless the missile weapon is throwable (Aim's own rule 0x1529B).
    /// </summary>
    public bool FireOffered(Fight f, EclCharacter c)
    {
        var sets = Sets(f.Items, c);
        if (sets.Missile is not { } missile || ReferenceEquals(missile, sets.Melee))
            return false;
        if (!AmmoFor(f.Items, c, missile, out _, out _))
            return false;
        return IsThrowable(f.Items, missile) || FightSearch.EnemiesNear(f, c, 1).Count == 0;
    }

    /// <summary>FIRE's swap in a fight: the missile set readied (<see cref="Swap"/>), then attacks left (0x1351E) and the
    /// panel. False when a refusal kept the set from being readied (its message shown; nothing changed).</summary>
    public bool ReadyMissile(Fight f, EclCharacter c)
    {
        var sets = Sets(f.Items, c);
        return sets.Missile is { } m && InFight(f, c, () => Swap(f.Items, c, m, null, true, f.RecalculateStats, FightItemScreens.InFight, f.ReadyItem));
    }

    /// <summary>The melee set readied in a fight (Aim or a move into an enemy with a missile weapon in hand). False when
    /// a refusal kept it (message shown), or the character has no melee set to change to (nothing to do).</summary>
    public bool ReadyMelee(Fight f, EclCharacter c)
    {
        var sets = Sets(f.Items, c);
        var eq = FightRules.Equipment(c, f.Items);
        if (sets.Melee is null && eq[FightRules.SlotWeapon] is null)
            return false;
        return InFight(f, c, () => Swap(f.Items, c, sets.Melee, sets.Shield, false, f.RecalculateStats, FightItemScreens.InFight, f.ReadyItem));
    }

    private bool InFight(Fight f, EclCharacter c, Func<bool> swap)
    {
        var before = FightRules.Equipment(c, f.Items)[FightRules.SlotWeapon];
        bool ok = swap();
        if (!ReferenceEquals(before, FightRules.Equipment(c, f.Items)[FightRules.SlotWeapon]))
        {
            FightRules.RecalcAttacksLeft(c, f.Record(c), f.Items, f.State, f.Effects, f.Program == FightProgram.Cotab || f.Pod);
            PanelRedrawn?.Invoke(c);
        }
        return ok;
    }

    /// <summary>
    /// Readies <paramref name="weapon"/> (null: none, the natural attack) and, for the melee set, <paramref name="shield"/>
    /// through Ready 0x2250A (<see cref="ItemCommands.Ready"/>), with <paramref name="recalc"/> (START 0x1758) after each
    /// step so the hands byte 0x100 is right for the next. First, with nothing changed: a cursed weapon in hand that is
    /// not the one wanted, or (missile) a cursed off-hand item the missile weapon's hands need free, refuses with "It's
    /// Cursed". Then the weapon in hand is unreadied, the off-hand item too when the missile weapon's hands need it
    /// free, and the weapon readied; for a missile weapon its ammunition is readied when its slot is empty and the pack
    /// has some (<see cref="AmmoFor"/>). For the melee set the shield is readied when the off hand is free and the
    /// weapon leaves a hand. A refusal of the wanted weapon (wrong class) shows its message and puts the old weapon
    /// and off-hand item back. Returns whether the wanted weapon is in hand.
    /// </summary>
    public bool Swap(BaseItemTable items, EclCharacter c, byte[]? weapon, byte[]? shield, bool missile,
        Action<EclCharacter> recalc, byte context, Func<EclCharacter, byte[], ReadyResult>? ready = null)
    {
        // The game's own Ready where it is not PoR's 0x2250A (PoD tpov_00aa:1845, Fight.ReadyItem).
        ReadyResult Do(byte[] it) => ready?.Invoke(c, it) ?? ItemCommands.Ready(items, c, it, context, ItemHandler);
        recalc(c);
        var eq = FightRules.Equipment(c, items);
        var cur = eq[FightRules.SlotWeapon];
        var off = eq[FightRules.SlotOffHand];
        bool change = !ReferenceEquals(cur, weapon);
        if (change && cur is not null && cur[ItemCommands.Cursed] != 0)
        {
            Notice?.Invoke(c, ItemNotice.Cursed, cur);
            return false;
        }
        bool freeOff = missile && weapon is not null && off is not null && !ReferenceEquals(off, weapon)
                       && Hands(items, weapon) + Hands(items, off) > 2;
        if (freeOff && off![ItemCommands.Cursed] != 0)
        {
            Notice?.Invoke(c, ItemNotice.Cursed, off);
            return false;
        }
        bool Ready(byte[] it)
        {
            var r = Do(it);
            recalc(c);
            if (r.Message)
                Notice?.Invoke(c, FightItemScreens.Notice(r.Refusal), r.Refusal == ReadyRefusal.SlotTaken ? r.InTheWay : it);
            return r.Refusal == ReadyRefusal.None;
        }
        if (change)
        {
            if (cur is not null)
                Ready(cur); // unready (not cursed: tested above)
            if (freeOff)
                Ready(off!);
            if (weapon is not null && weapon[ItemCommands.Readied] == 0 && !Ready(weapon))
            {
                // Put back what was in hand (each was readied a moment ago, so it fits again).
                if (freeOff && off![ItemCommands.Readied] == 0)
                    Do(off);
                recalc(c);
                if (cur is not null && cur[ItemCommands.Readied] == 0)
                    Do(cur);
                recalc(c);
                return false;
            }
        }
        if (missile && weapon is not null && AmmoFor(items, c, weapon, out _, out var toReady) && toReady is not null)
            Ready(toReady);
        if (!missile && shield is not null && shield[ItemCommands.Readied] == 0)
        {
            var now = FightRules.Equipment(c, items);
            if (now[FightRules.SlotOffHand] is null && c[CreatureField.HandsUsed] + Hands(items, shield) <= 2)
                Ready(shield);
        }
        return weapon is null ? FightRules.Equipment(c, items)[FightRules.SlotWeapon] is null
            : weapon[ItemCommands.Readied] != 0;
    }
}

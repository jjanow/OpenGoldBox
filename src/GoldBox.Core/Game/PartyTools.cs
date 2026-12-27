using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// The Gold Box Companion's party tools and cheats (docs/party-tools.md; GBC.txt sections 2 and 3), each a Client
/// option that is off by default. No original program has them: GBC changes the running game's memory. Where a tool
/// repeats a rule of the program it calls the engine's port of that routine (the training hall's level-up, the rest's
/// heal, Restoration, the level stats) instead of a formula of its own; the rest is plain record edits, said so.
/// PoR DOS records (285 bytes, docs/re/character-format.md).
/// </summary>
public static class PartyTools
{
    public static readonly CreatureRef Status = CreatureField.Status,
        Race = CreatureField.Race,
        ClassByte = CreatureField.Class,
        Levels = CreatureField.Levels,
        Hp = CreatureField.Hp,
        HpMax = CreatureField.HpMax,
        DrainLevels = CreatureField.DrainLevels,
        Npc = CreatureField.Npc,
        Auto = CreatureField.AutoCombat;
    public const int ItemHidden = 0x35, ItemCount = 0x39, ItemType = 0x2E, ItemPlus = 0x32, ItemReadied = 0x34, Human = 7;

    /// <summary>The most items a PoR character carries (the Halve and take-item tests stop at 16, START 0x20A9).</summary>
    public const int MaxItems = 16;

    /// <summary>
    /// The item types auto-ammo tops up: arrows 0x49 and bolts 0x1C (the program's own ammunition types, START
    /// 0x0BA0 / FightRules.Equipment) and darts 9 (PoR's ITEMS data: the stacked thrown weapon). GBC keeps
    /// "arrows/bolts/darts". Curse's are the same numbers; SotSB's are <see cref="SotsbAmmoTypes"/>.
    /// </summary>
    public static readonly byte[] AmmoTypes = [0x49, 0x1C, 0x09];

    /// <summary>
    /// SotSB's ammunition types: arrows 0x1E and bolts 0x0C (its stat recalculation <c>tpov_0151:2141</c>'s ammunition
    /// slots, docs/re/sotsb-save.md; <see cref="SotsbRecalc.ArrowType"/>) and darts 5 (the item word of type 5, as 0x1E's
    /// is the arrow and 0x0C's the quarrel; its ITEMS row has PoR's dart's damage 1d2 / 1d3, hands and rate).
    /// </summary>
    public static readonly byte[] SotsbAmmoTypes = [SotsbRecalc.ArrowType, SotsbRecalc.BoltType, 0x05];

    /// <summary>A Secret of the Silver Blades record (<see cref="CreatureLayout.Sotsb"/>).</summary>
    public static bool IsSotsb(EclCharacter c) => ReferenceEquals(c.Layout, CreatureLayout.Sotsb);

    /// <summary>A Pools of Darkness record (<see cref="CreatureLayout.Pod"/>; <see cref="PodPartyTools"/>).</summary>
    public static bool IsPod(EclCharacter c) => ReferenceEquals(c.Layout, CreatureLayout.Pod);

    /// <summary>A Dark Queen of Krynn record (<see cref="CreatureLayout.Dqk"/>): Pools' rules, the Krynn races.</summary>
    public static bool IsDqk(EclCharacter c) => ReferenceEquals(c.Layout, CreatureLayout.Dqk);

    /// <summary>A Champions of Krynn or Death Knights of Krynn record.</summary>
    public static bool IsCok(EclCharacter c) => KrynnRecord.IsKrynn(c);

    /// <summary>The ammunition types of <paramref name="c"/>'s game (PoR's and Curse's are the same numbers; CoK's
    /// are SotSB's: arrows 0x1E and bolts 0x0C, <see cref="CokRecalc.ArrowType"/>, and the same ITEMS rows, darts 5).</summary>
    public static byte[] AmmoTypesOf(EclCharacter c) => IsSotsb(c) || IsCok(c) ? SotsbAmmoTypes : IsPod(c) || IsDqk(c) ? PodPartyTools.AmmoTypes : AmmoTypes;

    /// <summary>The human race code of <paramref name="c"/>'s game: 7 (PoR, Curse), 6 on SotSB (its races 1 elf, 2
    /// half-elf, 3 dwarf, 4 gnome, 5 halfling, 6 human; sotsb-start-menu.md), 6 on CoK (0 Silvanesti … 5 kender, 6 human; DS:1140),
    /// 5 on PoD (0 elf … 4 halfling, 5 human, 6 monster).</summary>
    public static byte HumanOf(EclCharacter c) => IsSotsb(c) || IsCok(c) || IsDqk(c) ? (byte)6 : IsPod(c) ? PodPartyTools.Human : (byte)Human;

    // ---- Level up without a training hall --------------------------------------------------------------------------

    /// <summary>
    /// GBC's "level up" (no hall, free, several levels at once, no experience lost): while the character is okay
    /// (status 0, the hall's first test) and some class can rise by the hall's own test (<see cref="TrainingHall.Scan"/>:
    /// the experience reaches the next threshold, the class's table goes on, the race limit START 0x3AF7 does not stop
    /// it), the hall's level-up runs on those classes (<see cref="TrainingHall.Train"/> with the program's cheat
    /// path, which skips the 1000 gold): levels + 1, drained levels paid back, level stats 0x2AA87, a new magic-user
    /// spell (<paramref name="learn"/>), hit dice rolled with the game's generator. The experience cap the hall writes
    /// (one level per visit) is not applied. Unlike GBC, the race limit stays (the race hack lifts it). Returns the number of trainings done (0: nothing could rise).
    /// </summary>
    public static int LevelUp(EclCharacter c, TrainingTables t, Func<ushort, ushort> random, Func<IReadOnlyList<int>, int> learn)
    {
        int done = 0;
        while (c[Status] == 0 && done < 40)
        {
            var (_, ok, _) = TrainingHall.Scan(c, cheat: false, t);
            if (ok == 0)
                break;
            TrainingHall.Train(c, ok, cheat: true, t, random, learn);
            done++;
        }
        return done;
    }

    /// <summary>The classes (0..7) that <see cref="LevelUp"/> would raise now, with the level each becomes.</summary>
    public static List<(int Class, int NewLevel)> CanRise(EclCharacter c, TrainingTables t)
    {
        if (c[Status] != 0)
            return [];
        var (_, ok, _) = TrainingHall.Scan(c, cheat: false, t);
        return ok == 0 ? [] : TrainingHall.Raised(c, ok, t);
    }

    // ---- Fix stats -------------------------------------------------------------------------------------------------

    /// <summary>
    /// GBC's "fix stats": THAC0, saving throws, spell slots and thief skills from the levels, by the program's level-stats
    /// routine 0x2AA87 (<see cref="LevelStats.Apply"/>) and its tables, as after a level change.
    /// </summary>
    public static void FixStats(EclCharacter c, LevelStatsTables t) => LevelStats.Apply(c, t);

    // ---- Encamp-fix and fix drain ----------------------------------------------------------------------------------

    /// <summary>
    /// GBC's "encamp-fix" (instant, no game time): the rest's heal (0x2463D: <paramref name="heal"/> = 0x2C647 one
    /// point, no bypass, <see cref="EffectHandlers.RestoreHitPoints"/>) repeated until the character is at its maximum
    /// or the heal refuses (a status it does not heal, the rot effect 0x32), as that many days of rest would heal.
    /// Spells, effect timers and the clock are left alone. Returns the hit points healed.
    /// </summary>
    public static int EncampFix(EclCharacter c, Func<EclCharacter, bool> heal)
    {
        int healed = 0;
        while (c.Hp < c.HpMax) // whole hit points, above 255 too (docs/re/wide-hp.md)
        {
            int before = c.Hp;
            if (!heal(c) || c.Hp <= before)
                break;
            healed += c.Hp - before;
        }
        return healed;
    }

    /// <summary>
    /// GBC's "fix drain" (with encamp-fix): Restoration (spell 56, 0x29C5B, <see cref="FightSpells.RestoreLevel"/>) once
    /// per drained level (record 0x74) while a class qualifies for it (<see cref="FightSpells.RestorationClass"/>; the
    /// program's no-class path, which raises the byte after the levels, is not taken). Returns the levels restored.
    /// </summary>
    public static int FixDrain(EclCharacter c, FightSpells spells)
    {
        int n = 0;
        while (c[DrainLevels] > 0 && n < 40 && spells.RestorationClass(c) is not null)
        {
            spells.RestoreLevel(c);
            n++;
        }
        return n;
    }

    /// <summary>
    /// FIX DRAIN on a Curse game: Curse's Restoration (<c>tpov_00c2:3d68</c>, <see cref="FightSpells.CotabRestore"/>) once
    /// per drained level (record 0xE7). Curse's routine always takes the drained level and its hit points back; with no
    /// class to raise it gives no level (an original bug fixed there), so the loop ends with the drain. Returns the
    /// drained levels taken back.
    /// </summary>
    public static int CotabFixDrain(EclCharacter c, FightSpells spells)
    {
        int n = 0;
        while (c[DrainLevels] > 0 && n < 40 && spells.CotabRestore(c))
            n++;
        return n;
    }

    // ---- Race hack -------------------------------------------------------------------------------------------------

    /// <summary>
    /// GBC's "race hack": a demi-human (race 1..6) becomes human (7), so the race level limits (START 0x3AF7) no longer
    /// stop the training. On SotSB (<see cref="HumanOf"/>): races 1..5 become human 6, so its training's limits
    /// (<see cref="SotsbTraining.AtRaceLimit"/>) no longer stop it; on PoD races 0..4 become human 5
    /// (<see cref="PodTraining.AtRaceLimit"/>, DS:7CDE), the monster race 6 stays. Returns the race it had, or null when there was nothing to change. Only the race byte
    /// changes; racial effects (infravision…) stay. <see cref="RestoreRace"/> puts it back.
    /// </summary>
    public static byte? RaceHack(EclCharacter c)
    {
        byte race = c[Race], human = HumanOf(c);
        if (race < (IsPod(c) || IsCok(c) || IsDqk(c) ? 0 : 1) || race >= human) // PoD's elf and CoK's Silvanesti are race 0
            return null;
        c[Race] = human;
        return race;
    }

    /// <summary>GBC's "restore races": the race byte back to <paramref name="race"/> (what <see cref="RaceHack"/> returned).</summary>
    public static void RestoreRace(EclCharacter c, byte race) => c[Race] = race;

    // ---- PoR class conversions -------------------------------------------------------------------------------------

    /// <summary>The conversions GBC offers for PoR (2.31, "experimental"): a level-1 fighter to paladin or ranger, a
    /// level-1 thief to monk. Class codes (record 0x2F) and level slots are the same numbers in PoR.</summary>
    public static readonly (int From, int To)[] Conversions = [(2, 3), (2, 4), (6, 7)];

    /// <summary>Why a class conversion is refused.</summary>
    public enum ConvertRefusal { None, NotSingleClass, NotLevelOne, Abilities, Alignment }

    /// <summary>
    /// The test before <see cref="ConvertClass"/>: the character is single-classed in <paramref name="from"/> (class
    /// code = the slot) at level 1, its abilities meet the program's class minimums for <paramref name="to"/> (DS:3F81,
    /// class × 6 + ability, the table Create clamps by) and its alignment is one the program's alignment list offers
    /// <paramref name="to"/> (DS:3FE7, count then codes; an empty list is not checked). Tables from
    /// <paramref name="data"/>, the program's data segment.
    /// </summary>
    public static ConvertRefusal CanConvert(EclCharacter c, int from, int to, byte[] data)
    {
        byte At(int o) => o >= 0 && o < data.Length ? data[o] : (byte)0;
        if (c[ClassByte] != from)
            return ConvertRefusal.NotSingleClass;
        for (int k = 0; k < 8; k++)
            if (k != from && (sbyte)c[Levels + k] > 0)
                return ConvertRefusal.NotSingleClass;
        if (c[Levels + from] != 1)
            return ConvertRefusal.NotLevelOne;
        for (int stat = 0; stat < 6; stat++)
            if (c[CreatureField.Abilities + stat] < At(CreationTables.ClassMinimums + to * 6 + stat))
                return ConvertRefusal.Abilities;
        int n = At(CreationTables.AlignmentsByClass + 10 * to);
        if (n > 0)
        {
            bool found = false;
            for (int k = 1; k <= n && k < 10; k++)
                found |= At(CreationTables.AlignmentsByClass + 10 * to + k) == c[CreatureField.Alignment];
            if (!found)
                return ConvertRefusal.Alignment;
        }
        return ConvertRefusal.None;
    }

    /// <summary>
    /// The conversion: the level moves from slot <paramref name="from"/> to <paramref name="to"/>, the class code becomes
    /// <paramref name="to"/>, and the level stats (0x2AA87) run. Items are not checked (GBC: "no items"): a readied item
    /// the new class may not use stays readied. Experience is kept (both classes start at 0).
    /// </summary>
    public static void ConvertClass(EclCharacter c, int from, int to, LevelStatsTables t)
    {
        c[Levels + to] = c[Levels + from];
        c[Levels + from] = 0;
        c[ClassByte] = (byte)to;
        LevelStats.Apply(c, t);
        PorKnights.GiveEffects(c);
    }

    /// <summary>The class conversions option (set by the Client): converted paladins and rangers sweep.</summary>
    public static Func<bool> ConvertedSweeps { get; set; } = () => false;

    private static bool IsPor(EclCharacter c) => PorKnights.IsPor(c);

    /// <summary>
    /// The sweep budget a creature's round starts with (GAME.OVR 0x127FB: record 0x6B). In Pool of Radiance,
    /// or with <see cref="ConvertedSweeps"/> on, a party-side creature (0x10E = 0) whose class code is paladin (3) or ranger (4), with fighter level 0 and a
    /// level in that class, gets that level, as a fighter of that level has. Ours (docs/party-tools.md "Paladin and
    /// ranger sweeps"): GBC gave such members fighter levels for the fight; the record is not changed here.
    /// </summary>
    public static byte SweepBudget(EclCharacter c)
    {
        byte budget = c[CreatureField.SweepLevel];
        if (!((IsPor(c) && PorKnights.Ours) || ConvertedSweeps()) || IsCok(c)) // no conversions on CoK (its class numbers are its own)
            return budget;
        int cls = c[ClassByte];
        if ((cls != 3 && cls != 4) || c[CreatureField.Hostile] != 0 || (sbyte)c[Levels + 2] > 0)
            return budget;
        sbyte lvl = (sbyte)c[Levels + cls];
        return lvl > budget ? (byte)lvl : budget;
    }

    // ---- Inventory copy --------------------------------------------------------------------------------------------

    /// <summary>
    /// GBC's inventory duplication (SGE "duplicate one character's inventory to another"): a copy of each of
    /// <paramref name="from"/>'s items is added to <paramref name="to"/>, unreadied, until it carries <see cref="MaxItems"/>.
    /// Returns the items copied. The caller recalculates (START 0x1758).
    /// </summary>
    public static int CopyInventory(EclCharacter from, EclCharacter to)
    {
        int n = 0;
        foreach (var it in from.Items.ToList())
        {
            if (to.Items.Count >= MaxItems)
                break;
            var copy = (byte[])it.Clone();
            copy[ItemReadied] = 0;
            to.Items.Add(copy);
            n++;
        }
        return n;
    }

    // ---- Item cheats -----------------------------------------------------------------------------------------------

    /// <summary>GBC's auto-identify on one character: every item's hide mask (item 0x35) cleared, as the shop's Id does.
    /// Returns the items newly identified.</summary>
    public static int IdentifyAll(EclCharacter c)
    {
        int n = 0;
        foreach (var it in c.Items)
            if (it[ItemHidden] != 0)
            {
                it[ItemHidden] = 0;
                n++;
            }
        return n;
    }

    /// <summary>
    /// GBC's auto-ammo on one character: every stack of an <see cref="AmmoTypes"/> type with a count of 1 or more and a
    /// plus of at most <paramref name="maxPlus"/> is raised to <paramref name="amount"/> (never lowered). Returns the
    /// stacks topped up.
    /// </summary>
    public static int TopUpAmmo(EclCharacter c, int amount, int maxPlus)
    {
        int n = 0;
        amount = Math.Clamp(amount, 1, 255);
        foreach (var it in c.Items)
            if (AmmoTypesOf(c).Contains(it[ItemType]) && it[ItemCount] >= 1 && it[ItemCount] < amount && (sbyte)it[ItemPlus] <= maxPlus)
            {
                it[ItemCount] = (byte)amount;
                n++;
            }
        return n;
    }

    /// <summary>
    /// GBC's "auto-disable quickfight" after a fight: Quick (record 0x10F) off for every member the program's own
    /// "party back to manual" (the space key, 0xBB81 / FightMenu PartyToManual) would take back: not an NPC
    /// (0x84 &lt; 0x80) and not animated (status 1). Returns the members changed.
    /// </summary>
    public static int QuickOff(IEnumerable<EclCharacter> party)
    {
        int n = 0;
        foreach (var c in party)
            if (c[Npc] < 0x80 && c[Status] != 1 && c[Auto] != 0)
            {
                c[Auto] = 0;
                n++;
            }
        return n;
    }

    // ---- Inventory sorting (ours) ----------------------------------------------------------------------------------

    /// <summary>
    /// Inventory sorting (ours: no Gold Box game nor GBC has it): readied items first, then by the base item slot
    /// (ITEMS byte 0: weapons, armour … scrolls), then by type, then the higher plus first; a stable sort, so equal
    /// items keep their order. Returns true when the order changed.
    /// </summary>
    public static bool SortItems(EclCharacter c, BaseItemTable items)
    {
        // a Dark Queen's bundle stands for its scrolls, which stay right behind it
        var sorted = DqkBundles.Listed(c)
            .Select((it, i) => (it, i))
            .OrderBy(x => x.it[ItemReadied] != 0 ? 0 : 1)
            .ThenBy(x => items[x.it[ItemType], BaseItemTable.Slot])
            .ThenBy(x => x.it[ItemType])
            .ThenByDescending(x => (sbyte)x.it[ItemPlus])
            .ThenBy(x => x.i)
            .SelectMany(x => c.PoolsRecord.IsDqk ? DqkBundles.With(c.Items, x.it) : [x.it])
            .ToList();
        if (sorted.SequenceEqual(c.Items))
            return false;
        c.Items.Clear();
        c.Items.AddRange(sorted);
        return true;
    }
}

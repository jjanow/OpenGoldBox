using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>PoD's global area DS:87F8 (1,024 bytes, VM $0001–$0400; e.g. <c>() => memory.PodGlobals</c>).</summary>
public delegate Span<byte> PodGlobalsSource();

/// <summary>A menu's answer: an entry (<see cref="IsKey"/> false) or a key the menu handed back (DS:AAE6 set: Esc
/// 0x1B, the arrows 0x48 / 0x50). A menu returns only entries it offered.</summary>
public readonly record struct PodMenuPick(byte Value, bool IsKey);

/// <summary>The summary's first line (PoD <c>tpov_004f:0b99</c>; the DS offset of its text in v1.10).</summary>
public enum PodSummaryLine
{
    /// <summary>No monster was met (DS:7FF4 = 0): DS:2481.</summary>
    NoMonsters = 0x2481,
    /// <summary>The party fled (DS:7FF5): DS:23B4, share shown 0.</summary>
    Fled = 0x23B4,
    /// <summary>Nobody won and the fight was not lethal (global byte 0x1C): DS:23DD, share shown 0.</summary>
    Lost = 0x23DD,
    /// <summary>The party won: DS:2406.</summary>
    Won = 0x2406,
}

/// <summary>The summary's last line (row 10), shown only when monsters were met.</summary>
public enum PodSummaryLootLine
{
    /// <summary>No line (no monsters).</summary>
    None = 0,
    /// <summary>Treasure is left (money or items): DS:2481.</summary>
    Treasure = 0x2481,
    /// <summary>No treasure: DS:24AA.</summary>
    NoTreasure = 0x24AA,
}

/// <summary>
/// What PoD's after-combat step calls outside its unit <c>tpov_004f</c> (the host wires these; the screens are its own).
/// </summary>
public interface IPodAfterCombatCalls
{
    /// <summary>PoD <c>tpov_00e2:0104(0, 0, id, c)</c>: the first effect <paramref name="id"/> leaves <paramref name="c"/>
    /// (its handler run as removed). Ported: <see cref="EffectHandlers.RemoveEffect"/>.</summary>
    void RemoveEffect(EclCharacter c, byte id);

    /// <summary>PoD <c>tpov_00ec:0484(0,0,0,0, item, owner)</c>: the item's name into its cache bytes (owner null: none).</summary>
    void NameItem(byte[] item, EclCharacter? owner);

    /// <summary>PoD <c>tpov_00ec:38fa(c)</c>: the byte the award stores at +0x1EC.</summary>
    byte LevelCheck(EclCharacter c);

    /// <summary>PoD <c>tpov_00ec:0ebf(c)</c>, the stat recalculation (ported: <see cref="PodRecalc"/>).</summary>
    void Recalculate(EclCharacter c);

    /// <summary>PoD <c>tpov_0075:3770(freeIcon, keepCount)</c>'s frees: the port has already taken <paramref name="c"/> off
    /// the list, moved the current creature and (keepCount false) lowered the party count, global byte 0x1F; the host
    /// frees its icon (<c>tpov_013e:0101</c>, with <paramref name="freeIcon"/>) and the record.</summary>
    void CreatureLeft(EclCharacter c, bool freeIcon, bool keepCount);

    /// <summary>FreeMem(0x16) of the creature's combat record (+0x1E7 then nil): the host drops it.</summary>
    void FreeCombatRecord(EclCharacter c);

    /// <summary>Resident 0142:00d4(0): the screen cleared.</summary>
    void ClearScreen();

    /// <summary>PoD <c>tpov_004f:145f</c>'s defeat texts (DS:9D92 = 2, DS:9D93 = 6 set by the port).</summary>
    void PartyGoneScreen();

    /// <summary>PoD <c>tpov_004f:0b99</c>'s texts and the key wait (<c>tpov_0108:1009</c>): the line, the share shown, the
    /// experience lines (global byte 0x1E = 0) and the treasure line.</summary>
    void SummaryScreen(PodSummaryLine line, int share, bool experienceLines, PodSummaryLootLine loot);

    /// <summary>PoD <c>tpov_004f:107c</c>'s menu: entries 0..5 (view, take, pool, share, detect, exit) offered as given
    /// (<c>tpov_0108:00ab</c>), then <c>tpov_0108:1009</c>. <paramref name="cursor"/> is DS:AAE5.</summary>
    PodMenuPick LootMenu(ReadOnlySpan<bool> offered, ref byte cursor);

    /// <summary>PoD <c>tpov_00ec:0987(on, DS:9CEE)</c>: the current member's mark off / on.</summary>
    void MarkCurrent(bool on);

    /// <summary>PoD <c>tpov_00aa:2f7b(key)</c>: the current member moves up / down (0x48 / 0x50).</summary>
    void MoveCurrent(byte key);

    /// <summary>PoD <c>tpov_00aa:0c9d</c>: view the current member.</summary>
    void View();

    /// <summary>PoD <c>tpov_00b5:0453</c>: pool money.</summary>
    void PoolMoney();

    /// <summary>PoD <c>tpov_00b5:0567</c>: share the money.</summary>
    void ShareMoney();

    /// <summary>PoD <c>tpov_00bb:121c(var, 0, 0, spell)</c>: detect magic with that spell.</summary>
    void DetectMagic(byte spell);

    /// <summary>PoD <c>tpov_004f:107c</c>'s question on leaving treasure (two texts, <c>tpov_0108:2254</c>): true = yes, leave.</summary>
    bool AskLeave();

    /// <summary>Resident 047f:0f07: the question's box cleared (after "no").</summary>
    void ClearAsk();

    /// <summary>PoD <c>tpov_004f:0f77</c>'s menu (<c>tpov_0108:00cb(2)</c>, <c>tpov_0108:1009</c>): 0 money, 1 items, 2 exit.</summary>
    PodMenuPick TakeMenu();

    /// <summary>PoD <c>tpov_00b5:0b93</c>: take money.</summary>
    void TakeMoney();

    /// <summary>PoD <c>tpov_00ec:2ed1</c>: the party list redrawn.</summary>
    void Redraw();

    /// <summary>PoD <c>tpov_00ec:07c0(DS:9CEE)</c>.</summary>
    void RefreshCurrent();

    /// <summary>PoD <c>tpov_004f:0d89</c>'s list (<c>tpov_0108:00cb(0)</c>, <c>tpov_0108:1d45</c>): true = leave; else
    /// <paramref name="cursor"/> is the chosen item's index in <paramref name="pool"/>.</summary>
    bool PickTreasureItem(IReadOnlyList<byte[]> pool, ref int cursor);

    /// <summary>PoD <c>tpov_0052:035e(item, var fail)</c>: the current member (DS:9CEE) takes a copy of the item; true when
    /// taken (fail = 0).</summary>
    bool GiveItem(byte[] item);

    /// <summary>PoD <c>tpov_00ec:3e0e</c>, at the step's end.</summary>
    void End();
}

/// <summary>The DS cells PoD's after-combat step reads and writes (bytes as the program keeps them).</summary>
public sealed class PodAfterCombatState
{
    /// <summary>DS:A7BE / A7C2 / A7C6: the treasure pool's money (platinum, gems, jewelry).</summary>
    public uint[] Money { get; init; } = new uint[3];
    /// <summary>DS:A7CA: the treasure pool's items, head first (63 bytes each; +0x2A..+0x2D stale).</summary>
    public List<byte[]> Items { get; init; } = [];
    /// <summary>DS:9CFA: the last thrown item (in <see cref="Items"/>), or null.</summary>
    public byte[]? LastThrown { get; set; }
    /// <summary>DS:880E: the demo runs.</summary>
    public byte Demo;
    /// <summary>DS:C57B: the experience share (a longint kept between fights).</summary>
    public int Share;
    /// <summary>DS:8814: the party is gone.</summary>
    public byte PartyGone;
    /// <summary>DS:7FF4: a monster was met (counted or removed).</summary>
    public byte MonstersFound;
    /// <summary>DS:7FF5: the party fled.</summary>
    public byte Fled;
    /// <summary>DS:7FF6: the pool holds money.</summary>
    public byte LootMoney;
    /// <summary>DS:7FF7: the pool holds items.</summary>
    public byte LootItems;
    /// <summary>DS:C57A: party members out of play or status 1.</summary>
    public byte OutOfPlay;
    /// <summary>DS:C57F: a party member is okay (status 0 or 1): won.</summary>
    public byte Won;
    /// <summary>DS:8815: texts type again.</summary>
    public byte TypesText;
    /// <summary>DS:880C: the game mode (6 after a fight).</summary>
    public byte GameMode;
    /// <summary>DS:9D92 / 9D93: set to 2 / 6 by the defeat screen.</summary>
    public byte D9D92, D9D93;
    /// <summary>DS:AAE5: the menus' cursor.</summary>
    public byte MenuCursor;
    /// <summary>DS:B01E..B023 (cleared at the start; B01E / B01F set as the step goes).</summary>
    public byte[] B01E { get; init; } = new byte[6];
    /// <summary>Notes on fixed original bugs met.</summary>
    public List<string> Diagnostics { get; } = [];
}

/// <summary>
/// Pools of Darkness v1.10's after-combat step, unit <c>tpov_004f</c> (docs/re/pod-after-combat.md): the driver
/// <c>:145f</c>, the results <c>:072b</c>, the share <c>:0247</c>, the award <c>:051d</c>, the removal of the monsters
/// <c>:1308</c>, the summary <c>:0b99</c>, the loot menu <c>:107c</c>, take <c>:0f77</c>, take items <c>:0e4b</c> and the
/// bundling of like items <c>:0000</c>. Raw 510-byte PoD records; the creature list is <see cref="EclParty.Members"/>
/// (DS:9CF2, the current one DS:9CEE = <see cref="EclParty.CurrentIndex"/>). Confirmed by pod_after_combat_oracle.py
/// (PodAfterCombatProgramTests).
/// </summary>
public sealed class PodAfterCombat(EclParty party, Func<EclCharacter, CombatRecord?> record, PodGlobalsSource globals,
    PodAfterCombatState state, IPodAfterCombatCalls calls)
{
    // Record (raw PoD offsets)
    private const int Str = 0x11, Int = 0x13, Wis = 0x15, Dex = 0x17, Spells = 0x1E, Class = 0xAE, Npc = 0x147,
        Coins = 0x14B, Experience = 0x172, ExperienceValue = 0x198, LevelByte = 0x1EC, Status = 0x1ED, InPlay = 0x1EE,
        Hostile = 0x1EF, Hp = 0x1FC;
    // Item
    private const int ItemType = 0x2E, Readied = 0x34, Plus = 0x32, Count = 0x39;
    // Global bytes
    private const int GDefeated = 0x14, GNonLethal = 0x1C, GNoItems = 0x1D, GNoExperience = 0x1E, GPartySize = 0x1F;

    /// <summary>The effects every party member loses after a fight: PoD DS:4016..4024, removed by <c>tpov_00e2:0104</c>
    /// in <c>tpov_004f:072b</c> (fifteen ids).</summary>
    public static readonly byte[] EndedEffects =
        [0x03, 0x0B, 0x15, 0x17, 0x1B, 0x23, 0x1F, 0x33, 0x34, 0x35, 0x78, 0x76, 0x6F, 0x6A, 0x4D];

    /// <summary>[Test seam] Keep the original's bundling test (<c>tpov_004f:0000</c>) that compares +0x3C..+0x3E of an
    /// item with itself (original-bugs.md); false (the default) compares them with the bundle's item.</summary>
    public static bool KeepBundleCompareBug { get; set; }

    /// <summary>[Test seam] Keep the original's fled summary (<c>tpov_004f:0b99</c>): it frees the pool's items but leaves
    /// the list head DS:A7CA, so the treasure line and then the loot menu <c>:107c</c> see the freed items
    /// (original-bugs.md); false (the default) empties the pool.</summary>
    public static bool KeepFledPoolBug { get; set; }

    private List<EclCharacter> List => party.Members;
    private Span<byte> G => globals();

    /// <summary>PoD <c>tpov_004f:145f</c>, the whole step after a fight (and on COMBAT's treasure path).</summary>
    public static PodAfterCombatState Run(EclParty party, Func<EclCharacter, CombatRecord?> record, PodGlobalsSource globals,
        PodAfterCombatState state, IPodAfterCombatCalls calls)
    {
        new PodAfterCombat(party, record, globals, state, calls).Run();
        return state;
    }

    private bool NotParty(EclCharacter c) => record(c) is { } r && r[CombatRecord.NotParty] == 1; // raw +0x12; nil: party (rule b)

    /// <summary>PoD <c>tpov_004f:145f</c>: DS:B01E..B023 cleared, DS:7FF4 = 0; unless in the demo the results
    /// <c>:072b</c>; DS:880C = 6; the removal <c>:1308</c>; in the demo nothing more. Else DS:B01F = 1, the recalculation
    /// of every creature left; the party gone: the defeat screen (the pool kept); else after a flight the pool's items
    /// freed (else B01E = 1, B01F = 0), the summary <c>:0b99</c>, the loot menu <c>:107c</c> while the pool holds money
    /// or items, and the pool's items freed (its money stays). Then DS:8815 = 1, global bytes 0, 0x2E, 0x1B, 0x1D, 0x1C,
    /// 0x1E := 0 and <c>tpov_00ec:3e0e</c>.</summary>
    public void Run()
    {
        Array.Clear(state.B01E);
        state.MonstersFound = 0;
        if (state.Demo == 0)
            Results();
        state.GameMode = 6;
        RemoveMonsters();
        if (state.Demo != 0)
            return;
        state.B01E[1] = 1;
        foreach (var c in List.ToList())
            calls.Recalculate(c);
        if (state.PartyGone != 0)
        {
            calls.ClearScreen();
            state.D9D92 = 2;
            state.D9D93 = 6;
            calls.PartyGoneScreen();
        }
        else
        {
            if (state.Fled != 0)
                state.Items.Clear();
            else
            {
                state.B01E[0] = 1;
                state.B01E[1] = 0;
            }
            Summary(state.Share);
            if (state.LootMoney != 0 || state.LootItems != 0)
                Loot();
            state.Items.Clear();
        }
        state.TypesText = 1;
        var g = G;
        g[0] = 0;
        g[0x2E] = 0;
        g[0x1B] = 0;
        g[GNoItems] = 0;
        g[GNonLethal] = 0;
        g[GNoExperience] = 0;
        calls.End();
    }

    /// <summary>PoD <c>tpov_004f:072b</c>: who won, the share and award, the effects that end, what becomes of the party
    /// members (the party prefix: the creatures before the first not-party one). Curse's <c>tpov_0045:0556</c> in shape;
    /// PoD's statuses: 0 okay, 1 animated, 3 fled, 4 unconscious, 5 dying; global byte 0x1C the non-lethal fight.</summary>
    public void Results()
    {
        var list = List;
        state.OutOfPlay = 0;
        state.PartyGone = 1;
        state.Fled = 0;
        foreach (var c in list.TakeWhile(c => !NotParty(c)))
            if (c[Status] == 3)
                state.Fled = 1;
        bool standing = list.Any(c => c[InPlay] != 0 || c[Status] is 4 or 3 or 5);
        if (G[GNonLethal] != 0 && standing)
            state.PartyGone = 0;
        state.Won = 0;
        if (state.Demo == 0)
        {
            foreach (var c in list.TakeWhile(c => !NotParty(c)))
            {
                byte s = c[Status];
                if (s is 3 or 1 or 0 && c[Hostile] == 0 && c[Npc] < 0x80)
                    state.PartyGone = 0;
                if (s is 1 or 0)
                {
                    state.Won = 1;
                    state.Fled = 0;
                }
                if (c[InPlay] == 0 || s == 1)
                    state.OutOfPlay++;
                foreach (var id in EndedEffects)
                    calls.RemoveEffect(c, id);
            }
            if (state.Won != 0)
            {
                state.Share = Share();
                Award(state.Share);
            }
            if (state.PartyGone == 0)
            {
                for (int i = 0; i < list.Count && !NotParty(list[i]);)
                {
                    var c = list[i];
                    if (state.Fled == 0)
                    {
                        switch (c[Status])
                        {
                            case 3:
                                SetOkay(c);
                                break;
                            case 5 when G[GNonLethal] == 0:
                                c[Status] = 4;
                                break;
                            case 5:
                                SetOkay(c);
                                c[Hp] = 1;
                                break;
                            case 4 when c[Hp] != 0:
                                SetOkay(c);
                                break;
                            case 4 when G[GNonLethal] != 0:
                                SetOkay(c);
                                c[Hp] = 1;
                                break;
                        }
                        i++;
                    }
                    else if (c[Status] == 3)
                    {
                        SetOkay(c);
                        i++;
                    }
                    else
                    {
                        Leave(i, keepCount: false); // PoD tpov_0075:3770(1, 0)
                    }
                }
            }
            else
            {
                while (list.Count > 0 && !NotParty(list[0]))
                    Leave(0, keepCount: false);
                G[GPartySize] = 0;
            }
        }
        else
        {
            // PoD tpov_004f:0ad3, the demo's branch: never reached from :145f (it calls :072b only outside the demo).
            foreach (var c in list)
            {
                if (c[InPlay] == 1 && c[Status] == 0 && c[Hostile] != 1)
                {
                    state.Won = 1;
                    state.Share = Share();
                    Award(state.Share);
                }
            }
            foreach (var c in list)
            {
                if (c[Status] is 0 or 1)
                    c[InPlay] = 1;
                if (c[Status] == 5)
                    c[Status] = 4;
            }
        }
    }

    private static void SetOkay(EclCharacter c)
    {
        c[Status] = 0;
        c[InPlay] = 1;
    }

    /// <summary>PoD <c>tpov_0075:3770(1, keepCount)</c> with DS:9CEE = the creature at <paramref name="index"/>: off the
    /// list; the current creature becomes the one before it (the new head when it was the head); unless
    /// <paramref name="keepCount"/>, global byte 0x1F − 1. The host frees it.</summary>
    private void Leave(int index, bool keepCount)
    {
        var c = List[index];
        List.RemoveAt(index);
        party.CurrentIndex = index > 0 ? index - 1 : List.Count > 0 ? 0 : -1;
        if (!keepCount)
            G[GPartySize]--;
        calls.CreatureLeft(c, freeIcon: true, keepCount);
    }

    /// <summary>
    /// PoD <c>tpov_004f:0247</c>, the share (no Real48: longint maths, System LongMul / LongDiv). Every hostile creature
    /// (+0x1EF = 1) whose status is not 0, 9 or 3 sets DS:7FF4, adds its experience word +0x198 and, when not a party
    /// member, its three coin words +0x14B to the pool; unless global byte 0x1D = 1 each of its items but type 0x49 is
    /// named, copied to the pool's head (+0x34 := 0) and bundled (<see cref="Bundle"/>) when its count +0x39 is not 0.
    /// Then the pool's money × 2, × 250, × 2200 and, for every pool item before the last thrown one (DS:9CFA), plus × 400
    /// when the plus is above 0 (a 16-bit product, sign-extended), divided by (global byte 0x1F − DS:C57A) as a signed
    /// word, truncated. A divisor of 0 halts the original (run-time error 200): fixed as share 0 (original-bugs.md).
    /// </summary>
    public int Share()
    {
        int total = 0;
        foreach (var c in List)
        {
            byte s = c[Status];
            if (c[Hostile] != 1 || s is 0 or 9 or 3)
                continue;
            state.MonstersFound = 1;
            if (NotParty(c))
                for (int k = 0; k < 3; k++)
                    state.Money[k] = unchecked(state.Money[k] + c.Word(Coins + 2 * k));
            total = unchecked(total + c.Word(ExperienceValue));
            if (G[GNoItems] == 1)
                continue;
            foreach (var item in c.Items.ToList())
            {
                if (item[ItemType] == 0x49)
                    continue;
                calls.NameItem(item, c);
                var copy = (byte[])item.Clone();
                copy[Readied] = 0;
                state.Items.Insert(0, copy);
                if (copy[Count] != 0)
                    Bundle(copy);
            }
        }
        unchecked
        {
            total += (int)state.Money[0] * 2 + (int)state.Money[1] * 250 + (int)state.Money[2] * 2200;
        }
        foreach (var item in state.Items)
        {
            if (ReferenceEquals(item, state.LastThrown))
                break;
            if ((sbyte)item[Plus] > 0)
                total = unchecked(total + (short)(ushort)(item[Plus] * 400));
        }
        int divisor = G[GPartySize] - state.OutOfPlay;
        if (divisor == 0)
        {
            // Original bug (docs/re/original-bugs.md): every party member out of play or animated makes the divisor 0;
            // System's LongDiv ends the program (run-time error 200). Fixed: the share is 0.
            state.Diagnostics.Add("after combat: the experience share divides by 0 (the original halts, run-time error 200); share 0");
            return 0;
        }
        return total / divisor;
    }

    /// <summary>PoD <c>tpov_004f:0000</c>: like items in the pool join <paramref name="item"/> (the pool's head): every
    /// other item with a count above 0, equal bytes +0x2F, +0x30, +0x31, +0x2E, +0x32, +0x33, +0x36, the word +0x37,
    /// +0x3C..+0x3E (see <see cref="KeepBundleCompareBug"/>) and +0x3C below 2 adds its count and leaves the pool while
    /// the sum stays within 255; past that the bundle is filled to 255 and the other item keeps the rest and becomes
    /// the bundle.</summary>
    public void Bundle(byte[] item)
    {
        var items = state.Items;
        var t = item;
        byte count = t[Count];
        for (int i = 0; i < items.Count;)
        {
            var a = items[i];
            bool like = !ReferenceEquals(a, t) && a[Count] > 0 && a[0x2F] == t[0x2F] && a[0x30] == t[0x30]
                && a[0x31] == t[0x31] && a[0x2E] == t[0x2E] && a[0x32] == t[0x32] && a[0x33] == t[0x33]
                && a[0x36] == t[0x36] && a[0x37] == t[0x37] && a[0x38] == t[0x38]
                && (KeepBundleCompareBug || a[0x3C] == t[0x3C]) && a[0x3C] < 2
                && (KeepBundleCompareBug || (a[0x3D] == t[0x3D] && a[0x3E] == t[0x3E]));
            if (like)
            {
                if (count + a[Count] <= 0xFF)
                {
                    count += a[Count];
                    items.RemoveAt(i);
                    continue;
                }
                t[Count] = 0xFF;
                a[Count] = (byte)(a[Count] - (0xFF - count));
                count = a[Count];
                t = a;
            }
            i++;
        }
        t[Count] = count;
    }

    /// <summary>PoD <c>tpov_004f:051d</c>: unless global byte 0x1E is set, every creature in play and not status 1 gets its
    /// part of <paramref name="share"/> on +0x172 by class (+0xAE, signed): 0 (cleric) with Wis above 14, 2 with Str,
    /// 3 with Str and Wis, 4 with Str, Int and Wis, 5 with Int, 6 with Dex above 15: share / 10 + share; 8, 10..14 and
    /// 16: share / 2; 9 and 15: share / 3; any other: the share. Then +0x1EC := <c>tpov_00ec:38fa</c>.</summary>
    public void Award(int share)
    {
        if (G[GNoExperience] != 0)
            return;
        foreach (var c in List)
        {
            if (c[InPlay] == 0 || c[Status] == 1)
                continue;
            int x = ExperienceFor(c, share);
            var xp = BitConverter.ToUInt32(c.Record, Experience);
            BitConverter.TryWriteBytes(c.Record.AsSpan(Experience, 4), unchecked(xp + (uint)x));
            c[LevelByte] = calls.LevelCheck(c);
        }
    }

    /// <summary>One creature's part of a share (PoD <c>tpov_004f:051d</c>).</summary>
    public static int ExperienceFor(EclCharacter c, int share)
    {
        bool P(int a) => c[a] > 15;
        int bonus = unchecked(share / 10 + share);
        return (sbyte)c[Class] switch
        {
            0 => c[Wis] > 14 ? bonus : share,
            2 => P(Str) ? bonus : share,
            3 => P(Str) && P(Wis) ? bonus : share,
            4 => P(Str) && P(Int) && P(Wis) ? bonus : share,
            5 => P(Int) ? bonus : share,
            6 => P(Dex) ? bonus : share,
            8 or (>= 10 and <= 14) or 16 => share / 2,
            9 or 15 => share / 3,
            _ => share,
        };
    }

    /// <summary>PoD <c>tpov_004f:1308</c>: global byte 0x14 := 0; every creature not a party member or hostile sets
    /// DS:7FF4, counts in global byte 0x14 when its in-play byte is not 1, and leaves (<c>tpov_0075:3770(1, not party)</c>:
    /// the party count lowered for a party member); the others lose their combat record. The head becomes current.</summary>
    public void RemoveMonsters()
    {
        var list = List;
        G[GDefeated] = 0;
        for (int i = 0; i < list.Count;)
        {
            var c = list[i];
            bool notParty = NotParty(c);
            if (notParty || c[Hostile] == 1)
            {
                state.MonstersFound = 1;
                if (c[InPlay] != 1)
                    G[GDefeated]++;
                Leave(i, keepCount: notParty);
            }
            else
            {
                if (record(c) is not null)
                    calls.FreeCombatRecord(c);
                i++;
            }
        }
        party.CurrentIndex = list.Count > 0 ? 0 : -1;
    }

    /// <summary>PoD <c>tpov_00b5:0e45</c>: DS:7FF6 = the pool holds money, DS:7FF7 = it holds items.</summary>
    private void Holds()
    {
        state.LootMoney = (byte)(state.Money.Any(m => m != 0) ? 1 : 0);
        state.LootItems = (byte)(state.Items.Count > 0 ? 1 : 0);
    }

    /// <summary>PoD <c>tpov_004f:0b99</c>, the summary: no monsters: that line; fled: that line, the pool's items and money
    /// emptied, share shown 0; nobody okay in a non-lethal fight: lost, share shown 0; else won. DS:7FF6 / 7FF7 from the
    /// pool; the treasure line when monsters were met.</summary>
    public void Summary(int share)
    {
        calls.ClearScreen();
        PodSummaryLine line;
        if (state.MonstersFound == 0)
            line = PodSummaryLine.NoMonsters;
        else if (state.Fled != 0)
        {
            line = PodSummaryLine.Fled;
            share = 0;
            if (!KeepFledPoolBug)
                state.Items.Clear(); // PoD tpov_004f:0b99 frees the nodes but keeps DS:A7CA (original bug, fixed)
            Array.Clear(state.Money);
        }
        else if (state.Won == 0 && G[GNonLethal] != 0)
        {
            line = PodSummaryLine.Lost;
            share = 0;
        }
        else
            line = PodSummaryLine.Won;
        bool experience = G[GNoExperience] == 0;
        Holds();
        var loot = state.MonstersFound == 0 ? PodSummaryLootLine.None
            : state.LootMoney != 0 || state.LootItems != 0 ? PodSummaryLootLine.Treasure : PodSummaryLootLine.NoTreasure;
        calls.SummaryScreen(line, share, experience, loot);
    }

    /// <summary>PoD <c>tpov_004f:107c</c>, the loot menu: view, take (money or items), pool, share (money), detect magic
    /// (items in the pool and a current member in play knowing spell 5, 0x0B or 0x4D in its bytes +0x1E..+0xAA), exit.
    /// A key back from the menu: Esc is exit, the arrows move the current member. Exit with treasure left asks first.</summary>
    public void Loot()
    {
        bool done = false;
        byte spell = 0;
        calls.Redraw();
        byte cursor = 1;
        Span<bool> offered = stackalloc bool[6];
        do
        {
            Holds();
            bool detect = false;
            if (state.LootItems != 0 && party.Current is { } cur)
            {
                for (int k = 0; k <= 0x8C && !detect; k++)
                {
                    byte b = cur[Spells + k];
                    if (b is 5 or 0x0B or 0x4D && cur[InPlay] != 0)
                    {
                        detect = true;
                        spell = b;
                    }
                }
            }
            offered[0] = true;
            offered[1] = state.LootMoney != 0 || state.LootItems != 0;
            offered[2] = true;
            offered[3] = state.LootMoney != 0;
            offered[4] = detect;
            offered[5] = true;
            state.MenuCursor = cursor;
            var pick = calls.LootMenu(offered, ref state.MenuCursor);
            cursor = state.MenuCursor;
            byte v = pick.Value;
            if (pick.IsKey)
            {
                if (v == 0x1B)
                    v = 5;
                else if (v is 0x48 or 0x50)
                {
                    calls.MarkCurrent(false);
                    calls.MoveCurrent(v);
                    calls.MarkCurrent(true);
                    v = 0xFF;
                }
            }
            switch (v)
            {
                case 0: calls.View(); break;
                case 1: Take(); break;
                case 2: calls.PoolMoney(); break;
                case 3: calls.ShareMoney(); break;
                case 4: calls.DetectMagic(spell); break;
                case 5:
                    Holds();
                    if (state.LootMoney == 0 && state.LootItems == 0)
                        done = true;
                    else if (calls.AskLeave())
                        done = true;
                    else
                        calls.ClearAsk();
                    break;
            }
        } while (!done);
    }

    /// <summary>PoD <c>tpov_004f:0f77</c>, take: no money: the items (<see cref="TakeItems"/>); money only: take money;
    /// both: a Money / Items / Exit menu until exit or either runs out (a key back: Esc leaves, the arrows move).</summary>
    public void Take()
    {
        state.MenuCursor = 1;
        if (state.LootMoney == 0)
        {
            TakeItems();
            return;
        }
        if (state.LootItems == 0)
        {
            calls.TakeMoney();
            calls.Redraw();
            return;
        }
        bool done = false;
        do
        {
            var pick = calls.TakeMenu();
            if (pick.IsKey)
            {
                if (pick.Value == 0x1B)
                    done = true;
                else if (pick.Value is 0x48 or 0x50)
                    calls.MoveCurrent(pick.Value);
            }
            else if (pick.Value == 0)
            {
                calls.TakeMoney();
                calls.Redraw();
            }
            else if (pick.Value == 1)
                TakeItems();
            else if (pick.Value == 2)
                done = true;
            calls.RefreshCurrent();
            Holds();
            if (state.LootMoney == 0 || state.LootItems == 0)
                done = true;
        } while (!done);
    }

    /// <summary>PoD <c>tpov_004f:0e4b</c> (with the list <c>:0d89</c>): until leave or the pool is empty, the pool's items
    /// named and listed; the chosen one, taken by the current member, leaves the pool.</summary>
    public void TakeItems()
    {
        int cursor = 0;
        state.MenuCursor = 1;
        bool done;
        do
        {
            calls.ClearScreen();
            foreach (var item in state.Items.ToList())
                calls.NameItem(item, null);
            if (calls.PickTreasureItem(state.Items, ref cursor))
                done = true;
            else
            {
                done = false;
                var item = state.Items[cursor];
                if (calls.GiveItem(item))
                {
                    state.Items.Remove(item);
                    if (state.Items.Count == 0)
                        done = true;
                }
            }
        } while (!done);
        calls.Redraw();
    }
}

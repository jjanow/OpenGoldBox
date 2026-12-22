using GoldBox.Core.Game;

namespace GoldBox.Core.Ecl;

/// <summary>
/// Champions of Krynn v1.2 party handlers (tpov_003e, docs/re/cok-ecl.md section 7) on the 409-byte record: CHKPARTY,
/// SPELL, ROB, DAMAGE, DESTROY ITEMS and ADD EP. The dice (tpov_00db:1216), the money cut (tpov_004e:1c7c, Curse's
/// tpov_004c:1def: <see cref="EclPartyRules.RobMoney"/>), the hit (tpov_004e:20a6: <see cref="EclPartyRules.Apply"/>)
/// and the item unlink (tpov_00e6:1697) are Curse's and come from <see cref="EclPartyRules"/>. The routines other
/// lanes port are seams here: the to-hit tpov_00db:0ffb (<see cref="ToHit"/>), the saving throw tpov_00db:113a
/// (<see cref="Save"/>), the ready / unready routine tpov_00a8:1ea7 (<see cref="Unready"/>) and the stat
/// recalculation tpov_00e6:0d20 (<see cref="Recalc"/>). An unwired seam falls back to Curse's routine (to-hit, save)
/// or to nothing, with a diagnostic.
/// </summary>
public sealed class CokEclRules(EclPartyRules rules)
{
    /// <summary>Item record bytes: type (DESTROY ITEMS' match), readied flag, weight word (ROB).</summary>
    public const int ItemType = 0x2E, ItemReadied = 0x34, ItemWeight = 0x37;

    /// <summary>The record's money words in order (tpov_004e:1c7c reads CoK's seven, +0xEB..+0xF7: four small coins the
    /// Death Knights record lacks, steel, gems, jewelry).</summary>
    private static IEnumerable<CreatureRef> MoneyWords(EclCharacter m)
    {
        for (int i = 0; i + 1 < KrynnRecord.LayoutOf(m).Count(CreatureField.SmallCoins); i += 2)
            yield return CreatureField.SmallCoins + i;
        yield return CreatureField.Steel;
        yield return CreatureField.Gems;
        yield return CreatureField.Jewelry;
    }

    public EclPartyRules Rules { get; } = rules;

    /// <summary>tpov_00db:0ffb(member, t): the to-hit DAMAGE's attack form asks (combat lane). Null: Curse's
    /// <see cref="EclPartyRules.Hits"/>, with a diagnostic.</summary>
    public Func<EclCharacter, int, bool>? ToHit { get; set; }

    /// <summary>tpov_00db:113a(member, type, bonus): the saving throw of DAMAGE's save form (combat lane; type = t AND
    /// 7, or that minus 1 for the current character; bonus = f AND 0x1F). Null: Curse's
    /// <see cref="EclPartyRules.SavingThrow"/>, with a diagnostic.</summary>
    public Func<EclCharacter, int, int, bool>? Save { get; set; }

    /// <summary>tpov_00a8:1ea7 (CALLF 3000:f9f7, OVR 0x28C12; Curse tpov_00af:1ed6): ready / unready an item, called by
    /// ROB and DESTROY ITEMS for a readied item (+0x34 ≠ 0) before it is unlinked (items lane). Null: the item is
    /// removed without it, with a diagnostic.</summary>
    public Action<EclCharacter, byte[]>? Unready { get; set; }

    /// <summary>tpov_00e6:0d20: the stat recalculation DESTROY ITEMS runs on every member. Null: skipped (with a
    /// diagnostic when the member lost an item).</summary>
    public Action<EclCharacter>? Recalc { get; set; }

    public event Action<string>? Diagnostic;

    private EclMemory Memory => Rules.Memory;
    private EclParty Party => Memory.Party ?? throw new InvalidOperationException("no party attached");
    private int PartySize => Memory.Read(Memory.Profile.Cells.PartySize) & 0xFF; // DS:4B2C far + 0x67C ($7F3E)

    // ---- CHKPARTY (tpov_003e:1517) ------------------------------------------------------------------------------

    /// <summary>
    /// The view's movement cell $7D1B selects the movement byte +0x198 too. The program knows it only as $7C9F, which no
    /// script names, so block 80's "is everyone fast enough" test (at 8869: slowest member against 12) writes nothing
    /// and the escape from the minotaurs always fails. Original bug fixed (docs/re/original-bugs.md "CoK CHKPARTY's
    /// movement", Curse's twin <see cref="EclPartyRules.CotabViewSelectorFixed"/>); false: the program's way.
    /// </summary>
    internal bool MovementSelectorFixed { get; set; } = true;

    /// <summary>
    /// CHKPARTY: k = selector − 0x7C00 (SotSB's shape). k = 0: (0, 0, 0, some member has effect v) (tpov_00e6:2447);
    /// k = 0x19: byte +0x1B; k = 0x9F: byte +0x198; k = 0xA5..0xAC: byte +0xDA + (k − 0xA4). Those give (min, max,
    /// sum div count, 0), min starting at 0xFF and max at 0 (unsigned bytes). Anything else: null (nothing written). An
    /// empty list divides by zero in the program (a fault here) on the paths with an average.
    /// </summary>
    public EclPartyCheck? CheckParty(ushort selector, int effect)
    {
        var members = Party.Members;
        int k = (ushort)(selector - 0x7C00);
        // tpov_003e:15b6: SUB 0x7C00 then CMP AX,0x8400: the effect branch runs for selector 0, not 0x7C00 (Curse's
        // effect selector); 0x7C00 matches no branch and writes nothing. Kept as the program has it: no script asks with
        // either (the four CHKPARTY of the 22 blocks ask $7CA5 three times and $7D1B once; s228).
        if (k == 0x8400)
        {
            bool any = members.Any(m => m.HasEffect((byte)effect));
            return new EclPartyCheck(0, 0, 0, (ushort)(any ? 1 : 0));
        }
        CreatureRef? field = k switch
        {
            0x19 => CreatureField.Abilities + 5, // Charisma, +0x1B
            0x9F => CreatureField.Movement, // +0x198; Curse's old movement constant on the new base; the view's movement cell is $7D1B
            0x11B when MovementSelectorFixed => CreatureField.Movement, // block 80 at 8869 asks $7D1B (original bug fixed, as Curse's)
            >= 0xA5 and <= 0xAC => CreatureField.ThiefSkills + (k - 0xA5), // +0xDA + (k - 0xA4)
            _ => (CreatureRef?)null, // typed: a bare null would convert through CreatureField
        };
        if (field is not { } asked)
            return null;
        if (members.Count == 0)
            throw new EclVmFault("CHKPARTY over an empty party list: division by zero in the program");
        int min = 0xFF, max = 0, sum = 0;
        foreach (var m in members)
        {
            min = Math.Min(min, m[asked]);
            max = Math.Max(max, m[asked]);
            sum += m[asked];
        }
        return new EclPartyCheck((ushort)min, (ushort)max, (ushort)((sum / members.Count) & 0xFF), 0);
    }

    // ---- SPELL (tpov_003e:318b) ---------------------------------------------------------------------------------

    /// <summary>
    /// SPELL: (slot index, member index). Each member in list order until a match: i = 0..0x39 compares byte +0x1E + i
    /// (the 58 memorised slots). The member index counts the members passed without a match while a next member
    /// exists (the last member's index when none matched; 0 for an empty list). No match: index 0xFF.
    /// </summary>
    public (byte Index, byte Member) Spell(int spell)
    {
        var members = Party.Members;
        int i = 1, member = 0;
        bool found = false;
        for (int k = 0; k < members.Count && !found; k++)
        {
            var m = members[k];
            for (i = 0; ; i++)
            {
                if (m[CreatureField.SpellsMemorised + i] == (byte)spell)
                {
                    found = true;
                    break;
                }
                if (i >= CokSpellLists.Slots(KrynnRecord.LayoutOf(m)) - 1)
                    break;
            }
            if (k + 1 < members.Count && !found)
                member++;
        }
        return ((byte)(found ? i : 0xFF), (byte)member);
    }

    // ---- ROB (tpov_003e:229e) -----------------------------------------------------------------------------------

    /// <summary>
    /// ROB v1, v2, v3: v1 = 0 the current record, else every member. Money words +0xEB..+0xF7 × (100 − v2) / 100
    /// (tpov_004e:1c7c, Curse's arithmetic: <see cref="EclPartyRules.RobMoney"/>). Items (tpov_004e:1da9) from +0x143:
    /// per item the chance v3 is cut first (weight +0x37 &gt; 255: by 90, &gt; 24: by 50, floor 0; the cut carries on
    /// to the next items), then 1d100 ≤ chance loses it: a readied item (+0x34 ≠ 0) goes through
    /// tpov_00a8:1ea7 (<see cref="Unready"/>) first, then tpov_00e6:1697 unlinks it.
    /// </summary>
    public void Rob(int who, int percent, int itemChance)
    {
        var party = Party;
        int p = (byte)percent;
        IEnumerable<EclCharacter> targets = (byte)who == 0
            ? party.Current is { } c ? [c] : []
            : party.Members.ToList();
        if ((byte)who == 0 && party.Current is null)
            Diagnostic?.Invoke("ROB of the current character with none current: the program writes through a nil pointer; nothing robbed");
        foreach (var m in targets)
        {
            foreach (var money in MoneyWords(m))
                m.SetWord(money, EclPartyRules.RobMoney(m.Word(money), p));
            int chance = (byte)itemChance;
            foreach (var item in m.Items.ToList())
            {
                int weight = item.Length > ItemWeight + 1 ? item[ItemWeight] | (item[ItemWeight + 1] << 8) : 0;
                if (weight > 0xFF)
                    chance = chance > 90 ? chance - 90 : 0;
                else if (weight > 0x18)
                    chance = chance > 50 ? chance - 50 : 0;
                if (Rules.Dice(1, 100) <= chance)
                    Remove(m, item, "ROB");
            }
        }
    }

    private void Remove(EclCharacter m, byte[] item, string opcode)
    {
        if (item.Length > ItemReadied && item[ItemReadied] != 0)
        {
            if (Unready is { } unready)
                unready(m, item);
            else
                Diagnostic?.Invoke($"{opcode}: {m.Name}'s readied item removed without CoK's ready / unready routine tpov_00a8:1ea7 (not wired)");
        }
        m.Items.Remove(item);
    }

    // ---- DAMAGE (tpov_003e:2c80) --------------------------------------------------------------------------------

    /// <summary>
    /// DAMAGE f, n, s, b, t (all low bytes), Curse's handler with CoK's routines: damage d = b + n d s, rolled once
    /// before anything else and again after each attack. Without f bit 0x40 a member die 1d(party size) is rolled
    /// next. Attack form (f bit 0x80 clear), f times: a new member die r, the r-th member (r ≤ 1: the head), to-hit
    /// tpov_00db:0ffb with t, hit → <see cref="EclPartyRules.Apply"/>. Save form (bonus f AND 0x1F, type t AND 7):
    /// f bit 0x40: every member (f bit 0x20: no save); else t bit 0x80: the current record (type 0: no save, else type
    /// − 1); else the r-th member. A failed save hits; with f bit 0x10 a made one as well. Returns DS:4B57: true when
    /// no member has +0x189 (in play) set. The current record is restored.
    /// </summary>
    public bool Damage(int f, int n, int s, int b, int t)
    {
        var party = Party;
        var members = party.Members;
        int saved = party.CurrentIndex;
        Rules.WholeDamage = b > 0xFF;
        int d = Rules.Dice(n, s) + b;
        bool wholeParty = (f & 0x40) != 0, hitOnSave = (f & 0x10) != 0;
        int r = 0;
        if (!wholeParty)
            r = Rules.Dice(1, PartySize);
        if ((f & 0x80) != 0)
        {
            int bonus = f & 0x1F, type = t & 7;
            if (wholeParty)
            {
                foreach (var m in members.ToList())
                    if ((f & 0x20) != 0 || !Saves(m, type, bonus) || hitOnSave)
                        Rules.Apply(m, d);
            }
            else if ((t & 0x80) != 0)
            {
                if (party.Current is { } cur && (type == 0 || !Saves(cur, type - 1, bonus) || hitOnSave))
                    Rules.Apply(cur, d);
            }
            else if (MemberAt(r) is { } m && (!Saves(m, type, bonus) || hitOnSave))
                Rules.Apply(m, d);
        }
        else
        {
            for (int k = 1; k <= f; k++)
            {
                r = Rules.Dice(1, PartySize);
                if (MemberAt(r) is { } m && Hits(m, t))
                    Rules.Apply(m, d);
                d = Rules.Dice(n, s) + b;
            }
        }
        party.CurrentIndex = saved < members.Count ? saved : -1;
        return !members.Any(m => m[CreatureField.InPlay] != 0);
    }

    private EclCharacter? MemberAt(int r)
    {
        var members = Party.Members;
        int i = Math.Max(r, 1) - 1;
        return i < members.Count ? members[i] : null;
    }

    private bool Hits(EclCharacter m, int t)
    {
        if (ToHit is { } hit)
            return hit(m, t);
        Diagnostic?.Invoke("DAMAGE: CoK's to-hit tpov_00db:0ffb not wired; Curse's to-hit used");
        return Rules.Hits(m, t);
    }

    private bool Saves(EclCharacter m, int type, int bonus)
    {
        if (Save is { } save)
            return save(m, type, bonus);
        Diagnostic?.Invoke("DAMAGE: CoK's saving throw tpov_00db:113a not wired; Curse's save used");
        return Rules.SavingThrow(m, type, bonus);
    }

    // ---- DESTROY ITEMS (tpov_003e:35a3) -------------------------------------------------------------------------

    /// <summary>
    /// DESTROY ITEMS v1: per member, every item whose type byte +0x2E is v1 is removed (the member becomes current
    /// while it is; a readied one goes through <see cref="Unready"/> first, then tpov_00e6:1697 unlinks it); after each
    /// member tpov_00e6:0d20 (<see cref="Recalc"/>). The current record is restored at the end.
    /// </summary>
    public void DestroyItems(int type)
    {
        var party = Party;
        int saved = party.CurrentIndex;
        foreach (var m in party.Members.ToList())
        {
            bool lost = false;
            foreach (var item in m.Items.ToList())
            {
                if (item.Length > ItemType && item[ItemType] == (byte)type)
                {
                    party.SetCurrent(m);
                    Remove(m, item, "DESTROY ITEMS");
                    lost = true;
                }
            }
            if (Recalc is { } recalc)
                recalc(m);
            else if (lost)
                Diagnostic?.Invoke($"DESTROY ITEMS: {m.Name}'s stats not recalculated (tpov_00e6:0d20 not wired)");
        }
        party.CurrentIndex = saved < party.Members.Count ? saved : -1;
    }

    // ---- ADD EP (tpov_003e:36dc) --------------------------------------------------------------------------------

    /// <summary>
    /// ADD EP: share = amount div k (unsigned 16-bit), k = the number of the eight signed bytes +0xF9..+0x100 above 0;
    /// added to the dword +0x116 when +0x189 (in play) ≠ 0. Returns the share and the new total, or null when nothing
    /// was added. k = 0 divides by zero in the program (run-time error 200, for every member on the party path, before
    /// the in-play test): an original bug, fixed: such a record gets nothing (docs/re/original-bugs.md).
    /// </summary>
    public (int Share, uint Total)? AddEp(EclCharacter m, ushort amount)
    {
        int k = 0;
        for (int i = 0; i < 8; i++)
            if ((sbyte)m[CreatureField.Levels + i] > 0)
                k++;
        if (k == 0)
        {
            Diagnostic?.Invoke($"ADDEP: {m.Name} has no class level above 0: the original divides by zero (run-time error 200); fixed, nothing added");
            return null;
        }
        int share = amount / k;
        if (m[CreatureField.InPlay] == 0)
            return null;
        uint total = m.DWord(CreatureField.Experience) + (uint)share;
        m.SetDWord(CreatureField.Experience, total);
        return (share, total);
    }
}

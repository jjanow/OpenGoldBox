namespace GoldBox.Core.Ecl;

/// <summary>What DAMAGE (0x2E) did to one creature, for the text box ("dies" / "is hit FOR n points").</summary>
public readonly record struct EclDamageReport(EclCharacter Target, int Damage, bool Dies);

/// <summary>
/// The party opcodes the spec reads from the program (docs/re/ecl-format.md "Party, damage and text-box opcodes"):
/// LOADCHAR (GAME.OVR 0x1026), CHKPARTY (0x217B), SPELL (0x3949), ROB (0x2AF7) and DAMAGE (0x34BB). They work on the
/// party list (<see cref="EclParty.Members"/>, which also holds the creatures LOADMON appended) and draw their dice
/// from <see cref="Random"/> (Turbo Pascal Random(n), 0..n−1), in the program's order.
/// </summary>
public sealed partial class EclPartyRules(EclMemory memory, Func<int, int> random)
{
    /// <summary>VM cell holding the party size (DS:49D6 + 0x67C).</summary>
    public const ushort PartySizeCell = 0x6E3E;

    /// <summary>Record offsets used here (docs/re/character-format.md).</summary>
    public const int Hp = 0x11B, Status = 0x10C, InPlay = 0x10D, Hostile = 0x10E, Ac = 0x111, SaveBonus = 0x101,
        Saves = 0x6D, Morale = 0x84, Money = 0x88, MoneyWords = 7, ItemWeight = 0x37;

    /// <summary>Effect ids whose handlers run for trigger class 12 (saving throw) and 16 (to-hit) (0x2B1E4).</summary>
    public static readonly byte[] SaveTriggerEffects = [8, 9, 10, 0x11, 0x14, 0x21, 0x24, 0x2D, 0x2E, 0x31, 0x3D, 0x6F, 0x7D, 0x5A, 0x61];
    public static readonly byte[] HitTriggerEffects = [0x19, 0x47, 0x25, 0x2F, 0x30, 0x59];

    /// <summary>
    /// Curse's class 12 and 16 lists (dispatcher tpov_00e3:0414, the compare chain on the class byte; each id runs
    /// through tpov_4a5b:027a in this order). Class 12 drops PoR's 0x5A and adds 0x32, 0x36; class 16 adds 4.
    /// </summary>
    public static readonly byte[] CotabSaveTriggerEffects = [8, 9, 10, 0x11, 0x14, 0x21, 0x24, 0x2D, 0x2E, 0x31, 0x3D, 0x6F, 0x7D, 0x61, 0x32, 0x36];
    public static readonly byte[] CotabHitTriggerEffects = [0x19, 0x47, 0x25, 0x2F, 0x30, 0x59, 4];

    /// <summary>
    /// SotSB's class 12 list (<c>tpov_0145:0466</c>, the compare chain on the class byte; each id through
    /// <c>tpov_0145:0287</c> in this order). SotSB's chain has no case for class 16 (0x10): its to-hit runs no effect.
    /// </summary>
    public static readonly byte[] SotsbSaveTriggerEffects = [8, 9, 10, 0x0D, 0x11, 0x14, 0x21, 0x24, 0x2D, 0x2E, 0x31, 0x32, 0x36, 0x3D, 0x4E, 0x5E];

    public EclMemory Memory { get; } = memory;

    /// <summary>SotSB: Ready / unready <c>tpov_0100:1c0f</c> (<see cref="Game.SotsbRecalc.Ready"/>), which ROB runs on a
    /// readied item before removing it (<see cref="EclVm.SotsbReady"/>, set with it).</summary>
    public Func<EclCharacter, byte[], Game.ReadyResult>? SotsbReady { get; set; }

    /// <summary>Curse's handlers (docs/re/cotab-ecl.md section 5), which branch off PoR's where they differ.</summary>
    private bool Cotab => Memory.Profile.Handlers == Profiles.EclHandlerSet.Cotab;
    private bool Gtsf => Profiles.EclProfiles.IsGtsf(Memory.Profile);

    /// <summary>SotSB's handlers (docs/re/sotsb-party.md), which branch off PoR's and Curse's where they differ.</summary>
    private bool Sotsb => Memory.Profile.Handlers == Profiles.EclHandlerSet.Sotsb;

    /// <summary>The party size cell of the profile (PoR $6E3E, Curse $7F3E).</summary>
    private int PartySize => Memory.Read(Memory.Profile.Cells.PartySize) & 0xFF;
    public Func<int, int> Random { get; } = random;

    /// <summary>
    /// The effect handlers of trigger classes 12 and 16 (0x0C saving throw, 0x10 attack roll, the dispatcher 0x2B1E4's
    /// lists, read; spells-effects.md "Triggers"): (creature, class, roll) → roll; the game wires
    /// <c>EffectHandlers.EclTrigger</c> for all three games. Null (tests without the fight kit): the roll is left as it
    /// is, and a creature carrying one of the listed effects is reported through <see cref="Diagnostic"/>.
    /// </summary>
    public Func<EclCharacter, int, int, int>? EffectTrigger { get; set; }

    /// <summary>Curse's class 12 / 16 hook (tpov_00e3:0414 with Curse's handlers); unset = the roll unchanged.</summary>
    public Func<EclCharacter, int, int, int>? CotabEffectTrigger { get; set; }

    /// <summary>SotSB's class 12 hook (tpov_0145:0466 with SotSB's handlers, <c>EffectHandlers.Sotsb</c>); unset = the
    /// roll unchanged, with a diagnostic when the creature carries a listed effect.</summary>
    public Func<EclCharacter, int, int, int>? SotsbEffectTrigger { get; set; }

    /// <summary>DS:682A: the save type of the saving throw being rolled (read by class-12 handlers).</summary>
    public int LastSaveType { get; internal set; }

    public event Action<string>? Diagnostic;
    /// <summary>DAMAGE applied to one creature (0x959F), for the text box.</summary>
    public event Action<EclDamageReport>? Damaged;
    /// <summary>DAMAGE's hit applied (0x96BF, START 0x2DC8): the line's creature has its new HP and status; the program
    /// blanks the cells under the list and draws the party list now (0x96D0 / 0x96DD).</summary>
    public event Action<EclCharacter>? DamageApplied;

    private EclParty Party => Memory.Party ?? throw new InvalidOperationException("no party attached");

    /// <summary>Dice routine 0x2BCCD: count × (Random(sides) + 1), summed as a byte; count 0 gives 0.</summary>
    public int Dice(int count, int sides)
    {
        int sum = 0;
        for (int k = 0; k < (byte)count; k++)
            sum += Random((byte)sides) + 1;
        return sum & 0xFF;
    }

    // ---- LOADCHAR ----------------------------------------------------------------------------------------------

    /// <summary>
    /// LOADCHAR (PoR 0x1026, SotSB OVR 0xEA3): DS:4430 (SotSB DS:59B6) set; the (v AND 0x7F)-th list member (0-based
    /// walk from the head) becomes current when it exists (SotSB: DS:A4D1 = 0, else 1, <see cref="EclMemory.MemberMissing"/>).
    /// With bit 0x80 and both DS:84D2 and DS:84D3 (SotSB DS:A4B6 and A4B7) set, the current character is removed from
    /// the list (<see cref="RemoveCurrent"/>) and both flags are cleared. Returns the removed record, if any.
    /// </summary>
    public EclCharacter? LoadCharacter(int v)
    {
        var party = Party;
        party.ChangedByScript = true;
        int n = v & 0x7F;
        bool found = n < party.Members.Count;
        if (found)
            party.CurrentIndex = n;
        if (Memory.Profile.Handlers is Profiles.EclHandlerSet.Sotsb or Profiles.EclHandlerSet.Cotab or Profiles.EclHandlerSet.Cok)
            Memory.MemberMissing = !found; // OVR 0xF20 / 0xF27 (Curse OVR 0xBF2: DS:8B87; CoK DS:8855)
        if ((v & 0x80) == 0 || !Memory.Ds84D2 || !Memory.Ds84D3)
            return null;
        if (ReferenceEquals(party.Current, party.Selected))
            party.ChangedByScript = false;
        var removed = RemoveCurrent();
        Memory.Ds84D2 = false;
        Memory.Ds84D3 = false;
        return removed;
    }

    /// <summary>
    /// Removes the current character from the list (PoR 0x1CC10; SotSB OVR 0x20E40, called with (0, 1) by LOADCHAR
    /// and DUMP): the predecessor becomes current; when the head went, the new head (or none); the party size cell
    /// ($6E3E / $7F3E) − 1. A current record that is not listed stays. Returns the removed record, if any. SotSB
    /// also frees the icon slot 0x155 first (<c>tpov_0195:014e</c>, sotsb-party.md section 4: display memory only).
    /// </summary>
    /// <param name="countDown">False for Curse's <c>tpov_00a7:3a25</c> with p2 = 1 (the demo's removal): the party size
    /// cell is left as it is.</param>
    public EclCharacter? RemoveCurrent(bool countDown = true)
    {
        var party = Party;
        var cur = party.Current;
        if (cur is null)
            return null;
        int i = party.CurrentIndex;
        party.Members.RemoveAt(i);
        Memory.SpellGlobals.MemberLeft(cur); // the remembered cast target DS:6DB5 (original bug fixed s51)
        party.CurrentIndex = i > 0 ? i - 1 : party.Members.Count > 0 ? 0 : -1;
        if (!countDown)
            return cur;
        ushort size = Memory.Profile.Cells.PartySize;
        Memory.Write(size, (ushort)(Memory.Read(size) - 1));
        return cur;
    }

    // ---- CHKPARTY ----------------------------------------------------------------------------------------------

    /// <summary>
    /// CHKPARTY (0x217B): selector 0 → (0, 0, 0, anyone has effect e); $6BA7 / $6C1B → (min, max, sum div count, 0) of
    /// record byte 0x79 / 0x11C over the list; any other selector → null (nothing written).
    /// </summary>
    public EclPartyCheck? CheckParty(ushort selector, int effect)
    {
        var members = Party.Members;
        if (selector == 0)
        {
            bool any = members.Any(m => m.HasEffect((byte)effect));
            return new EclPartyCheck(0, 0, 0, (ushort)(any ? 1 : 0));
        }
        int offset = Cotab ? CotabCheckOffset(members.Count > 0 ? members[0] : null, selector)
            : selector switch { 0x6BA7 => 0x79, 0x6C1B => 0x11C, _ => -1 };
        if (offset < 0)
            return null;
        int min = 255, max = 0, sum = 0;
        foreach (var m in members)
        {
            min = Math.Min(min, m[offset]);
            max = Math.Max(max, m[offset]);
            sum += m[offset];
        }
        if (members.Count == 0)
            throw new EclVmFault("CHKPARTY over an empty party list: division by zero in the program");
        return new EclPartyCheck((ushort)min, (ushort)max, (ushort)((sum / members.Count) & 0xFF), 0);
    }

    /// <summary>
    /// Curse CHKPARTY (tpov_003c:1454, OVR 0x1D5D): the selector minus 0x7FFF (16 bits, signed compares) is 0xA5..0xAC →
    /// thief skill k − 0xA5 (record 0xEA..0xF1), 0x9F → current movement (record 0x1A5). In the program the view cells
    /// $7CA5..$7CAC and $7D1B, the only selectors a script can name for these fields (and ECL4 block 32's pick-pocket
    /// check does), never match: only $80A4..$80AB and $809E do. Original bug fixed (user, s88; docs/re/original-bugs.md):
    /// the view cells also select their fields (<see cref="CotabViewSelectorFixed"/>), as PoR's $6BA7 / $6C1B do.
    /// </summary>
    private static int CotabCheckOffset(EclCharacter? any, ushort selector)
    {
        int k = (short)(ushort)(selector - 0x7FFF);
        var layout = any?.Layout ?? CreatureLayout.Cotab;
        if (k is >= 0xA5 and <= 0xAC)
            return layout.Offset(CreatureField.ThiefSkills + (k - 0xA5));
        if (k == 0x9F)
            return layout.Offset(CreatureField.Movement);
        int view = selector - 0x7C00; // the fix: the $7C00 view cell of the field (cotab-ecl.md section 4)
        if (view is >= 0xA5 and <= 0xAC)
            return layout.Offset(CreatureField.ThiefSkills + (view - 0xA5));
        if (view == 0x11B)
            return layout.Offset(CreatureField.Movement);
        return -1;
    }

    /// <summary>
    /// Whether a Curse CHKPARTY selector is one the program ignores but the engine reads (the original bug fixed): the
    /// view cells $7CA5..$7CAC (thief skills) and $7D1B (current movement).
    /// </summary>
    public static bool CotabViewSelectorFixed(ushort selector) => selector is >= 0x7CA5 and <= 0x7CAC or 0x7D1B;

    // ---- SPELL -------------------------------------------------------------------------------------------------

    /// <summary>
    /// SPELL (0x3949): (slot index, member count). The member loop runs only while the uninitialised "found" byte is 0
    /// (<paramref name="foundResidue"/>, stack residue: non-zero in both DOSBox samples); it then scans the first member's record bytes 0x18.. for
    /// the spell: index i of the match (record 0x17 + i), or 255 after i = 0x52, and the count is 1. When the loop does
    /// not run: (1, 0).
    /// </summary>
    public (byte Index, byte Count) Spell(int spell, byte foundResidue)
    {
        var members = Party.Members;
        if (foundResidue != 0 || members.Count == 0)
            return (1, 0);
        var m = members[0];
        int i = 1;
        while (true)
        {
            if (m[CreatureField.SpellsMemorised.PastEnd + i] == (byte)spell) // 0x17 + i, on past the 21 slots
                break;
            if (i > 0x51)
            {
                i = 0xFF;
                break;
            }
            i++;
        }
        return ((byte)i, 1);
    }

    /// <summary>
    /// Curse SPELL (tpov_003c:2e33, OVR 0x373C): (slot index, member index). "found" starts false. Each member in list
    /// order, until a match: i = 1..101 compares record 0x1E + i (the memorised slots from the second, then on past the
    /// 84 slots to 0x83); the member index counts the members passed without a match (the last member's index when none
    /// matched; 0 for an empty list). The index is 255 when i &gt; 100 (no match, or a match at i = 101); 1 for an
    /// empty list.
    /// </summary>
    public (byte Index, byte Member) CotabSpell(int spell)
    {
        var members = Party.Members;
        int i = 1, member = 0;
        bool found = false;
        for (int k = 0; k < members.Count && !found; k++)
        {
            var m = members[k];
            i = 1;
            while (true)
            {
                if (m[CreatureField.SpellsMemorised.PastEnd + i] == (byte)spell)
                {
                    found = true;
                    break;
                }
                if (i < 0x65)
                    i++;
                else
                    break;
            }
            if (k + 1 < members.Count && !found)
                member++;
        }
        if (i > 100)
            i = 0xFF;
        return ((byte)i, (byte)member);
    }

    // ---- ROB ---------------------------------------------------------------------------------------------------

    /// <summary>
    /// ROB (0x2AF7): v1 = 0 the current character, else every list member. Money words 0x88..0x94 × (100 − p) / 100 in
    /// Turbo Pascal's Real, truncated (<see cref="RobMoney"/>). Items (0x92C3): per item the chance is reduced
    /// first (by 90 for weight &gt; 255, by 50 for weight &gt; 24, floor 0; the reduction carries over to the next
    /// items), then 1d100 ≤ chance loses it.
    /// </summary>
    public void Rob(int who, int percent) => Rob(who, percent, percent);

    /// <summary>
    /// ROB with its item chance: PoR passes operand 2 twice; Curse (tpov_003c:1f76, OVR 0x287F) takes operand 3, with the
    /// same money (tpov_004c:1def) and item (tpov_004c:1f1c) routines at its offsets.
    /// </summary>
    public void Rob(int who, int percent, int itemChance)
    {
        var party = Party;
        int p = (byte)percent;
        // v1 = 0: the current record (PoR's, Curse's; SotSB tpov_0050:23d1 passes DS:7D38, the $7C00 view's record,
        // read s157). With none current the program robs through a nil pointer (machine bytes): nothing is robbed here.
        IEnumerable<EclCharacter> targets = (byte)who == 0
            ? party.Current is { } c ? [c] : []
            : party.Members.ToList();
        if ((byte)who == 0 && party.Current is null)
            Diagnostic?.Invoke("ROB of the current character with none current: the program writes through a nil pointer; nothing robbed");
        foreach (var m in targets)
        {
            for (int k = 0; k < MoneyWords; k++)
            {
                int w = m.Word(CreatureField.Money + 2 * k);
                m.SetWord(CreatureField.Money + 2 * k, RobMoney(w, p));
            }
            int chance = (byte)itemChance;
            foreach (var item in m.Items.ToList())
            {
                int weight = item.Length > ItemWeight + 1 ? item[ItemWeight] | (item[ItemWeight + 1] << 8) : 0;
                if (weight > 0xFF)
                    chance = chance > 90 ? chance - 90 : 0;
                else if (weight > 0x18)
                    chance = chance > 50 ? chance - 50 : 0;
                if (Dice(1, 100) <= chance)
                {
                    // SotSB (tpov_007d:1e78): a readied item (+0x34 ≠ 0) goes through the unready routine
                    // tpov_0100:1c0f (SotsbReady) before tpov_0151:151b removes it.
                    if (Sotsb && item.Length > 0x34 && item[0x34] != 0)
                    {
                        if (SotsbReady is { } ready)
                            ready(m, item);
                        else
                            Diagnostic?.Invoke($"ROB: {m.Name}'s readied item removed without SotSB's unready tpov_0100:1c0f (no SotSB program attached; play attaches it, SotsbRecalc.Attach)");
                    }
                    m.Items.Remove(item);
                }
            }
        }
    }

    /// <summary>
    /// One money word after ROB (PoR 0x9196, Curse tpov_004c:1def): Trunc(w × r) in Turbo Pascal's six-byte Real, with
    /// r = (100 − p) / 100 (LongInt, CWD) divided by 100.0 (root:a0b3), the 40-bit mantissa rounded to nearest (checked
    /// for all 256 p under emulation), and the product by the RTL multiply's short path (root:9e91, a 16-bit mantissa
    /// times a 40-bit one): the low byte of w's mantissa times r's low byte is dropped, the 48-bit sum is normalised and
    /// rounded at bit 7 (root:9f39). Trunc (root:a03f) cuts toward zero; the low 16 bits are stored.
    /// </summary>
    public static ushort RobMoney(int w, int p)
    {
        int n = 100 - (byte)p;
        w &= 0xFFFF;
        if (w == 0 || n == 0)
            return 0;
        // r: |n| / 100 = rm · 2^rk, rm a 40-bit mantissa with its top bit set, rounded to nearest (ties to even)
        int rk = 0;
        UInt128 num = (UInt128)(ulong)Math.Abs(n);
        UInt128 den = 100;
        while (num < den << 39)
        {
            num <<= 1;
            rk--;
        }
        while (num >= den << 40)
        {
            den <<= 1;
            rk++;
        }
        ulong rm = (ulong)(num / den);
        UInt128 rem = num % den;
        if (rem * 2 > den || (rem * 2 == den && (rm & 1) != 0))
            rm++;
        if (rm == 1UL << 40)
        {
            rm >>= 1;
            rk++;
        }
        // w normalised to a 16-bit mantissa
        ulong ma = (ulong)w;
        int k = rk;
        while (ma < 0x8000)
        {
            ma <<= 1;
            k--;
        }
        ulong di = rm >> 24, si = (rm >> 8) & 0xFFFF, ch = rm & 0xFF;
        ulong r = ma * di * 0x10000 + ma * si + (ma >> 8) * ch; // 48 bits, units 2^(k + 8)
        k += 8;
        if (r < 1UL << 47)
        {
            r <<= 1;
            k--;
        }
        r += 0x80;
        if (r >= 1UL << 48)
        {
            r >>= 1;
            k++;
        }
        ulong m = r >> 8;
        k += 8;
        long t = k >= 0 ? (long)(m << k) : (long)(m >> -k);
        return (ushort)(n < 0 ? -t : t);
    }

    // ---- SotSB CHKPARTY / SPELL ---------------------------------------------------------------------------------

    /// <summary>
    /// SotSB CHKPARTY (<c>tpov_0050:1521</c>, OVR 0x212C): k = selector − 0x7C00, so the $7C00 view cells select the
    /// fields (selector 0 is the effect search). Returns the four bytes written in order (min, max, average, found), or
    /// null when nothing is written. <paramref name="averageResidue"/>: the race test (0x72) never sets the average
    /// local, so the program writes stack residue there (rule (b)); the engine then leaves that destination untouched.
    /// <list type="bullet">
    /// <item>selector 0: (0, 0, 0, any member has effect v2) (FillChar of the three bytes; the effect list at 0xFB).</item>
    /// <item>0x19: min, max, sum div count of record 0x1B (CHA, current byte).</item>
    /// <item>0x72: found = some member's race 0x6B is v2; min 0xFF, max 0, average residue.</item>
    /// <item>0x9F: min, max, sum div count of record 0x1B6 (current movement).</item>
    /// <item>0xA5–0xAC: the same of thief skill k − 0xA5 (record 0xF3–0xFA).</item>
    /// <item>0xC9–0xD0 (level pairs, class index 5, 0, 6, 2, ·, ·, 3, 4): per member the level 0x111 + i, or the old
    /// level 0x118 + i when it is higher and <c>tpov_0164:0d6b</c> (<see cref="EclMemory.SotsbSecondClassActive"/>) holds
    /// (signed bytes); only levels ≥ v2 (signed) count for min and max, all for the sum. min starts at 0xFF, which the
    /// signed compare reads as −1, so it moves only for a negative level. 0xCD and 0xCE index with an unset local (stack
    /// residue, rule (b)): null (nothing written), with a diagnostic.</item>
    /// <item>anything else: null.</item>
    /// </list>
    /// An empty list divides by zero in the program (a fault here) on the paths with an average.
    /// </summary>
    public EclPartyCheck? SotsbCheckParty(ushort selector, int v2, out bool averageResidue)
    {
        averageResidue = false;
        var members = Party.Members;
        byte value = (byte)v2;
        if (selector == 0)
            return new EclPartyCheck(0, 0, 0, (ushort)(members.Any(m => m.HasEffect(value)) ? 1 : 0));
        int k = (ushort)(selector - 0x7C00);
        if (k == 0x72)
        {
            averageResidue = true;
            bool found = members.Any(m => m[CreatureField.Race] == value);
            return new EclPartyCheck(0xFF, 0, 0, (ushort)(found ? 1 : 0));
        }
        CreatureRef? field = k switch
        {
            0x19 => (CreatureRef?)(CreatureField.Abilities + 5),
            0x9F => CreatureField.Movement,
            >= 0xA5 and <= 0xAC => CreatureField.ThiefSkills + (k - 0xA5),
            _ => (CreatureRef?)null,
        };
        if (field is { } f)
        {
            if (members.Count == 0)
                throw new EclVmFault("CHKPARTY over an empty party list: division by zero in the program");
            int min = 0xFF, max = 0, sum = 0;
            foreach (var m in members)
            {
                int b = m[f];
                max = Math.Max(max, b);
                min = Math.Min(min, b);
                sum += b;
            }
            return new EclPartyCheck((ushort)min, (ushort)max, (ushort)((short)sum / members.Count & 0xFF), 0);
        }
        if (k is > 200 and < 0xD1)
        {
            int? index = k switch { 0xC9 => 5, 0xCA => 0, 0xCB => 6, 0xCC => 2, 0xCF => 3, 0xD0 => 4, _ => null };
            if (index is not { } i)
            {
                Diagnostic?.Invoke($"(b) CHKPARTY ${selector:X4}: the class index is an unset local in the program; nothing written");
                return null;
            }
            if (members.Count == 0)
                throw new EclVmFault("CHKPARTY over an empty party list: division by zero in the program");
            sbyte min = -1, max = 0;
            short sum = 0;
            foreach (var m in members)
            {
                sbyte lv = (sbyte)m[CreatureField.Levels + i];
                sbyte old = (sbyte)m[CreatureField.LevelsOld + i];
                if (lv < old && EclMemory.SotsbSecondClassActive(m) != 0)
                    lv = old;
                if ((sbyte)value <= lv)
                {
                    if (lv < min)
                        min = lv;
                    if (max < lv)
                        max = lv;
                }
                sum += lv;
            }
            return new EclPartyCheck((byte)min, (byte)max, (ushort)(byte)(sum / members.Count), 0);
        }
        return null;
    }

    /// <summary>
    /// SotSB SPELL (<c>tpov_0050:32ba</c>, OVR 0x3EC5): (slot index, member index). Members in list order until a match:
    /// i = 0..0x4A compares record 0x1E + i (the 75 memorised slots); the member index counts the members passed
    /// without a match. No match (an empty list too): index 0xFF. Both destinations are real (the raw fields).
    /// </summary>
    public (byte Index, byte Member) SotsbSpell(int spell)
    {
        var members = Party.Members;
        int i = 1, member = 0;
        bool found = false;
        for (int k = 0; k < members.Count && !found; k++)
        {
            var m = members[k];
            i = 0;
            while (true)
            {
                if (m[CreatureField.SpellsMemorised + i] == (byte)spell)
                {
                    found = true;
                    break;
                }
                if (i < 0x4A)
                    i++;
                else
                    break;
            }
            if (k + 1 < members.Count && !found)
                member++;
        }
        if (!found)
            i = 0xFF;
        return ((byte)i, (byte)member);
    }

    // ---- DAMAGE ------------------------------------------------------------------------------------------------

    /// <summary>
    /// DAMAGE f, n, s, b, t (0x34BB, all low bytes). Returns true when no list member is left in play (DS:49FF set).
    /// </summary>
    public bool Damage(int f, int n, int s, int b, int t)
    {
        var party = Party;
        var members = party.Members;
        int saved = party.CurrentIndex;
        WholeDamage = b > 0xFF;
        // Gateway (tpov_0040:2b03): n's bit 0x80 takes the current character (its place in the list) instead of the
        // member die, which is then not rolled; the dice count is n AND 0x7F.
        bool currentOnly = Gtsf && (n & 0x80) != 0;
        if (Gtsf)
            n &= 0x7F;
        int Target() => currentOnly ? (saved < 0 ? members.Count : saved) + 1 : Dice(1, PartySize);
        int d = Dice(n, s) + b;
        bool wholeParty = (f & 0x40) != 0;
        int r = 0;
        if (!wholeParty)
            r = Target();
        if ((f & 0x80) != 0)
        {
            int bonus = f & 0x1F, type = t & 7;
            // Curse (tpov_003c:2958): with f bit 0x10 a saved creature is hit as well (the save is still rolled).
            bool hitOnSave = Cotab && (f & 0x10) != 0;
            if (wholeParty)
            {
                foreach (var m in members.ToList())
                    if ((f & 0x20) != 0 || !SavingThrow(m, type, bonus) || hitOnSave)
                        Apply(m, d);
            }
            else if ((t & 0x80) != 0)
            {
                if (party.Current is { } cur && (type == 0 || !SavingThrow(cur, type - 1, bonus) || hitOnSave))
                    Apply(cur, d);
            }
            else if (Member(r) is { } m && (!SavingThrow(m, type, bonus) || hitOnSave))
                Apply(m, d);
        }
        else
        {
            for (int k = 1; k <= f; k++)
            {
                r = Target();
                if (MemberFromHead(r) is { } m && Hits(m, t))
                    Apply(m, d);
                d = Dice(n, s) + b;
            }
        }
        party.CurrentIndex = saved < members.Count ? saved : -1;
        return !members.Any(m => m[CreatureField.InPlay] != 0);
    }

    /// <summary>
    /// SotSB DAMAGE f, n, s, b, t (<c>tpov_0050:2d82</c>, OVR 0x398D, all low bytes). The draws differ from PoR's:
    /// <list type="number">
    /// <item>Without f bit 0x40 the member die 1d(party size $7F3E) is rolled first.</item>
    /// <item>Attack form (f bit 0x80 clear), f times: the damage b + n d s, a new member die r, the r-th member from the
    /// head (<c>tpov_0145:0fcd</c> to-hit with t; no class-16 effects), hit → <see cref="Apply"/>.</item>
    /// <item>Save form (bonus f AND 0x1F, type t AND 7): one member: the damage, then the save (<c>tpov_0145:1137</c>);
    /// with t bit 0x80 the current character (type 0: no save, else type − 1); with f bit 0x40 every member in list
    /// order, each with its own damage roll, f bit 0x20 skipping the save. A failed save hits; with f bit 0x10 a made
    /// save hits as well (the save is still rolled).</item>
    /// </list>
    /// Returns DS:67F5: 1 when no list member has 0x1A7 (in play) set. The current character is restored.
    /// </summary>
    public bool SotsbDamage(int f, int n, int s, int b, int t)
    {
        var party = Party;
        var members = party.Members;
        int saved = party.CurrentIndex;
        bool hitOnSave = (f & 0x10) != 0, wholeParty = (f & 0x40) != 0;
        int r = 0;
        if (!wholeParty)
            r = Dice(1, PartySize);
        WholeDamage = b > 0xFF;
        int Roll() => (WholeDamage ? b : (byte)b) + Dice(n, s);
        if ((f & 0x80) == 0)
        {
            for (int k = 1; k <= (byte)f; k++)
            {
                int d = Roll();
                r = Dice(1, PartySize);
                if (MemberAt(r) is { } m && Hits(m, t))
                    Apply(m, d);
            }
        }
        else
        {
            int bonus = f & 0x1F, type = t & 7;
            if (wholeParty)
            {
                foreach (var m in members.ToList())
                {
                    int d = Roll();
                    if ((f & 0x20) != 0 || !SavingThrow(m, type, bonus) || hitOnSave)
                        Apply(m, d);
                }
            }
            else if ((t & 0x80) == 0)
            {
                int d = Roll();
                if (MemberAt(r) is { } m && (!SavingThrow(m, type, bonus) || hitOnSave))
                    Apply(m, d);
            }
            else
            {
                int d = Roll();
                if (party.Current is { } cur && (type == 0 || !SavingThrow(cur, type - 1, bonus) || hitOnSave))
                    Apply(cur, d);
            }
        }
        party.CurrentIndex = saved < members.Count ? saved : -1;
        return !members.Any(m => m[CreatureField.InPlay] != 0);
    }

    /// <summary>The r-th member walking from the head (r ≤ 1 = the head); past the list: null (the program reads
    /// through a nil pointer there: rule (b), a machine read).</summary>
    private EclCharacter? MemberAt(int r)
    {
        var members = Party.Members;
        int i = Math.Max(r, 1) - 1;
        return i < members.Count ? members[i] : null;
    }

    /// <summary>The r-th list member for the save form: walk from the head, r ≤ 1 = the head (0x3624 loop from 2).</summary>
    private EclCharacter? Member(int r)
    {
        var members = Party.Members;
        int i = Math.Max(r, 1) - 1;
        if (members.Count == 0)
            return null;
        return i < members.Count ? members[i] : null;
    }

    /// <summary>The r-th member for the attack form (walk while index &lt; r, starting at 1).</summary>
    private EclCharacter? MemberFromHead(int r) => Member(r);

    /// <summary>Saving throw 0x2BC4D: 1d20; 1 fails, 20 saves; else roll + 0x101 + bonus (signed bytes) ≥ save byte.</summary>
    public bool SavingThrow(EclCharacter m, int type, int bonus)
    {
        int roll = Dice(1, 20);
        if (roll == 1)
            return false;
        if (roll == 20)
            return true;
        int total = (byte)(roll + (sbyte)m[CreatureField.SaveBonus] + (sbyte)(byte)bonus);
        LastSaveType = type;
        total = Trigger(m, 12, total, SaveTriggerEffects);
        return m[CreatureField.Saves.PastEnd + (sbyte)(byte)type] <= (byte)total; // Curse: type up to 7 reads past the 5 saves
    }

    /// <summary>To-hit 0x2BB39: 1d20 (≤ 1 misses, 20 counts as 100), then hits when roll + t &gt; AC byte 0x111.</summary>
    public bool Hits(EclCharacter m, int t)
    {
        int roll = Dice(1, 20);
        if (roll <= 1)
            return false;
        if (roll == 20)
            roll = 100;
        roll = (sbyte)(byte)Trigger(m, 16, roll, HitTriggerEffects);
        if (roll < 0)
            return false;
        return roll + (byte)t > m[CreatureField.Ac];
    }

    private int Trigger(EclCharacter m, int cls, int roll, byte[] ids)
    {
        if (Sotsb)
        {
            // tpov_0145:0466: class 12 runs SotSB's list through tpov_0145:0287; class 16 has no case (nothing runs).
            if (cls != 12)
                return roll;
            if (SotsbEffectTrigger is { } sotsbHook)
                return sotsbHook(m, cls, roll);
            if (m.Effects.Any(e => e.Length > 0 && SotsbSaveTriggerEffects.Contains(e[0])))
                Diagnostic?.Invoke($"SotSB effect handlers of trigger class 12 not wired ({m.Name})");
            return roll;
        }
        if (Cotab)
        {
            // Curse's dispatcher tpov_00e3:0414 runs its own lists and Curse's handler table (the VM wires
            // EffectHandlers with Cotab set); without a hook the roll is unchanged.
            if (CotabEffectTrigger is { } cotabHook)
                return cotabHook(m, cls, roll);
            byte[] cotabIds = cls == 12 ? CotabSaveTriggerEffects : CotabHitTriggerEffects;
            if (m.Effects.Any(e => e.Length > 0 && cotabIds.Contains(e[0])))
                Diagnostic?.Invoke($"Curse effect handlers of trigger class {cls} not wired ({m.Name})");
            return roll;
        }
        if (EffectTrigger is { } hook)
            return hook(m, cls, roll);
        if (m.Effects.Any(e => e.Length > 0 && ids.Contains(e[0])))
            Diagnostic?.Invoke($"effect handlers of trigger class {cls} not wired ({m.Name})");
        return roll;
    }

    /// <summary>The running DAMAGE's bonus is a whole value from hit points above 255 (docs/re/wide-hp.md section 7), so
    /// <see cref="Apply"/> takes the damage whole; else its low byte, as the programs.</summary>
    internal bool WholeDamage { get; set; }

    /// <summary>DAMAGE's line as the programs print it ("dies" only when more than 10 over), for the oracle tests.</summary>
    internal bool DamageLineAsProgram { get; set; }

    /// <summary>
    /// 0x959F → START.EXE 0x2DC8: nothing for status 6; else (damage as a byte) HP − d or HP 0 with "over" = d − HP;
    /// status 6 when over &gt; 9 or (HP 0 and status 1), 5 when over &gt; 0, 4 when HP 0; a status other than 0/1 then
    /// takes the creature out of play with HP 0.
    /// </summary>
    public void Apply(EclCharacter m, int damage)
    {
        if (m[CreatureField.Status] == 6)
            return;
        if (Sotsb && m[CreatureField.Status] == 7)
            return; // SotSB tpov_007d:210d also skips status 7
        // Original bug fixed (s227): the program compares HP + 10 < damage, but the hit below kills at 10 over, so a
        // member killed by exactly 10 over was told "is hit". original-bugs.md, "a script's damage that kills".
        Damaged?.Invoke(new EclDamageReport(m, damage, DamageLineAsProgram ? m.Hp + 10 < damage : m.Hp + 10 <= damage));
        int d = WholeDamage ? damage : damage & 0xFF, hp = m.Hp, over = 0, left = 0;
        if (hp >= d)
            left = hp - d;
        else
            over = d - hp;
        if (over > 9 || (left == 0 && m[CreatureField.Status] == 1))
            m[CreatureField.Status] = 6;
        else if (over > 0)
            m[CreatureField.Status] = 5;
        else if (left == 0)
            m[CreatureField.Status] = 4;
        if (m[CreatureField.Status] is 0 or 1)
            m.Hp = left;
        else
        {
            m[CreatureField.InPlay] = 0;
            m.Hp = 0;
        }
        DamageApplied?.Invoke(m);
    }
}

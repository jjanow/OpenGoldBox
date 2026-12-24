using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// The calls out of Curse's temple entries (unit <c>tpov_0042</c>), each its own routine; the Client draws them, the
/// oracle test logs them as <c>cotab_venue_oracle.py</c> traps them.
/// </summary>
public interface ICotabTempleCalls
{
    /// <summary><c>tpov_00ed:1788</c>(creature, text, row, pause): the member's name and a text in the text box.</summary>
    void MemberMessage(EclCharacter c, CotabVenues.Said text, CotabVenues.Cure cure, int row, bool pause);
    /// <summary><c>tpov_0104:11e4</c>: the yes / no question; true for Y.</summary>
    bool YesNo(CotabVenues.Asked question, CotabVenues.Cure cure);
    /// <summary><c>tpov_00ed:186f</c>: the text box cleared.</summary>
    void ClearBox();
    /// <summary><c>root:5178</c>: the price line (the cure's name, the price) in the text window.</summary>
    void PriceText(CotabVenues.Cure cure, ushort price);
    /// <summary><c>tpov_00ed:172c</c>: the not-enough-money message on row 24.</summary>
    void NoMoney();
    /// <summary><c>tpov_00ed:218a</c>(text, 1, creature): Remove Curse's spell message (the curse-lifted or item-freed message).</summary>
    void SpellMessage(EclCharacter c, EffectEvent e);
}

/// <summary>
/// Curse of the Azure Bonds v1.3's shop (<c>tpov_0048</c>) and temple (<c>tpov_0042</c>), ported whole
/// (docs/re/cotab-shops.md). Confirmed under emulation: <c>tools/scripts/cotab_venue_oracle.py</c>,
/// <c>CotabVenueProgramTests</c>. Where Curse differs from PoR (<see cref="ShopRules"/>, <see cref="TempleRules"/>):
/// ten heal rows with a new Heal (5000 gold) and no Leave row; the heal routine <c>tpov_00e3:23d5</c> without the rot
/// test; Raise Dead lowers the current Constitution (0x19); Remove Curse <c>tpov_00c2:3605</c> unreadies the first
/// cursed item and drops the effect its kind gives instead of clearing the curse; Buy's price by the shop's price class
/// (VM cell $7F6D, DS:4FB6 + 0x6DA); the Buy list starts on its first row. Original bugs fixed here (each in
/// docs/re/original-bugs.md; <see cref="AsProgram"/> keeps the program's way for the oracle tests): Heal's amount wraps
/// near full HP; Raise Dead's max-HP division and its permanent Constitution kept; Buy charging a stale word in a shop of another price class; the Heal
/// entry's disease removal without the effect lock; the poison cure's removal order (PoR's s51 fix).
/// </summary>
public sealed class CotabVenues
{
    /// <summary>The ten heal rows (<c>tpov_0042:0b11</c>, names DS:00BD + 41·k, k = 1..10).</summary>
    public enum Cure
    {
        Blindness = 0, Disease = 1, CureLight = 2, CureSerious = 3, CureCritical = 4, Heal = 5, Poison = 6,
        RaiseDead = 7, RemoveCurse = 8, StoneToFlesh = 9,
    }

    /// <summary>The member messages of the entries (<c>tpov_00ed:1788</c>).</summary>
    public enum Said { Absent, Cured, EffectRemoved }

    /// <summary>The yes / no questions (<c>tpov_0104:11e4</c>).</summary>
    public enum Asked { CureAnyway, Pay }

    /// <summary>Rows in the heal list; no row leaves (key 0 does).</summary>
    public const int HealRows = 10;

    /// <summary>DS:00E0..00E5, read by the disease entry and Heal through DS:00DF + k (k = 1..6).</summary>
    public static readonly byte[] Diseases = [0x1F, 0x22, 0x2B, 0x2C, 0x32, 0x39];

    /// <summary>Price classes Buy knows (<c>tpov_0048:0474</c>): the value shifted right (1, 2, 4, 8) or left (32, 64, 128).</summary>
    public static readonly int[] PriceClasses = [1, 2, 4, 8, 32, 64, 128];

    /// <summary>The VM cell of the shop's price class ($7F6D = DS:4FB6 + 0x6DA; scripts write 8, 16, 32 or 64).</summary>
    public const int PriceClassCell = 0x7F6D;

    private const int Hp = 0x1A4, HpMax = 0x78, HpRolled = 0x12C, Status = 0x195, InPlay = 0x196, Con = 0x19, ConPermanent = 0x18,
        Levels = 0x109, LevelAtChange = 0xE6, ItemReadied = 0x34, ItemCursed = 0x36, ItemPower = 0x3D, ItemKind = 0x3E,
        ItemValue = 0x3A;

    private readonly EffectHandlers effects;
    private readonly Func<int, int> random;
    private readonly ICotabTempleCalls calls;
    private readonly byte[]? classLevels;

    /// <param name="effects">The game's effect engine outside a fight (<c>Cotab</c> set): removals, handlers, the item
    /// handler, the ability recalculation.</param>
    /// <param name="random">Random(n) from the game's generator (the dice <c>tpov_00e3:1381</c>).</param>
    /// <param name="classLevels">DS:3EBB (<see cref="CotabAbilities.ClassLevels"/>) for the fixed Raise Dead; null (a
    /// module imported without it; Curse's import carries it): max HP is left as it is (rule (b)).</param>
    public CotabVenues(EffectHandlers effects, Func<int, int> random, ICotabTempleCalls calls, byte[]? classLevels)
    {
        this.effects = effects;
        this.random = random;
        this.calls = calls;
        this.classLevels = classLevels;
    }

    /// <summary>[Test seam] The program's way for the bugs fixed here (see the class summary).</summary>
    public bool AsProgram { get; init; }

    /// <summary>Prices in gold (the immediates the entries pass to the pay question <c>:00f1</c>).</summary>
    public static ushort Price(Cure cure) => cure switch
    {
        Cure.Blindness or Cure.Disease or Cure.Poison => 1000,
        Cure.CureLight => 100,
        Cure.CureSerious => 350,
        Cure.CureCritical => 600,
        Cure.Heal => 5000,
        Cure.RaiseDead => 5500,
        Cure.RemoveCurse => 3500,
        Cure.StoneToFlesh => 2000,
        _ => throw new ArgumentOutOfRangeException(nameof(cure)),
    };

    /// <summary>
    /// The entry's test before the questions: blindness 0x21; any of <see cref="Diseases"/>; poison 0x37; Raise Dead
    /// status 6 or 1; Remove Curse an item with <c>cursed</c> (0x36) set or effect 0x24; Stone to Flesh status 7. The
    /// wound cures and Heal have none. False: the condition-absent message and the cure-anyway question.
    /// </summary>
    public static bool Applies(Cure cure, EclCharacter c) => cure switch
    {
        Cure.Blindness => EffectHandlers.FindEffect(c, 0x21) is not null,
        Cure.Disease => Diseases.Any(d => EffectHandlers.FindEffect(c, d) is not null),
        Cure.Poison => EffectHandlers.FindEffect(c, 0x37) is not null,
        Cure.RaiseDead => c.Record[Status] is 6 or 1,
        Cure.RemoveCurse => c.Items.Any(i => i[ItemCursed] != 0) || EffectHandlers.FindEffect(c, 0x24) is not null,
        Cure.StoneToFlesh => c.Record[Status] == 7,
        _ => true,
    };

    /// <summary>
    /// One heal entry (<c>tpov_0042:027e</c> … <c>:0a62</c>) on the current member <paramref name="c"/>. Without the
    /// condition: <c>:0045</c> (the condition-absent message, row 0, no pause; the cure-anyway question; the box cleared). On yes (or with the
    /// condition) the pay question <c>:00f1</c> (<see cref="Pay"/>); once paid, the effect. Returns whether it was paid.
    /// </summary>
    public bool Run(Cure cure, EclCharacter c, uint[] pool)
    {
        bool applies = Applies(cure, c);
        if (cure is not (Cure.CureLight or Cure.CureSerious or Cure.CureCritical or Cure.Heal) && !applies)
        {
            calls.MemberMessage(c, Said.Absent, cure, 0, false);
            bool anyway = calls.YesNo(Asked.CureAnyway, cure);
            calls.ClearBox();
            if (!anyway)
                return false;
        }
        if (!Pay(cure, c, pool))
            return false;
        switch (cure)
        {
            case Cure.Blindness: // :027e: tpov_00e3:010a(member, 0x21), no lock
                effects.RemoveEffect(c, 0x21);
                break;
            case Cure.Disease: // :0322: DS:6FB6 = 1, the six removed, DS:6FB6 = 0
                CureDiseases(c, locked: true);
                break;
            case Cure.CureLight: // :043b(1..3): 1d8, 2d8 + 1, 3d8 + 3 through tpov_00e3:1381, then 23d5(member, n, 0)
                effects.CotabRestoreHitPoints(c, Dice(8, 1), false);
                break;
            case Cure.CureSerious:
                effects.CotabRestoreHitPoints(c, (byte)(Dice(8, 2) + 1), false);
                break;
            case Cure.CureCritical:
                effects.CotabRestoreHitPoints(c, (byte)(Dice(8, 3) + 3), false);
                break;
            case Cure.Heal:
                Heal(c);
                break;
            case Cure.Poison:
                CurePoison(c);
                break;
            case Cure.RaiseDead:
                if (applies) // :0636: the status test made before the questions
                    RaiseDead(c);
                break;
            case Cure.RemoveCurse: // :0974: DS:744F := the member, tpov_00c2:3605
                RemoveCurse(c);
                break;
            case Cure.StoneToFlesh: // :0a62
                if (c.Record[Status] == 7)
                {
                    c.Record[Status] = 0;
                    c.Record[InPlay] = 1;
                    c.Hp = 1;
                }
                break;
        }
        return true;
    }

    /// <summary>
    /// The 1992 temple's REPAIR on Curse's records (backlog step 18b merge step 8; docs/re/rules-1992.md section 1): free,
    /// every member at once, PoD's steps with Curse's own cures (no payment, no question, no message): blindness 0x21,
    /// the six diseases (under the lock) and poison removed where present, a dead member raised (status 6 or 1: Raise
    /// Dead), a stoned one (7) back in play with 1 HP, HP := max HP where <paramref name="rule"/> restores it, an
    /// unconscious one (4) back in play. PoD's Restoration step is PodRestoration.
    /// </summary>
    public void Repair(IEnumerable<EclCharacter> party, Shell.Rules1992.RepairRule rule)
    {
        foreach (var c in party)
        {
            var r = c.Record;
            if (Applies(Cure.Blindness, c))
                effects.RemoveEffect(c, 0x21);
            if (Applies(Cure.Disease, c))
                CureDiseases(c, locked: true);
            if (Applies(Cure.Poison, c))
                CurePoison(c);
            if (Applies(Cure.RaiseDead, c))
                RaiseDead(c);
            if (r[Status] == 7)
            {
                r[Status] = 0;
                r[InPlay] = 1;
                c.Hp = 1;
            }
            if (rule.RestoresHp(r[Status]))
                c.Hp = c.HpMax;
            if (r[Status] == 4)
            {
                r[Status] = 0;
                r[InPlay] = 1;
            }
        }
    }

    /// <summary>
    /// The pay question <c>tpov_0042:00f1</c>: the price line, the yes / no question; on yes the member's gold (the 16-bit
    /// total <c>tpov_00af:33ae</c>) pays when it covers the price, else the pool (<c>tpov_00ba:00c1</c>, a signed 32-bit
    /// total) when it does, else the row-24 message and the answer becomes no. The payer's coins are rewritten as
    /// platinum and gold of the remainder (<c>tpov_00ba:0149</c> / <c>:019e</c>, <see cref="Money"/>). Paid: the box
    /// cleared and the cured message (row 0, with the pause) before the effect.
    /// </summary>
    public bool Pay(Cure cure, EclCharacter c, uint[] pool)
    {
        ushort price = Price(cure);
        calls.PriceText(cure, price);
        if (!calls.YesNo(Asked.Pay, cure))
            return false;
        if (PayGold(c, pool, price) == Money.Payer.None)
        {
            calls.NoMoney();
            return false;
        }
        calls.ClearBox();
        calls.MemberMessage(c, Said.Cured, cure, 0, true);
        return true;
    }

    /// <summary>The temple's and Buy's payment: the member when its 16-bit gold total covers the price, else the pool when
    /// its signed 32-bit total does, else nobody.</summary>
    public static Money.Payer PayGold(EclCharacter c, uint[] pool, ushort price) =>
        Money.Pay(c, pool, price, wideCharacterTotal: false);

    /// <summary><c>tpov_00e3:1381(sides, count)</c>: the sum of <paramref name="count"/> rolls of Random(sides) + 1, a byte.</summary>
    private byte Dice(int sides, int count)
    {
        byte sum = 0;
        for (int k = 0; k < count; k++)
            sum = (byte)(sum + random(sides) + 1);
        return sum;
    }

    /// <summary>The six diseases go. <b>Original bug, fixed (s244):</b> the points of Strength effect 0x2B took stayed away; they
    /// come back, as with the spell.</summary>
    private void CureDiseases(EclCharacter c, bool locked)
    {
        bool weak = EffectHandlers.FindEffect(c, 0x2B) is not null;
        if (locked)
            effects.Cells.Lock = 1;
        foreach (var d in Diseases)
            effects.RemoveEffect(c, d);
        if (locked)
            effects.Cells.Lock = 0;
        if (weak && !AsProgram)
            effects.CotabRecalculate(0, c);
    }

    /// <summary>
    /// Heal (<c>:043b(4)</c>, new in Curse): the amount max HP − HP − 1d4 (a byte) through 23d5 with flag 0; then
    /// blindness 0x21, the six diseases and feeblemind 0x44 removed, and Intelligence and Wisdom recalculated
    /// (<c>tpov_00e3:18d9(1)</c>, <c>(2)</c>). <b>Original bugs, fixed:</b> (1) within 1d4 of full HP (or above it) the
    /// byte wraps and the heal takes hit points away (HP ends at max HP − 1d4): the amount is 0 then, so no HP is lost;
    /// (2) the diseases go without the effect lock DS:6FB6 that the disease entry sets, so handlers 0x2B and 0x2C put
    /// themselves back and do their harm (seen under emulation): the lock is set around them as the disease entry does. The die is rolled either way.
    /// </summary>
    private void Heal(EclCharacter c)
    {
        var r = c.Record;
        byte d = Dice(4, 1);
        int amount = c.HpMax - c.Hp - d;
        effects.CotabRestoreHitPoints(c, AsProgram ? (byte)amount : Math.Max(0, amount), false);
        effects.RemoveEffect(c, 0x21);
        CureDiseases(c, locked: !AsProgram);
        effects.RemoveEffect(c, 0x44);
        effects.CotabRecalculate(1, c);
        effects.CotabRecalculate(2, c);
    }

    /// <summary>
    /// The poison entry <c>:088b</c>: DS:6FB6 = 1; 0x37, 0x16 and 0x0F removed (the first record of each); DS:6FB6 = 0.
    /// <b>Original bug, fixed as PoR's (user, s51):</b> handler 0x16 can kill on a second 0x37 record and writes the lock
    /// 0 itself, so a second 0x0F's removal runs unlocked and harms: every record of each goes, the lock set again before
    /// each removal (<see cref="TempleRules.CurePoison"/>).
    /// </summary>
    private void CurePoison(EclCharacter c)
    {
        // Gateway (tpov_004a:0922): who died of the poison lives again with 1 hit point. The program puts anybody back on
        // their feet here, the stoned and the dead of other causes too (original bug, fixed: only with the poison)
        bool revives = effects.Gtsf && EffectHandlers.FindEffect(c, 0x37) is not null && c.Record[Status] is not (7 or 8);
        CurePoisonEffects(c);
        if (!revives)
            return;
        if (c.Hp == 0)
            c.Hp = 1;
        c.Record[InPlay] = 1;
        c.Record[Status] = 0;
    }

    private void CurePoisonEffects(EclCharacter c)
    {
        if (!AsProgram)
        {
            TempleRules.CurePoison(c, effects);
            return;
        }
        effects.Cells.Lock = 1;
        effects.RemoveEffect(c, 0x37);
        effects.RemoveEffect(c, 0x16);
        effects.RemoveEffect(c, 0x0F);
        effects.Cells.Lock = 0;
    }

    /// <summary>
    /// Raise Dead (<c>:0636</c>) after payment: DS:6FB6 = 1, 0x20 and 0x37 removed, DS:6FB6 = 0; HP 1, status 0, in play
    /// 1; the <b>current</b> Constitution 0x19 − 1 when above 0. The program keeps the permanent 0x18, so a later
    /// recalculation of Constitution <c>18d9(4)</c> gives the point and its hit points back. <b>Original bug, fixed
    /// (user, s105):</b> the permanent Constitution 0x18 − 1 too, when above 0. Max HP: see <see cref="RaiseDeadMaxHp"/>.
    /// </summary>
    private void RaiseDead(EclCharacter c)
    {
        var r = c.Record;
        // Gateway (tpov_004a:063b): the poisons go too, and who died of one keeps the point of Constitution
        bool poisoned = effects.Gtsf && EffectHandlers.FindEffect(c, 0x37) is not null;
        if (effects.Gtsf)
            CurePoisonEffects(c);
        effects.Cells.Lock = 1;
        effects.RemoveEffect(c, 0x20);
        effects.RemoveEffect(c, 0x37);
        effects.Cells.Lock = 0;
        c.Hp = 1;
        r[Status] = 0;
        r[InPlay] = 1;
        if (poisoned)
            return;
        byte oldCon = r[Con];
        if (r[Con] != 0)
            r[Con]--;
        if (!AsProgram && r[ConPermanent] != 0)
            r[ConPermanent]--;
        RaiseDeadMaxHp(c, oldCon);
    }

    /// <summary>
    /// Raise Dead's max HP. The program keeps PoR's rule: d = max HP − rolled HP (0 when not above), and from the new
    /// Constitution 14 up s = Σ over classes with a level &gt; 0 of (fighter: (Con − 14) × level, else level, × 2 from Con
    /// 16), bytes; d div s when s ≠ 0; max HP − d unless Con ≥ 17 with no fighter level and 0xE6 ≥ the fighter level.
    /// <b>Original bug, fixed as decided for PoR (user, s61):</b> max HP loses what the lost point gave by Curse's own
    /// Constitution rule (<see cref="CotabAbilities.ConstitutionHitPoints"/> at the old minus at the new Constitution),
    /// never below 1; without the class table DS:3EBB (a module imported without it) it is left as it is (rule (b)).
    /// </summary>
    private void RaiseDeadMaxHp(EclCharacter c, byte oldCon)
    {
        var r = c.Record;
        byte con = r[Con];
        if (!AsProgram)
        {
            if (CotabAbilities.ConstitutionHitPoints(c, oldCon, classLevels) is { } before
                && CotabAbilities.ConstitutionHitPoints(c, con, classLevels) is { } after && before > after)
                c.HpMax = Math.Max(1, c.HpMax - (before - after));
            return;
        }
        byte d = r[HpRolled] < r[HpMax] ? (byte)(r[HpMax] - r[HpRolled]) : (byte)0;
        if (con <= 0x0D)
            return;
        byte s = 0;
        for (int k = 0; k < 8; k++)
        {
            sbyte lv = (sbyte)r[Levels + k];
            if (lv <= 0)
                continue;
            if (k == 2)
                s = (byte)(s + (con - 0x0E) * r[Levels + 2]);
            else if (con < 0x10)
                s = (byte)(s + lv);
            else
                s = (byte)(s + lv * 2);
        }
        if (s != 0)
            d = (byte)(d / s);
        if (con < 0x11 || (sbyte)r[Levels + 2] > 0 || (sbyte)r[LevelAtChange] < (sbyte)r[Levels + 2])
            r[HpMax] = (byte)(r[HpMax] - d);
    }

    /// <summary>
    /// Remove Curse <c>tpov_00c2:3605</c> (the spell routine) on <paramref name="c"/>. With effect 0x24
    /// (<c>tpov_00e3:164d</c>): its member message (row 10, pause), the effect removed (the handler first when byte 4 is
    /// set), then the spell message the curse-lifted message. Else the item walk stops at the first item with <c>cursed</c> 0x36
    /// set: it is <b>unreadied</b> (0x34 = 0; the curse stays, so the item can then be dropped), and for a kind 0x3E
    /// above 0x7F DS:759C = 1 sends the handler call <c>tpov_00e3:00c7</c> to the item handler DS:720C
    /// (<c>tpov_0064:26d3</c>), which clears DS:759C and, for a removal, drops the effect the item gives (id +0x3D);
    /// then all six abilities are recalculated (<c>18d9(0..5)</c>). Found: the spell message the item-freed message.
    /// </summary>
    public void RemoveCurse(EclCharacter c)
    {
        if (EffectHandlers.FindEffect(c, 0x24) is { } node)
        {
            calls.MemberMessage(c, Said.EffectRemoved, Cure.RemoveCurse, 10, true);
            effects.RemoveEffect(c, 0x24, node);
            calls.SpellMessage(c, EffectEvent.SpellCurseLifted);
            return;
        }
        var item = c.Items.FirstOrDefault(i => i[ItemCursed] != 0);
        if (item is null)
            return;
        item[ItemReadied] = 0;
        if (item[ItemKind] > 0x7F && !effects.GtsfScroll(item))
        {
            effects.RemoveEffect(c, item[ItemPower]); // tpov_0064:26d3, removed
            for (int a = 0; a <= 5; a++)
                effects.CotabRecalculate(a, c);
        }
        calls.SpellMessage(c, EffectEvent.SpellItemUncursed);
    }

    // ---- The shop (tpov_0048) ----------------------------------------------------------------------------------------

    /// <summary>
    /// The price Buy's list shows (<c>tpov_0048:004e</c>) for a value and the shop's price class: 1, 2, 4, 8 shift the
    /// value right by 4, 3, 2, 1; 32, 64, 128 shift it left by 1, 2, 3 (a word); any other class shows the value.
    /// </summary>
    public static ushort ListPrice(ushort value, int priceClass) => priceClass switch
    {
        1 => (ushort)(value >> 4),
        2 => (ushort)(value >> 3),
        4 => (ushort)(value >> 2),
        8 => (ushort)(value >> 1),
        32 => (ushort)(value << 1),
        64 => (ushort)(value << 2),
        128 => (ushort)(value << 3),
        _ => value,
    };

    /// <summary>
    /// A row of Buy's list (<c>tpov_0048:004e</c>): 30 spaces, the price's digits ending at column 30, then the item's name
    /// written over the start (a long name hides the digits), cut to 30 characters. The program writes the row into the
    /// item's name field and the naming routine <c>tpov_00ed:0466</c> builds the name again after the list.
    /// </summary>
    public static string ListRow(string name, ushort price)
    {
        var row = new char[30];
        Array.Fill(row, ' ');
        string digits = price.ToString(System.Globalization.CultureInfo.InvariantCulture);
        digits.CopyTo(0, row, 30 - digits.Length, digits.Length);
        for (int i = 0; i < Math.Min(name.Length, 30); i++)
            row[i] = name[i];
        return new string(row);
    }

    /// <summary>
    /// The price Buy charges (<c>tpov_0048:0474</c>): the same shifts as <see cref="ListPrice"/>, but for any other class
    /// (16, the scripts' plain shops, or 0) the program sets no price and charges the stack word [bp−8] as the menu call
    /// left it (<paramref name="staleWord"/>; 15 under emulation, the menu routine's colour argument). <b>Original bug,
    /// fixed:</b> the price shown is charged (<see cref="AsProgram"/> callers pass the stale word).
    /// </summary>
    public static ushort BuyPrice(ushort value, int priceClass, ushort? staleWord = null) =>
        PriceClasses.Contains(priceClass) || staleWord is not { } w ? ListPrice(value, priceClass) : w;

    /// <summary>
    /// The Buy list's set-up (<c>tpov_0048:004e</c>): every stock item whose value word is 0 gets 1 first (written into
    /// the record).
    /// </summary>
    public static void PriceStock(IEnumerable<byte[]> stock) => ShopRules.PriceStock(stock);

    public enum BuyResult { Bought, CannotCarry, NotEnoughMoney }

    /// <summary>
    /// One purchase (<c>tpov_0048:0474</c>, B or Return): the price (<see cref="BuyPrice"/>); when the member's 16-bit
    /// gold total is below it, the pool's signed total must cover it (else the not-enough-money message, row 24); then the copy
    /// step <c>:034c</c>: the carry test <c>tpov_00af:324b</c> (<paramref name="canCarry"/>, which recalculates first;
    /// refused: its row-24 message, nothing paid), a copy with <c>next</c> cleared at the end of the member's items and
    /// the stat recalculation <c>tpov_00ed:0c20</c> (<paramref name="recalculate"/>); only then the payer's coins are
    /// rewritten (<see cref="Money"/>), with no recalculation after.
    /// </summary>
    public static BuyResult Buy(EclCharacter c, uint[] pool, byte[] stockItem, ushort price,
        Func<EclCharacter, byte[], bool> canCarry, Action<EclCharacter> recalculate)
    {
        int gold = (ushort)Money.CharacterGold(c);
        bool member = gold >= price;
        int poolGold = Money.PoolGoldTotal(pool);
        if (!member && poolGold < price)
            return BuyResult.NotEnoughMoney;
        if (!canCarry(c, stockItem))
            return BuyResult.CannotCarry;
        c.Items.Add(SotsbItems.CopyFor(c, stockItem)); // next = nil (SotSB: a 0x43 record)
        recalculate(c);
        if (member)
            Money.SetCharacterGold(c, (ushort)(gold - price));
        else
            Money.SetPoolGold(pool, unchecked((ushort)(poolGold - price)));
        return BuyResult.Bought;
    }

    /// <summary>The value word of an item record (+0x3A).</summary>
    public static ushort Value(byte[] item) => (ushort)(item[ItemValue] | item[ItemValue + 1] << 8);
}

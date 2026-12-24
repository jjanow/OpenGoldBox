using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>What Dark Queen's own handlers call beyond Pools' <see cref="IPodEffectCalls"/> (DQK.EXE v1.1, file offsets).
/// The fight host answers it (EffectHandlers.DqkHost.cs); the oracle test answers it from the program's own runs.</summary>
public interface IDqkEffectCalls
{
    /// <summary>The creature has a combat record (+0x40); without one half of the handlers do nothing.</summary>
    bool HasCombat(EclCharacter c);
    /// <summary>0x30177(x, y, range, 0xFF, size) round a creature: the near list DS:C2F3, its first entry (the creature itself)
    /// first. <paramref name="size"/> 0: the creature's own size (0x2AE69).</summary>
    IReadOnlyList<EclCharacter?> Near(EclCharacter c, byte range, byte size);
    /// <summary>0x093B1(creature, hit points, text): it stands up on its square; false when that is taken.</summary>
    bool StandUp(EclCharacter c, byte hp, PodText text);
    /// <summary>0x2B075(creature): off the map.</summary>
    void LeaveMap(EclCharacter c);
    /// <summary>0x5A2EC: the waiting death blasts.</summary>
    void DeathBlasts();
    /// <summary>0x50A0E(x, y, creature): an acid pool for 1d6 rounds.</summary>
    void AcidPool(int x, int y, EclCharacter c);
    /// <summary>The square's terrain is plain floor (DS:6197 + 4·terrain = 1).</summary>
    bool PlainFloor(int x, int y);
    /// <summary>0x107DD(n): 0 to n - 1.</summary>
    byte Random(byte n);
    /// <summary>0x2AE99(creature): its number among the fighters; 0 = none.</summary>
    byte Index(EclCharacter c);
    /// <summary>DS:B2F8 + 4·number.</summary>
    EclCharacter? Combatant(byte index);
    /// <summary>0x0A63F(creature): its movement, counted anew.</summary>
    byte MovementCount(EclCharacter c);
    /// <summary>0x26636(creature, target, 1, 0, 0): the attack.</summary>
    void Attack(EclCharacter c, EclCharacter target);
    /// <summary>0x5E515(item) on the current character, then the item goes to the pool DS:B415 with its owner (given back after the
    /// fight) and leaves the list; the weapon slot is empty.</summary>
    void LoseWeapon(EclCharacter owner, byte[] weapon);
    /// <summary>The pick DS:C6ED(spell, 1): fills the targets; false when nobody is found.</summary>
    bool Pick(byte spell);
    /// <summary>0x5BCDF from the creature to the aimed square: fills the targets.</summary>
    void Cone(EclCharacter c, byte width, byte length);
    /// <summary>DS:C5DF + 4k, k = 1 to DS:C6F4.</summary>
    IReadOnlyList<EclCharacter?> Targets { get; }
    /// <summary>The creature turns to the first target and the ray flies (0x2B9FD, 0x2ACCB, 0x23CAF).</summary>
    void Fly(EclCharacter c);
    /// <summary>0x249BF(rings, set, 12) on the creature's square: the burst's sound, its random draws, its picture. <paramref name="set"/>
    /// is Pools' number, 2 below hers (0x4BE70).</summary>
    void Burst(EclCharacter c, byte rings, byte set);
    /// <summary>0x0AD48 / 0x0AC2D(creature): the bonus to hit of Strength / of Dexterity for missiles.</summary>
    sbyte StrengthToHit(EclCharacter c);
    sbyte MissileToHit(EclCharacter c);
    /// <summary>Spell table DS:27E9 + 22·spell: the class (+0), the level (+2), the save entry (+0x0A), whether it is a hostile one (+0x13, word).</summary>
    byte SpellClass(byte spell);
    byte SpellLevel(byte spell);
    byte SpellSave(byte spell);
    byte SpellOffensive(byte spell);
    /// <summary>The fighters of a side (DS:B7F2 + side).</summary>
    byte SideCount(int side);
    /// <summary>Everybody in play (list DS:C6E5).</summary>
    IReadOnlyList<EclCharacter> Everybody { get; }
    /// <summary>The player's own movement is being counted (DS:B7F5) or a rest of FIX runs (DS:B7FB).</summary>
    bool CountingPlayer { get; }
    bool Resting { get; }
    /// <summary>The phase of the moon of the creature's robe (globals + 0x1F9 + robe): 1 waxing, 2 full.</summary>
    int MoonPhase(EclCharacter c);
    /// <summary>A death blast is running (DS:B257, C6F2, C6F3).</summary>
    bool InDeathBlast { get; }
    /// <summary>The list of death blasts of an effect (154: DS:C282, 188: AD70, 189: ADC4; at most 20).</summary>
    void QueueDeathBlast(byte effect, EclCharacter c);
}

/// <summary>
/// The Dark Queen of Krynn's effect handlers that are not Pools' (docs/re/dqk-effects.md, dqk-routine-ledger.md "Effect handlers"):
/// each its routine of DQK.EXE v1.1 read whole and run against the program (tools/scripts/dqk_effects_oracle.py,
/// DqkEffectHandlerTests). They work on the cells of <see cref="PodEffects"/> (B2E7 save roll, B181 pending effect, BEBD elements,
/// B2EA spell, B7F4 dice, AE55 damage, AE66 target blocked, B184 lock, C280 several targets, BEC5 attack roll, C2DE morale, BCE3
/// the other creature, B182 the save made, C2EB the save category) and on her 414-byte record.
/// </summary>
public sealed partial class DqkEffects(PodEffects cells, IDqkEffectCalls more)
{
    private IPodEffectCalls Calls => cells.Calls;

    /// <summary>Tests: the program's slips stay in (docs/re/original-bugs.md, "The Dark Queen of Krynn").</summary>
    public bool Faithful { get; set; }

    /// <summary>DS:BCDF, the hits made with the first form in this attack; DS:B2EF, the attack phase of the many-headed (116).</summary>
    public byte HitsMade { get => cells.Cell(0xA7DF); set => cells.SetCell(0xA7DF, value); }
    public byte AttackPhase { get; set; }

    /// <summary>Every line the handlers name, by its place in the data segment (<c>.1</c>: what follows its <c>%s</c>): the texts'
    /// <c>PodFx.dqk:</c> keys.</summary>
    public static readonly IReadOnlyList<string> Lines =
    [
        "41e9", "41f6", "41ff", "4214", "4221", "422b", "5286", "52cf", "52d8", "52ec", "5306", "531d", "55f4", "6a42", "6b15", "6bac",
        "8304", "830d", "830e", "8322", "8333", "8341", "835e", "836a", "8373", "8380", "8393", "83a2", "83ad", "83bc", "83c9", "83d6", "83e9", "8401", "8412", "841c",
        "8427", "843d", "8447", "8458", "846d", "8481", "848b", "8495", "84a0", "84ad", "84b9", "84d0", "84d8", "84e7", "84f2", "84fd",
        "8507", "8519", "8519.1", "8532", "8532.1", "8548", "8551", "8575", "8590", "85aa", "85b6", "85c7", "85e2", "85f8", "8606", "860c",
        "863d", "8674", "867a", "8686", "8693", "86a7", "86b1", "86bd", "86ca", "86d5", "86df", "86f2", "8702", "871b", "872a", "8753",
        "8758", "8762", "8767", "876c", "8772", "877e",
    ];

    private const byte Hold = 0x34, Vanish = 0x1F;

    // her record
    private const int Race = 0x58, UndeadWord = 0x5C, Status = 0x64, Side = 0x66, Str = 0x79, Int = 0x7B, Wis = 0x7D, Dex = 0x7F, Cha = 0x83,
        Thac0Base = 0x87, Level = 0x91, Npc = 0x9B, TypeC7 = 0xC7, TypeC8 = 0xC8, ItemCount = 0xC9, Memorised = 0xCE, InPlay = 0x18B,
        Auto = 0x18C, Thac0 = 0x18D, Ac = 0x18E, AcRear = 0x18F, Attacks = 0x190, Dice = 0x192, Sides = 0x194, DamageBonus = 0x196;

    // the combat record in Pools' form (PodCombatRecord): her +0, +1, +2, +3 are the same, +7 and +0x11 are these
    private const int MovementLeft = 5, Fleeing = 0x0F;

    // an item in Pools' 63-byte node form (DqkRecord.TemplateOrder): her +0x28, +0x2B, +0x30, +0x32, +0x34, +0x37, +0x38
    private const int ItemType = 0x2E, ItemWord = 0x31, ItemPlus = 0x32, ItemReadied = 0x34, ItemCursed = 0x36, ItemEffect = 0x3D, ItemUse = 0x3E;

    /// <summary>Ids 1 to 127 whose routine differs from Pools' (7 and 48 are empty: <see cref="EffectHandlers.DqkEmptied"/>).</summary>
    public static readonly IReadOnlySet<byte> Changed = new HashSet<byte>
    {
        11, 15, 21, 22, 23, 25, 28, 30, 32, 35, 37, 40, 42, 43, 44, 50, 54, 57, 58, 61, 62, 63, 64, 65, 68, 70, 74, 75, 77, 79, 83, 84, 85, 86, 88, 90, 96, 100, 101, 102, 104, 105, 107, 108,
        112, 114, 116, 119, 121, 127,
    };

    /// <summary>The program's string at DS:<paramref name="at"/> (up to its <c>%s</c>), and another after it.</summary>
    private static PodText T(string at, string? then = null) => new("dqk:" + at + (then is null ? "" : "+dqk:" + then));

    /// <summary>A name inside a message: a literal piece; <paramref name="tail"/>: the string goes on after its <c>%s</c>.</summary>
    private static PodText Named(string at, EclCharacter? c, bool tail = false) =>
        new("dqk:" + at + "+=" + (c?.Name ?? "").Replace('+', ' ') + (tail ? "+dqk:" + at + ".1" : ""));

    private static bool Is(byte[] item, int type, byte word) => item[ItemType] == type && item[ItemWord] == word;

    private bool Has(EclCharacter c, byte id) => Calls.FindEffect(c, id) is not null;

    private EclCharacter? Other(EclCharacter c) => cells.Other = cells.CombatOf(c).Target;

    /// <summary>0x4DF31(id): the effect being given is stopped when it is this one (0: any), and the damage with it.</summary>
    private void Stop(byte id)
    {
        if (id != 0 && cells.PendingEffect != id)
            return;
        cells.Damage = 0;
        cells.PendingEffect = 0;
    }

    /// <summary>0x4DF4F: added again unless the lock is on.</summary>
    private bool AddAgain(EclCharacter c, byte id, byte param, ushort duration)
    {
        if (cells.Lock != 0)
            return false;
        Calls.AddEffect(c, id, duration, param, 1);
        return true;
    }

    /// <summary>0x4E664: the missile of a weapon that shoots, else the weapon.</summary>
    private byte[]? Weapon(EclCharacter? c) => c is null || cells.WeaponOf(c) is not { } w ? null : Calls.FindAmmo(c) ?? w;

    private byte TypeByte(byte[] item, int field) =>
        cells.ItemTable is { } t && 16 * item[ItemType] + field - 7 is var i && i >= 0 && i < t.Length ? t[i] : (byte)0;

    /// <summary>0x244CD: the number of the side against it.</summary>
    private static byte EnemySide(EclCharacter c) => (byte)(c.Record[Side] != 0 ? 0 : 1);

    private bool Element(int mask) => (cells.ElementMask & mask) != 0;

    /// <summary>0x4DE90(…, modifier): the other creature saves against poison or is paralysed for 10; the text depends on 88.</summary>
    private void ParalysingHit(EclCharacter c, byte modifier)
    {
        if (Other(c) is not { } o)
            return;
        byte saved = Bit(Calls.Save(o, 0, modifier));
        Calls.AddEffectText(o, Hold, 10, 12, 0, 1, saved, T(Has(c, 0x58) ? "8304" : "830e"));
    }

    /// <summary>0x53D69(…, modifier): the other creature saves against poison or is killed; its effect 0x92 helps the save, unless the
    /// poison is a strong one.</summary>
    private void PoisonHit(EclCharacter c, int modifier)
    {
        if (Other(c) is not { } o)
            return;
        if (Calls.FindEffect(o, 0x92) is { } ward)
            modifier = modifier < 0 ? 0 : modifier + ward[3];
        byte saved = Bit(Calls.Save(o, 0, (byte)modifier));
        Calls.AddEffectText(o, 0x37, 0, 0xFF, 0, 1, saved, T("8674+dqk:6bac"));
        if (Has(o, 0x37))
            Calls.CombatLine(o, 6, T("86d5"));
    }

    private static byte Bit(bool b) => b ? (byte)1 : (byte)0;

    /// <summary>The handler of <paramref name="id"/>; false when it is not here.</summary>
    public bool Run(byte id, EclCharacter c, byte[] node, bool removed) =>
        id < 128 ? RunChanged(id, c, node, removed) : id is < 149 or 155 ? RunKrynn(id, c, node, removed) : RunOwn(id, c, node, removed);

    private bool RunChanged(byte id, EclCharacter c, byte[] node, bool removed)
    {
        var r = c.Record;
        if (id is 11 or 21 or 30 or 32 or 35 or 37 or 64 or 65 or 68 or 75 or 77 or 86 or 101 or 102 or 104 or 107 or 108 or 121 && !more.HasCombat(c))
            return true;
        switch (id)
        {
            case 11: Charm(c, node, removed); return true;
            case 21: // silence: a spell being cast is lost
                if (removed)
                    return true;
                var cast = cells.CombatOf(c);
                if (cast[2] != 0)
                    Calls.Message(c, T("8674+dqk:6a42"), 10, 1);
                if (cast[0] > 0)
                    Calls.ForgetSpell(c, cast[0]);
                cast[0] = cast[2] = cast[1] = 0;
                return true;
            case 15: // 0x4E0CD: once when it is given and once when it ends (Pools: only when it is given)
                if (!AddAgain(c, 26, node[3], 10) || c.Hp <= 1)
                    return true;
                cells.ElementMask = 0;
                Calls.Damage(c, 1, 0, 0);
                if (cells.Mode != 5)
                    Calls.Status(c, Bit(ReferenceEquals(c, cells.Current)));
                return true;
            case 25: // 0x4E3DA, invisible: it can't be aimed at either
                if (removed || cells.Current is null || Has(cells.Current, 24))
                    return true;
                cells.TargetBlocked = 1;
                cells.AttackRoll -= 4;
                return true;
            case 62: // 0x4EC86: a hit point back at each end of its clock
                if (AddAgain(c, 62, node[3], 0x3C) && Calls.Heal(c, 1, 1))
                    Calls.HealedMessage(c);
                return true;
            case 22:
                if (removed)
                    return true;
                if (Has(c, 0x37))
                    Calls.CombatLine(c, 6, T("8322"));
                cells.Lock = 1;
                Calls.RemoveEffect(c, 15, null);
                cells.Lock = 0;
                return true;
            case 23: Hammer(c, removed); return true;
            case 28: Images(c, node, removed); return true;
            case 30:
                if (cells.Mode != 5)
                    return true;
                var choke = cells.CombatOf(c);
                if (choke[2] != 0)
                    Calls.Message(c, T("867a"), 10, 1);
                choke[2] = choke[1] = 0;
                Calls.Recalc(c);
                r[Ac] -= 2;
                r[AcRear] -= 2;
                if (ReferenceEquals(c, cells.Current))
                    Calls.Panel(c);
                return true;
            case 32:
                if (removed || Other(c) is not { } evil)
                    return true;
                bool resists = Calls.Save(evil, 4, 0); // rolled whoever it is (0x53AA0)
                if ((evil.Record[TypeC7] & 1) != 0 && !resists)
                {
                    Calls.CombatLine(evil, 8, T("8686"));
                    Calls.RemoveEffect(c, 4, null);
                    Calls.RemoveEffect(c, 32, null);
                }
                else
                    Calls.Message(evil, T("8693"), 10, 1);
                return true;
            case 35: Confused(c, removed); return true;
            case 37:
                if (!removed && cells.CombatOf(c)[3] == 0)
                {
                    cells.TargetBlocked = 1;
                    cells.AttackRoll = 0xFF;
                }
                return true;
            case 40:
                if (!removed && cells.Spell != 0 && more.SpellLevel(cells.Spell) < 8)
                    Stop(0);
                return true;
            case 42: // slow
                if (!removed && !Has(c, 0x96))
                {
                    cells.SetCell(0xA7D4, cells.Cell(0xA7D4) / 2);
                    cells.SetCell(0xA7D3, cells.Cell(0xA7D3) / 2);
                }
                return true;
            case 43: // the wasting: a point of Strength at each end of its clock (0x4E74A asks nothing about "removed")
                if (!AddAgain(c, 43, node[3], 0x3C))
                    return true;
                if (r[Str] > 3)
                {
                    Calls.Message(c, T("835e"), 10, 1);
                    r[Str]--;
                }
                else
                    Calls.AddEffect(c, Vanish, 0, 0xFF, 0);
                return true;
            case 44:
                if (!AddAgain(c, 44, node[3], 10))
                    return true;
                if (c.Hp <= 1)
                {
                    Calls.AddEffect(c, Vanish, 0, 0xFF, 0);
                    return true;
                }
                cells.ElementMask = 0;
                Calls.Damage(c, 1, 0, 0);
                if (cells.Mode != 5)
                    Calls.Status(c, Bit(ReferenceEquals(c, cells.Current)));
                return true;
            case 50: Shield(2, 1, removed); return true;
            case 54: Shield(1, 2, removed); return true;
            case 57 or 63: // the globes: spells up to level 4 / 3
                if (!removed && cells.Spell > 0 && more.SpellLevel(cells.Spell) <= (id == 57 ? 4 : 3) && Element(8))
                    Stop(0);
                return true;
            case 58:
                if (!removed)
                    StoneGaze(c);
                return true;
            case 61: // 2 off a die, never below 1 a die
                if (removed || !Element(1) || cells.Damage <= 0)
                    return true;
                for (int i = 1; i <= cells.Cell(0xA7D6); i++)
                    cells.Damage = (short)Math.Max(cells.Damage - 2, cells.Cell(0xA7D6));
                cells.SaveRoll += 4;
                if (!Element(8))
                    Stop(0);
                return true;
            case 64 or 86: // poison, 86 saved against at - 2
                if (!removed)
                    PoisonHit(c, id == 64 ? 0 : -2);
                return true;
            case 65:
                if (!removed && Other(c) is { } stone && !Calls.Save(stone, 1, 0))
                    Calls.CombatLine(stone, 7, T("86df"));
                return true;
            case 68: // feeblemind
                if (removed)
                    return true;
                r[Int] = r[Wis] = 3;
                Calls.Message(c, T("86f2"), 10, 1);
                if (cells.Mode == 5)
                {
                    var f = cells.CombatOf(c);
                    f[1] = 0;
                    if (f[0] > 0)
                    {
                        Calls.Message(c, T("8702"), 12, 1);
                        Calls.ForgetSpell(c, f[0]);
                        f[0] = 0;
                    }
                }
                for (int i = 0; i <= 0x88; i++)
                    if ((r[Memorised + i] & 0x80) != 0)
                        r[Memorised + i] = 0;
                return true;
            case 70:
                if (!removed)
                    BlankGaze(c);
                return true;
            case 74:
                if (!removed)
                    cells.SetCell(0xA7D4, cells.Cell(0xA7D4) << 1);
                return true;
            case 75: // against flag 1: 6d6 and Strength
                if (!removed && Other(c) is { } giant && (giant.Record[TypeC8] & 1) != 0)
                {
                    byte dice = Calls.Dice2(6, 6);
                    cells.Damage = (short)(dice + (sbyte)Calls.StrengthBonus(c));
                    cells.AttackRoll++;
                }
                return true;
            case 77 or 107: Berserk(id, c, node, removed); return true;
            case 79: // iron golem
                if (Element(1) && Element(8))
                {
                    Calls.Message(c, T("83a2"), 10, 1);
                    c.Hp = Math.Min(c.HpMax, c.Hp + cells.Damage);
                }
                else if (Element(4))
                {
                    Calls.AddEffect(c, 0x2A, 3, 0xFF, 0);
                    Calls.Message(c, T("83ad+dqk:6b15"), 10, 1);
                }
                Stop(0);
                return true;
            case 83 or 84 or 85 or 96: ConeBreath(id, c, node); return true;
            case 88: // 0x4F145: as 132, with a line of its own
                if (!removed && cells.CombatOf(c).Target is { } near88 && Calls.Distance(c, near88) < 2)
                    ParalysingHit(c, 0);
                return true;
            case 90: CloudBreath(id, c, node); return true;
            case 100: // terror: who is below level 7
                cells.MultiTarget = 1;
                foreach (var e in more.Everybody)
                    if (e.Record[Side] != r[Side] && e.Record[Status] == 0 && e.Record[Level] < 7 && !Has(e, 0x78) && !Has(e, 0x5C))
                        Calls.AddEffectText(e, 0x78, 0, 0, 1, 1, 0, T("83bc"));
                cells.MultiTarget = 0;
                return true;
            case 101 or 102:
                if (cells.Mode == 5)
                    Drain(cells.CombatOf(c).Target, (byte)(id - 100));
                return true;
            case 104 or 108 or 121: // fire at each hit, half on a save
                if (cells.Mode != 5 || cells.CombatOf(c).Target is not { } burnt)
                    return true;
                cells.ElementMask = 9;
                byte safe = Bit(Calls.Save(burnt, 4, 0));
                Calls.Damage(burnt, Calls.Dice2((byte)(id == 104 ? 4 : 2), 6), 2, safe);
                return true;
            case 105: // a ranger's blow at a giant: from beside it only
                if (!removed && Other(c) is { } big && Calls.Distance(c, big) <= 1 && (big.Record[TypeC7] & 8) != 0)
                    cells.Damage += Calls.Roll1276(c, 4);
                return true;
            case 112: FireShield(c, removed); return true;
            case 114:
                if (!removed)
                    HoldGaze(c);
                return true;
            case 116: Heads(c); return true;
            case 119: Ward(c, node); return true;
            case 127: // an item's power
                if (removed)
                    Calls.RemoveEffect(c, node[ItemEffect], null);
                else
                    Calls.AddEffect(c, node[ItemEffect], 0, 0xFF, (byte)(node[ItemEffect] == 0x96 ? 0 : 1));
                return true;
        }
        return false;
    }

    /// <summary>50 and 54: the element it guards against (nothing on a save made, else half) and the opposite one (twice).</summary>
    private void Shield(int guarded, int opposite, bool removed)
    {
        if (removed)
            return;
        bool saved = cells.Cell(0xA7E7) != 0;
        if (Element(guarded))
        {
            cells.SaveRoll += 2;
            cells.Damage = (short)(saved ? 0 : cells.Damage / 2);
        }
        else if (Element(opposite) && !saved)
            cells.Damage = (short)(cells.Damage << 1);
    }

    /// <summary>0x5382A.</summary>
    private void Charm(EclCharacter c, byte[] node, bool removed)
    {
        var r = c.Record;
        if (removed)
        {
            r[Side] = (byte)(node[3] >> 6 & 1);
            r[Side + 1] = 0;
            if (r[Npc] == 0xB3)
                r[Npc] = r[Auto] = 0;
            return;
        }
        if ((node[3] & 0x20) == 0)
        {
            node[3] = (byte)(node[3] + (r[Side] << 6) + 0x20);
            r[Side] = (byte)(node[3] >> 7);
            r[Side + 1] = 0;
            r[Auto] = 1;
            if ((r[Npc] & 0x80) == 0)
                r[Npc] = 0xB3;
            cells.CombatOf(c).Target = null;
            Calls.CountTeams();
        }
        cells.Morale = 100;
    }

    /// <summary>0x4E227, the Spiritual Hammer: type 6, name word 0x79.</summary>
    private void Hammer(EclCharacter c, bool removed)
    {
        var mine = c.Items.FirstOrDefault(i => Is(i, 6, 0x79));
        if (removed)
        {
            if (mine is not null)
                Calls.RemoveItem(c, mine);
        }
        else if (mine is null && c.Record[ItemCount] < 16)
        {
            var item = new byte[0x3F];
            item[ItemType] = 6;
            item[0x30] = 6; // her +0x2A, the second name word
            item[ItemWord] = 0x79;
            item[ItemPlus] = 1;
            item[ItemEffect] = 0x17;
            item[ItemUse] = 0x80;
            Calls.AddItem(c, item);
            if (c.Items.FirstOrDefault(i => Is(i, 6, 0x79)) is { } got && cells.WeaponOf(c) is null)
            {
                var acting = cells.Current;
                cells.Current = c;
                Calls.ReadyItem(got);
                got[ItemReadied] = 1;
                cells.Current = acting;
            }
            Calls.Message(c, T("8333"), 10, 1);
        }
        Calls.Recalc(c);
    }

    /// <summary>0x4E410, Mirror Image: for a single target, or a spell that is no attack.</summary>
    private void Images(EclCharacter c, byte[] node, bool removed)
    {
        if (removed || cells.Mode != 5 || Calls.Dice(1, (byte)(node[3] / 32 + 1)) <= 1)
            return;
        if (cells.MultiTarget != 0 && (cells.Spell == 0 || more.SpellOffensive(cells.Spell) != 0))
            return;
        Stop(0);
        Calls.Message(c, T("8341"), 10, 1);
        int left = (node[3] >> 5) - 1;
        if ((byte)left == 0)
            Calls.RemoveEffect(c, 28, null);
        else
            node[3] = (byte)(node[3] & 0x1F | left << 5);
    }

    /// <summary>0x53AEF, Confusion.</summary>
    private void Confused(EclCharacter c, bool removed)
    {
        if (removed)
            return;
        var r = c.Record;
        switch (Calls.Dice(1, 100))
        {
            case >= 1 and <= 10:
                Calls.RemoveEffect(c, 35, null);
                var fight = cells.CombatOf(c);
                fight[Fleeing] = 1;
                r[Auto] = 1;
                if ((r[Npc] & 0x80) == 0)
                    r[Npc] = 0xB3;
                fight.Target = null;
                Calls.AddEffectText(c, 0x6F, 10, 0, 1, 1, 0, T("86a7"));
                break;
            case <= 60:
                Calls.EffectMessage(c, 1, T("86b1"));
                Calls.EndActions(c);
                break;
            case <= 80:
                Calls.AddEffectText(c, 0x4D, 1, r[Side], 1, 1, 0, T("86bd"));
                Calls.CallHandler(0x4D, c, null, 0);
                break;
            case <= 100:
                Calls.EffectMessage(c, 1, T("86ca"));
                break;
        }
        if (Calls.Save(c, 4, 0xFE))
            Calls.RemoveEffect(c, 35, null);
    }

    /// <summary>0x53FCF (77), 0x54198 (107): against the nearest creature, whoever it is. The end gives the side back.</summary>
    private void Berserk(byte id, EclCharacter c, byte[] node, bool removed)
    {
        var r = c.Record;
        if (removed)
        {
            if (r[Npc] == 0xB3)
            {
                r[Npc] = 0;
                if (id == 77)
                    r[Auto] = 0;
            }
            r[Side] = id == 77 ? (byte)0 : node[3];
            r[Side + 1] = 0;
            return;
        }
        r[Auto] = 1;
        r[Npc] = (r[Npc] & 0x80) == 0 || r[Npc] == 0xB3 ? (byte)0xB3 : (byte)0xB2;
        if (id == 77 && cells.Mode != 5)
            return;
        TurnOnNearest(c, id == 77);
        if (id == 77)
            Calls.Message(c, T("86bd"), 10, 1);
    }

    private void TurnOnNearest(EclCharacter c, bool loseSpell)
    {
        var fight = cells.CombatOf(c);
        fight.Target = null;
        var near = more.Near(c, 0xFF, 0);
        fight.Target = near.Count > 1 ? near[1] : null; // entry 2: the nearest other creature
        if (loseSpell)
            fight[1] = 0;
        if (fight.Target is { } t)
        {
            c.Record[Side] = (byte)(t.Record[Side] ^ 1);
            c.Record[Side + 1] = t.Record[Side + 1];
        }
    }

    /// <summary>The pick of a gaze: somebody of the other side (<paramref name="ownSide"/>: anybody).</summary>
    private EclCharacter? GazeTarget(EclCharacter c, byte spell, bool ownSide = false)
    {
        bool found = more.Pick(spell);
        var t = more.Targets.Count > 0 ? more.Targets[0] : null;
        return found && t is not null && (ownSide || t.Record[Side] == EnemySide(c)) ? t : null;
    }

    /// <summary>The gazes' reflection: the gazer's own 59 lets a mirror (72) send it back.</summary>
    private EclCharacter Reflected(EclCharacter c, EclCharacter t)
    {
        if (!Has(c, 0x3B) || !Has(t, 0x48))
            return t;
        Calls.Message(t, T("8373"), 12, 0);
        more.Fly(t);
        return cells.Other = c;
    }

    private void Gaze(EclCharacter c, EclCharacter t)
    {
        cells.Other = t;
        Calls.Message(c, T("836a"), 10, 0);
        more.Fly(c);
    }

    /// <summary>0x4E9E0 (58): stone; 79 keeps from it, as 126.</summary>
    private void StoneGaze(EclCharacter c)
    {
        if (GazeTarget(c, 0x82) is not { } t)
            return;
        Gaze(c, t);
        t = Reflected(c, t);
        if (!Calls.Save(t, 1, 0) && !Has(t, 0x7E) && !Has(t, 0x4F))
            Calls.CombatLine(t, 7, T("8380"));
    }

    /// <summary>0x4EDFB (70).</summary>
    private void BlankGaze(EclCharacter c)
    {
        var t = GazeTarget(c, 0x44, true);
        cells.Other = more.Targets.Count > 0 ? more.Targets[0] : null; // found or not
        if (t is null || Calls.Distance(c, t) >= 2)
            return;
        cells.ElementMask = 0x10;
        Gaze(c, t);
        if (!Calls.Save(t, 4, 0) && !Has(t, 0x7E))
            Calls.AddEffectText(t, 35, (ushort)(Calls.Dice(1, 10) + 2), c.Record[Side], 1, 1, 0, T("8393"));
    }

    /// <summary>0x4FAA2 (114): the program gives the hold with "saved" when the save was made or 126 is on.</summary>
    private void HoldGaze(EclCharacter c)
    {
        if (GazeTarget(c, 10) is not { } t)
            return;
        cells.ElementMask = 0x10;
        Gaze(c, t);
        t = Reflected(c, t);
        byte safe = Bit(Calls.Save(t, 1, 3) || Has(t, 0x7E));
        Calls.AddEffectText(t, Hold, 10, 12, 0, 1, safe, T("8304"));
    }

    /// <summary>0x4F9C9 (112): twice the damage back at an attacker beside it.</summary>
    private void FireShield(EclCharacter c, bool removed)
    {
        if (removed || cells.Current is not { } a || Calls.Distance(a, c) >= 2)
            return;
        short damage = cells.Damage;
        cells.Damage = (short)(damage << 1);
        if (cells.Damage <= 0)
            return;
        byte element = cells.ElementMask, spell = cells.Spell;
        cells.ElementMask = 8;
        cells.Spell = 0x55;
        Calls.Message(a, T("8401"), 10, 1);
        Calls.Damage(a, (ushort)cells.Damage, 0, 0);
        cells.Damage = damage;
        cells.ElementMask = element;
        cells.Spell = spell;
    }

    /// <summary>0x4FC86 (116): six kinds of blow, one a phase.</summary>
    private void Heads(EclCharacter c)
    {
        int bonus = (sbyte)Calls.StrengthBonus(c);
        (int count, int sides, string weapon) = AttackPhase switch
        {
            1 => (1, 10, "531d"), 2 => (2, 4, "52ec"), 3 => (1, 8, "5306"), 4 => (1, 8, "52cf"), 5 => (1, 4, "5286"), 6 => (1, 6, "52d8"), _ => (0, 0, ""),
        };
        if (count > 0)
            cells.Damage = (short)(Calls.Dice((byte)count, (byte)sides) + bonus + 4);
        Calls.WindowText(0x17, 7, 0x26, 9, 7, 0, 1, count > 0 ? T(weapon, "55f4") : new PodText("=")); // the weapon in the hand, "+4"
    }

    /// <summary>0x4FEC9 (119): a ward against fire of 12 points a param.</summary>
    private void Ward(EclCharacter c, byte[] node)
    {
        if (!Element(1))
            return;
        int points = node[3] * 12;
        if (points > cells.Damage)
        {
            points -= cells.Damage;
            cells.Damage = 0;
            node[3] = (byte)(points / 12);
            if (node[3] != 0)
                return;
        }
        else
            cells.Damage -= (short)points;
        Calls.RemoveEffect(c, 0x77, null);
    }
}

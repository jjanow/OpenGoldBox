using GoldBox.Core.Game;

namespace GoldBox.Core.Ecl;

/// <summary>
/// Death Knights' party opcodes on the joined 436-byte record (docs/re/dkk-ecl.md section 4; unit <c>tpov_002f</c>):
/// CHKPARTY, SPELL, ROB, DAMAGE and ADDEP. Champions' shapes on Pools of Darkness' storage (three money words, a caster part
/// apart), so neither class fits as it is. DESTROY ITEMS is Champions' own (<see cref="CokEclRules.DestroyItems"/>).
/// </summary>
public sealed class DkkEclRules(EclPartyRules rules)
{
    /// <summary>The money words: steel, gems, jewelry.</summary>
    public const int Money = 0x3F, MoneyWords = 3;

    /// <summary>The mage's robe byte (0 none, 1-3 the moon it follows).</summary>
    public const int Robe = 0x24;

    /// <summary>The five saving throws; a script's types 5-7 read the three bytes after them, as the program does.</summary>
    public const int SavesAt = 0x2A;

    /// <summary>The mage level byte.</summary>
    public const int MageLevel = 0x4A;

    /// <summary>The can-train byte, set again after each award (<c>tpov_00cf:38c7</c>).</summary>
    public const int CanTrain = 0xC6;

    /// <summary>The first moon-phase cell less one: phase of robe r at $4CF8 + r (0 low, 1 average, 2 high).</summary>
    public const ushort MoonPhaseBase = 0x4CF8;

    /// <summary>The effect that fails every saving throw (<c>tpov_00c5:10f8</c>).</summary>
    public const byte SaveFailsEffect = 0x39;

    public EclPartyRules Rules { get; } = rules;

    /// <summary>The effect dispatcher <c>tpov_00c5:055b</c> on a roll (member, trigger class, roll).</summary>
    public Func<EclCharacter, int, int, int>? Trigger { get; set; }

    /// <summary>The unready routine <c>tpov_0092:1717</c> for a readied item that is taken.</summary>
    public Action<EclCharacter, byte[]>? Unready { get; set; }

    public event Action<string>? Diagnostic;

    private EclMemory Memory => Rules.Memory;
    private EclParty Party => Memory.Party ?? throw new InvalidOperationException("no party attached");

    /// <summary>
    /// CHKPARTY <c>tpov_002f:1452</c>: minimum, maximum and average of a record byte over the list, or whether any member
    /// has an effect. The effect test runs for the selector value 0, not $7C00 (as Champions'). Null: nothing is written.
    /// </summary>
    public EclPartyCheck? CheckParty(ushort selector, byte effect)
    {
        var members = Party.Members;
        if (selector == 0)
            return new EclPartyCheck(0, 0, 0, (ushort)(members.Any(m => m.HasEffect(effect)) ? 1 : 0));
        int k = (ushort)(selector - 0x7C00);
        int offset = k switch
        {
            0x19 => 0x1B,                             // charisma, the current value
            0x9F => 0xD7,                             // movement
            >= 0xA5 and <= 0xAC => 0x32 + (k - 0xA5), // thief skills
            _ => -1,
        };
        if (offset < 0)
            return null;
        if (members.Count == 0)
            throw new EclVmFault("CHKPARTY over an empty party list: division by zero in the program");
        return new EclPartyCheck(members.Min(m => m[offset]), members.Max(m => m[offset]),
            (byte)(members.Sum(m => m[offset]) / members.Count), 0);
    }

    /// <summary>
    /// SPELL <c>tpov_002f:2177</c>: the first member in play with a caster part who has the spell memorised: its slot
    /// (0-73) and the member's place in the list; slot 0xFF and the last place when nobody has.
    /// </summary>
    public (byte Index, byte Member) Spell(byte spell)
    {
        var members = Party.Members;
        for (int k = 0; k < members.Count; k++)
        {
            var m = members[k];
            if (m[CreatureField.InPlay] == 0 || !EclMemory.DkkHasCasterPart(m))
                continue;
            int i = m.Record.AsSpan(CreatureLayout.DkkCasterPart, 74).IndexOf(spell);
            if (i >= 0)
                return ((byte)i, (byte)k);
        }
        return (0xFF, (byte)Math.Max(0, members.Count - 1));
    }

    /// <summary>ROB <c>tpov_002f:1a76</c>: who (0 the current member), the percentage of each money word, the item chance.</summary>
    public void Rob(byte who, byte percent, byte chance)
    {
        var party = Party;
        if (who == 0 && party.Current is null)
            Diagnostic?.Invoke("ROB of the current character with none current: the program writes through a nil pointer; nothing robbed");
        List<EclCharacter> targets = who != 0 ? [.. party.Members] : party.Current is { } c ? [c] : [];
        foreach (var m in targets)
        {
            for (int k = 0; k < MoneyWords; k++)
                m.SetWord(Money + 2 * k, EclPartyRules.RobMoney(m.Word(Money + 2 * k), percent));
            PodRob.Items(m, chance, () => Rules.Dice(1, 100), Drop); // the weight rule of tpov_0041:1a7f
        }
    }

    private void Drop(EclCharacter m, byte[] item)
    {
        if (Unready is { } unready)
            unready(m, item);
        else
            Diagnostic?.Invoke($"{m.Name}'s readied item removed without the unready routine tpov_0092:1717 (not wired)");
    }

    /// <summary>
    /// DAMAGE <c>tpov_002f:1ca2</c> (flags f, dice n x s + add, target t). f and 0x80: one roll with a saving throw of type
    /// t and 7, bonus f and 15, half on a save with f and 0x10: the whole list (f and 0x40; f and 0x20 without a save),
    /// the current member (t and 0x80; type 0 without a save, else type - 1) or a random member. Else f attacks at
    /// to-hit t, each on a random member with its own dice. Returns whether nobody is left in play.
    /// </summary>
    public bool Damage(byte f, byte n, byte s, int add, byte t)
    {
        Rules.WholeDamage = add > 0xFF;
        var party = Party;
        var members = party.Members;
        var saved = party.Current;
        int Roll() => add + (byte)Rules.Dice(n, s);
        EclCharacter? Someone()
        {
            int r = Rules.Dice(1, Memory.ReadByteAt(Memory.Profile.Cells.PartySize));
            return members.ElementAtOrDefault(Math.Max(r, 1) - 1);
        }
        int damage = Roll();
        void Saved(EclCharacter m, int type)
        {
            if (!SavingThrow(m, type, f & 0x0F))
                Rules.Apply(m, damage);
            else if ((f & 0x10) != 0)
                Rules.Apply(m, damage >> 1);
        }
        var one = (f & 0x40) == 0 ? Someone() : null; // rolled in every case but the whole list's
        if ((f & 0x80) == 0)
        {
            for (int k = 0; k < f; k++)
            {
                if (Someone() is { } m && Hits(m, t))
                    Rules.Apply(m, damage);
                damage = Roll();
            }
        }
        else if ((f & 0x40) != 0)
        {
            foreach (var m in members.ToList())
            {
                if ((f & 0x20) != 0)
                    Rules.Apply(m, damage);
                else
                    Saved(m, t & 7);
            }
        }
        else if ((t & 0x80) != 0)
        {
            if (party.Current is not { } c)
                Diagnostic?.Invoke("DAMAGE to the current character with none current: nothing hurt");
            else if ((t & 7) == 0)
                Rules.Apply(c, damage);
            else
                Saved(c, (t & 7) - 1);
        }
        else if (one is not null)
            Saved(one, t & 7);
        party.SetCurrent(saved);
        return !members.Any(m => m[CreatureField.InPlay] != 0);
    }

    /// <summary>The to-hit roll <c>tpov_00c5:0fa9</c> (Champions' <c>tpov_00db:0ffb</c>): 1 misses, 20 counts as 100.</summary>
    public bool Hits(EclCharacter m, byte bonus)
    {
        int roll = Rules.Dice(1, 20);
        if (roll <= 1)
            return false;
        roll = (sbyte)(byte)Effect(m, 16, roll == 20 ? 100 : roll);
        return roll >= 0 && m[CreatureField.Ac] < roll + bonus;
    }

    /// <summary>
    /// The saving throw <c>tpov_00c5:10f8</c>: Champions', but a member with effect 0x39 always rolls 1, and the moon phase is
    /// a byte cell. Robes: a mage's save is 1 worse under a low moon, 1 better under a high one.
    /// </summary>
    public bool SavingThrow(EclCharacter m, int type, int bonus)
    {
        int roll = Rules.Dice(1, 20);
        if (roll == 1 || m.HasEffect(SaveFailsEffect))
            return false;
        if (roll == 20)
            return true;
        if ((sbyte)m[MageLevel] > 0 && m[Robe] != 0)
            bonus += Memory.ReadByteAt((ushort)(MoonPhaseBase + m[Robe])) switch { 0 => -1, 2 => 1, _ => 0 };
        roll = (byte)(roll + (sbyte)m[CreatureField.SaveBonus] + bonus);
        Rules.LastSaveType = type;
        return (byte)Effect(m, 12, roll) >= m.Record[SavesAt + type];
    }

    private int Effect(EclCharacter m, int cls, int roll)
    {
        if (Trigger is { } trigger)
            return trigger(m, cls, roll);
        if (m.Effects.Count > 0)
            Diagnostic?.Invoke($"{m.Name}: no effect engine attached (class {cls}); roll unchanged");
        return roll;
    }

    /// <summary>
    /// ADDEP's award to one member <c>tpov_002f:25f1</c>: the amount divided by the number of classes with a level, for a
    /// member in play. Null when nothing is added. The program divides by zero for a member without a class (fixed).
    /// </summary>
    public (int Share, uint Total)? AddEp(EclCharacter m, ushort amount)
    {
        if (m[CreatureField.InPlay] == 0)
            return null;
        int classes = Enumerable.Range(0, 8).Count(i => (sbyte)m[CreatureField.Levels + i] > 0);
        if (classes == 0)
        {
            Diagnostic?.Invoke($"ADDEP: {m.Name} has no class level: the original divides by zero; fixed, nothing added");
            return null;
        }
        int share = amount / classes;
        uint total = m.DWord(CreatureField.Experience) + (uint)share;
        m.SetDWord(CreatureField.Experience, total);
        return (share, total);
    }
}

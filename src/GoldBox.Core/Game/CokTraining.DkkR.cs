using GoldBox.Core.Ecl;
using F = GoldBox.Core.Ecl.CreatureField;

namespace GoldBox.Core.Game;

/// <summary>
/// Death Knights v1.10's side of Train (<c>tpov_0061:43b6</c>), the order change (<c>:4da1</c>) and the hit point routines
/// (<c>tpov_0092:3193</c>, <c>:3454</c>), docs/re/dkk-party.md section 2. Everything not here is Champions' code on DKoK's
/// tables. Oracle: <c>tools/scripts/dkk_party_oracle.py</c> (train.json), DkkPartyProgramTests.
/// </summary>
public sealed partial class CokTraining
{
    /// <summary>The record byte 0xC6, "able to train": the names are shown in another colour (<c>tpov_00cf:1b3b</c>).</summary>
    public const int DkkAbleByte = 0xC6;

    private bool IsDkk => Tables.Layout == CreatureLayout.Dkk;

    /// <summary>
    /// <c>tpov_00cf:38c7</c>: some class below level 18 and below its race's limit has the experience for its next level.
    /// Every class is asked until one answers yes.
    /// </summary>
    public bool AbleToTrain(KrynnRecord r)
    {
        for (int k = 0; k < 8; k++)
        {
            sbyte level = S(r[F.Levels + k]);
            if (level is <= 0 or >= 18 || ExperienceRow(r, k) is not { } row)
                continue;
            int need = Need(row, level + 1);
            if (need > 0 && r.Xp >= need && !AtLimit(r, k, level))
                return true;
        }
        return false;
    }

    /// <summary>Writes <see cref="AbleToTrain"/> into record byte 0xC6, as the program does after Create, Train, an order change
    /// and a gain of experience. Nothing on another game's record.</summary>
    public void MarkAble(EclCharacter c)
    {
        if (c.Layout == CreatureLayout.Dkk)
            c.Record[DkkAbleByte] = AbleToTrain(c.Record) ? (byte)1 : (byte)0;
    }

    /// <summary>The mage's spells a new character gets at levels 3, 5 and 7 (<c>:43b6</c>), by White Robe or not.</summary>
    private static ReadOnlySpan<byte> DkkCreationSpells(bool white, int mageLevel) => (white, mageLevel) switch
    {
        (true, 3) => [0x1D, 0x21, 0x22],
        (true, 5) => [0x2E, 0x2F, 0x33],
        (true, 7) => [0x51, 0x52, 0x55, 0x57],
        (false, 3) => [0x1E, 0x1F, 0x20, 0x22],
        (false, 5) => [0x2D, 0x2F, 0x30, 0x32],
        (false, 7) => [0x53, 0x55, 0x54, 0x57],
        _ => [],
    };

    /// <summary><c>:43b6</c> after the yes. A spell is offered when the mage's level rose, or the ranger's did and is above 8.</summary>
    private bool DkkLevelUp(EclCharacter c, byte trained, bool creating, Func<int, int, int> roll)
    {
        KrynnRecord r = c.Record;
        int classes = 0;
        sbyte mage = S(r[F.Levels + 5]), ranger = S(r[F.Levels + 4]);
        for (int i = 0; i < 8; i++)
        {
            if (S(r[F.Levels + i]) <= 0)
                continue;
            classes++;
            if ((Bit(i) & trained) != 0)
                r[F.Levels + i]++;
        }
        _recalc.Class(c);
        sbyte now = S(r[F.Levels + 4]);
        bool learns = !creating && (mage < S(r[F.Levels + 5]) || (now > 8 && ranger < now));
        if (creating && DkkRecord.HasCaster(r.Bytes))
            foreach (byte id in DkkCreationSpells(r[F.Robe] == 1, r[F.Levels + 5]))
                r[F.SpellsKnown + id] = 1;
        Hp(c, classes, trained, roll);
        MarkAble(c);
        return learns;
    }

    /// <summary>
    /// <c>:4da1</c>: as Champions', but a knight below level 10 loses the share of the rolled hit points and the Constitution
    /// adjustment, one of level 10 or more just 2.
    /// </summary>
    private void DkkAdvance(EclCharacter c)
    {
        KrynnRecord r = c.Record;
        sbyte level = S(r[F.Levels + 7]);
        if (r.Xp < Need(r[F.KnightOrder] == 1 ? 4 : 5, level))
        {
            r[F.Levels + 7]--;
            int adj = level < 10 ? CokModify.ConAdjust(r, 7) : 0;
            if (Faithful)
            {
                byte q = level < 10 ? (byte)(r[F.HpRolled] / (level + 1)) : (byte)2;
                r[F.HpRolled] -= q;
                r[F.HpMax] = (byte)(r[F.HpMax] - (q + adj));
                r[F.Hp] = Math.Min(r[F.Hp], r[F.HpMax]);
            }
            else
            {
                int q = level < 10 ? c.HpRolled / (level + 1) : 2;
                c.HpRolled = Math.Max(0, c.HpRolled - q);
                c.HpMax = Math.Max(0, c.HpMax - q - adj);
                c.Hp = Math.Min(c.Hp, c.HpMax);
            }
        }
        r[F.KnightOrder]++;
        _recalc.Class(c);
        MarkAble(c);
    }

    /// <summary><c>tpov_0092:3193</c> with gain 1: a level's hit points for the classes of <paramref name="mask"/> (Train, and
    /// a level given back).</summary>
    public void GainHp(EclCharacter c, int classes, byte mask, Func<int, int, int> roll) => Hp(c, classes, mask, roll);

    /// <summary>
    /// <c>tpov_0092:3193</c> with gain 0: a level lost in the classes of <paramref name="mask"/>. The roll and the Constitution
    /// bonus come off the maximum, more when it would stay above what the levels allow (<see cref="DkkMostHp"/>); the damage taken
    /// stays. No class at all (<paramref name="classes"/> 0) leaves 0 hit points.
    /// </summary>
    public void LoseHp(EclCharacter c, int classes, byte mask, Func<int, int, int> roll)
    {
        if (classes == 0)
        {
            (c.Hp, c.HpRolled, c.HpMax) = (0, 0, 0);
            return;
        }
        var (sum, con) = HpDice(c.Record, mask, roll);
        int taken = c.HpMax - c.Hp;
        int g = Faithful ? Math.Max(1, (byte)sum / classes) : Math.Max(1, sum / classes);
        c.HpRolled = Math.Max(0, c.HpRolled - g);
        int loss = Faithful ? (byte)(g + (byte)con / classes) : Math.Max(0, g + con / classes); // a bad Constitution never gives hit points back here
        int most = DkkMostHp(c.Record);
        if (c.HpMax - loss > most)
            loss = c.HpMax - most;
        c.HpMax = Math.Max(0, c.HpMax - loss);
        c.Hp = Math.Max(0, c.HpMax - taken);
    }

    /// <summary><c>tpov_0092:3454</c>: the most hit points the levels allow, the mean over the classes held.</summary>
    public int DkkMostHp(KrynnRecord r)
    {
        int sum = 0, n = 0;
        for (int k = 0; k < 8; k++)
        {
            int level = S(r[F.Levels + k]);
            if (level <= 0)
                continue;
            n++;
            int con = CokModify.ConAdjust(r, k), cap = D(Tables.DiceCap + k), over = level - cap + 1;
            if (level < cap)
                sum += k switch
                {
                    0 => (con + 8) * (S(r[F.Deity]) < 5 ? level + 1 : level),
                    1 => (con + 8) * level,
                    2 or 3 => (con + 10) * level,
                    7 => (con + 10) * (level + 1),
                    4 => (con + 8) * (level + 1),
                    5 => (con + 4) * level,
                    _ => (con + 6) * level,
                };
            else
                sum += k switch
                {
                    0 => con * 9 + 72 + over * 2,
                    1 => 112,
                    2 or 3 or 7 => con * 9 + 90 + over * 3,
                    4 => con * 11 + 88 + over * 2,
                    5 => con * 11 + 44 + over,
                    _ => con * 10 + 60 + over * 2,
                };
        }
        return n == 0 ? 0 : sum / n;
    }
}

using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Gateway to the Savage Frontier's FIX (<c>tpov_00ac:28fd</c>, docs/re/gtsf-town.md section 1): Curse's rule
/// (<see cref="CampFix"/>) in up to four rounds, which also cures diseases and finishes the pending spells. Each round:
/// the memorised cures into the pool (what is left stays in it), one quiet rest without finishing spells, the diseases, the
/// cleric slots' cures, the healing in party order, then every pending spell at once. The stale values of Curse's rest time
/// are fixed here as there (docs/re/original-bugs.md).
/// </summary>
public sealed class GtsfCampFix(CampFix fix, EffectHandlers effects, Action<EclCharacter> cureDisease)
{
    public const int Rounds = 4;

    /// <summary>Cure Disease, the spell whose book byte (+0x9F) makes a healthy member a disease curer.</summary>
    public const int CureDiseaseSpell = 0x27;

    /// <summary><c>:231c</c>: the diseases FIX looks for.</summary>
    public static readonly byte[] Diseases = [0x22, 0x2B, 0x32];

    private CampRest Rest => fix.Rest;
    private CampSpells Spells => fix.Rest.Spells;
    private IReadOnlyList<EclCharacter> Party => Rest.Memory.Party?.Members ?? [];

    /// <summary><c>:246d</c>: the hit points missing, without the dead and without who is above the most.</summary>
    public int Missing() => Party.Where(c => c[EffectHandlers.Status] != 6 && c.Hp < c.HpMax).Sum(c => c.HpMax - c.Hp);

    /// <summary><c>:250f</c>: 15 minutes per level of every spell being memorised or scribed (status 0, 1, 4 or 5).</summary>
    public int PendingMinutes()
    {
        int minutes = 0;
        foreach (var c in Party.Where(c => c[EffectHandlers.Status] is 0 or 1 or 4 or 5))
        {
            for (int i = 0; i < CampSpells.SlotCount(c); i++)
                if (c[CampSpells.Memorised + i] is > 0x7F and var s)
                    minutes += 15 * Spells.Level(s);
            foreach (var it in c.Items.Where(it => Spells.Readable(it)))
                for (int k = 0; k < 3; k++)
                    if (it[CampSpells.ScrollBytes + k] is > 0x80 and var b)
                        minutes += 15 * Spells.Level(b);
        }
        return minutes;
    }

    private int Curers() => Party.Count(c => CampFix.CanCast(c) && c[CampSpells.Known + CureDiseaseSpell] != 0);

    /// <summary><c>:2388</c>: 45 minutes for each time the curers must cast to reach all the sick; 0 without either.</summary>
    public int DiseaseMinutes()
    {
        int curers = Curers(), sick = Party.Count(c => Diseases.Any(c.HasEffect));
        return curers == 0 || sick == 0 ? 0 : ((sick - 1) / curers + 1) * 45;
    }

    /// <summary>Whether FIX has anything to do.</summary>
    public bool Needed() => Missing() != 0 || PendingMinutes() != 0 || DiseaseMinutes() != 0;

    /// <summary><c>:264e</c>: Curse's longest member time, scaled down when the slots can heal more than is missing, and the
    /// two times above; null: a day (no cleric slots and nothing pending).</summary>
    public int? RestMinutes()
    {
        int longest = 0, capacity = 0;
        foreach (var c in Party.Where(CampFix.CanCast))
        {
            var (l1, l4, l5) = CampFix.CureSlots(c);
            int member = l1 * 15 + l4 * 60 + l5 * 75;
            if (l1 != 0)
            {
                member += 240;
                capacity += 27;
            }
            if (l4 + l5 != 0)
            {
                member += l1 != 0 ? 120 : 360; // the base becomes 360
                capacity += l5 == 0 ? 34 : 78;
            }
            longest = Math.Max(longest, member);
        }
        int pending = PendingMinutes(), missing = Missing();
        if (longest == 0 && pending == 0)
            return null;
        if (missing < capacity)
            longest = longest * missing / capacity;
        return longest + pending + DiseaseMinutes();
    }

    private void SetRestTime()
    {
        var t = Rest.State.RestTime;
        if (RestMinutes() is not { } m)
        {
            t[CampTime.Days] = 1;
            return;
        }
        t[CampTime.Hours] = (ushort)(m / 60);
        t[CampTime.TenMinutes] = (ushort)(m % 60 / 10);
        t[CampTime.Minutes] = (ushort)(m % 10);
    }

    /// <summary>FIX: true when a rest was interrupted (nothing of that round is healed).</summary>
    public bool Run(ICampRestUi ui, Action? healed = null)
    {
        int pool = 0;
        for (int round = 0; round < Rounds && (round == 0 ? Needed() : Missing() != 0 || PendingMinutes() != 0); round++)
        {
            fix.RollMemorised(ref pool);
            var kept = (ushort[])Rest.State.RestTime.Clone();
            SetRestTime();
            effects.DiseaseHeld = true; // DS:540B
            try
            {
                if (Rest.Run(ui, quiet: true, prepare: false)) // DS:1048 = 0
                    return true;
            }
            finally
            {
                effects.DiseaseHeld = false;
            }
            if (Curers() > 0)
                foreach (var c in Party)
                    cureDisease(c);
            fix.RollSlots(ref pool);
            fix.HandOut(ref pool);
            healed?.Invoke();
            FinishSpells();
            kept.CopyTo(Rest.State.RestTime, 0);
        }
        return false;
    }

    /// <summary><c>tpov_00c7:0b04</c>: every pending spell of the members in play finished, with no message.</summary>
    private void FinishSpells()
    {
        foreach (var c in Party.Where(c => c[EffectHandlers.InPlay] != 0))
        {
            bool done;
            do
            {
                done = false;
                Spells.FinishScribe(c, ref done, (_, _) => { });
                Spells.FinishMemorise(c, ref done, (_, _) => { });
            }
            while (done);
        }
    }
}

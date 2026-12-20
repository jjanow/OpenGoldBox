using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Champions of Krynn v1.2's monster AI (overlay unit <c>tpov_005b</c>, docs/re/cok-combat.md "The monster AI"): Curse's
/// port (<see cref="MonsterAi"/>, MonsterAi.Cotab.cs) with CoK's variants. Read against Curse's <c>tpov_005a</c>
/// (s219 lane B2): the turn <c>:004b</c>, the move / attack pass <c>:0d49</c> and the weapon readying <c>:1608</c> are
/// Curse's code on the CoK record and data addresses (no branch); the step test <c>:0743</c>, the step <c>:095a</c>'s
/// end and the turn-undead gate <c>:024b</c> differ and branch here.
/// </summary>
public sealed partial class MonsterAi
{
    /// <summary>Effects that let a creature step onto terrain 0x1E in CoK (<c>tpov_005b:0743</c>, in this order): Curse's
    /// 0x6F, 0x7D and 0x81 are gone, 0x63 is new.</summary>
    public static readonly byte[] CokCross1E = [0x20, 0x1E, 0x63, 0x3F];

    /// <summary>The one effect that lets a low-level creature step onto terrain 0x1C in CoK (<c>tpov_005b:0743</c>;
    /// Curse tested 0x81, 0x6F, 0x85 and 0x7D).</summary>
    public const byte CokCross1C = 0x63;

    /// <summary>
    /// <c>tpov_005b:0743</c> (Curse <c>tpov_005a:073b</c>, <see cref="CanStepCotab(Fight, EclCharacter, int, CombatMap.CotabProbe, Func{int, byte}, out bool)"/>)
    /// after the probe (<c>tpov_0116:0c9d</c>): terrain 0 = the edge (no); cost (DS:1EE4, 4 bytes a row) 0xFF: no; need
    /// = cost × 2, × 3 diagonally (byte); a creature there or need ≥ movement (+6): no. A cell of 0x1E needs movement + 1
    /// unless the creature has one of <see cref="CokCross1E"/>, is forced to flee (+0x10), or makes the saving throw
    /// (type 0, no modifier, <c>tpov_00db:113a</c>, rolled last); a cell of 0x1D (the probe's second flag, <see cref="CombatMap.CokProbeSecond"/>) needs movement + 1 when the highest level
    /// (+0xD6, signed) is under 7, the creature lacks <see cref="CokCross1C"/> and is not forced to flee (CoK has no
    /// 0x7D test here). Yes when need ≤ movement. Oracle: <c>cok_ai_oracle.py --step</c>.
    /// </summary>
    public static bool CanStepCok(Fight f, EclCharacter c, int dir, CombatMap.CotabProbe probe, Func<int, byte> cost, out bool edge)
    {
        edge = false;
        var rec = f.Record(c);
        if (probe.Terrain == 0)
        {
            edge = true;
            return false;
        }
        byte k = cost(probe.Terrain);
        if (k == 0xFF)
            return false;
        byte need = (byte)(k * ((dir & 1) != 0 ? 3 : 2));
        byte move = rec[CombatRecord.Movement];
        if (probe.Slot != 0 || need >= move)
            return false;
        if (probe.Has1E && !CokCross1E.Any(c.HasEffect) && rec[ForcedFlee] == 0 && !SavingThrowCotab(f, c, 0, 0))
            need = (byte)(move + 1);
        if (probe.Has1C && (sbyte)c[CreatureField.LevelHighest] < 7 && !c.HasEffect(CokCross1C) && rec[ForcedFlee] == 0)
            need = (byte)(move + 1);
        return need <= move;
    }

    /// <summary>
    /// <c>tpov_005b:024b</c> (Curse <c>tpov_005a:024b</c>, <see cref="TryTurnUndead"/>), CoK's turn-undead gate: the
    /// combat record's tries (+0x11) below the count of undead monsters loaded (DS:8859, <see cref="Fight.CokUndeadLoaded"/>;
    /// Curse tests +0x11 = 0), the cleric test <see cref="IsClericCotab"/> (+0xF9 above 0, or +0xD7 below +0x101), and
    /// a target (<c>tpov_0088:14a2</c>, <see cref="CokTurnTarget"/>): then the turn (<c>tpov_0088:12b7</c>,
    /// <see cref="CokTurn"/>), and true. Oracle: <c>cok_ai_oracle.py --gate</c>.
    /// </summary>
    public bool TryTurnUndeadCok(Fight f, EclCharacter c)
    {
        if (f.Record(c)[NoTurning] >= f.CokUndeadLoaded || !IsClericCotab(c))
            return false;
        // The CoK kit binds both seams (FightKit.CokTurn.cs, s220); unbound (a bare test fight), Curse's port runs.
        if (!(CokTurnTarget is { } target ? target(f, c) : TurnUndead.NextTarget(f, c) is not null))
            return false;
        if (CokTurn is { } turn)
            turn(f, c);
        else
            TurnUndead.Run(f, c, TurnUndeadTable);
        return true;
    }

    /// <summary>Seam for CoK's turn-undead target test <c>tpov_0088:14a2</c> (true when there is a target).</summary>
    public Func<Fight, EclCharacter, bool>? CokTurnTarget { get; set; }

    /// <summary>Seam for CoK's turn undead <c>tpov_0088:12b7</c>.</summary>
    public Action<Fight, EclCharacter>? CokTurn { get; set; }
}

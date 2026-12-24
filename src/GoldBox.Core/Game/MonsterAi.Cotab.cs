using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Curse of the Azure Bonds v1.3's monster AI (overlay unit <c>tpov_005a</c>, docs/re/cotab-fight.md "The monster AI"):
/// the routines whose logic differs from PoR's unit 0x38, run when <see cref="Fight.Program"/> is
/// <see cref="FightProgram.Cotab"/>. The routines that only moved record fields or table bases are PoR's code on the
/// Curse layout (<see cref="CreatureLayout.Cotab"/>, the kit's tables). Its calls out of the unit are confirmed under
/// emulation (cotab-fight.md "The monster AI": the target search and attack s102, turning and the item use s103, the
/// cast with cotab-spells.md, the step's free attacks, move and terrain s104 / s117).
/// </summary>
public sealed partial class MonsterAi
{
    /// <summary><c>tpov_005a:060b</c> lists the memorised bytes 0x1E + 1 .. 0x1E + 0x53 (the slot index end, exclusive).</summary>
    public const int CotabSpellsEnd = 0x54;
    /// <summary>Effects that let a creature step onto terrain 0x1E (<c>tpov_005a:073b</c>; PoR's four and 0x81, 0x3F).</summary>
    public static readonly byte[] CotabCross1E = [0x20, 0x1E, 0x6F, 0x7D, 0x81, 0x3F];
    /// <summary>Terrain 0x1C (<c>tpov_005a:073b</c>): highest level under 7 and none of 0x81, 0x6F, 0x85, 0x7D (in this
    /// order, with the combat record's +0x10 tested before 0x7D).</summary>
    public static readonly byte[] CotabCross1C = [0x81, 0x6F, 0x85];

    /// <summary>
    /// <c>tpov_005a:024b</c> (PoR 0xADC3)'s cleric test: a cleric level (+0x109, signed) above 0, <b>or</b> a level at
    /// the class change (+0xE6) below the old cleric level (+0x111, both signed): a dual-classed former cleric whose new
    /// class has passed the old level. Turning itself is Curse's (<c>tpov_008d:1228</c>: <see cref="TurnUndead.ColumnCotab"/>);
    /// the target test <c>tpov_008d:1433</c> is PoR's 0x13B4C on the Curse record (ledger: same code, offsets only).
    /// </summary>
    public static bool IsClericCotab(EclCharacter c) =>
        (sbyte)c[ClericLevel] > 0 || (sbyte)c[CreatureField.LevelAtChange] < (sbyte)c[CreatureField.LevelsOld];

    /// <summary>
    /// <c>tpov_005a:02af</c> (PoR 0xAE15) on the target list around one enemy: the area is refused when a creature in it
    /// is not on the enemy side (of the current creature), the spell's save byte (table +8) is not 1 and that creature
    /// fails a saving throw of the spell's save type (table +9) with modifier +8 when the current creature is hostile,
    /// −2 when it is on the party side (<c>tpov_00e3:12f1</c>). Every creature in the list is tested (each throw rolls).
    /// PoR refuses any such creature, with no throw.
    /// </summary>
    public static bool AreaBlockedCotab(Fight f, int spell, IReadOnlyList<EclCharacter> around)
    {
        var current = f.State.Current!;
        int modifier = current[FightRules.Hostile] == 0 ? -2 : 8;
        var (save, saveType) = f.Spells.AiSaveInfo(spell);
        int side = EnemySide(current);
        bool blocked = false;
        foreach (var o in around)
            if (o[FightRules.Hostile] != side && save != 1 && !SavingThrowCotab(f, o, saveType, modifier))
                blocked = true;
        return blocked;
    }

    /// <summary>The saving throw <c>tpov_00e3:12f1</c> (PoR 0x2BC4D): the fight's effect engine's
    /// (<see cref="EffectHandlers.SavingThrow"/>, class-12 effects included) or, with another engine, the same throw with
    /// its trigger 12 as a call only: 1d20; 1 fails, 20 saves, else roll + save bonus (+0x186) + modifier (byte, signed) ≥ save byte (+0xDF + type).</summary>
    public static bool SavingThrowCotab(Fight f, EclCharacter c, int type, int modifier)
    {
        if (f.Effects is EffectHandlers eh)
            return eh.SavingThrow(c, type, modifier);
        byte roll = D(f, 20);
        if (roll == 1)
            return false;
        if (roll == 20)
            return true;
        roll = (byte)(roll + (sbyte)c[CreatureField.SaveBonus] + (sbyte)(byte)modifier);
        f.Effects.Trigger(12, c, f.State);
        return c[CreatureField.Saves + (sbyte)(byte)type] <= roll;
    }

    /// <summary>
    /// <c>tpov_005a:0db1</c> after trigger 0x0E: a creature on the party side (+0x197 = 0) first bandages the first
    /// dying party member (<c>tpov_00ed:335f(1)</c> = PoR's Bandage 0xA806 with the message) and then has initiative 0,
    /// which ends its move and attack. PoR's AI never bandages.
    /// </summary>
    private void BandageCotab(Fight f, EclCharacter c)
    {
        if (c[FightRules.Hostile] != 0 || FightMenu.Bandage(f, true) is not { } dying)
            return;
        Message?.Invoke(dying, AiMessage.Bandaged);
        f.Record(c).InitiativeValue = 0;
    }

    /// <summary>
    /// <c>tpov_005a:1673</c>, Curse's weapon readying (PoR 0xBF8A, <see cref="EquipWeapon"/>; read whole s132). Every
    /// branch is PoR's on the Curse record (hands +0x185, slots +0x151 weapon / +0x155 off-hand / +0x17D arrows /
    /// +0x181 bolts, natural attack +0x120 × +0x11E + 2 × +0x122, usability +0x12B, base items DS:5D10): the worth
    /// <c>:1535</c> (<see cref="WeaponPriority(Fight, EclCharacter, byte[])"/>), "an enemy adjacent"
    /// <c>tpov_00ed:25e0(1)</c>, the ready toggle <c>tpov_00af:1ed6</c> (PoR 0x2250A, <see cref="Toggle"/>), the
    /// recalculation <c>tpov_00ed:0c20</c> and the attacks left <c>tpov_008d:0dd4</c>. The one difference is the redraw:
    /// when anything changed the program calls the panel <c>tpov_00ed:0a2d</c> (<c>:1bc0</c>) <b>without</b> setting
    /// DS:75FF first, and the panel draws only while DS:75FF is set (<see cref="FightState.CotabPanelPending"/>). The
    /// turn start drew the panel and cleared it, so the readying at the turn's top (<c>tpov_005a:01df</c>) never
    /// redraws; the one in the move / attack pass (<c>:109d</c>) redraws only after a step whose free-attack check left
    /// the flag set. The weapon is readied all the same: what the screen shows lags until the next panel (DOSBox-X s131,
    /// the demo fight: Cynthia's QUARTER STAFF +1 is readied before her first step but first shown at her turn's end).
    /// </summary>
    public void EquipWeaponCotab(Fight f, EclCharacter c)
    {
        if (!ReadyBestWeapon(f, c) || !f.State.CotabPanelPending)
            return;
        f.State.CotabPanelPending = false; // tpov_00ed:0a2d clears DS:75FF as it draws
        PanelRedrawn?.Invoke(c);
    }

    /// <summary>
    /// <c>tpov_005a:09d1</c>'s test before a step (PoR 0xB3B2): the creature stays (finish) with movement / 2 = 0,
    /// initiative ≤ 0; an NPC (+0xF7 &gt; 0x7F) rolls 1d100 and stays when the enemy-side HP % (DS:75F3) &gt; roll +
    /// morale (DS:6FBC) and it is not hostile = 1; a magic-user (class 5) that is not fleeing stays when it wears no body
    /// armour (readied slot 2, +0x159). PoR: every magic-user not fleeing, and no NPC roll.
    /// </summary>
    public static bool StaysCotab(Fight f, EclCharacter c)
    {
        var rec = f.Record(c);
        if ((rec[CombatRecord.Movement] >> 1) == 0 || rec.InitiativeValue <= 0)
            return true;
        if (c[CombatRules.Npc] > 0x7F)
        {
            int roll = D(f, 100);
            if (f.State.HostileHpPercent > roll + f.State.Morale && c[FightRules.Hostile] != 1)
                return true;
        }
        // SotSB (tpov_0090:08ce): not while the creature's second class is active (tpov_0164:0d6b).
        // Gateway (tpov_0061:0a7e): the mage's own rule, MageStepGtsf.
        return !f.Gtsf && rec[Fleeing] == 0 && FightRules.Equipment(c, f.Items)[FightRules.SlotBodyArmour] is null && c[Class] == 5
            && !(f.Sotsb && EclMemory.SotsbSecondClassActive(c) != 0);
    }

    /// <summary>
    /// <c>tpov_005a:09d1</c> (PoR 0xB3B2, <see cref="MoveStep"/>): as PoR's with <see cref="StaysCotab"/>, Curse's
    /// direction toward the target (<see cref="CombatMap.DirectionTowardCotab(EclCharacter, EclCharacter?)"/>), the
    /// facing DS:722B for a fleeing creature, <see cref="CanStepCotab"/>, and the step through
    /// <see cref="IFightMoves.StepCotab"/> (no move with movement 0 after the free attacks).
    /// </summary>
    private void MoveStepCotab(Fight f, EclCharacter c)
    {
        var rec = f.Record(c);
        f.AiMoveStarting?.Invoke(c);
        if (CheckKeystroke(f, c))
            return;
        if (StaysCotab(f, c))
        {
            FinishRound(f, c);
            return;
        }
        int dir;
        if (rec[Fleeing] == 0)
            // Curse's own direction routine tpov_008d:29bc (by slope), not PoR's cone test 0x14E38.
            // SotSB's step tpov_0090:08ce calls its own tpov_0151:38c8 (:0a07).
            dir = f.Geometry is CombatMap m ? f.Sotsb ? m.DirectionTowardSotsb(c, rec.Other) : m.DirectionTowardCotab(c, rec.Other)
                : rec.Other is { } t ? f.Geometry.DirectionToward(c, t) & 0xFF : 0; // (b) a host without the combat map (tests): PoR's seam
        else
        {
            rec[StepRow] = D(f, 2);
            byte facing = f.Memory.Position.Facing;
            byte d = (byte)(facing - (((facing + 2) % 4) >> 1));
            if (f.Dkk)
                d++; // DKoK tpov_004e:08c6 (0xa20) flees one direction further round
            if (c[FightRules.Hostile] == 0)
                d = (byte)(d + 4);
            dir = d % 8;
        }
        if (f.Gtsf && rec[Fleeing] == 0)
        {
            if (MageStepGtsf(f, c, dir) is not { } way)
            {
                FinishRound(f, c);
                return;
            }
            dir = way;
        }
        int attempt = 1;
        bool done = false;
        for (int g = 0; attempt < 6 && !done; g++)
        {
            if (CanStepCotab(f, c, attempt, dir, out bool edge))
                break;
            if (rec[Fleeing] != 0 && edge)
            {
                f.GtsfFleeDirection = dir;
                f.Moves.Flee(f, c);
                done = true;
            }
            else
                attempt++;
        }
        if (done)
        {
            rec[CombatRecord.Movement] = 0;
            rec[Fleeing] = 0;
            f.EndActions(c);
            return;
        }
        byte newDir = (byte)((dir + Step(rec[StepRow], attempt)) % 8);
        if (attempt == 6 || (newDir + 4) % 8 == _lastDir)
        {
            _blocked++;
            rec[StepRow] = (byte)(rec[StepRow] % 6 + 1);
            if (_blocked > 1)
            {
                rec.Other = null;
                if (_blocked > 2)
                {
                    rec[CombatRecord.Movement] = 0;
                    done = true;
                }
                else if (!AcquireTarget(f, c, 0xFF, true, false))
                    done = FinishRound(f, c);
            }
        }
        if (attempt < 6)
            _lastDir = newDir;
        else
            done = true;
        if (done)
            return;
        byte before = rec[CombatRecord.Facing];
        rec[CombatRecord.Facing] = newDir; // tpov_0121:0b3f
        if (f.State.CotabStepFaced is { } faced)
            faced(c, before); // tpov_005a:0d03 (DS:7600), tpov_0121:0b3f(0, 0, newDir, c)
        else
            f.State.Posed?.Invoke(c);
        if (f.Sotsb || f.Cok) // CoK tpov_005b:095a: the same order as SotSB's (helpless before the terrain)
        {
            // tpov_0090:08ce: the out-of-play / helpless end comes before the terrain check, inside the step
            // (FightMoves.StepCotab with SotsbAiStepping); nothing is tested after the terrain.
            f.SotsbAiStepping = true;
            try
            {
                f.Moves.StepCotab(f, c, newDir);
            }
            finally
            {
                f.SotsbAiStepping = false;
            }
            return;
        }
        f.Moves.StepCotab(f, c, newDir);
        if (c[FightRules.InPlay] == 0)
            f.EndActions(c);
    }

    /// <summary>The last-direction and block counters of the step (DS:4808 / 4809; PoR DS:443C / 443D), for tests.</summary>
    internal (byte LastDir, byte Blocked) StepCounters
    {
        get => (_lastDir, _blocked);
        set => (_lastDir, _blocked) = value;
    }

    /// <summary>
    /// <c>tpov_005a:073b</c> (PoR 0xB235, <see cref="CanStep"/>): direction (base + the row's offset) mod 8, then Curse's
    /// probe (<see cref="CombatMap.ProbeCotab"/>). Terrain 0 = the edge (no). A terrain whose cost (DS:26A4) is 0xFF: no.
    /// Need = cost × 2, × 3 diagonally (byte). Another creature there, or need ≥ movement (+6; PoR compares the cost
    /// itself): no. A cell of 0x1E needs movement + 1 (no) unless the creature has one of <see cref="CotabCross1E"/>, is
    /// forced to flee (+0x10), or makes a saving throw (type 0, no modifier; rolled only when the rest let it come to
    /// that); a cell of 0x1C needs movement + 1 when the highest level (+0xE5, signed) is under 7, the creature has none
    /// of <see cref="CotabCross1C"/>, is not forced to flee and has no 0x7D. Yes when need ≤ movement.
    /// </summary>
    public bool CanStepCotab(Fight f, EclCharacter c, int attempt, int baseDir, out bool edge)
    {
        edge = false;
        if (f.Map is not CombatMap map)
            return false;
        var rec = f.Record(c);
        int dir = (Step(rec[StepRow], attempt) + baseDir) % 8;
        if (f.Pod)
            return CanStepPod(f, c, dir, map.ProbePod(c, dir), map.Tables.Cost, out edge); // PoD tpov_0062:05e2
        return CanStepCotab(f, c, dir, map.ProbeCotab(c, dir), map.Tables.Cost, out edge);
    }

    /// <summary><see cref="CanStepCotab(Fight, EclCharacter, int, int, out bool)"/> after the probe: <paramref name="dir"/>
    /// the step's direction, <paramref name="probe"/> what lies there, <paramref name="cost"/> the terrain cost table.</summary>
    public static bool CanStepCotab(Fight f, EclCharacter c, int dir, CombatMap.CotabProbe probe, Func<int, byte> cost, out bool edge)
    {
        if (f.Sotsb)
            return CanStepSotsb(f, c, dir, probe, cost, out edge); // tpov_0090:06bb
        if (f.Cok)
            return CanStepCok(f, c, dir, probe, cost, out edge); // tpov_005b:0743 (MonsterAi.Cok.cs)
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
        if (probe.Has1E && !CotabCross1E.Any(c.HasEffect) && rec[ForcedFlee] == 0 && !SavingThrowCotab(f, c, 0, 0))
            need = (byte)(move + 1);
        if (probe.Has1C && (sbyte)c[CreatureField.LevelHighest] < 7 && !CotabCross1C.Any(c.HasEffect) && rec[ForcedFlee] == 0 &&
            !c.HasEffect(0x7D))
            need = (byte)(move + 1);
        return need <= move;
    }
}

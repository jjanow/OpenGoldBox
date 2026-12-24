using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// Gateway to the Savage Frontier v1.2's computer turn (unit tpov_0061, docs/re/gtsf-fight.md "The computer's turn") where it
// is not Curse's.
public sealed partial class MonsterAi
{
    /// <summary><c>tpov_0061:0682</c> looks at every memorised spell, all 81 bytes.</summary>
    public const int GtsfSpellsEnd = 0x51;

    /// <summary><c>tpov_0061:000f</c>: as Curse's up to the morale test; then a spell begun, an item, turning; the weapon is
    /// readied before any spell, and the spell is tried again before every step and attack, in a cloud not at all. At the end
    /// the creature faces its target.</summary>
    private void TurnGtsf(Fight f, EclCharacter c)
    {
        var rec = f.Record(c);
        f.State.Current = c;
        Starting?.Invoke(c);
        bool done = CheckKeystroke(f, c);
        if (c[FightRules.InPlay] == 0)
        {
            f.EndActions(c);
            done = true;
        }
        OpeningDice(f, c);
        if (!done)
            done = CheckMorale(f, c);
        if (rec[Fleeing] != 0 && rec[ForcedFlee] == 0)
            Message?.Invoke(c, AiMessage.FleesInPanic);
        if (!done)
        {
            if (CastBegun(f, c) || UseItem(f, c) || TryTurnUndead(f, c))
                f.EndActions(c);
            else
            {
                EquipWeapon(f, c);
                done = CheckKeystroke(f, c);
                for (int guard = 0; !done; guard++)
                {
                    if (guard > 200) // not the program's: a seam that never ends the turn
                    {
                        f.Diagnostics.Add($"AI loop for {c.Name} did not end; actions ended");
                        f.EndActions(c);
                        break;
                    }
                    if (rec[CombatRecord.CastAllowed] != 0 && CastSpell(f, c))
                        done = true;
                    else if (AcquireTarget(f, c, 0xFF, true, false) && rec.InitiativeValue > 0 && c[FightRules.InPlay] != 0)
                        done = MoveAttack(f, c);
                    else
                        done = FinishRound(f, c);
                }
            }
        }
        if (c[FightRules.InPlay] != 0 && rec.Other is { } target && f.Geometry is CombatMap map && map.OnMap(target) && map.OnMap(c))
        {
            byte before = rec[CombatRecord.Facing], toward = (byte)map.DirectionTowardCotab(c, target);
            if (toward != before)
            {
                rec[CombatRecord.Facing] = toward;
                if (f.State.CotabStepFaced is { } faced)
                    faced(c, before);
                else
                    f.State.Posed?.Invoke(c);
            }
        }
    }

    /// <summary><c>tpov_0061:03ff</c>: a spell that aims at nobody in particular is always fit (a healing one when somebody
    /// next to the caster needs it); else, and for a healing one with nobody to heal, as Curse's.</summary>
    private static bool? DecideCastGtsf(Fight f, EclCharacter c, int spell, int targeted) =>
        targeted == 0 && (!FightSpells.GtsfHeals(spell) || f.Spells.FindCureTarget(f, c)) ? true : null;

    /// <summary>The step's choice of a mage without armour (<c>tpov_0061:0a7e</c>): two or three squares from its target it
    /// backs away, nearer it stays (null), farther it goes on.</summary>
    private static int? MageStepGtsf(Fight f, EclCharacter c, int dir)
    {
        if (c[Class] != 5 || FightRules.Equipment(c, f.Items)[FightRules.SlotBodyArmour] is not null || f.Record(c).Other is not { } t)
            return dir;
        return f.Geometry.Distance(c, t) switch
        {
            2 or 3 => (dir + 4) % 8,
            0 or 1 => null,
            _ => dir,
        };
    }

    /// <summary><c>tpov_0061:17d8</c>: a weapon that shoots is a candidate only with something to shoot (a thrown one is its
    /// own).</summary>
    private static bool HasAmmoGtsf(Fight f, byte[] weapon, byte[]?[] equipment)
    {
        byte flags = f.Items[weapon[0x2E], BaseItemTable.Flags];
        bool ammo = (flags & 0x10) != 0;
        if ((flags & 8) != 0)
        {
            if ((flags & 1) != 0)
                ammo = equipment[FightRules.SlotArrows] is not null;
            if ((flags & 0x80) != 0)
                ammo = equipment[FightRules.SlotBolts] is not null;
        }
        return ammo || flags == 0x0A;
    }
}

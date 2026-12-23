using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// The 22-byte combat record each creature gets at the fight start (far pointer at creature record +0x108, allocated
/// and zeroed by GAME.OVR 0xD8B2; docs/re/combat-format.md "Combat record"). Field names are ours; the offsets are
/// those the fight code reads and writes.
/// </summary>
public sealed class CombatRecord
{
    public const int Size = 22;
    /// <summary>SotSB's record: 23 bytes (<c>tpov_0097:09bf</c>: GetMem(0x17)); the 23rd is <see cref="Sotsb16"/>.</summary>
    public const int SotsbSize = 23;
    /// <summary>Offsets: spell being cast (+0), cast allowed (+1), item use allowed (+2), initiative (+3, signed),
    /// attack phase (+4), sweep budget (+5), movement in half squares (+6), guarding (+7), attacked this round (+8),
    /// facing (+9), creature attacked last (+0x0A, far pointer), rounds dying (+0x0E), attacks from other creatures this
    /// turn (+0x0F), sum of their angles mod 8 (+0x12), not a party member (+0x13).</summary>
    public const int SpellCast = 0, CastAllowed = 1, ItemUseAllowed = 2, Initiative = 3, AttackPhase = 4, SweepBudget = 5,
        Movement = 6, Guarding = 7, MadeAttack = 8, Facing = 9, Dying = 0x0E, FlankCount = 0x0F, FlankSpread = 0x12,
        NotParty = 0x13;
    /// <summary>+0x10: turned by turn undead (0x13A84; the AI reads it). +0x11: has tried turning undead this fight
    /// (0x139A5; the menu's Turn entry needs 0). docs/re/combat-menu.md.</summary>
    public const int Turned = 0x10, TriedTurning = 0x11;
    /// <summary>SotSB only, +0x16: may cast (the fight start <c>tpov_0097:09bf</c> sets it to 1 for every creature; the AI's
    /// cast <c>tpov_0090:0544</c> needs it and clears it when no spell is memorised). sotsb-party.md section 8.</summary>
    public const int SotsbMayCast = 0x16;

    /// <summary>The <see cref="Size"/> bytes PoR's and Curse's record holds (SotSB's +0x16 is <see cref="Sotsb16"/>).</summary>
    public byte[] Bytes { get; } = new byte[Size];

    /// <summary>SotSB's 23rd byte, +0x16 (<see cref="SotsbMayCast"/>), kept apart so <see cref="Bytes"/> stays PoR's 22.</summary>
    public byte Sotsb16 { get; set; }

    public byte this[int offset]
    {
        get => offset == SotsbMayCast ? Sotsb16 : Bytes[offset];
        set
        {
            if (offset == SotsbMayCast)
                Sotsb16 = value;
            else
                Bytes[offset] = value;
        }
    }

    public sbyte InitiativeValue
    {
        get => (sbyte)Bytes[Initiative];
        set => Bytes[Initiative] = (byte)value;
    }

    /// <summary>+0x0A: the creature this one attacked last (MakeAttack 0x14118 writes the defender's pointer).</summary>
    public EclCharacter? Other { get; set; }
}

/// <summary>
/// The arguments of the attack message routine 0x12AF4 (read s19): <paramref name="Manner"/> 1 from behind, 2 a
/// backstab, 3 a slain helpless defender (0x13CA6), else 0 (0x13E30–0x13E52); <paramref name="Damage"/> the damage
/// shown (DS:6818 on a hit, 1 for the helpless defender, 0 on the miss); <paramref name="Hit"/>. Plus what the routine
/// saw before its damage: the defender in play (its name's colour on row 12) and a spell it was casting (+0 &gt; 0,
/// lost on damage).
/// </summary>
public readonly record struct AttackMessage(EclCharacter Attacker, EclCharacter Defender, int Manner, int Damage, bool Hit,
    bool DefenderWasInPlay, bool SpellLost);

/// <summary>
/// Data-segment state of a running fight (GAME.OVR 0x9881 and the units it calls): the combat records, the round
/// counter, the team counts and the scratch cells the attack code passes values through. Headless.
/// </summary>
public sealed class FightState
{
    private readonly Dictionary<EclCharacter, CombatRecord> _records = new(ReferenceEqualityComparer.Instance);

    /// <summary>The difficulty LEVEL the fight runs at (the 1992 shell's LEVEL, standard in every game, s193): a party-side
    /// attacker's to-hit gets its term (<see cref="Shell.Rules1992.DifficultyToHit"/>; TotSF <c>tpov_00fb:1605</c>, DQK,
    /// MC, as PoD). Always set (s207): VETERAN by default, whose term is 0 (PoD's fight adds its own from global 0x26).</summary>
    public DifficultyLevel Difficulty { get; set; } = DifficultyLevel.Veteran;

    /// <summary>The session's rest re-memorising (<see cref="EclMemory.KeepCastSpells"/>; <see cref="Fight"/> reads its
    /// memory's): null = the program's rule.</summary>
    public Func<bool?> KeepCastSpells { get; set; } = static () => null;

    /// <summary>The program's sound calls in a fight (docs/re/sound.md section 2.4); none by default.</summary>
    public Sound.ISoundSink Sound { get; set; } = GoldBox.Core.Sound.NoSound.Instance;

    /// <summary>
    /// The front end draws CreatureDowned (0x3154B) after an attack's drop and the effect engine's drops and plays its
    /// sound there: the bracket opened at 0x31554, the body cue at 0x31744 once the picture is drawn, the pause, closed at
    /// 0x317D6. The map removal then makes no sound of its own (<see cref="CombatMap.Downed"/>).
    /// </summary>
    public bool FrontEndPlaysDowned { get; set; }

    /// <summary>The combat record of a creature (created on first use, zeroed, as 0xD8B2 does at the fight start).</summary>
    public CombatRecord Record(EclCharacter c)
    {
        if (!_records.TryGetValue(c, out var r))
            _records[c] = r = new CombatRecord();
        return r;
    }

    /// <summary>Dark Queen's 0x24C93: true while the fight is under water, where no missile weapon finds ammunition; null
    /// everywhere else.</summary>
    public Func<bool>? NoMissiles { get; set; }

    /// <summary>SotSB's DS:8E23 (a far pointer): the creature a carrier of effect 0x5B is drawn to (sotsb-party.md section 8:
    /// <c>tpov_0151:2b70</c> puts it first in the enemy list, <c>tpov_00c9:3bf1</c> takes it on its first try). Nothing
    /// sets it: GAME.OVR only compares it (OVR 0x18BFF, 0x3AE27; 0 in the image, s160), so it stays null and the lure never acts.</summary>
    public EclCharacter? SotsbLure { get; set; }

    /// <summary>DS:6DE3: rounds ended in this fight (END of round 0xA087 adds 1). Odd rounds round half attacks up
    /// (<see cref="FightRules.AttacksFromRate"/>). The fight start sets it to 0 (0xE45C in 0xE402, read s173).</summary>
    public byte RoundCounter { get; set; }
    /// <summary>Curse DS:75A8: the round at which a fight with no attack since ends (<see cref="Fight.CotabIdleRounds"/>).
    /// Not used by PoR's fight.</summary>
    public byte RoundLimit { get; set; }

    /// <summary>No attack for <see cref="Fight.CotabIdleRounds"/> rounds: limit &lt;= round, bytes. <b>Original bug fixed</b>
    /// (docs/re/original-bugs.md "The idle limit wraps"): an attack from round 241 on set a limit past 255, which wrapped to
    /// 0..14 and stopped the fight at once; hit points above 255 make fights that long.</summary>
    public bool IdleRoundsOver => RoundLimit <= RoundCounter
        && (RoundLimitWraps || !(RoundLimit < Fight.CotabIdleRounds && RoundCounter > byte.MaxValue - Fight.CotabIdleRounds));

    /// <summary>[Test seam] The program's byte, for the oracle tests of the end of a round.</summary>
    internal bool RoundLimitWraps { get; set; }

    /// <summary>DS:6814 / DS:6815: creatures in play on the party side (hostile 0) and the enemy side (hostile 1)
    /// (START 0x2F7B); the damage routine lowers them when a creature drops.</summary>
    public byte[] TeamCount { get; } = new byte[2];

    /// <summary>DS:681A: the rate (attacks or movement, in halves) the trigger-0x12 effects may change.</summary>
    public byte RateX2 { get; set; }
    /// <summary>DS:681D: 1 while the movement is being computed (0x1294B), 0 for attack rates.</summary>
    public bool CalculatingMovement { get; set; }
    /// <summary>DS:6818: damage of the current hit, a byte in the programs. Damage made from hit points above 255 is held
    /// whole (docs/re/wide-hp.md section 7).</summary>
    public int PendingDamage { get; set; }

    /// <summary>A sum on <see cref="PendingDamage"/> as the cell takes it: the program's byte while the cell holds one,
    /// whole while it holds more than 255. A whole value that a halving brought to 255 or less is a byte again, as the
    /// program's for the same number.</summary>
    public int DamageCell(int value) => PendingDamage > 0xFF ? Math.Max(0, value) : (byte)value;
    /// <summary>DS:6819: the element mask of the current damage (PoR, spells-effects.md: bit 0 fire, 1 cold, 2
    /// electricity, 3 magic, 4 acid / other; Curse and SotSB add bits of their own). Cleared before the damage effects
    /// run (0x12A08); PoR's handlers that deal damage of their own set it first (9 at 0xEE78 / 0x10677, 0x10 at 0x106AA,
    /// 8 at 0x11D45; EffectHandlers.Handlers / .More), the others only test it (read s173).</summary>
    public byte DamageFlags { get; set; }
    /// <summary>DS:681C: dice count of the last damage roll (0x2BD18).</summary>
    public byte DamageDice { get; set; }
    /// <summary>DS:6822: the last attack roll, signed byte; a natural 20 is stored as 100.</summary>
    public sbyte AttackRoll { get; set; }
    /// <summary>DS:6823/6824: hits made in phase 1 / 2 by the current attack (index 1, 2).</summary>
    public byte[] HitsMade { get; } = new byte[3];
    /// <summary>DS:6E2D/6E2E: attacks made in phase 1 / 2 by the current attack (index 1, 2).</summary>
    public byte[] AttacksMade { get; } = new byte[3];
    /// <summary>DS:6E2F: the enemy side's hit points left, in 5 % steps (0x15074).</summary>
    public byte HostileHpPercent { get; set; }
    /// <summary>DS:6E30: quick (computer-controlled) party members may cast spells. The menu's Alt-M toggles it, the
    /// fight start (0xE457) clears it, the AI reads it (0xB187).</summary>
    public bool QuickMagic { get; set; }
    /// <summary>DS:681E: set by effect handlers during the target check 0x13880 (triggers 1 and 0) when the creature
    /// can't be targeted; cleared by the check before it runs them.</summary>
    public byte TargetBlocked { get; set; }
    /// <summary>The creature acting now (DS:5D92 during the fight).</summary>
    public EclCharacter? Current { get; set; }

    /// <summary>
    /// Display hook (no game state): each call of the attack message routine 0x12AF4 from the attack routine 0x13C01
    /// (a hit, a slain helpless defender, or the miss after no hit), called after its damage
    /// (<see cref="FightRules.ApplyAttackDamage"/>) and before the defender's drop (<see cref="FightRules.DropDefender"/>).
    /// A front end shows the program's message here, up to the down and dying / killed words.
    /// </summary>
    public Action<AttackMessage>? AttackMessage { get; set; }

    /// <summary>
    /// Display hook (no game state): the end of the same 0x12AF4 call, after the defender's drop (0x2BEF4 and trigger
    /// 0x0D, when it went out of play: the flag): a defender still out of play gets CreatureDowned 0x3154B's picture and
    /// pause (the map removal itself is <see cref="Fight.MakeAttack"/>'s), one back in play PauseOnly; then START 0x2383
    /// clears the message area.
    /// </summary>
    public Action<AttackMessage, bool>? AttackEnd { get; set; }

    /// <summary>
    /// Display hook (no game state): the flee 0x13465's message (read s30), with whether the creature got away. Away:
    /// 0x2BDF0's message (0x319D2(creature, 3, 0), then START 0x16EC(creature, its text CS:0C4F, row 10, pause 1)), called
    /// while the creature is still in play and on the map. Not away: START 0x1693 with CS:0C58 (row 24, the pause).
    /// </summary>
    public Action<EclCharacter, bool>? FleeMessage { get; set; }

    /// <summary>
    /// Display hook (no game state): the moving icon START 0x25C9 (a missile's, a spell's or a bolt's flight, a gaze or
    /// breath, the aim cursor's Next / Prev), called where the program calls it: the missiles and casts inside their
    /// resident sound bracket, the effect handlers and the aim with none. A front end animates it there.
    /// </summary>
    public Action<FlightAnimation>? Flight { get; set; }

    /// <summary>
    /// Display hook (no game state): PoD's burst round the aimed square (<c>tpov_00ec:3b46</c>, <see cref="PodBurst"/>),
    /// after its Random draws were made. A front end draws the rings over the view, then redraws the view.
    /// </summary>
    public Action<PodBurstPicture>? Burst { get; set; }

    /// <summary>
    /// Display hook (no game state): 0x31232(creature, direction, frame 1, 0) after the creature's facing changed: its
    /// cell is drawn again (a cursor box there goes) with the action picture (icon frame 1), which stays until the cell is
    /// next drawn. The cast calls it at 0x27E00 before its flight.
    /// </summary>
    public Action<EclCharacter>? Posed { get; set; }

    /// <summary>
    /// Display hook (no game state), Curse's AI step <c>tpov_005a:09d1</c> before it moves: DS:7600 (the map display's
    /// flag) set again, 0 for a hostile creature none of whose cells is in view, else 1 (<c>:0d03</c>), then
    /// <c>tpov_0121:0b3f</c>(0, 0, new facing, creature) (the facing already stored; the argument is the old one). A
    /// front end without it gets <see cref="Posed"/>.
    /// </summary>
    public Action<EclCharacter, byte>? CotabStepFaced { get; set; }

    /// <summary>
    /// Display hook (no game state), PoR's AI step 0xB3B2 before it moves: 0x31232(0, 0, new facing, creature) (the
    /// facing already stored; the argument is the old one). Read s173: a creature not wholly in view gets
    /// ScrollView(its square, 3, none); its footprint's ground is drawn again (a cursor box there goes) only when the
    /// icon's side changed (old facing shr 2 ≠ new shr 2); then the icon is drawn in frame 0 over what is there, masked,
    /// and copied. A front end without it gets <see cref="Posed"/>.
    /// </summary>
    public Action<EclCharacter, byte>? StepFaced { get; set; }

    /// <summary>
    /// Curse's DS:75FE, the AI move / attack pass's "attacking" byte (<c>tpov_005a:0db1</c>): 0 at each pass's top
    /// (<c>:0ecc</c>), 1 when the remembered target is in reach (<c>:0fdb</c>) or a picked enemy may be attacked
    /// (<c>:10d0</c>), then, with a ranged weapon readied, the ammunition search's result (<c>:1176</c>,
    /// <c>tpov_00ed:306c</c>). No other writer: the program never resets it between turns or fights, so the fleeing
    /// steps at a pass's top (<c>:0e6c</c>) read what the last pass of any creature left. Its one other reader is the AI
    /// step's map flag (<c>tpov_005a:0cd9</c>, <see cref="CotabStepFaced"/>): display only. Per fight here (decisions).
    /// </summary>
    public byte CotabAttacking { get; set; }

    /// <summary>
    /// Curse's DS:75FF, the panel's pending flag: <c>tpov_00ed:0a2d</c> (the status panel, PoR START 0x1583) draws only
    /// while it is set and clears it. Every writer sets it and calls the panel at once (the turn start
    /// <c>tpov_0057:0281</c>, the attack <c>tpov_008d:19db</c>, turn undead, the casts, the free attacks after an
    /// attack), save the free attacks' <c>tpov_008d:0954</c> at <c>:0ae0</c>, which sets it for each enemy the mover
    /// leaves and draws only after an attack. So the AI's readying (<c>tpov_005a:1673</c>), whose redraw is the panel
    /// call alone, draws nothing unless such a step left the flag set (<see cref="MonsterAi.EquipWeaponCotab"/>).
    /// </summary>
    public bool CotabPanelPending { get; set; }

    // Cells the monster AI (GAME.OVR 0xABCF, docs/re/combat-ai.md) passes to the effect handlers and the map.
    /// <summary>DS:6825: the morale value the trigger-0x11 effects see (morale check 0xBC97).</summary>
    public byte Morale { get; set; }
    /// <summary>Arena (DS:6716) byte +6: lines ignore obstacles (read by 0x2FF74); set for the second pass of the
    /// target search 0x15FDF and cleared at its end.</summary>
    public bool IgnoreObstacles { get; set; }
}

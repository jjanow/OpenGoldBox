using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>The combat menu's commands: the shell's line (backlog step 18b merge step 10; docs/reference-experience.md
/// "Encounters and combat"), Pools of Darkness's DS:2F8C on every game: MOVE AIM USE CAST TURN GUARD QUICK DELAY BANDAGE
/// VIEW SPEED END. PoR's and Curse's Done menu (0xA64C, Curse <c>tpov_0057:1003</c>) and SotSB's (<c>tpov_0089</c>)
/// held Guard, Delay, Quit, Bandage and Speed: their words are on the line now (Quit is End), each with the program's
/// rule (docs/re/combat-menu.md "Menu").</summary>
public enum FightCommand
{
    // Entries (shown by Entries when their condition holds; a hidden entry can't be chosen).
    Move, View, Aim, Use, Cast, Turn, Quick,
    /// <summary>QoL WEAPON SETS (ours, off = original; user s86): ready the missile set, then Aim. Shown right after Aim
    /// only with the option on and <see cref="WeaponSets.FireOffered"/>.</summary>
    Fire,
    // Keys accepted whether or not anything is shown: Alt-M, space, Alt-Q, Alt-R, Alt-X.
    ToggleQuickMagic, PartyToManual, AllQuick, AltR, GodsIntervene,
    /// <summary>Curse only (<c>tpov_0057:03ec</c>, docs/re/cotab-fight.md "The turn menu"): a cursor key at the menu
    /// (the arrows, Home, PgUp, End, PgDn and the digits 1–4, 6–9, all read as extended keys) is a step in that
    /// direction (0 N, clockwise) through Move with the key (<c>:0b26</c>), move mode staying on after it. PoR's menu
    /// drops these keys (the keypad filter), so it never accepts them.</summary>
    StepNorth, StepNorthEast, StepEast, StepSouthEast, StepSouth, StepSouthWest, StepWest, StepNorthWest,
    /// <summary>The words the Done menus held (PoD <c>tpov_005f:0de4</c> has them on its line,
    /// <see cref="FightMenu.PodEntries"/>): Guard, Delay, Bandage, Speed; End ends the actions (the Done menu's Quit).</summary>
    Guard, Delay, Bandage, Speed, End,
    /// <summary>Champions of Krynn's kender taunt (<c>tpov_0058:08d5</c> "Yell", key 'Y' in <c>:0573</c>):
    /// <see cref="Fight.CokYell"/>, then the actions end.</summary>
    Yell,
}

/// <summary>The game-speed menu's entries (0xA8FD).</summary>
public enum SpeedCommand { Slower, Faster, Exit }

/// <summary>Keys of the aim menu (0x1529B) the Core model takes. Manual opens the cursor on squares (0x155F5,
/// <see cref="IFightMenuChooser.ChooseManual"/>). Center: the view is the screen's; the step byte is cleared and the
/// loop comes round to the same candidate (its target check and the menu again). Other is a key Aim (0x15D53,
/// <c>tpov_008d:3b25</c>) does nothing with (space; PoR's Return; in Curse an extended key that is not a cursor
/// key): its step byte keeps its value, so the last Next / Prev is made again (none after Target, Manual or Center;
/// before the first key the byte is what the stack held, <see cref="FightMenu.AimStepAtTurnStart"/>).</summary>
public enum AimKey { Next, Prev, Target, Exit, Manual, Center, Other }

/// <summary>
/// What Manual (0x155F5) reads: a cursor direction 0–7 (0 N, clockwise: the arrow, Home, PgUp, End, PgDn keys),
/// Center (re-centres the view, the cursor stays), Target (Return or T) or Exit (E or Escape).
/// </summary>
public readonly record struct ManualInput(int Direction)
{
    public static readonly ManualInput Center = new(8), Target = new(-1), Exit = new(-2);
    public bool IsDirection => Direction is >= 0 and <= 7;
}

/// <summary>
/// The Manual cursor as 0x155F5 shows it: the square (0..49 × 0..24), the creature under it (a live creature's slot,
/// or a body on ground 0x1F; null on an empty square or one the line from the aimer does not reach), the path
/// distance from the aimer in squares (0x2FF74, half squares ÷ 2; "Range = n" is shown in attack mode when the line
/// reaches the square), the aim's range, and whether Target is offered.
/// </summary>
public sealed record ManualView(int X, int Y, EclCharacter? Creature, int Distance, int Range, bool TargetOffered, bool Attack)
{
    /// <summary>The line 0x2FF74 from the aimer got through to the square (the "Range = n" line is shown then, in attack mode).</summary>
    public bool LineReached { get; init; } = true;
}

/// <summary>Messages the fight shows (paraphrased names; the text is the Client's).</summary>
public enum FightNotice
{
    MagicOn, MagicOff, DoesNotWork, Blocked, NotWithThatWeapon, Bandaged, Guarding, Sweeps, TurnsUndead, Turned,
    Destroyed, NothingHappens, CampOnlySpell, BeginsCasting, GodsIntervene,
    /// <summary>A several-target spell aimed at a creature already taken (0x14B79).</summary>
    AlreadyTargeted,
    /// <summary>SotSB's pick aimed at the caster itself (<c>tpov_0151:16e3</c> with CS:1F8A; another creature gets
    /// <see cref="AlreadyTargeted"/>, CS:1F74; read s173).</summary>
    SotsbCannotTargetSelf,
    /// <summary>Dark Queen under water: a spell of fire, lightning or gas (0x272A3), a weapon that shoots (0x239A3).</summary>
    DqkNoEffectUnderwater, DqkCannotUseUnderwater,
}

/// <summary>What the move mode (0xA1E6) reads: a direction 0–7 (0 N, clockwise), Return (keep the move) or Escape
/// (undo it).</summary>
public readonly record struct MoveInput(int Direction)
{
    public static readonly MoveInput Return = new(-1), Escape = new(-2);
    /// <summary>The shell's UNDO in Move (standard on every game, step 18b merge step 10; first read as the Amiga SotSB
    /// Move's "Undo", U, <c>h0:4564</c> → <c>h0:44c2</c>, s164): the move undone as by Escape, then the prompt again.
    /// DONE is <see cref="Return"/>.</summary>
    public static readonly MoveInput Undo = new(-3);
    public bool IsDirection => Direction is >= 0 and <= 7;
}

/// <summary>One aim candidate as the aim menu shows it (0x1529B). SotSB (<c>tpov_00c9:2c85</c>): after a cursor walk
/// the menu shows what the walk left, which may be no creature (<see cref="Candidate"/> null) on <see cref="Square"/>.</summary>
public sealed record AimView(EclCharacter? Candidate, int Distance, int Range, bool TargetOffered)
{
    /// <summary>PoD: the word the menu opens lit on (0-based; DS:AAE5 − 1 as PoD's aim wrote it); null: the menu's
    /// highlight as it stands.</summary>
    public int? Lit { get; init; }

    /// <summary>SotSB: the square the menu is on (the candidate's, or the one the walk left); null: the candidate's.</summary>
    public (int X, int Y)? Square { get; init; }

    /// <summary>Attack mode (the menu's Aim); false for a spell's aim (0x14611), where Target only picks the creature.</summary>
    public bool Attack { get; init; } = true;
}

/// <summary>
/// The player's side of the menu: the Client's UI (or a test script) answers each question the program asks. Every
/// method is called only at the point where the program waits for a key.
/// </summary>
public interface IFightMenuChooser
{
    /// <summary>The main menu (0x9E6D): one of <paramref name="entries"/> or an always-accepted key.</summary>
    FightCommand Choose(FightMenu menu, IReadOnlyList<FightCommand> entries);
    /// <summary>The speed menu (0xA8FD) with the game speed DS:49E2.</summary>
    SpeedCommand ChooseSpeed(FightMenu menu, byte speed, IReadOnlyList<SpeedCommand> entries) => SpeedCommand.Exit;
    /// <summary>Move mode, with the squares of movement left (+6 shr 1).</summary>
    MoveInput ChooseMove(FightMenu menu, int movementLeft);
    /// <summary>The aim menu on one candidate.</summary>
    AimKey ChooseAim(FightMenu menu, AimView view);
    /// <summary>Manual (0x155F5), once per cursor position; the default leaves at once (Exit).</summary>
    ManualInput ChooseManual(FightMenu menu, ManualView view) => ManualInput.Exit;
    /// <summary>The flee question (moving off the map).</summary>
    bool ConfirmFlee(FightMenu menu);
    /// <summary>The attack-ally question (0x15193).</summary>
    bool ConfirmAttackAlly(FightMenu menu, EclCharacter ally);
    /// <summary>The spell list (0x239D6): a spell id from <paramref name="castable"/>, or null to go back.</summary>
    int? ChooseSpell(FightMenu menu, IReadOnlyList<int> castable);
    /// <summary>The spell's aim picked nothing: abort the spell (yes: it is lost; no: aim again; 0x27EF2).</summary>
    bool ConfirmAbortSpell(FightMenu menu) => true;
    /// <summary>A message (<paramref name="who"/> is the creature it names, if any).</summary>
    void Notice(FightNotice notice, EclCharacter? who) { }
    /// <summary>The end-of-round "continue battle" question (0xA087).</summary>
    bool ContinueBattle() => false;
}

/// <summary>
/// The character screens the menu opens: View (0x21AED) and Use (0x21F32), read in combat-menu.md "View / Use"
/// (<see cref="FightItemScreens"/>). Each returns the "done"
/// flag the screen reports (an action that used the turn).
/// </summary>
public interface IFightItemScreens
{
    bool View(Fight fight, EclCharacter c) => false;
    bool Use(Fight fight, EclCharacter c) => false;
    /// <summary>The same screens opened from the combat menu: an item's spell aims through the menu's aim
    /// (<see cref="FightMenu.PickForItem"/>).</summary>
    bool View(Fight fight, EclCharacter c, FightMenu menu) => View(fight, c);
    bool Use(Fight fight, EclCharacter c, FightMenu menu) => Use(fight, c);
}

/// <summary>Screens that do nothing.</summary>
public sealed class NoFightItemScreens : IFightItemScreens
{
    public static readonly NoFightItemScreens Instance = new();
}

/// <summary>
/// The player's combat menu for one creature's turn (GAME.OVR 0x9B21 and the routines it calls; docs/re/combat-menu.md),
/// headless: it asks <see cref="IFightMenuChooser"/> wherever the program reads a key and acts through
/// <see cref="Fight"/> and its seams (<see cref="Fight.Map"/>, <see cref="Fight.Moves"/>, <see cref="Fight.Spells"/>).
/// The menu itself draws no random numbers.
/// </summary>
public sealed partial class FightMenu
{
    /// <summary>VM cells: no magic here ($49E5, word [DS:49D2]+0x1CA), the party attacked an ally ($6E33).</summary>
    public const ushort NoMagicCell = 0x49E5, AttackedAlliesCell = 0x6E33;
    /// <summary>Curse's: no magic $4BE5 (word [DS:4FB2]+0x1CA, read by <c>tpov_0057:0788</c>), attacked an ally $7F33
    /// (word [DS:4FB6]+0x666, written by <c>tpov_008d:2f1f</c>; the fight start clears it).</summary>
    public const ushort CotabNoMagicCell = 0x4BE5, CotabAttackedAlliesCell = 0x7F33;
    /// <summary>CoK <c>tpov_0088:2f12</c>: the NPC byte value the attack-ally answer leaves on its side: a member an effect took over
    /// (<see cref="EffectHandlers.AnimatedMember"/>).</summary>
    public const byte CokAllyKept = 0xB3;
    /// <summary>Creature bytes: memorised spells 0x17–0x2B, item count 0xC7.</summary>
    public static readonly CreatureRef SpellsFirst = CreatureField.SpellsMemorised,
        SpellsLast = CreatureField.SpellsMemorised + 20,
        ItemCount = CreatureField.ItemCount;
    /// <summary>Trigger classes of the target check 0x13880 (1 on the defender, 0 on the attacker).</summary>
    public const int TriggerTargetDefender = 1, TriggerTargetAttacker = 0;
    /// <summary>Aim's search range (0x15AFF) and the "from the weapon" range argument.</summary>
    public const int AimSearchRange = 0x7F, RangeFromWeapon = 0xFF;

    /// <summary>Step offsets of the 8 directions (0 N, clockwise; y grows downwards), as the combat map uses them.</summary>
    public static readonly (int Dx, int Dy)[] Steps = [(0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1)];

    public FightMenu(Fight fight, EclCharacter creature, IFightMenuChooser chooser, IFightController? ai = null,
        IFightItemScreens? screens = null, TurnUndeadTable? turnTable = null)
    {
        Fight = fight;
        Creature = creature;
        Chooser = chooser;
        Ai = ai ?? new EndActionsController();
        Screens = screens ?? NoFightItemScreens.Instance;
        TurnTable = turnTable;
    }

    public Fight Fight { get; }
    public EclCharacter Creature { get; }
    public IFightMenuChooser Chooser { get; }
    /// <summary>The AI that acts after Quick (0xABCF).</summary>
    public IFightController Ai { get; }
    public IFightItemScreens Screens { get; }
    public TurnUndeadTable? TurnTable { get; }
    public CombatRecord Record => Fight.Record(Creature);
    /// <summary>QoL WEAPON SETS (user s86; docs/qol-plan.md "Melee and missile weapons"): null = off, the original menu.
    /// On: FIRE after Aim; Aim and a move into an enemy with a missile weapon in hand next to an enemy ready the melee
    /// set first.</summary>
    public WeaponSets? WeaponSets { get; init; }
    /// <summary>Alt-X works (the program's debugging switch, set from its command line). Off = the original's normal play.</summary>
    public bool CheatEnabled { get; init; }
    /// <summary>DS:49E2: game speed (0 fastest … 9), changed by Speed.</summary>
    public byte GameSpeed { get; set; }
    /// <summary>Choices the chooser made that the program would not accept (hidden entries); each is asked again.</summary>
    public int Rejected { get; private set; }

    private const int MaxRejected = 1000;

    private void Notice(FightNotice n, EclCharacter? who = null) => Chooser.Notice(n, who);

    /// <summary>The fight runs Curse's program (<see cref="FightProgram.Cotab"/>): Curse's turn menu
    /// (<c>tpov_0057:03ec</c> and its routines; docs/re/cotab-fight.md "The turn menu").</summary>
    private bool Cotab => Fight.Program == FightProgram.Cotab;

    // ---- 0x9B21 -----------------------------------------------------------------------------------------------------

    /// <summary>
    /// 0x9B21: out of play → actions end. A spell begun earlier (+0 &gt; 0): +0 = 0 (0x9B59, before the cast, so the
    /// caster caught in its own area spell loses nothing: no lost-spell line, no second copy removed), cast now
    /// (0x27C38: aimed now, <see cref="IFightSpells.ContinueCasting"/>), actions end.
    /// Else menu loop until an action reports done; each display runs trigger 0x0F first (0x9E7D).
    /// </summary>
    /// <summary>The spell begun earlier that <see cref="Run"/> is casting now (0x9B21 passes it to 0x27C38 with +0
    /// already cleared), for the chooser's cast message before the aim; 0 otherwise.</summary>
    public int BegunSpell { get; private set; }

    public void Run()
    {
        if (Fight.Pod)
        {
            PodRun(); // PoD tpov_005f:09c4 (FightMenu.Pod.cs)
            return;
        }
        var c = Creature;
        if (c[FightRules.InPlay] == 0)
        {
            Fight.EndActions(c);
            return;
        }
        var rec = Record;
        if (rec[CombatRecord.SpellCast] > 0)
        {
            // 0x9B4B–0x9B59: the spell taken from +0 and +0 cleared before 0x27C38 (the AI's 0xACEE does not clear it).
            int begun = rec[CombatRecord.SpellCast];
            rec[CombatRecord.SpellCast] = 0;
            BegunSpell = begun;
            try
            {
                CastNow(begun, true);
            }
            finally
            {
                BegunSpell = 0;
            }
            Fight.EndActions(c);
            return;
        }
        bool done = false;
        while (!done)
        {
            // 0x9E6D runs trigger 0x0F at every display; Curse's :0788 none (its turn :0281 runs it once).
            if (!Cotab)
                Fight.Effects.Trigger(FightRules.TriggerActionStart, c, Fight.State);
            var entries = Entries();
            FightCommand cmd;
            while (!Accepted(cmd = Chooser.Choose(this, entries), entries))
                if (Reject())
                    return;
            done = Perform(cmd);
        }
    }

    private bool Reject()
    {
        if (++Rejected < MaxRejected)
            return false;
        Fight.Diagnostics.Add($"menu chooser kept choosing hidden entries for {Creature.Name}; actions ended");
        Fight.EndActions(Creature);
        return true;
    }

    /// <summary>A step command is taken in Curse's program and in SotSB's: DOS SotSB's menu never returns one (the
    /// cursor keys are read again), but the Amiga's turn menu <c>h0:4080</c> does (the cursor
    /// keys, keypad 1–4 / 6–9 and a click on the map round the mover, <c>h0:3f58</c> → Move <c>h0:43d4</c> with the key;
    /// docs/re/sotsb-g9-gate.md, s164); the front end sends one only under the Amiga keys.</summary>
    internal bool Accepted(FightCommand cmd, IReadOnlyList<FightCommand> entries) =>
        StepDirection(cmd) is null ? (cmd >= FightCommand.ToggleQuickMagic && cmd < FightCommand.Guard) || entries.Contains(cmd) : Cotab;

    /// <summary>The direction (0 N, clockwise) of a <see cref="FightCommand.StepNorth"/>… command, else null.</summary>
    public static int? StepDirection(FightCommand cmd) =>
        cmd is >= FightCommand.StepNorth and <= FightCommand.StepNorthWest ? cmd - FightCommand.StepNorth : null;

    /// <summary>The step command in direction <paramref name="direction"/> (0 N, clockwise).</summary>
    public static FightCommand Step(int direction) => FightCommand.StepNorth + (direction & 7);

    /// <summary>
    /// Curse's menu keys (<c>tpov_0057:0788</c> with the menu routine <c>tpov_0104:03d8</c>, then the dispatch of
    /// <c>:03ec</c> on the extended-key flag DS:72AF): what a key the menu routine returns does, or null when the
    /// program reads again or does nothing. Not extended: the hotkey of a shown entry (the routine returns no other
    /// letter; Return gives the lit entry's) or space. Extended (the routine's set CS:0x748 keeps 0x10, 0x13, 0x2D,
    /// 0x32 and the cursor keys, the rest becomes 0 and is read again): the cursor keys (0x48 N, 0x49 NE, 0x4D E,
    /// 0x51 SE, 0x50 S, 0x4F SW, 0x4B W, 0x47 NW) step, Alt-M (0x32) toggles quick magic, Alt-Q (0x10), Alt-X (0x2D),
    /// Alt-R (0x13: nothing). The menu routine gives the digits 1–9 and the backslash as extended keys through DS:279F (1 End,
    /// 2 Down, 3 PgDn, 4 Left, 5 space, 6 Right, 7 Home, 8 Up, 9 PgUp; the backslash 0x37): so '2' is a step south, not
    /// PoR's Alt-M, and '5' and the backslash are read again.
    /// </summary>
    public static FightCommand? CotabMenuKey(byte key, bool extended, IReadOnlyList<FightCommand> entries)
    {
        if (!extended)
            return key == 0x20 ? FightCommand.PartyToManual
                : entries.Where(e => e < FightCommand.ToggleQuickMagic && e != FightCommand.Fire)
                    .Select(e => (FightCommand?)e).FirstOrDefault(e => e.ToString()![0] == key);
        if (CotabStepKey(key) is int d)
            return Step(d);
        return key switch
        {
            0x32 => FightCommand.ToggleQuickMagic,
            0x10 => FightCommand.AllQuick,
            0x2D => FightCommand.GodsIntervene,
            0x13 => FightCommand.AltR,
            _ => null,
        };
    }

    /// <summary>
    /// Curse's menu routine (<c>tpov_0104:03d8</c> with "extended keys allowed", as the fight menu and Move call it) on
    /// one BIOS key (ReadKey's character, then its scan code for an extended key): the key it returns and its extended
    /// flag (DS:72AF), before any hotkey test. An extended key gives its scan code; the digits 1–9 and the backslash
    /// become extended keys through DS:279F (1 0x4F End, 2 0x50 Down, 3 0x51 PgDn, 4 0x4B Left, 5 0x20, 6 0x4D Right,
    /// 7 0x47 Home, 8 0x48 Up, 9 0x49 PgUp; backslash 0x37); a letter is upper-cased. Escape (0), Return (the lit
    /// entry's letter) and ',' / '.' (the lit entry moves) are the routine's own and not mapped here. Run under
    /// emulation (<c>cotab_menu_oracle.py</c> "keys").
    /// </summary>
    public static (byte Key, bool Extended) CotabMenuRead(byte ascii, byte scan)
    {
        if (ascii == 0)
            return (scan, true);
        if (ascii is >= (byte)'1' and <= (byte)'9')
            return (CotabDigitKeys[ascii - '1'], true);
        if (ascii == '\\')
            return (0x37, true);
        return (ascii is >= (byte)'a' and <= (byte)'z' ? (byte)(ascii - 0x20) : ascii, false);
    }

    /// <summary>DS:279F + '1'..'9': the scan codes Curse's menu routine gives the digits.</summary>
    private static readonly byte[] CotabDigitKeys = [0x4F, 0x50, 0x51, 0x4B, 0x20, 0x4D, 0x47, 0x48, 0x49];

    /// <summary>Curse's Move (<c>tpov_0057:0b26</c>): the scan code of a direction key → 0–7 (0 N, clockwise), else null.</summary>
    public static int? CotabStepKey(byte key) => key switch
    {
        0x48 => 0, 0x49 => 1, 0x4D => 2, 0x51 => 3, 0x50 => 4, 0x4F => 5, 0x4B => 6, 0x47 => 7, _ => null,
    };

    /// <summary>
    /// The shell's line (PoD's DS:2F8C order on every game): Move when +6 &gt; 0; Aim (FIRE after it with option WEAPON
    /// SETS); Use when the item count 0xC7 &gt; 0; Cast when a memorised byte is non-zero, +1 ≠ 0 and the no-magic cell
    /// is 0; Turn by the game's rule; Guard when no ranged weapon is readied or a throwable one is; Quick; Delay; Bandage
    /// when a party member is dying (0xA806); View; Speed; End. Each condition is the program's: the main menu 0x9E6D
    /// (Curse <c>:0788</c>, SotSB <c>tpov_0089:0d63</c>) for Move … Turn, the Done menu 0xA64C for Guard and Bandage.
    /// Pools of Darkness: <see cref="PodEntries"/> (its own tests, the same line).
    /// </summary>
    public IReadOnlyList<FightCommand> Entries()
    {
        if (Fight.Pod)
            return [.. PodEntries().Select(PodCommand)];
        var c = Creature;
        var rec = Record;
        var e = new List<FightCommand>();
        // Curse (:0788): the memorised spells over the whole field (0x1E–0x71, 84 slots; DS:4FB2 the zone); Turn when
        // the cleric level 0x109 > 0 or the old cleric level 0x111 > 0 with the second class past the first
        // (tpov_00fe:13d1), and +0x11 = 0.
        // SotSB (tpov_0089:0d63): slots 0..0x4A (75); no Turn (SotSB has no turning).
        int spellSlots = Sotsb ? SotsbSpellSlotsLast : Fight.Cok ? CokSpellSlotsLast : Fight.Gtsf ? MonsterAi.GtsfSpellsEnd - 1 : Cotab ? 83 : SpellsLast.Index - SpellsFirst.Index;
        if (rec[CombatRecord.Movement] > 0)
            e.Add(FightCommand.Move);
        e.Add(FightCommand.Aim);
        if (WeaponSets is { } sets && sets.FireOffered(Fight, c))
            e.Add(FightCommand.Fire); // ours, option WEAPON SETS
        if (c[ItemCount] > 0)
            e.Add(FightCommand.Use);
        bool spells = false;
        for (int i = 0; i <= spellSlots; i++)
            if (c[SpellsFirst + i] > 0)
                spells = true;
        if (Fight.Dkk && !DkkRecord.HasCaster(c.Record))
            spells = false; // DKoK tpov_004b:0ccc: no caster part, no Cast
        if (spells && rec[CombatRecord.CastAllowed] != 0 && Fight.Memory.Read(Cotab ? CotabNoMagicCell : NoMagicCell) == 0)
            e.Add(FightCommand.Cast);
        bool turns = Fight.Dkk ? DkkTurnUndead.Turns(c) : Fight.Gtsf ? TurnUndead.TurnsGtsf(c) : Cotab
            ? (sbyte)c[TurnUndead.ClericLevel] > 0 ||
              (sbyte)c[CreatureField.LevelsOld] > 0 && EclMemory.CotabSecondClassActive(c) != 0
            : PorKnights.TurnLevel(c) > 0; // a cleric, or ours: a paladin above level 2
        if (turns && (Fight.Cok ? CokTurnOffered(Fight, rec) : rec[CombatRecord.TriedTurning] == 0) && !Sotsb) // CoK tpov_0058:08d5 (Fight.CokMenu.cs)
            e.Add(FightCommand.Turn);
        if (Fight.Cok && CokYellOffered(Fight, c)) // CoK tpov_0058:08d5 (Fight.CokMenu.cs)
            e.Add(FightCommand.Yell);
        if (!FightRules.HasRangedWeapon(c, Fight.Items) || FightRules.HasThrowableWeapon(c, Fight.Items))
            e.Add(FightCommand.Guard);
        e.Add(FightCommand.Quick);
        e.Add(FightCommand.Delay);
        if (Bandage(Fight, false) is not null)
            e.Add(FightCommand.Bandage);
        e.Add(FightCommand.View);
        e.Add(FightCommand.Speed);
        e.Add(FightCommand.End);
        return e;
    }

    /// <summary>
    /// 0x1638E with the start word (ParamStr(1) equal to its copy at GAME.OVR 0x16374, the hall's J word; read whole
    /// s51, every branch): after its message (0x1637A, START 0x2233), in list order every hostile creature (0x10E = 1)
    /// gets in play 0 and status 6 and its slot's icon size 0 (DS:5F2A + 4 × slot; no grid rebuild, no body, no body
    /// sound: not 0x3154B; a creature with no slot is skipped there, where the program zeroes the slot count: an
    /// original bug fixed, s51, <see cref="CombatMap.ClearIconSize"/>), and every creature's actions end (START 0x31D7, its result unused); then the view is
    /// redrawn in place (0x310D0(view x + 3, view y + 3, 255, 8): drawing only). A hostile party member (charmed) is
    /// treated the same. Called by Alt-X in the menu and by X in the AI's key check (0xBB81). Oracle:
    /// <c>por_altx_oracle.py</c> (AltXProgramTests).
    /// </summary>
    public static void GodsIntervene(Fight fight)
    {
        foreach (var x in fight.List)
        {
            if (x[FightRules.Hostile] == 1)
            {
                x[FightRules.InPlay] = 0;
                x[FightRules.Status] = (byte)CreatureStatus.Dead;
                fight.Map?.ClearIconSize(x);
            }
            fight.EndActions(x);
        }
    }

    /// <summary>The Dark Queen's test for it (0x28D4B): the third start word is the program's, in capitals or not (0x0564C).</summary>
    public static bool DqkGodsAllowed(string? tail, string? word) =>
        word is { Length: > 0 } && string.Equals(CotabTitle.ParamStr(tail, 3), word, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// [Test seam] Replaces the sub-routine a main-menu command calls (Move 0xA1E6, View 0x21AED, Aim 0x15D53, Use
    /// 0x21F32, Cast 0x14C0F, Turn 0x13965; Guard, Delay, Bandage, Speed and End stand for the Done menu 0xA64C the
    /// programs called there), as the oracle's traps do: returns its "done" (Turn's is not
    /// read). What <see cref="Perform"/> does around the call (the recalculation after View / Use, Turn's end of
    /// actions) still runs.
    /// </summary>
    internal Func<FightCommand, bool>? SubRoutine { get; set; }

    /// <summary>Runs one command of the main menu (0x9BA1–0x9DC0). Returns "done".</summary>
    public bool Perform(FightCommand cmd)
    {
        var c = Creature;
        var sub = SubRoutine;
        if (StepDirection(cmd) is int step)
            return sub?.Invoke(cmd) ?? MoveCotab(step); // Curse :03ec: a cursor key → :0b26 with the key
        switch (cmd)
        {
            case FightCommand.Move:
                return sub?.Invoke(cmd) ?? Move();
            case FightCommand.View:
            {
                bool done = sub?.Invoke(cmd) ?? Screens.View(Fight, c, this);
                FightRules.RecalcAttacksLeft(c, Record, Fight.Items, Fight.State, Fight.Effects, Cotab);
                return done;
            }
            case FightCommand.Aim:
                if (sub is null)
                    MeleeSetIfCornered();
                return sub?.Invoke(cmd) ?? Aim();
            case FightCommand.Fire:
                // Ours (option WEAPON SETS): the missile set readied through Ready 0x2250A (free, as the original's
                // in-fight Ready), attacks left 0x1351E, then the menu's Aim. A refusal ("It's Cursed", "Wrong Class")
                // leaves everything as it was and the menu comes back.
                if (WeaponSets is not { } ws || !ws.ReadyMissile(Fight, c))
                    return false;
                return Aim();
            case FightCommand.Use:
            {
                bool done = sub?.Invoke(cmd) ?? Screens.Use(Fight, c, this);
                FightRules.RecalcAttacksLeft(c, Record, Fight.Items, Fight.State, Fight.Effects, Cotab);
                return done;
            }
            case FightCommand.Cast:
                return sub?.Invoke(cmd) ?? Cast();
            case FightCommand.Yell: // CoK tpov_0058:0573 'Y': tpov_00db:0023, then the end of actions tpov_00e6:2964
                Fight.CokYell(c);
                Fight.EndActions(c);
                return true;
            case FightCommand.Turn:
                if (sub is not null)
                    sub(cmd);
                else if (Fight.Pod)
                    PodTurnUndead.Run(Fight, c, Fight.PodTurn); // PoD tpov_005f:0b14 → tpov_00a1:10d8
                else if (Fight.Cok)
                    CokTurnUndead.Run(Fight, c, Fight.CokTurn); // CoK tpov_0058:08d5 → tpov_0088:12b7
                else
                    TurnUndead.Run(Fight, c, TurnTable, Notice);
                Fight.EndActions(c);
                return true;
            case FightCommand.Quick:
                MakeQuick(Fight, c);
                Ai.Act(Fight, c, true);
                return true;
            case FightCommand.Guard:
                if (sub is not null)
                    return sub(cmd);
                Fight.Guard(c); // its message through Fight.Guarded (START 0x3226)
                return true;
            case FightCommand.Delay:
                if (sub is not null)
                    return sub(cmd);
                Fight.Delay(c);
                return true;
            case FightCommand.Bandage:
                if (sub is not null)
                    return sub(cmd);
                if (Bandage(Fight, true) is { } b)
                    Notice(FightNotice.Bandaged, b);
                Fight.EndActions(c);
                return true;
            case FightCommand.Speed:
                if (sub is not null)
                    return sub(cmd);
                SpeedMenu();
                return false;
            case FightCommand.End:
                if (sub is not null)
                    return sub(cmd);
                Fight.EndActions(c); // the Done menu's Quit
                return true;
            case FightCommand.ToggleQuickMagic:
                Fight.State.QuickMagic = !Fight.State.QuickMagic;
                Notice(Fight.State.QuickMagic ? FightNotice.MagicOn : FightNotice.MagicOff);
                return false;
            case FightCommand.PartyToManual:
                foreach (var x in Fight.List)
                    if (x[CombatRules.Npc] < 0x80)
                        x[CombatRules.AutoCombat] = 0;
                return false;
            case FightCommand.AllQuick:
                Record.InitiativeValue = 20;
                foreach (var x in Fight.List)
                    MakeQuick(Fight, x);
                return true;
            case FightCommand.GodsIntervene:
                if (sub is not null && Cotab)
                {
                    // The test seam stands for tpov_008d:48d9 (Curse's menu oracle): its result is "it worked".
                    if (sub(cmd))
                        return true;
                    Notice(FightNotice.DoesNotWork);
                    return false;
                }
                if (!CheatEnabled)
                {
                    Notice(FightNotice.DoesNotWork);
                    return false;
                }
                Notice(FightNotice.GodsIntervene);
                GodsIntervene(Fight);
                return true;
            default: // Alt-R: accepted, nothing happens
                return false;
        }
    }

    // ---- Speed (the Done menu 0xA64C's Speed, on the line) ------------------------------------------------------

    /// <summary>0xA8FD: Slower (shown when DS:49E2 &lt; 9) adds 1, Faster (when &gt; 0) subtracts 1, until Exit.</summary>
    private void SpeedMenu()
    {
        while (true)
        {
            var e = new List<SpeedCommand>();
            if (GameSpeed < 9)
                e.Add(SpeedCommand.Slower);
            if (GameSpeed > 0)
                e.Add(SpeedCommand.Faster);
            e.Add(SpeedCommand.Exit);
            var cmd = Chooser.ChooseSpeed(this, GameSpeed, e);
            if (!e.Contains(cmd))
            {
                if (Reject())
                    return;
                continue;
            }
            if (cmd == SpeedCommand.Slower)
                GameSpeed++;
            else if (cmd == SpeedCommand.Faster)
                GameSpeed--;
            else
                return;
        }
    }

    /// <summary>
    /// 0xA806: the first creature in list order with combat record +0x13 = 0, hostile 0 and status 5 (dying). With
    /// <paramref name="bandage"/> it becomes unconscious (status 4) and its dying count +0x0E = 0. Null when none.
    /// </summary>
    public static EclCharacter? Bandage(Fight fight, bool bandage)
    {
        EclCharacter? first = null;
        foreach (var x in fight.List)
        {
            if (fight.Record(x)[CombatRecord.NotParty] != 0 || x[FightRules.Hostile] != 0 ||
                x[FightRules.Status] != (byte)CreatureStatus.Dying)
                continue;
            if (first is null)
            {
                first = x;
                if (bandage)
                {
                    x[FightRules.Status] = (byte)CreatureStatus.Unconscious;
                    fight.Record(x)[CombatRecord.Dying] = 0;
                }
            }
        }
        return first;
    }

    /// <summary>0xAA32: computer-controlled from now on (0x10F = 1); a remembered target (+0x0A) on its own side is forgotten.</summary>
    public static void MakeQuick(Fight fight, EclCharacter c)
    {
        c[CombatRules.AutoCombat] = 1;
        var rec = fight.Record(c);
        if (rec.Other is { } o && o[FightRules.Hostile] == c[FightRules.Hostile])
            rec.Other = null;
    }

    // ---- Move (0xA1E6) ---------------------------------------------------------------------------------------------

    /// <summary>
    /// 0xA1E6: while movement +6 &gt; 1 and the last key was not Return / Escape: a direction faces that way (+9) and
    /// looks at the square there: a creature → attack it (<see cref="AttackByMove"/>); off the map → the flee question,
    /// yes → flee (<see cref="IFightMoves.Step"/> off the edge, 0x13465 always ends the actions, done); else a step
    /// (<see cref="IFightMoves.Step"/>: 0x130AD, 0x12F0D, the terrain effects 0x2B9D1), "blocked" when it can't; a
    /// creature out of play or helpless after it ends its actions. Escape undoes the move: +6 and facing restored and the
    /// creature put back (0x317E1; done when it can't be). At the end +6 &lt; 2 becomes 0. Returns "done".
    /// </summary>
    public bool Move() => Cotab ? MoveCotab(null) : MovePor();

    private bool MovePor()
    {
        var c = Creature;
        var rec = Record;
        byte savedMove = rec[CombatRecord.Movement], savedFacing = rec[CombatRecord.Facing];
        var map = Fight.Map;
        var start = map?.Position(c);
        bool done = false;
        var key = new MoveInput(8);
        while (rec[CombatRecord.Movement] > 1 && key != MoveInput.Return && key != MoveInput.Escape)
        {
            key = Chooser.ChooseMove(this, rec[CombatRecord.Movement] >> 1);
            if (key == MoveInput.Undo)
            {
                // The shell's UNDO (standard, step 18b merge step 10): the move undone as by Escape, the prompt again.
                done = UndoMove(savedMove, savedFacing, start);
                if (done)
                    break;
                continue;
            }
            if (key == MoveInput.Escape)
            {
                rec[CombatRecord.Movement] = savedMove;
                // 0x317E1 puts it back; done when that fails. With no combat map nothing moved: not done.
                done = map is not null && start is { } s && !map.Place(c, s.X, s.Y);
                rec[CombatRecord.Facing] = savedFacing;
                continue;
            }
            if (!key.IsDirection)
                continue;
            int dir = key.Direction;
            rec[CombatRecord.Facing] = (byte)dir;
            EclCharacter? occupant = null;
            bool offMap = false;
            if (map is not null)
            {
                var (x, y) = map.Position(c);
                int tx = x + Steps[dir].Dx, ty = y + Steps[dir].Dy;
                occupant = map.At(tx, ty);
                offMap = occupant is null && map.IsOffMap(tx, ty);
            }
            if (occupant is not null && !ReferenceEquals(occupant, c))
                AttackByMove(occupant, ref done);
            else if (offMap)
            {
                if (Chooser.ConfirmFlee(this))
                {
                    Fight.Moves.Step(Fight, c, dir);
                    Fight.EndActions(c);
                    done = true;
                }
                else
                    done = false;
            }
            else
            {
                // 0xA45B–0xA50F: only the terrain cost test before the step shows the message (0xA487); once the
                // step is taken (0x130AD, 0x12F0D, 0x2B9D1) the helpless test (START 0x1713) runs whether or not
                // 0x12F0D moved (it fails silently for want of movement, +6 = 0). s52: Core had shown the message for
                // that failure too and skipped the helpless test, so a creature made helpless by a free attack kept
                // its turn.
                var r = Fight.Moves.Step(Fight, c, dir);
                if (r is StepResult.Blocked)
                    Notice(FightNotice.Blocked);
                else if (c[FightRules.InPlay] == 0 || FightRules.IsHelpless(c))
                {
                    Fight.EndActions(c);
                    done = true;
                }
            }
        }
        if (rec[CombatRecord.Movement] < 2)
            rec[CombatRecord.Movement] = 0;
        return done;
    }

    /// <summary>
    /// Curse's Move (<c>tpov_0057:0b26</c>, docs/re/cotab-fight.md "The turn menu"), entered with a key: a cursor key
    /// from the menu (<paramref name="first"/> = its direction) is taken as the first key, the menu's M (key 0x20)
    /// reads one. PoR's loop otherwise (while +6 &gt; 1 and the last key was not Return / Escape; Escape undoes the move,
    /// at the end +6 &lt; 2 becomes 0), with Curse's step: the creature faces the direction (+9,
    /// <c>tpov_0121:0b3f</c>); the square there (<see cref="IFightMap.Look"/>, Curse's probe <c>tpov_0121:0d04</c>):
    /// a creature → <see cref="AttackByMove"/> (<c>:0f03</c>, PoR's with Curse offsets); ground 0 → the flee question,
    /// yes: done = the flee (<c>tpov_008d:0d1b</c>, PoR's 0x13465), no: not done; else the cost test is Curse's:
    /// the terrain's cost byte (DS:26A4 + 4 × ground) × 3 for a diagonal (odd direction), × 2 otherwise (a byte, so it
    /// wraps), 0xFF when the byte is 0xFF; more than +6 → "can't go there", else the step. Curse's step is
    /// <c>tpov_008d:0954</c> (free attacks), <c>:0748</c> (the move, only while +6 ≠ 0) and <c>tpov_00e3:0e47(1)</c>
    /// (terrain): <see cref="IFightMoves.StepCotab"/>. A creature out of play or helpless (<c>tpov_00ed:0bdb</c>) after it
    /// ends its actions, done. Returns "done".
    /// </summary>
    private bool MoveCotab(int? first)
    {
        var c = Creature;
        var rec = Record;
        byte savedMove = rec[CombatRecord.Movement], savedFacing = rec[CombatRecord.Facing];
        var map = Fight.Map;
        var start = map?.Position(c);
        bool done = false;
        var read = new MoveInput(8); // :0b26's key 0x20: read one
        var key = first is int d ? new MoveInput(d) : read;
        // SotSB (tpov_0089:1194): no movement test (the prompt stays until Return, Escape or D, or a step ends the
        // turn); a step the movement cannot pay is refused with its message as in Curse.
        // CoK (tpov_0058:0d9c) is SotSB's loop: ends on Escape (0), Return, 'D' or done; Escape's restore is the nested
        // tpov_0058:0cad (SotSB tpov_0089:10a0), UndoMove.
        while ((Sotsb || Fight.Cok ? !done : rec[CombatRecord.Movement] > 1) && key != MoveInput.Return && key != MoveInput.Escape)
        {
            if (key == read)
                key = Chooser.ChooseMove(this, rec[CombatRecord.Movement] >> 1);
            if (key == MoveInput.Escape || key == MoveInput.Undo)
            {
                done = UndoMove(savedMove, savedFacing, start);
                if (key == MoveInput.Undo && !done)
                    key = read; // the shell's UNDO (the Amiga SotSB's U, h0:4724): undone, the prompt again
                else if (key == MoveInput.Undo)
                    break;
                continue;
            }
            if (key.IsDirection)
                StepCotab(key.Direction, ref done);
            if (key != MoveInput.Return)
                key = read;
        }
        if (rec[CombatRecord.Movement] < 2)
            rec[CombatRecord.Movement] = 0;
        return done;
    }

    /// <summary>
    /// The Move's undo on Escape (Curse <c>tpov_0057:0b26</c>'s; SotSB <c>tpov_0089:10a0</c>, PoD <c>tpov_005f:111a</c>
    /// nested in the Move): the movement (+6, PoD +5) as it was when the Move began; the creature put back on its square
    /// then (Curse <c>tpov_0121:115a</c>; PoD: its icon taken off <c>tpov_0135:067c</c>, put back
    /// <c>tpov_0135:122b</c>(creature, x, y, 0), the view on the square <c>tpov_0135:0a4d</c>), "done" when it cannot
    /// stand there; the facing (+9, PoD +8) as it was. PoD's also sets the step key [bp−7] to 8 (no step). Returns "done".
    /// </summary>
    internal bool UndoMove(byte savedMove, byte savedFacing, (int X, int Y)? start)
    {
        var rec = Record;
        var map = Fight.Map;
        rec[CombatRecord.Movement] = savedMove;
        bool done = map is not null && start is { } s && !map.Place(Creature, s.X, s.Y);
        rec[CombatRecord.Facing] = Fight.DqkFacing(Creature, savedFacing);
        return done;
    }

    private void StepCotab(int dir, ref bool done)
    {
        var c = Creature;
        var rec = Record;
        var map = Fight.Map;
        rec[CombatRecord.Facing] = Fight.DqkFacing(c, dir); // tpov_0121:0b3f (the rest of it draws)
        var (ground, occupant) = map is null ? ((byte)1, null) : map.Look(c, dir);
        if (occupant is not null)
        {
            if (AttackByMoveSeam is { } seam)
            {
                if (seam(occupant) is bool r)
                    done = r;
            }
            else
                AttackByMove(occupant, ref done);
            return;
        }
        if (ground == 0)
        {
            // tpov_008d:0d1b (PoR's 0x13465) ends the actions on every path and returns that routine's 1: done
            // whether or not the creature got away.
            done = false;
            if (Fight.GtsfFleesUnasked || Chooser.ConfirmFlee(this))
            {
                Fight.GtsfFleeDirection = dir;
                Fight.Moves.Flee(Fight, c);
                Fight.EndActions(c);
                done = true;
            }
            return;
        }
        byte raw = map?.MoveCost(ground) ?? 1;
        byte cost = raw == 0xFF ? (byte)0xFF : (byte)(raw * ((dir & 1) != 0 ? 3 : 2));
        if (rec[CombatRecord.Movement] < cost)
        {
            Notice(FightNotice.Blocked);
            return;
        }
        Fight.Moves.StepCotab(Fight, c, dir);
        if (c[FightRules.InPlay] == 0 || FightRules.IsHelpless(c))
        {
            Fight.EndActions(c);
            done = true;
        }
    }

    /// <summary>[Test seam] Replaces Curse's attack by moving (<c>:0f03</c>) as the move oracle's trap does: returns its
    /// "done", or null when it leaves "done" as it was.</summary>
    internal Func<EclCharacter, bool?>? AttackByMoveSeam { get; set; }

    /// <summary>[Test seam] Replaces the sweep test of <see cref="AttackByMove"/> (CoK <c>tpov_0088:0fce</c>) as the attack
    /// oracle's trap does.</summary>
    internal Func<EclCharacter, bool>? SweepSeam { get; set; }

    /// <summary>
    /// 0xA54C: attack the creature moved into. A ranged weapon that is not throwable can't ("not with that weapon").
    /// Else the attack-ally check; then +0x0A = the defender, the sweep when it applies (done), else the note-direction
    /// + MakeAttack pair with no ammunition (done = actions over). <paramref name="done"/> is left alone otherwise.
    /// </summary>
    public void AttackByMove(EclCharacter defender, ref bool done)
    {
        var c = Creature;
        if (WeaponSets is { } ws && WeaponSets.MissileInHand(Fight.Items, c))
            ws.ReadyMelee(Fight, c); // ours, option WEAPON SETS: the melee set for a move into an enemy
        if (FightRules.HasRangedWeapon(c, Fight.Items) && !FightRules.HasThrowableWeapon(c, Fight.Items))
        {
            if (Fight.DqkUnderWater || Fight.GtsfUnderWater)
                Notice(FightNotice.DqkCannotUseUnderwater); // 0x239A3 says both
            Notice(FightNotice.NotWithThatWeapon);
            return;
        }
        if (!CanAttack(defender))
            return;
        Record.Other = defender;
        if (SweepSeam?.Invoke(defender) ?? SweepAttack.Try(Fight, c, defender, Notice))
        {
            done = true;
            return;
        }
        done = Fight.Attack(c, defender).ActionsDone;
    }

    /// <summary>
    /// 0x15193: a defender whose enemy side (START 0x2F57) is the attacker's hostile byte is attacked without a
    /// question, and so is anyone when the attacker is computer-controlled (its 0x10F ≠ 0); else the question first;
    /// yes: VM $6E33 = 1 (DS:6DE2 = 1 too, a byte nothing reads), every okay NPC (status 0, 0x84 &gt; 0x7F) becomes
    /// hostile and forgets its target, the teams are counted again. Run under emulation (AiTurnProgramTests; combat-menu.md "Attack-ally check"): the program
    /// tests the attacker's 0x10F, not the defender's (Core had attacked a Quick ally without the question).
    /// CoK (<c>tpov_0088:2f12</c>, CokAllyProgramTests): the same on CoK offsets, save that a record whose NPC byte
    /// (+0xE7) is <see cref="CokAllyKept"/> is not turned.
    /// </summary>
    public bool CanAttack(EclCharacter defender)
    {
        if (Fight.Pod) // PoD tpov_00a1:2a57 from the move-attack tpov_005f:1530 (Fight.PodAttack.cs)
            return Fight.PodCanAttack(Creature, defender, () => Chooser.ConfirmAttackAlly(this, defender));
        if (Fight.Sotsb) // tpov_00c9:2b73, also called by the move-attack tpov_0089:1515 (FightMenu.SotsbTarget.cs)
            return SotsbCanAttack(defender);
        var c = Creature;
        if (FightSearch.EnemySide(defender) == c[FightRules.Hostile] || c[CombatRules.AutoCombat] != 0)
            return true;
        if (!Chooser.ConfirmAttackAlly(this, defender))
            return false;
        Fight.Memory.Write(Cotab ? CotabAttackedAlliesCell : AttackedAlliesCell, 1);
        if (Fight.Dkk) // DKoK tpov_0089:2b81 stores the cell (and DS:C470) only: no hired member changes sides
            return true;
        foreach (var x in Fight.List)
        {
            // CoK tpov_0088:2f12 adds one test: a record whose +0xE7 is 0xB3 stays on its side (0xB3: a member an effect took over)
            if (x[FightRules.Status] == 0 && x[CombatRules.Npc] > 0x7F && !(Fight.Cok && x[CombatRules.Npc] == CokAllyKept))
            {
                x[FightRules.Hostile] = 1;
                Fight.Record(x).Other = null;
            }
        }
        FightRules.CountTeams(Fight.List, Fight.State);
        return true;
    }

    // ---- Aim (0x15D53) ---------------------------------------------------------------------------------------------

    /// <summary>The range of an item row's byte 12: the byte - 1; Death Knights (<c>tpov_0089:3888</c>, <c>tpov_004e:0ccc</c>)
    /// takes the byte itself, as Pools of Darkness.</summary>
    internal static byte WeaponRange(EclCharacter c, byte row) =>
        ReferenceEquals(c.Layout, CreatureLayout.Dkk) ? row : (byte)(row - 1);

    /// <summary>Aim's range for "from the weapon" (0x15D83–0x15DD4): a readied weapon's base range (byte 12) − 1, no
    /// weapon 1; 0 or 0xFF become 1.</summary>
    public static int AimRange(EclCharacter c, BaseItemTable items)
    {
        byte r = FightRules.Equipment(c, items)[FightRules.SlotWeapon] is { } w
            ? WeaponRange(c, items[w[0x2E], BaseItemTable.Range])
            : (byte)1;
        return r is 0 or 0xFF ? 1 : r;
    }

    /// <summary>
    /// 0x13880, the target check: none → no; the attacker itself → yes; else DS:681E = 0, trigger 1 on the defender,
    /// and while still 0 trigger 0 on the attacker with its +0x0A set to the defender for the call; yes when DS:681E
    /// stayed 0.
    /// </summary>
    public static bool Targetable(Fight fight, EclCharacter attacker, EclCharacter? target)
    {
        if (target is null)
            return false;
        if (ReferenceEquals(target, attacker))
            return true;
        fight.State.TargetBlocked = 0;
        fight.Effects.Trigger(TriggerTargetDefender, target, fight.State);
        if (fight.State.TargetBlocked == 0)
        {
            var rec = fight.Record(attacker);
            var saved = rec.Other;
            rec.Other = target;
            fight.Effects.Trigger(TriggerTargetAttacker, attacker, fight.State);
            rec.Other = saved;
        }
        return fight.State.TargetBlocked == 0;
    }

    /// <summary>
    /// 0x1529B, attack mode: Target is offered when the distance (START 0x30FB) ≤ <paramref name="range"/>, the candidate
    /// is not the creature itself, and the creature has no ranged weapon, or has one with ammunition (START 0x3A2B) and
    /// no enemy next to it (START 0x2FD3 range 1) unless the weapon is throwable.
    /// </summary>
    public bool TargetOffered(EclCharacter candidate, int range)
    {
        var c = Creature;
        if (Fight.Geometry.Distance(c, candidate) > range)
            return false;
        if (ReferenceEquals(candidate, c))
            return false;
        if (!FightRules.HasRangedWeapon(c, Fight.Items))
            return true;
        if (Fight.GtsfUnderWater || !FightRules.FindRangedAmmo(c, Fight.Items, out _)) // Gateway tpov_00fe:374d
            return false;
        return FightSearch.EnemiesNear(Fight, c, 1).Count == 0 || FightRules.HasThrowableWeapon(c, Fight.Items);
    }

    /// <summary>
    /// 0x15D53 in attack mode with the weapon's range (the menu's Aim): the candidates are the area search from the
    /// creature (range 0x7F), walked from the first with Next / Prev (wrapping, 0x15B84), skipping those that fail the
    /// target check in the direction of travel. Target (when offered) attacks (<see cref="TargetAttack"/>) and rebuilds
    /// the list; Aim goes on while not done, until Exit. Returns "done". Manual (<see cref="Manual"/>) moves a cursor
    /// over squares (square mode 0 here, 0x9BEE: only a creature's square can be taken).
    /// </summary>
    public bool Aim() => AimAt(RangeFromWeapon, true, false, out _, out _);

    /// <summary>Ours (option WEAPON SETS): before the menu's Aim, a missile weapon that cannot strike next to an enemy
    /// (ranged, not throwable) while an enemy is adjacent gives way to the melee set (without the option Aim offers
    /// no target at all there, 0x1529B).</summary>
    private void MeleeSetIfCornered()
    {
        var c = Creature;
        if (WeaponSets is { } ws && WeaponSets.MissileInHand(Fight.Items, c) && FightSearch.EnemiesNear(Fight, c, 1).Count > 0)
            ws.ReadyMelee(Fight, c);
    }

    /// <summary>
    /// 0x15D53 (creature, range, attack mode, square mode, done, result) on the candidate list. <paramref name="range"/>
    /// 0xFF = from the weapon (<see cref="AimRange"/>); a range of 0 or 0xFF becomes 1 (0x15DC6). The result is cleared
    /// first (0x15D77). In attack mode Target attacks (<see cref="TargetAttack"/>); otherwise (0x15438 with attack mode
    /// 0) it only takes the candidate and its square as the result and reports done. Manual runs the cursor
    /// (<see cref="Manual"/>, starting on the shown candidate), then the list is built again (0x15AE1) and the walk
    /// goes on from the same place. Aim goes on while not done, until Exit (E or Escape, set CS:0x3538). Returns
    /// "done"; <paramref name="result"/> is the creature taken (null when none, or for a bare square taken by Manual
    /// in square mode) and <paramref name="square"/> the square taken (null when nothing was taken).
    /// </summary>
    private bool AimAt(int range, bool attack, bool squareMode, out EclCharacter? result, out (int X, int Y)? square)
    {
        if (AimSeam is { } seam)
        {
            var got = seam(range, squareMode, _cotabAimTakesCreature);
            (result, square) = (got?.Target, got?.Square);
            return got is not null;
        }
        bool done = PodAiming ? PodAimAt(range, attack, squareMode, _cotabAimTakesCreature, out result, out square) // FightMenu.PodAim.cs
            : Sotsb || Fight.Cok ? SotsbAim(range, attack, squareMode, _cotabAimTakesCreature, out result, out square) // FightMenu.SotsbAim.cs
            : AimLoop(range, attack, squareMode, out result, out square);
        if (attack)
            Fight.AimEnded?.Invoke(Creature); // 0x15D53's end (0x15FC2–0x15FD4): row 23 cleared in attack mode
        return done;
    }

    /// <summary>[Test seam] The aim screen's answer (range, square mode, takes a creature) → what it took, null = left.</summary>
    internal Func<int, bool, bool, (EclCharacter? Target, (int X, int Y) Square)?>? AimSeam { get; set; }

    private bool AimLoop(int range, bool attack, bool squareMode, out EclCharacter? result, out (int X, int Y)? square)
    {
        var c = Creature;
        result = null;
        square = null;
        range = range == RangeFromWeapon ? AimRange(c, Fight.Items) : (byte)range;
        if (range is 0 or 0xFF)
            range = 1;
        var list = FightSearch.Nearby(Fight, c, AimSearchRange);
        if (list.Count == 0)
            return false;
        int idx = 0, dir = 1, skipped = 0; // dir: the last Next / Prev (bp-0xDC), the direction skips go
        // The step byte (0x15D53 and tpov_008d:3b25 [bp-0xDD]): Next 1, Prev 0xFF, Target / Manual / Center 0; a key
        // that does nothing leaves it, and the step is made again. Aim never sets it before its first key: it is
        // what the stack holds (AimStepMenu / AimStepCast).
        ref byte last = ref (attack ? ref AimStepMenu : ref AimStepCast);
        bool done = false;
        while (true)
        {
            var cand = list[idx];
            if (!Targetable(Fight, c, cand))
            {
                if (++skipped > list.Count)
                    return done; // nobody targetable: not reached (the creature itself always is); the program would loop
                idx = Wrap(idx + dir, list.Count);
                continue;
            }
            skipped = 0;
            bool offered = attack ? TargetOffered(cand, range)
                : Fight.Geometry.Distance(c, cand) <= range && (!Cotab || _cotabAimTakesCreature); // Curse: tpov_008d:3027
            var view = new AimView(cand, Fight.Geometry.Distance(c, cand), range, offered) { Attack = attack };
            var key = Chooser.ChooseAim(this, view);
            switch (key)
            {
                case AimKey.Next:
                    dir = 1;
                    last = 1;
                    idx = Wrap(idx + 1, list.Count);
                    AimFlight(cand, list[idx]);
                    break;
                case AimKey.Prev:
                    dir = -1;
                    last = 0xFF;
                    idx = Wrap(idx - 1, list.Count);
                    AimFlight(cand, list[idx]);
                    break;
                case AimKey.Other:
                    idx = AimStepIndex(idx, last, list.Count);
                    AimFlight(cand, list[idx]);
                    break;
                case AimKey.Target:
                    last = 0;
                    if (!view.TargetOffered)
                    {
                        if (Reject())
                            return true;
                        break;
                    }
                    if (!attack)
                    {
                        result = cand; // 0x15438 with attack mode 0: result = the candidate and its square, done
                        square = Fight.Map is { } m && m.OnMap(cand) ? m.Position(cand) : null;
                        Fight.AimCellRedrawn?.Invoke(cand);
                        return true;
                    }
                    var at = Fight.Map is { } am && am.OnMap(cand) ? am.Position(cand) : ((int X, int Y)?)null;
                    done = TargetAttack(cand);
                    Fight.AimCellRedrawn?.Invoke(cand);
                    if (done)
                    {
                        result = cand; // the result is the candidate and its square (0x15438; unread in attack mode)
                        square = at;
                        return true;
                    }
                    list = FightSearch.Nearby(Fight, c, AimSearchRange);
                    if (list.Count == 0)
                        return false;
                    if (idx >= list.Count) // same place in the rebuilt list (step 0, 0x15B84 wraps)
                    {
                        idx = 0;
                        AimFlightFrom(at, list[0]);
                    }
                    break;
                case AimKey.Manual:
                    last = 0;
                    var from = Fight.Map is { } mm && mm.OnMap(cand) ? mm.Position(cand) : ((int X, int Y)?)null;
                    done = Manual(cand, range, attack, squareMode, out result, out square);
                    if (done)
                        return true;
                    list = FightSearch.Nearby(Fight, c, AimSearchRange); // 0x15AE1 again, step 0
                    if (list.Count == 0)
                        return false;
                    if (idx >= list.Count)
                    {
                        idx = 0;
                        AimFlightFrom(from, list[0]);
                    }
                    break;
                case AimKey.Center:
                    last = 0;
                    break;
                default:
                    return done;
            }
        }
    }

    private static int Wrap(int i, int n) => ((i % n) + n) % n;

    /// <summary>0x15B84 / <c>tpov_008d:3932</c>'s step on the list index (a byte, 1-based there; 0-based here): the
    /// step byte is added (wrapping at 256), 0 becomes the last entry, a place past the list the first. Next (1) and
    /// Prev (0xFF) wrap round the list; a stack leftover like 0x73 goes to the first entry from anywhere in a list
    /// of fewer than 116.</summary>
    internal static int AimStepIndex(int index, byte step, int count)
    {
        int i = (index + 1 + step) & 0xFF;
        if (i == 0)
            i = count;
        if (i > count)
            i = 1;
        return i - 1;
    }

    /// <summary>What Aim's step byte holds at the first Aim of a creature's turn from the menu: 0x73, the same in
    /// PoR v1.3 and Curse v1.3 (DOSBox-X, a probe at Aim's entry: 10 turn starts of six members over three rounds in
    /// Curse, 5 in PoR; the byte is never set by Aim before its first key, so it is what the turn's earlier calls
    /// left on the stack). A key Aim has no use for as the first key so steps 0x73 on: to the list's first entry,
    /// the aimer.</summary>
    public const byte AimStepAtTurnStart = 0x73;

    /// <summary>The same byte at the first aim of a cast, where Aim's frame lies deeper (Curse <c>tpov_008d:201c</c>:
    /// 0x1C at every fresh Cast, Sleep three times and Charm Person twice; PoR 0x14611: 0xA0, six casts). With 0x1C a
    /// do-nothing first key goes 28 candidates on in a list of 29 or more, else to the first. A spell begun earlier
    /// and cast from the turn's start lies at another depth and holds the same (s127: Curse BP 3CFE 0x1C, a begun
    /// Fireball; PoR BP 3DFE 0xA0, three begun Cure Light Wounds, one after another member's turn).</summary>
    public const byte CotabAimStepAtCast = 0x1C, PorAimStepAtCast = 0xA0;

    /// <summary>The same byte at the first aim of an item's spell (Use; DOSBox-X s127, a readied wand). Curse: 0x74
    /// every time (the menu's Use at BP 3B92 three times, two boots, and View, Items, Use at BP 3A56). PoR (BP
    /// 3C92): 0xFE twice (two members, with and without an Aim before), 0x20 once after keys the Items screen has no
    /// use for: a leftover of the Items screen, the usual value is kept. Each goes to the list's first entry (the
    /// aimer) in a list shorter than 116 / 254.</summary>
    public const byte CotabAimStepAtItem = 0x74, PorAimStepAtItem = 0xFE;

    /// <summary>What Curse's spell list leaves in the menu Aim's cell: the Cast entry's list page lies over it, so
    /// after Cast and Exit from the list the next Aim of the turn starts at 0x1C whatever the step was (DOSBox-X
    /// s127, three times: after Next, as the turn's first Aim, after Prev; keys on the list or none). PoR's list
    /// leaves the cell alone (0x73 stayed, 1 stayed 1).</summary>
    public const byte CotabAimStepAfterSpellList = 0x1C;

    /// <summary>The step byte of the menu's Aim (attack mode): a stack cell that View, Move, Use and PoR's spell list
    /// do not write between two Aims of one turn (DOSBox-X: Aim, Next, Exit, then one of them, Aim again: still 1),
    /// so a later Aim of the turn starts with the step the last one ended on. Curse's spell list does write it
    /// (<see cref="CotabAimStepAfterSpellList"/>).</summary>
    internal byte AimStepMenu = AimStepAtTurnStart;

    /// <summary>The step byte of a cast's aim: set when a cast starts its pick (<see cref="StartCastAim"/>), kept
    /// from aim to aim through the abort question's No (DOSBox-X: Next, Exit, No: 1; Prev: 0xFF; Center: 0).</summary>
    internal byte AimStepCast;

    private void StartCastAim() => AimStepCast = Cotab ? CotabAimStepAtCast : PorAimStepAtCast;

    private void StartItemAim() => AimStepCast = Cotab ? CotabAimStepAtItem : PorAimStepAtItem;

    /// <summary>
    /// 0x15B84 with its fly flag set (the call at 0x15FB4 after a key that is not Exit and left Aim not done): the cursor
    /// box flies (<see cref="FlightAnimation.AimCursor"/>, 0x15D02) from the shown candidate's square (DS:5F27 / 5F28)
    /// to the square of the list entry one step on, before that entry's target check (a skip, 0x15E4D, has the flag
    /// clear and flies nothing). Only Next / Prev step; the step-0 calls (Aim's start, after Target, Manual or Center)
    /// fly from a square to itself, which draws nothing. A display hook.
    /// </summary>
    private void AimFlight(EclCharacter from, EclCharacter to)
    {
        if (Fight.State.Flight is { } fly && Fight.Map is { } m && m.OnMap(from) && m.OnMap(to))
        {
            var (fx, fy) = m.Position(from);
            var (tx, ty) = m.Position(to);
            fly(FlightAnimation.AimCursor(fx, fy, tx, ty));
        }
    }

    /// <summary>The same flight from a square: after Target or Manual the list is built again, and when it has become
    /// too short for the candidate's place the step-0 call wraps to the first entry and flies there from the square
    /// the candidate stood on (the list's stale entry; run under the oracle, CotabAimProgramTests). With the place
    /// still in the list nothing flies, whoever stands there now.</summary>
    private void AimFlightFrom((int X, int Y)? from, EclCharacter to)
    {
        if (from is { } f && Fight.State.Flight is { } fl && Fight.Map is { } map && map.OnMap(to) && map.Position(to) != f)
            fl(FlightAnimation.AimCursor(f.X, f.Y, map.Position(to).X, map.Position(to).Y));
    }

    /// <summary>
    /// The player's pick for an item's spell (0x22AC4 → 0x27C38 with ai = 0, the same pick loop as a cast from the
    /// menu): the aim (<see cref="AimSpell"/>: 0x148BE / 0x14611 / 0x15D53, Manual included) and the target pick
    /// (<see cref="FightSpells.Pick"/>); not picked → the abort question (0x27EF2): yes → not picked, no → aim again.
    /// Not picked still uses the item up in a fight when the spell's table byte 11 ≠ 0 (<see cref="FightSpells.UseItemNow"/>).
    /// Needs <see cref="FightSpells"/>.
    /// </summary>
    public bool PickForItem(int spell)
    {
        StartItemAim();
        if (Fight.Spells is not FightSpells fs)
            return false;
        while (true)
        {
            var (picked, targets, square) = AimSpell(spell);
            if (picked)
                return fs.Pick(Fight, Creature, spell, targets, square);
            if (Chooser.ConfirmAbortSpell(this) || Reject())
            {
                fs.PodPlayerPick = null; // PoD: the aim's pick, not taken
                return false;
            }
        }
    }

    /// <summary>
    /// 0x155F5, Manual: a cursor on squares, starting on <paramref name="start"/>'s square. Each pass moves it one square
    /// in the direction read (Center and other keys: none), kept within 0..49 × 0..24, then: the line from the aimer
    /// (0x2FF74, any length) to the cursor; when it reaches the square, the creature there is the live creature in its
    /// slot, else on a body (ground 0x1F) the last body of the list DS:66D6 lying there. Target is offered when the line
    /// reached it, the distance (half squares ÷ 2) ≤ <paramref name="range"/> and the ground's cost is not 0xFF; and
    /// with a creature: it passes the target check (0x13880), and in attack mode it is not the aimer, not a body with
    /// no live occupant, and the ranged-weapon rule of <see cref="TargetOffered"/> holds; with no creature: only in
    /// <paramref name="squareMode"/>. Target with Target offered: the result is the creature (or none) and the square;
    /// in attack mode the attack (0x15438, <see cref="TargetAttack"/>) gives "done", otherwise done = 1. Target
    /// otherwise, or not done, or Exit: the result is cleared, done 0. Manual ends after any Target or Exit (set
    /// CS:0x2DA7: Escape, Return, E, T). Needs the combat map (<see cref="CombatMap"/>); without one it ends at once
    /// [our choice].
    /// </summary>
    public bool Manual(EclCharacter start, int range, bool attack, bool squareMode, out EclCharacter? result, out (int X, int Y)? square)
    {
        var c = Creature;
        result = null;
        square = null;
        if (Fight.Geometry is not CombatMap map || !map.OnMap(start) || !map.OnMap(c))
            return false;
        var (x, y) = map.Position(start);
        int dir = CombatTables.Center;
        while (true)
        {
            x = Math.Clamp(x + CombatTables.DirDx[dir], 0, CombatArena.Width - 1);
            y = Math.Clamp(y + CombatTables.DirDy[dir], 0, CombatArena.Height - 1);
            var (slot, ground) = map.Contents(x, y);
            var (cx, cy) = map.Position(c);
            int tx = x, ty = y, dist = 0xFF;
            bool offered = map.WalkLine(cx, cy, ref tx, ref ty, ref dist);
            bool reached = offered;
            dist >>= 1;
            EclCharacter? who = null;
            if (offered)
            {
                if (slot > 0)
                    who = map.SlotCreature(slot);
                else if (CombatMap.IsBodyGround(ground, Sotsb)) // SotSB: 0x1E / 0x1C (the walk tpov_00c9:302d, read s160)
                    foreach (var b in map.Bodies)
                        if (b is not null && (byte)b.X == x && (byte)b.Y == y)
                            who = b.Creature;
            }
            if ((byte)range < dist || map.Tables.Cost((byte)ground) == 0xFF)
                offered = false;
            if (who is not null)
            {
                if (!Targetable(Fight, c, who) || (Cotab && !_cotabAimTakesCreature)) // Curse: tpov_008d:3395
                    offered = false;
                if (attack)
                {
                    if (ReferenceEquals(who, c) || (slot == 0 && CombatMap.IsBodyGround(ground, Sotsb)))
                        offered = false;
                    else if (FightRules.HasRangedWeapon(c, Fight.Items))
                    {
                        if (Fight.GtsfUnderWater || !FightRules.FindRangedAmmo(c, Fight.Items, out _))
                            offered = false;
                        else if (FightSearch.EnemiesNear(Fight, c, 1).Count > 0 && !FightRules.HasThrowableWeapon(c, Fight.Items))
                            offered = false;
                    }
                }
            }
            else if (!squareMode)
                offered = false;
            var key = Chooser.ChooseManual(this, new ManualView(x, y, who, dist, range, offered, attack) { LineReached = reached });
            if (key == ManualInput.Target)
            {
                bool done = false;
                if (offered)
                {
                    result = who;
                    square = (x, y);
                    if (attack && who is not null)
                    {
                        // Target (0x154F2 / tpov_008d:31d8) stores the creature's own square over the cursor's (the
                        // corner of a large creature); read before the attack, which may take it off the map
                        if (map.OnMap(who))
                            square = map.Position(who);
                        done = TargetAttack(who);
                    }
                    else
                        done = !attack;
                }
                if (!done)
                {
                    result = null;
                    square = null;
                }
                return done;
            }
            if (key == ManualInput.Exit)
                return false;
            dir = key.IsDirection ? key.Direction : CombatTables.Center;
        }
    }

    /// <summary>
    /// 0x15438, attack mode: the attack-ally check (not allowed → not done); the sweep when it applies → actions end,
    /// done; else the note-direction + MakeAttack pair (<see cref="Fight.Attack"/>) with the ranged weapon's
    /// ammunition (START 0x3A2B), none for a throwable weapon at distance 1. Returns "done".
    /// </summary>
    public bool TargetAttack(EclCharacter target)
    {
        var c = Creature;
        if (!CanAttack(target))
            return false;
        if (SweepAttack.Try(Fight, c, target, Notice))
        {
            Fight.EndActions(c);
            return true;
        }
        byte[]? ammo = null;
        if (FightRules.HasRangedWeapon(c, Fight.Items) && FightRules.FindRangedAmmo(c, Fight.Items, out var a))
        {
            ammo = a;
            if (FightRules.HasThrowableWeapon(c, Fight.Items) && Fight.Geometry.Distance(c, target) == 1)
                ammo = null;
        }
        return Fight.Attack(c, target, false, ammo).ActionsDone;
    }

    // ---- Cast (0x14C0F) --------------------------------------------------------------------------------------------

    /// <summary>
    /// 0x14C0F(0, ai = 0) from the menu, ported whole (spells-effects.md "Combat cast"; checked under emulation,
    /// CombatCastProgramTests): the spell list 0x239D6(kind 0, action 1, position −1) picks a memorised spell
    /// (<see cref="IFightSpells.Castable"/>, the list's ids; Exit or an empty list → 0, not done). Then
    /// <see cref="FightSpells.CombatCastStep"/>: camp only → the message, not done; casting time 0 → cast now
    /// (<see cref="CastNow"/>: the player aims, then <see cref="IFightSpells.Cast"/> / <see cref="IFightSpells.CastOn"/>
    /// with what was aimed at) and the actions end (START 0x31D7); else "begins casting", +0 = the spell, initiative −
    /// the casting time when larger, else 1 (<see cref="Fight.Postpone"/>): cast at the creature's next pick this round.
    /// The redraw the program does for ai = 0 after the pick (START 0x3728, 0x319D2, START 0x1583) is the Client's.
    /// </summary>
    public bool Cast()
    {
        var c = Creature;
        var castable = Fight.Spells.Castable(Fight, c);
        var chosen = Chooser.ChooseSpell(this, castable);
        if (Cotab)
            AimStepMenu = CotabAimStepAfterSpellList;   // the list page's frames lie over the menu Aim's cell
        if (chosen is not { } spell || spell <= 0)
            return false;
        switch (FightSpells.CombatCastStep(Fight.Spells, Record, spell, out sbyte initiative))
        {
            case CombatCastOutcome.CastNow:
                CastNow(spell, false);
                Fight.EndActions(c);
                return true;
            case CombatCastOutcome.Begun:
                Notice(FightNotice.BeginsCasting, c);
                Fight.Postpone(c, initiative);
                return true;
            case CombatCastOutcome.CampOnly:
                Notice(FightNotice.CampOnlySpell);
                return false;
            default:
                return false;
        }
    }

    /// <summary>
    /// 0x27C38 in a fight for the player's creature: the target pick (0x148BE with ai = 0, which aims through
    /// <see cref="AimSpell"/>) until a target is picked or the player answers yes to the abort question (0x27EF2; the
    /// spell is then lost: <see cref="IFightSpells"/> is called with no target, so its pick fails, the memorised copy
    /// goes). <paramref name="begun"/>: the spell begun earlier (<see cref="IFightSpells.ContinueCasting"/>).
    /// </summary>
    internal void CastNow(int spell, bool begun)
    {
        try
        {
            CastNowAimed(spell, begun);
        }
        finally
        {
            if (Fight.Spells is FightSpells fs)
                fs.PodPlayerPick = null; // PoD's handed pick never outlives its cast
        }
    }

    private void CastNowAimed(int spell, bool begun)
    {
        var c = Creature;
        StartCastAim();
        while (true)
        {
            var (picked, targets, square) = AimSpell(spell);
            if (!picked && !Chooser.ConfirmAbortSpell(this))
            {
                if (Reject())
                    return;
                continue;
            }
            if (begun)
                Fight.Spells.ContinueCasting(Fight, c, spell, targets, square);
            else if (targets.Count > 1)
                Fight.Spells.CastOn(Fight, c, spell, targets);
            else
                Fight.Spells.Cast(Fight, c, spell, targets.Count > 0 ? targets[0] : null, square);
            return;
        }
    }

    /// <summary>
    /// The aim part of the target pick 0x148BE for the player (0x14611 with ai = 0). Mode = spell table byte 6 AND 0x0F
    /// (<see cref="FightSpells"/>' table; another <see cref="IFightSpells"/> gives mode 0 [our choice]):
    /// 0 → no aim (the caster). 0x0F → one aim (square mode 0). 8–0x0E → one aim (square mode 1), the list is built
    /// around the aimed square. 1–7 → (byte 6 AND 3) + 1 aims (0x14AD1): an aim left with Exit uses up a pick, a
    /// creature already taken is refused with a message and aimed again. Each aim is 0x15D53 with the spell's range
    /// (0x27741), attack mode 0, and leaves the caster's +0x0A = the creature taken (none after Exit, 0x14648).
    /// Returns picked, the creatures taken and the aimed square (DS:6DB9/6DBA).
    /// </summary>
    public (bool Picked, List<EclCharacter> Targets, (int X, int Y)? Square) AimSpell(int spell)
    {
        AimingSpell = spell;
        try
        {
            return AimSpellPick(spell);
        }
        finally
        {
            AimingSpell = null;
        }
    }

    /// <summary>Ours: the spell being aimed (<see cref="AimSpell"/>), for the screen's description and area; null: none.</summary>
    public int? AimingSpell { get; private set; }

    private (bool Picked, List<EclCharacter> Targets, (int X, int Y)? Square) AimSpellPick(int spell)
    {
        var c = Creature;
        if (PodAiming && Fight.Spells is FightSpells pfs)
            return PodAimSpell(pfs, spell); // PoD tpov_00a1:1f46 with ai 0 (FightMenu.PodAim.cs)
        if (Sotsb && Fight.Spells is FightSpells sfs)
            return SotsbAimSpell(sfs, spell);
        int mode = Fight.Spells is FightSpells fs ? fs.Table[spell].Area & 0x0F : 0;
        var targets = new List<EclCharacter>();
        if (mode == 0)
            return (true, targets, null);
        int range = Fight.Spells.Range(Fight, c, spell);
        (int X, int Y)? aimed = null;
        EclCharacter? AimOnce(bool squareMode, out bool done)
        {
            _cotabAimTakesCreature = spell != CotabAimNoCreatureSpell; // Curse: tpov_008d:201c's third argument
            done = AimAt(range, false, squareMode, out var t, out aimed);
            _cotabAimTakesCreature = true;
            Record.Other = t; // 0x14648: +0x0A = the aim's result
            return t;
        }
        if (mode == 0x0F)
        {
            if (AimOnce(false, out _) is not { } t)
                return (false, targets, null);
            targets.Add(t);
            return (true, targets, null);
        }
        if (mode >= 8)
        {
            // Square mode 1 (0x14A27): picked when the aim is done; the list is built around the aimed square
            // (DS:6DB9/6DBA = the result's square), a bare square taken by Manual included.
            var t = AimOnce(true, out bool done);
            if (!done || aimed is null)
                return (false, targets, null);
            if (t is not null)
                targets.Add(t);
            return (true, targets, aimed);
        }
        if (mode == FightSpells.CotabBudgetMode && Fight.Spells is FightSpells { Cotab: true } f5)
        {
            // Curse tpov_008d:2231 mode 5 (Faerie Fire, Charm Monsters): aims against the budget; a creature already
            // taken gets the message and is aimed again
            var list = f5.CotabBudgetPick(spell, false, () => AimOnce(false, out _), t =>
            {
                Notice(FightNotice.AlreadyTargeted, t);
                return Reject();
            });
            return (true, list, null);
        }
        int picks = (Fight.Spells is FightSpells f2 ? f2.Table[spell].Area & 3 : 0) + 1;
        bool cok = Fight.Cok;
        bool endsPicks = cok || Fight.Spells is FightSpells { Cotab: true };
        while (picks > 0)
        {
            if (AimOnce(false, out _) is not { } t)
            {
                if (endsPicks)
                    break; // Curse tpov_008d:2231, CoK tpov_0088:2337: a cancelled aim ends the picks; PoR's uses one up
                picks--;
                continue;
            }
            if (cok && ReferenceEquals(t, c) && (targets.Contains(t) || FightSpells.CokPickRefuses(spell, c, t)))
            {
                // CoK tpov_0088:2337: the caster refused (always for spells 0x17 and 0x31) has its own line, CS:2320
                Notice(FightNotice.SotsbCannotTargetSelf, t);
                if (Reject())
                    break;
                continue;
            }
            if (targets.Contains(t))
            {
                Notice(FightNotice.AlreadyTargeted, t);
                if (Reject())
                    break;
                continue;
            }
            targets.Add(t);
            picks--;
        }
        return (targets.Count > 0, targets, null);
    }
}

/// <summary>
/// An <see cref="IFightController"/> for the player's side: computer-controlled creatures (record 0x10F ≠ 0) go to
/// <see cref="Ai"/> (the monster AI 0xABCF), the others get the menu (<see cref="FightMenu"/>, 0x9B21) answered by
/// <see cref="Chooser"/>.
/// </summary>
public sealed class MenuController(IFightMenuChooser chooser, IFightController? ai = null, IFightItemScreens? screens = null,
    TurnUndeadTable? turnTable = null) : IFightController
{
    public IFightMenuChooser Chooser { get; } = chooser;
    public IFightController Ai { get; } = ai ?? new EndActionsController();
    public IFightItemScreens Screens { get; } = screens ?? NoFightItemScreens.Instance;
    public TurnUndeadTable? TurnTable { get; } = turnTable;
    /// <summary>The program's Alt-X debugging switch (off in normal play).</summary>
    public bool CheatEnabled { get; init; }
    /// <summary>DS:49E2, the game speed Speed changes.</summary>
    public byte GameSpeed { get; set; }
    /// <summary>QoL WEAPON SETS for each menu (read at each turn, so the option applies at once); null or a null
    /// answer = off, the original menu.</summary>
    public Func<WeaponSets?>? WeaponSets { get; set; }

    public void Act(Fight fight, EclCharacter creature, bool auto)
    {
        if (auto)
        {
            Ai.Act(fight, creature, true);
            return;
        }
        var menu = new FightMenu(fight, creature, Chooser, Ai, Screens, TurnTable)
        {
            CheatEnabled = CheatEnabled,
            GameSpeed = GameSpeed,
            WeaponSets = WeaponSets?.Invoke(),
        };
        menu.Run();
        GameSpeed = menu.GameSpeed;
    }

    public bool ContinueBattle() => Chooser.ContinueBattle();
}

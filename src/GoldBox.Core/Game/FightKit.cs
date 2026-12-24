using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Whose fight routines a <see cref="Fight"/> follows where the programs differ (docs/re/cotab-fight.md): Pool of
/// Radiance v1.3, or Curse of the Azure Bonds v1.3 (its fight loop <c>tpov_0057</c> and start <c>tpov_005d</c>). Where
/// Curse's code is PoR's, PoR's port runs; docs/re/cotab-routine-ledger.md grades each Curse routine (Curse St).
/// </summary>
public enum FightProgram { Por, Cotab }

/// <summary>
/// The program's tables a fight needs, and the builder that puts the parts of the fight together: the combat map
/// (<see cref="CombatMap"/>, geometry and map), the moves (<see cref="FightMoves"/>), the effect engine
/// (<see cref="EffectHandlers"/>), the spells (<see cref="FightSpells"/>), the monster AI (<see cref="MonsterAi"/>) and
/// the player's menu (<see cref="MenuController"/>). The tables come from the player's program (GoldBox.Data's
/// <c>PorFight</c> loads them for Pool of Radiance).
/// </summary>
public sealed partial class FightKit
{
    /// <summary>Combat map tables (terrain costs, directions, placement rings).</summary>
    public required CombatTables Tables { get; init; }
    /// <summary>The spell table (DS:31FA).</summary>
    public required SpellTable Spells { get; init; }
    /// <summary>The base item table (<c>ITEMS</c>).</summary>
    public required BaseItemTable Items { get; init; }
    /// <summary>The AI's step pattern table (START DS:02AE).</summary>
    public required IReadOnlyList<byte> AiSteps { get; init; }
    /// <summary>The effect handlers' race-name tables; null = empty.</summary>
    public EffectNameTables? Names { get; init; }
    /// <summary>The experience table (DS:409B, <see cref="EffectHandlers.ExperienceTable"/>); null = not loaded.</summary>
    public int[]? Experience { get; init; }
    /// <summary>The turn-undead table (START.EXE); null = clerics can't turn.</summary>
    public TurnUndeadTable? TurnUndead { get; init; }
    /// <summary>The level-stats routine's tables (0x2AA87, <see cref="LevelStats"/>); null = not loaded.</summary>
    public LevelStatsTables? LevelTables { get; init; }
    /// <summary>Whose fight routines the fights follow (<see cref="Fight.Program"/>).</summary>
    public FightProgram Program { get; init; } = FightProgram.Por;
    /// <summary>SotSB's fight (<see cref="Fight.Sotsb"/>): Curse's routines (<see cref="Program"/> =
    /// <see cref="FightProgram.Cotab"/>) with SotSB's parts read so far.</summary>
    public bool Sotsb { get; init; }

    /// <summary>Gateway to the Savage Frontier: Curse's routines (its flag is set too) with Gateway's differences.</summary>
    public bool Gtsf { get; init; }
    /// <summary>SotSB's spell table bytes (DS:449D + 16·id) for the effect handlers' casting and spell levels
    /// (<see cref="EffectHandlers.SotsbSpellTable"/>); null = not carried.</summary>
    public byte[]? SotsbSpellBytes { get; init; }

    /// <summary>SotSB: DS:5448 on, the magic-user slot gains (level × 7 + spell level) its item handler's kind 1 reads
    /// (<see cref="SotsbItemHandler"/>); null = not carried (kind 1 reported, not run).</summary>
    public byte[]? SotsbMageGains { get; init; }

    /// <summary>SotSB: DS:4CA9, the ability recalculation's class table (<see cref="SotsbAbilities"/>); null = not carried.</summary>
    public byte[]? SotsbClassLevels { get; init; }

    /// <summary>Curse's magic-user slot rows (DS:44AB on, <see cref="CotabItemHandler.MageSlotRowsLength"/> bytes) for its
    /// item handler's kind 1 (<see cref="CotabItemHandler"/>); null = not carried (a module): kind 1 is reported and not run,
    /// readied or unreadied (rule (b): Curse's import carries the rows).</summary>
    public byte[]? CotabMageSlotRows { get; set; }

    /// <summary>Curse's class table DS:3EBB (<see cref="EffectHandlers.CotabClassLevels"/>); null = not carried (a
    /// module imported without it; rule (b)).</summary>
    public byte[]? CotabClassLevels { get; set; }

    /// <summary>Curse's experience table DS:4293 (<see cref="FightSpells.CotabExperienceRows"/>, 8 × 0x63 bytes); null =
    /// not carried (a module imported without it: Restoration not run; rule (b)).</summary>
    public byte[]? CotabExperienceRows { get; set; }

    /// <summary>
    /// The stat recalculation of the fights this kit builds (<see cref="Fight.Recalculate"/>); null = PoR's START 0x1758
    /// (<see cref="StatRecalc.Recalculate"/>). Curse's is <c>tpov_00ed:0c20</c>, which Core does not hold (GoldBox.Characters'
    /// <c>CotabVmHooks</c> sets <c>EclVm.CotabStatRecalc</c>; the host passes that here).
    /// </summary>
    public Action<EclCharacter>? Recalculate { get; set; }

    /// <summary>
    /// The AI's key check (0xBB81, <see cref="MonsterAi.ReadKey"/>) in the fights this kit builds: a waiting key (the
    /// last one, as GetKey takes it), 0 for none or one the check ignores; reading it empties the key buffer. Also read
    /// once, result dropped, when a fight is built (the fight start's START 0x8AB2 reads). Null = no keyboard (headless).
    /// </summary>
    public Func<byte>? AiKey { get; set; }

    /// <summary>
    /// The program's Alt-X debugging switch works in the fights this kit builds (0x1638E: ParamStr(1) equals the word at
    /// GAME.OVR 0x16374), asked when a fight is built; null = never (the original started without the word).
    /// </summary>
    public Func<bool>? AltXEnabled { get; set; }

    /// <summary>
    /// The level seams of an effect engine: the race level limit (START 0x3AF7, <see cref="LevelStats.RaceLimitStops"/>)
    /// and, with <paramref name="tables"/>, the level stats 0x2AA87 (<see cref="LevelStats.Apply"/>).
    /// </summary>
    public static void WireLevels(EffectHandlers effects, LevelStatsTables? tables, Action<EclCharacter>? cotabClassRecalc = null,
        Action<EclCharacter>? cotabThiefSkills = null)
    {
        // Curse: its thief-skill recalculation tpov_00fe:0aea (GoldBox.Characters), run by the item handler kinds 2 and 11
        if (effects.Cotab && cotabThiefSkills is not null)
            effects.CotabThiefSkills = cotabThiefSkills;
        // Curse (docs/re/cotab-spells.md section 14, Restoration): its race limit tpov_00ed:3138 and, when the host carries
        // it, its class recalculation tpov_00fe:03c6 (GoldBox.Characters, which this project cannot reference)
        effects.RaceLevelLimit = effects.Cotab ? (c, cls) => RaceLimitCheat.Stops(CotabLevels.RaceLimitStops(c, cls))
            : (c, cls) => RaceLimitCheat.Stops(LevelStats.RaceLimitStops(c, cls));
        if (effects.Cotab && cotabClassRecalc is not null)
            effects.LevelStats = cotabClassRecalc;
        else if (tables is not null)
            effects.LevelStats = c => LevelStats.Apply(c, tables);
    }

    /// <summary>Curse's class recalculation <c>tpov_00fe:03c6</c> (GoldBox.Characters <c>CotabPorImport.RecalcClassStats</c>,
    /// reached through the VM's <see cref="EclVm.CotabClassRecalc"/>) for the fights' level changes (Restoration);
    /// null = not carried.</summary>
    public Action<EclCharacter>? CotabClassRecalc { get; set; }

    /// <summary>The class pass for the end of a feeblemind in the fights this kit builds (<see cref="EffectHandlers.ClassPass"/>).</summary>
    public Action<EclCharacter>? ClassPass { get; set; }

    /// <summary>Curse's thief-skill recalculation <c>tpov_00fe:0aea</c> (GoldBox.Characters <c>CotabPorImport.RecalcThiefSkills</c>,
    /// reached through the VM's <see cref="EclVm.CotabThiefSkills"/>) for the item handler's kinds 2 and 11; null = not carried.</summary>
    public Action<EclCharacter>? CotabThiefSkills { get; set; }

    /// <summary>
    /// One fight over the creature list in <paramref name="memory"/>'s party (DS:5D96, party first, then the monsters),
    /// set up as the fight start 0xE402 leaves it: the arena and placement (<see cref="FightPlacement.Start"/>; the
    /// arena's dice are the only draws). Party members not on Quick (record 0x10F = 0) get the menu answered by
    /// <paramref name="chooser"/>; with no chooser they act through the AI as if on Quick [our choice: a headless
    /// fight]. The VM-cell part of 0xE402 (<see cref="EncounterHost"/>) is the caller's.
    /// </summary>
    /// <remarks><paramref name="time"/>: the session's program variables (the effect flags DS:471E the end of round's
    /// clock uses, <see cref="WireClock"/>); null = a fresh set for this fight. <paramref name="deferStartEffects"/>: the
    /// trigger-8 effects wait for <see cref="Fight.Run"/> (a display attaches in between; <see cref="FightPlacement.Start"/>).</remarks>
    public Fight Create(EclMemory memory, EncounterState encounter, Func<ushort, ushort> random, FightStartArea area,
        IFightMenuChooser? chooser = null, IFightItemScreens? screens = null, CampState? time = null,
        bool deferStartEffects = false)
    {
        var map = new CombatMap(Tables) { Cotab = Program == FightProgram.Cotab, Gtsf = Gtsf, Sotsb = Sotsb, Pod = Pod, Cok = Cok, Dkk = Dkk, PodIconCells = Pod ? PodIconCells : null }; // PoD DS:3FC6
        var effects = new EffectHandlers(random, Names) { Cotab = Program == FightProgram.Cotab, Gtsf = Gtsf, Sotsb = Sotsb, PodRolls = Pod, Dqk = Dqk, Cok = Cok, Dkk = Dkk, CotabClassLevels = CotabClassLevels, SotsbClassLevels = SotsbClassLevels };
        if (Pod)
            effects.UsePodEngine(); // PoD's handler unit tpov_007c (EffectHandlers.Pod.cs)
        effects.SotsbSpellTable = SotsbSpellBytes;
        if (Cok)
            (effects.DkkTraining, effects.DkkClassRecalc) = (CokTraining, CokRecalc is { } r ? r.Class : null); // the level drain; read by DKoK only
        if (Cok)
            effects.SpellTable = Spells; // DS:31B9..: handler 71 (tpov_0065:23a4) reads the spell's area byte (s221 D8: unset, it read 0)
        effects.SotsbAgeChanged = memory.SotsbAgeChanged; // SotSB DS:7D44 is the game's (a year carried before the fight)
        effects.ExperienceTable = Experience;
        effects.ClassPass = ClassPass;
        WireLevels(effects, LevelTables, CotabClassRecalc, CotabThiefSkills);
        // The fight start's key reads (START 0x8AB2 from 0xE402 and 0xDFC6): a waiting key is taken and dropped.
        _ = AiKey?.Invoke();
        bool altX = AltXEnabled?.Invoke() == true;
        // Ready / unready of an item with 0x3E > 0x7F runs its handler through 0x2AEEA (0x2250A; s30: handlers 131 and
        // 135 show their texts, 128… add the item's effect).
        // Curse: its own item handler tpov_00af:1b04 (CotabItemHandler), called by its Ready tpov_00af:1ed6.
        var cotabCalls = new CotabItemCalls(effects);
        void ItemHandler(EclCharacter c, byte[] item, bool removed)
        {
            if (Program != FightProgram.Cotab)
                effects.CallHandler(item[0x3E], c, item, removed);
            else if (Sotsb) // SotSB's own handler tpov_0100:1a23, called by its Ready tpov_0100:1c0f
                SotsbItemHandler.Ready(effects, c, item, removed, Spells, SotsbMageGains);
            else if (Cok) // CoK's own tpov_00a8:1d96 (item power 120; no magic-user slot kinds)
                CokItems.Handler(c, !removed, item, new CokItemCalls(effects));
            else
                CotabItemHandler.Ready(effects, c, item, removed, Spells, CotabMageSlotRows, cotabCalls);
        }
        var ai = new MonsterAi(AiSteps, null, TurnUndead) { ReadKey = AiKey, AltX = () => altX, ItemHandler = ItemHandler };
        // The View / Use screens (0x21AED / 0x21F32) when the chooser also answers them.
        screens ??= chooser is IItemScreenChooser itemChooser ? new FightItemScreens(itemChooser, ItemHandler) : null;
        IFightController controller = chooser is null
            ? new AllQuickController(ai)
            : new MenuController(chooser, ai, screens, TurnUndead) { CheatEnabled = altX };
        var fight = new Fight(memory, encounter, Items, random, controller, map, effects)
        {
            Moves = new FightMoves(map),
            Program = Program,
            Sotsb = Sotsb,
            Gtsf = Gtsf,
            Pod = Pod,
            Dqk = Dqk,
            Cok = Cok,
            Dkk = Dkk,
        };
        effects.LeaveMap = c => map.Remove(c, shown: true);
        if (CokRecalc is { } cokRecalc)
        {
            effects.CokWeapon = c => cokRecalc.Equipment(c)[0]; // CoK's readied weapon (record +0x147; handler 7)
            effects.CokEquipment = cokRecalc.Equipment; // the slots +0x147.. (handler 67's blow weapon and its +0x147 := nil)
        }
        if (Dqk && PodRecalc is { } dqkRecalc)
            effects.CokWeapon = c => dqkRecalc.Equipment(c.Pools)[0]; // the weapon of Death Knights' handler 7 (Dark Queen's 131)
        fight.Recalculate = Recalculate ?? (c => StatRecalc.Recalculate(c, Items));
        effects.Recalculate = fight.Recalculate;
        fight.Spells = new FightSpells(Spells, effects, random)
        {
            Globals = memory.SpellGlobals, Cotab = Program == FightProgram.Cotab, Gtsf = Gtsf, CotabExperienceRows = CotabExperienceRows,
            Pod = Pod, // PoD's spell unit tpov_00bb (FightSpells.Pod*.cs)
            Dqk = Dqk, // her spell numbers (FightSpells.Dqk.cs)
            Cok = Cok,
            Dkk = Dkk,
            DkkProgramByte = DkkProgramByte,
            ArmourItems = fight.Items,
        };
        effects.Attach(fight);
        if (Pod)
            AttachPod(fight, ai); // FightKit.PodWiring.cs: PoD's AI unit tpov_0062
        if (Cok)
        {
            fight.ReadyItem = (c, item) => CokItems.ReadyInFight(c, item, fight.Items, ItemHandler); // the WEAPON SETS swaps
            WireCokTurn(fight, ai); // FightKit.CokTurn.cs: tpov_0088:12b7 / :14a2
            if (Dkk)
                WireDkkAim(fight, map); // Fight.DkkAim.cs: tpov_0089:1ff7, :3fd5, :44f8
        }
        WireClock(fight, effects, time ?? new CampState());
        if (Pod)
            WirePodClock(fight, effects, time ?? new CampState());
        if (Dqk) // 0x29B32: her knights lead (Fight.Dqk.cs)
            fight.DkkLeadershipShown = DqkLeadership.Apply(fight.List, c => PodRecalc.Level(c.Record, DqkLeadership.KnightClass), random);
        else if (Pod) // PoD tpov_005f:010e: tpov_00a1:4943 (who is under the AI, a paladin's command of NPCs) before the start
            PodLeadership.Apply(fight.List, c => FightSpells.PodClassLevel(c, PodLeadership.PaladinClass), random);
        if (Dkk) // DKoK tpov_004b:00ec: tpov_0089:4acf, the knights' leadership, before the start
            fight.DkkLeadershipShown = DkkLeadership.Apply(fight.List, random);
        FightPlacement.Start(fight, map, area, deferStartEffects);
        return fight;
    }

    /// <summary>
    /// The end of round's minute (0xA087 → the clock 0x241A1 with count 1, unit 1): the game clock $49C6–$49CC, then
    /// the effect timeout 0x23DCC (<see cref="CampTime.AdvanceOutsideCamp"/>; DS:49F3 = 5 in a fight, so every flag of
    /// <paramref name="time"/> is set first) over the whole creature list, monsters included: each effect with minutes
    /// left loses one, one with 1 minute left is removed (0x2AF10, its handler with "removed" first when byte 4 is set).
    /// </summary>
    public static void WireClock(Fight fight, EffectHandlers effects, CampState time) =>
        fight.MinutePassed = () => CampTime.AdvanceOutsideCamp(fight.Memory, time, Explore.GameClock.Minutes, 1,
            (c, e) => effects.RemoveEffect(c, e[0], e), effects.Sotsb); // SotSB: tpov_010c:033b(1, 1) → tpov_010c:0000

    /// <summary>
    /// PoD's end of round minute, <c>tpov_005f:0fdc</c> → <c>tpov_00b2:02e7</c>(1, 1) (<see cref="PodClock.Advance"/>):
    /// the clock's global bytes $0005–$000B (PoD has no word clock cells, so <see cref="WireClock"/>'s
    /// <see cref="Explore.GameClock.Advance"/> left the clock standing: s190, DOSBox-X showed 00:02 after a two-round fight, the
    /// Client 00:00), then PoD's effect countdown <c>tpov_00b2:0000</c> over the creature list. The countdown runs as in a fight (DS:880C = 5, not the camp's 2: a camp interruption's fight counts too).
    /// </summary>
    public static void WirePodClock(Fight fight, EffectHandlers effects, CampState time) =>
        fight.MinutePassed = () =>
        {
            var m = fight.Memory;
            byte mode = m.GameMode;
            m.GameMode = 5;
            try
            {
                PodClock.Advance(m, time, Explore.GameClock.Minutes, 1, (c, e) => effects.RemoveEffect(c, e[0], e));
            }
            finally
            {
                m.GameMode = mode;
            }
        };

    /// <summary>A headless controller: every creature acts through the AI (party members as if on Quick).</summary>
    public sealed class AllQuickController(MonsterAi ai) : IFightController
    {
        public MonsterAi Ai { get; } = ai;
        public void Act(Fight fight, EclCharacter creature, bool auto) => Ai.Act(fight, creature, true); // Turn, or PoD's tpov_0062:000f
    }
}

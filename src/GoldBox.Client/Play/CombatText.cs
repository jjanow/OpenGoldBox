using GoldBox.Core.Game;
using GoldBox.Data.Por;
using GoldBox.Data.Pod;

namespace GoldBox.Client.Play;

/// <summary>The fight's texts the combat screen shows (where each is used: the routine in the comment).</summary>
public enum CombatMsg
{
    // Main menu (0x9E6D): the entries' words.
    MenuMove, MenuViewAim, MenuUse, MenuCast, MenuTurn, MenuQuickDone,
    // Alt-M, Alt-X (0x9B21); end of round (0xA087).
    MagicOn, MagicOff, DoesNotWork, TeammateDying, ContinueBattle, Guarding,
    // Alt-X's message (0x1638E).
    GodsIntervene,
    // Move (0xA1E6), attack by moving (0xA54C).
    MoveLeft, Flee, Blocked, NotWithThatWeapon,
    // Done menu (0xA64C), bandage (0xA806), speed menu (0xA8FD).
    DoneGuard, DoneDelayQuit, DoneBandage, DoneSpeedExit, IsBandaged, GameSpeed, Slower, Faster, SpeedExit,
    // Attack messages (0x12A2D–0x12AEA, the message routine before 0x12AF4).
    Backstabs, SlaysHelpless, Attacks, FromBehind, HittingFor, Point, Points, OfDamage, AndMisses, LostSpell, GoesDown,
    AndIsDying, IsKilled,
    // Flee (0x13465), sweep (0x1367D), turn undead (0x13965), cast (0x14C0F).
    GotAway, EscapeBlocked, Sweeps, TurnsUndead, IsTurned, IsDestroyed, NothingHappens, CampOnlySpell, BeginsCasting,
    // Attack-ally check (0x15193), aim (0x1529B, 0x155F5).
    AttackAlly, Range, Target, AimNextPrevManual, AimCenterExit, AimPrompt, UseCursorKeys,
    // Spell cast message (0x27C38; the fight's cast message 0x2A332), the yes/no menu (0x2D979).
    Casts, CastsASpell, SpellLabel, YesNo,
    // Spell aim: a creature already picked (0x14B79), the abort question (0x27EF2).
    AlreadyTargeted, AbortSpell, SpellAborted,
    // The status panel (START 0x1583; its strings are in START.EXE, offsets in the unpacked image).
    PanelHitpoints, PanelAc, PanelHelpless,
    // The View menu (0x21AED): entries and prompt.
    ViewItems, ViewSpells, ViewTrade, ViewDrop, ViewExit, ViewPrompt,
    // Curse's View adds the paladin's Heal and Cure (tpov_00af:0b70; PoR has neither).
    ViewHeal, ViewCure,
    ViewHealWhom, ViewHealed, ViewHealUnaffected, ViewCureWhom, ViewNotDiseased, ViewCureAnyway, ViewCured,
    // The Items screen (0x21F32): entries, title, column heading, messages; let go (0x21DAA).
    ItemsReady, ItemsUse, ItemsTrade, ItemsDrop, ItemsHalve, ItemsJoin, ItemsSell, ItemsId, ItemsTitle, ItemsHeading,
    MustBeReadied, Your, GoneForever, DropIt, MustBeUnreadied, ScribeWarning, OkayToLose,
    // Ready (0x2250A), Halve (0x22827), item use (0x22AC4), drop money (0x234E1).
    Cursed, WrongClass, AlreadyUsing, HandsFull, CannotHalve, UsesAnItem, ItemLabel, SelectCoin, HowMuch, WillYouDrop,
    // SotSB's item use tpov_0100:27b6: a scroll the reader failed to read (CS:27B0).
    SotsbScrollOops,
    // The AI's messages (0xABC0–0xBC8C).
    FleesInPanic, AiMagicOn, AiMagicOff, ForcedToFlee, Surrenders,
    // The slain helpless defender's words (0x12AF4); the AI's move prompt (0xB396, AiMoveStep).
    CruelBlow, AiMoveLeft,
    // Non-weapon damage (0x2C22E): the damage, the element, a lost spell, the down words; an effect resisted (0x2C540).
    Takes, PointsOfDamage, TakesOnePoint, FromFire, FromCold, FromElectricity, FromAcid, FromMagic, SpellLostSpell,
    SpellGoesDown, SpellAndIsDying, SpellIsKilled, Unaffected,
    // The monster specials' messages (class 0x0E handlers): the gaze 83 (0x10908) with its reflection and the stoning
    // (0xECB3's text), the charm gaze 84 (0x10AD2), the lightning breath 88 (0x2A0F1), the acid breath 121 (0x11877).
    HandlerGazes, HandlerGazeReflected, HandlerStoned, HandlerCharmGazes, HandlerBreathes, HandlerSpitsAcid,
    // The fight start's row-24 line (0xE402: the unit's CS:0x1E1E, GAME.OVR 0xE3EF).
    BattleBegins,
    // 0xECB3's other callers' texts: handler 22 (0xF406), 32 (0xF7A4), 57 (0x100A4), the poisoned hit (0x10230), the
    // level drain (status 8 at 0x10E15 / 0x10F35, status 6 at 0x10FAB), 95 (0x1129D).
    StatusPoisonDeath, StatusCollapses, StatusRotsAway, StatusPoisonKilled, StatusDeadForever, StatusDrainKilled,
    StatusFallsDead,
    // The messages before them: the poisoned hit (0x101F2), mummy rot 57 (0x1001F), the level drain (0x10DEC: the
    // drained words + "a level" or the count + the levels word).
    Poisoned, Rots, Drained, DrainedOneLevel, DrainedLevels,
    // s30: the revive 0x2C753 (by the hostile byte: enemy, party side), handler 103's put-out-of-play (0x2BDF0), and the
    // handler texts 87 (0x110E0), 73 (0x16240), 77 (0x10629), 75 (0x10485), 131 (0x11CB1), 40 (0xF9A4), 135 (0x11DCA).
    StatusRevivedEnemy, StatusRevived, StatusEscapes, HandlerDiseased, HandlerRakes, HandlerHeldFast, HandlerSucksBlood,
    HandlerStronger, HandlerAirClears, HandlerBladesEnd, HandlerAcidDrains, HandlerNeedsGiantStrength,
    // s60: the effect handlers' other own texts, each START 0x16EC(creature, text, row 10, pause 1): 4 (0xEDFB), 7
    // (0xEEAF), 21 (0xF39A), 23 (0xF55D), 28 (0xF668), 30 (0xF6F0), 39 (0xF8E7), the missile dodge (0xFC5F), 43
    // (0xFD81); and the paralysing hit's START 0x2B8B(target, effect frames, text) (0x10294).
    HandlerStartsTraining, HandlerHardier, HandlerSilenced, HandlerGainsItem, HandlerLostImage, HandlerCoughing,
    HandlerAges, HandlerAvoids, HandlerWeakened, HandlerParalyzed,
    SpellReduced, SpellEffectRemoved, SpellCloudFormed, SpellBlindnessCured, SpellMagicDispelled,
    SpellCurseLifted, SpellItemUncursed, SpellLevelRestored,
    // START 0x2EEA's healed words (HP 0x11B = 0x32 or not): handlers 50, 62 and Cure Light Wounds (s39).
    FullyHealed, PartiallyHealed,
    // SotSB's own (s156): Move's menu word (tpov_0089:1179), View's Cure on a healthy member (tpov_0100:3ed7), the
    // vault's money word on View (:0cd8 area) and the Items page, and its how-much question (:35f3).
    SotsbMoveDone, SotsbViewCuresHealthy, SotsbViewDeposit, SotsbItemsDeposit, SotsbWillYouDeposit, SotsbLeftInVault,
    // SotSB's pick at the caster itself (tpov_00c9 CS:1F8A, s173)
    SotsbCannotTargetSelf,
    // CoK's two own Ready refusals (tpov_00a8:1e7d, 1e91; CokTextCatalog)
    CokWrongOrder, CokKenderOnly, DkkThiefLevel, CokWantsToKill, CokExplodes,
    // DKoK's leadership page before a fight (tpov_0089:4acf): heading, knight + this + the led member + this, the key.
    DkkLeadership, DkkLeads, DkkLeadsEnd, DkkLeadershipKey, DkkBank,
    GtsfMazeClear, GtsfMazeGoOn, GtsfMazeEdge,
    // Dark Queen under water: a spell that fizzles (0x272A3), a weapon that shoots (0x239A3).
    DqkNoEffectUnderwater, DqkCannotUseUnderwater,
}

/// <summary>
/// The program's own fight texts, read from the player's GAME.OVR (PoR DOS v1.3: Pascal strings in the overlay units'
/// code segments, at the file offsets below; nothing of the text is in our code). For another GAME.OVR, or an offset
/// that does not hold a string, a short wording of ours is used instead (same scheme as <see cref="GameText"/>).
/// </summary>
public sealed class CombatText
{
    private static readonly Dictionary<CombatMsg, string> Table = new()
    {
        [CombatMsg.MenuMove] = "MOVE ",
        [CombatMsg.MenuViewAim] = "VIEW AIM ",
        [CombatMsg.MenuUse] = "USE ",
        [CombatMsg.MenuCast] = "CAST ",
        [CombatMsg.MenuTurn] = "TURN ",
        [CombatMsg.MenuQuickDone] = "QUICK DONE",
        [CombatMsg.MagicOn] = "AUTO MAGIC ON",
        [CombatMsg.MagicOff] = "AUTO MAGIC OFF",
        [CombatMsg.DoesNotWork] = "NOT ALLOWED",
        [CombatMsg.GodsIntervene] = "ALT-X: HOSTILES REMOVED",
        [CombatMsg.TeammateDying] = "A PARTY MEMBER IS DYING",
        [CombatMsg.ContinueBattle] = "FIGHT ON:",
        [CombatMsg.Guarding] = "ON GUARD",
        [CombatMsg.MoveLeft] = "MOVE, MOVES LEFT: ",
        [CombatMsg.Flee] = "RUN AWAY:",
        [CombatMsg.Blocked] = "CAN'T GO THERE",
        [CombatMsg.NotWithThatWeapon] = "NOT WITH THIS WEAPON",
        [CombatMsg.DoneGuard] = "GUARD ",
        [CombatMsg.DoneDelayQuit] = "DELAY QUIT ",
        [CombatMsg.DoneBandage] = "BANDAGE ",
        [CombatMsg.DoneSpeedExit] = "SPEED EXIT",
        [CombatMsg.IsBandaged] = "IS BANDAGED",
        [CombatMsg.GameSpeed] = "SPEED (",
        [CombatMsg.Slower] = "SLOWER ",
        [CombatMsg.Faster] = "FASTER ",
        [CombatMsg.SpeedExit] = "EXIT",
        [CombatMsg.Backstabs] = "-BACKSTAB-",
        [CombatMsg.SlaysHelpless] = "KILLS THE HELPLESS",
        [CombatMsg.Attacks] = "ATTACKS",
        [CombatMsg.FromBehind] = "(BEHIND) ",
        [CombatMsg.HittingFor] = "HITS FOR ",
        [CombatMsg.Point] = " HP ",
        [CombatMsg.Points] = " HP ",
        [CombatMsg.OfDamage] = "DAMAGE",
        [CombatMsg.AndMisses] = "MISSES",
        [CombatMsg.LostSpell] = "SPELL LOST",
        [CombatMsg.GoesDown] = "FALLS",
        [CombatMsg.AndIsDying] = "FALLS, DYING",
        [CombatMsg.IsKilled] = "IS DEAD",
        [CombatMsg.GotAway] = "ESCAPED",
        [CombatMsg.EscapeBlocked] = "CAN'T ESCAPE",
        [CombatMsg.Sweeps] = "SWEEPS",
        [CombatMsg.TurnsUndead] = "TURNS UNDEAD",
        [CombatMsg.IsTurned] = "IS TURNED",
        [CombatMsg.IsDestroyed] = "IS DESTROYED",
        [CombatMsg.NothingHappens] = "NO EFFECT",
        [CombatMsg.CampOnlySpell] = "NOT IN A FIGHT",
        [CombatMsg.BeginsCasting] = "STARTS A SPELL",
        [CombatMsg.AttackAlly] = "HIT A FRIEND: ",
        [CombatMsg.Range] = "DISTANCE ",
        [CombatMsg.Target] = "TARGET ",
        [CombatMsg.AimNextPrevManual] = "NEXT PREV MANUAL ",
        [CombatMsg.AimCenterExit] = "CENTER EXIT",
        [CombatMsg.AimPrompt] = "AIMING:",
        [CombatMsg.UseCursorKeys] = "(MOVE THE CURSOR) ",
        [CombatMsg.Casts] = "CASTS",
        [CombatMsg.CastsASpell] = "CASTS A SPELL",
        [CombatMsg.SpellLabel] = "SPELL:",
        [CombatMsg.YesNo] = "YES NO",
        [CombatMsg.AlreadyTargeted] = "PICKED ALREADY",
        [CombatMsg.AbortSpell] = "GIVE UP THE SPELL? ",
        [CombatMsg.SpellAborted] = "SPELL GIVEN UP",
        [CombatMsg.ViewItems] = "ITEMS ",
        [CombatMsg.ViewSpells] = "SPELLS ",
        [CombatMsg.ViewTrade] = "TRADE ",
        [CombatMsg.ViewDrop] = "DROP ",
        [CombatMsg.ViewExit] = "EXIT",
        [CombatMsg.ViewHeal] = "HEAL ",
        [CombatMsg.ViewCure] = "CURE ",
        [CombatMsg.ViewHealWhom] = "HEAL WHOM? ",
        [CombatMsg.ViewHealed] = " FEELS BETTER",
        [CombatMsg.ViewHealUnaffected] = " IS UNAFFECTED",
        [CombatMsg.ViewCureWhom] = "CURE WHOM? ",
        [CombatMsg.ViewNotDiseased] = "IS NOT DISEASED",
        [CombatMsg.ViewCureAnyway] = "CURE ANYWAY: ",
        [CombatMsg.ViewCured] = " IS CURED",
        [CombatMsg.ViewPrompt] = "VIEW:",
        [CombatMsg.ItemsReady] = "READY",
        [CombatMsg.ItemsUse] = " USE",
        [CombatMsg.ItemsTrade] = " TRADE",
        [CombatMsg.ItemsDrop] = " DROP",
        [CombatMsg.ItemsHalve] = " HALVE",
        [CombatMsg.ItemsJoin] = " JOIN",
        [CombatMsg.ItemsSell] = " SELL",
        [CombatMsg.ItemsId] = " ID",
        [CombatMsg.ItemsTitle] = "ITEMS",
        [CombatMsg.ItemsHeading] = "READY ITEM",
        [CombatMsg.MustBeReadied] = "READY IT FIRST",
        [CombatMsg.Your] = "THE ",
        [CombatMsg.GoneForever] = "WILL BE LOST",
        [CombatMsg.DropIt] = "DROP: ",
        [CombatMsg.MustBeUnreadied] = "UNREADY IT FIRST",
        [CombatMsg.ScribeWarning] = " WANTED TO COPY THIS SCROLL",
        [CombatMsg.OkayToLose] = "LOSE IT? ",
        [CombatMsg.Cursed] = "CURSED",
        [CombatMsg.WrongClass] = "NOT FOR THIS CLASS",
        [CombatMsg.AlreadyUsing] = "IN USE: ",
        [CombatMsg.HandsFull] = "NO FREE HAND",
        [CombatMsg.CannotHalve] = "CAN'T SPLIT",
        [CombatMsg.UsesAnItem] = "USES AN ITEM",
        [CombatMsg.ItemLabel] = "ITEM:",
        [CombatMsg.SotsbScrollOops] = "OOPS!",
        [CombatMsg.SelectCoin] = "WHICH COINS",
        [CombatMsg.HowMuch] = "HOW MANY ",
        [CombatMsg.WillYouDrop] = "TO DROP? ",
        [CombatMsg.FleesInPanic] = "RUNS IN FEAR",
        [CombatMsg.AiMagicOn] = "MAGIC ON",
        [CombatMsg.AiMagicOff] = "MAGIC OFF",
        [CombatMsg.ForcedToFlee] = "MUST RUN",
        [CombatMsg.Surrenders] = "GIVES UP",
        [CombatMsg.CruelBlow] = "FINISHED OFF",
        [CombatMsg.AiMoveLeft] = "MOVE, MOVES LEFT: ",
        [CombatMsg.Takes] = "SUFFERS ",
        [CombatMsg.PointsOfDamage] = " HP ",
        [CombatMsg.TakesOnePoint] = "SUFFERS 1 HP ",
        [CombatMsg.FromFire] = "BY FIRE",
        [CombatMsg.FromCold] = "BY FROST",
        [CombatMsg.FromElectricity] = "BY LIGHTNING",
        [CombatMsg.FromAcid] = "BY ACID",
        [CombatMsg.FromMagic] = "BY MAGIC",
        [CombatMsg.SpellLostSpell] = "SPELL LOST",
        [CombatMsg.SpellGoesDown] = "FALLS",
        [CombatMsg.SpellAndIsDying] = ", DYING",
        [CombatMsg.SpellIsKilled] = "IS DEAD",
        [CombatMsg.Unaffected] = "NO EFFECT",
        [CombatMsg.HandlerGazes] = "STARES",
        [CombatMsg.HandlerGazeReflected] = "TURNS THE STARE BACK",
        [CombatMsg.HandlerStoned] = "BECOMES STONE",
        [CombatMsg.HandlerCharmGazes] = "STARES",
        [CombatMsg.HandlerBreathes] = "EXHALES LIGHTNING",
        [CombatMsg.HandlerSpitsAcid] = "SPRAYS ACID",
        [CombatMsg.BattleBegins] = "TO ARMS!",
        [CombatMsg.StatusPoisonDeath] = "SUCCUMBS TO POISON",
        [CombatMsg.StatusCollapses] = "FALLS APART",
        [CombatMsg.StatusRotsAway] = "CRUMBLES TO DUST",
        [CombatMsg.StatusPoisonKilled] = "IS DEAD",
        [CombatMsg.StatusDeadForever] = "IS GONE FOR GOOD",
        [CombatMsg.StatusDrainKilled] = "IS DEAD",
        [CombatMsg.StatusFallsDead] = "DROPS DEAD",
        [CombatMsg.Poisoned] = "IS ENVENOMED",
        [CombatMsg.Rots] = "DECAYS",
        [CombatMsg.Drained] = "LOSES ",
        [CombatMsg.DrainedOneLevel] = "ONE LEVEL",
        [CombatMsg.DrainedLevels] = " LVLS",
        [CombatMsg.StatusRevivedEnemy] = "RISES AND SMIRKS",
        [CombatMsg.StatusRevived] = "STANDS AGAIN",
        [CombatMsg.StatusEscapes] = "BECOMES MIST AND FLEES",
        [CombatMsg.FullyHealed] = "IS WHOLE AGAIN",
        [CombatMsg.SotsbMoveDone] = " DONE",
        [CombatMsg.SotsbViewCuresHealthy] = " TENDS THE WELL",
        [CombatMsg.SotsbViewDeposit] = "DEPOSIT ",
        [CombatMsg.SotsbItemsDeposit] = " DEPOSIT",
        [CombatMsg.SotsbWillYouDeposit] = "TO DEPOSIT? ",
        [CombatMsg.SotsbLeftInVault] = "WILL BE LEFT IN THE VAULT",
        [CombatMsg.SotsbCannotTargetSelf] = "NOT ON YOURSELF",
        [CombatMsg.CokWrongOrder] = "NOT FOR THIS ORDER OF MAGIC",
        [CombatMsg.CokKenderOnly] = "FOR KENDER ONLY",
        [CombatMsg.DkkThiefLevel] = "A THIEF NEEDS LEVEL 10 FOR THAT",
        [CombatMsg.CokWantsToKill] = "WANTS TO KILL ",
        [CombatMsg.CokExplodes] = "BURSTS APART",
        [CombatMsg.DkkLeadership] = "A KNIGHT TAKES COMMAND",
        [CombatMsg.DkkBank] = "THE BANK",
        [CombatMsg.DkkLeads] = " COMMANDS ",
        [CombatMsg.DkkLeadsEnd] = ".",
        [CombatMsg.DqkNoEffectUnderwater] = "THAT SPELL FAILS IN WATER",
        [CombatMsg.DqkCannotUseUnderwater] = "IT WILL NOT SHOOT IN WATER",
        [CombatMsg.GtsfMazeClear] = "NO ENEMIES ARE LEFT.",
        [CombatMsg.GtsfMazeGoOn] = "GO ON THROUGH THE MAZE",
        [CombatMsg.GtsfMazeEdge] = "BY ANY EDGE OF THE MAP.",
        [CombatMsg.DkkLeadershipKey] = "PRESS ENTER TO GO ON",
        [CombatMsg.PartiallyHealed] = "FEELS BETTER",
        [CombatMsg.HandlerDiseased] = "IS SICKENED",
        [CombatMsg.HandlerRakes] = "CLAWS AGAIN",
        [CombatMsg.HandlerHeldFast] = "IS GRIPPED",
        [CombatMsg.HandlerSucksBlood] = "DRINKS BLOOD",
        [CombatMsg.HandlerStronger] = "GAINS MIGHT",
        [CombatMsg.HandlerAirClears] = "THE CLOUD THINS",
        [CombatMsg.HandlerBladesEnd] = "THE WHIRLING BLADES ARE GONE", // Dark Queen's own, as the next
        [CombatMsg.HandlerAcidDrains] = "THE ACID SEEPS AWAY",
        [CombatMsg.HandlerNeedsGiantStrength] = "NEEDS A GIANT'S MIGHT",
        [CombatMsg.HandlerStartsTraining] = "BEGINS TO PRACTISE",
        [CombatMsg.HandlerHardier] = "GROWS TOUGHER",
        [CombatMsg.HandlerSilenced] = "CANNOT SPEAK",
        [CombatMsg.HandlerGainsItem] = "RECEIVES AN ITEM",
        [CombatMsg.HandlerLostImage] = "ONE DOUBLE FADES",
        [CombatMsg.HandlerCoughing] = "CHOKES",
        [CombatMsg.HandlerAges] = "GROWS OLDER",
        [CombatMsg.HandlerAvoids] = "DODGES THE MISSILE",
        [CombatMsg.HandlerWeakened] = "LOSES STRENGTH",
        [CombatMsg.HandlerParalyzed] = "CANNOT MOVE",
        [CombatMsg.SpellReduced] = "RETURNS TO NORMAL SIZE",
        [CombatMsg.SpellEffectRemoved] = "LOSES AN EFFECT",
        [CombatMsg.SpellCloudFormed] = "CONJURES NOXIOUS FOG",
        [CombatMsg.SpellBlindnessCured] = "REGAINS SIGHT",
        [CombatMsg.SpellMagicDispelled] = "LOSES AN ENCHANTMENT",
        [CombatMsg.SpellCurseLifted] = "IS FREED FROM THE CURSE",
        [CombatMsg.SpellItemUncursed] = "CARRIES ONE FEWER CURSED ITEM",
        [CombatMsg.SpellLevelRestored] = "REGAINS A LEVEL",
    };

    /// <summary>START.EXE strings (offsets in the unpacked image, PorProgram.Image), read before the status panel 0x1583.</summary>
    private static readonly Dictionary<CombatMsg, string> StartTable = new()
    {
        [CombatMsg.PanelHitpoints] = "HP",
        [CombatMsg.PanelAc] = "AC",
        [CombatMsg.PanelHelpless] = "(HELPLESS)",
    };

    /// <summary>
    /// Our wordings of the effect messages (0x2C540's texts, Core <see cref="EffectTexts"/>), used when the game files
    /// do not give the program's own.
    /// </summary>
    private static readonly Dictionary<string, string> EffectTable = new()
    {
        [EffectTexts.Blessed] = "GAINS A BLESSING",
        [EffectTexts.Cursed] = "GETS A CURSE",
        [EffectTexts.Affected] = "FEELS THE SPELL",
        [EffectTexts.Protected] = "GAINS PROTECTION",
        [EffectTexts.ColdResistant] = "RESISTS COLD",
        [EffectTexts.Charmed] = "FALLS UNDER A CHARM",
        [EffectTexts.Friendly] = "TURNS FRIENDLY",
        [EffectTexts.Shielded] = "GAINS A SHIELD",
        [EffectTexts.Asleep] = "DOZES OFF",
        [EffectTexts.Held] = "CANNOT MOVE",
        [EffectTexts.FireResistant] = "RESISTS FIRE",
        [EffectTexts.Silenced] = "GOES SILENT",
        [EffectTexts.SlowPoison] = "FEELS THE SPELL",
        [EffectTexts.SnakeCharm] = "FALLS UNDER A CHARM",
        [EffectTexts.Invisible] = "VANISHES",
        [EffectTexts.Knock] = "HEARS A KNOCK",
        [EffectTexts.Duplicated] = "GAINS IMAGES",
        [EffectTexts.Weakened] = "LOSES STRENGTH",
        [EffectTexts.Animated] = "RISES AGAIN",
        [EffectTexts.Blind] = "LOSES SIGHT",
        [EffectTexts.Diseased] = "FALLS ILL",
        [EffectTexts.Praying] = "PRAYS",
        [EffectTexts.BestowCurse] = "GETS A CURSE",
        [EffectTexts.Blinking] = "FLICKERS",
        [EffectTexts.Hasted] = "SPEEDS UP",
        [EffectTexts.Slowed] = "SLOWS DOWN",
        [EffectTexts.Speedy] = "SPEEDS UP",
        [EffectTexts.Paralyzed] = "CANNOT MOVE",
        [EffectTexts.InvisibleItem] = "VANISHES",
        [EffectTexts.Reading] = "CAN READ IT",
        [EffectTexts.FearParalysis] = "FREEZES IN FEAR",
        [EffectTexts.FearWeakened] = "SHAKES IN FEAR",
        [EffectTexts.AuraParalysis] = "CANNOT MOVE",
        [EffectTexts.CharmGaze] = "FALLS UNDER A CHARM",
        [EffectTexts.Coughs] = "COUGHS",
        [EffectTexts.Nausea] = "RETCHES",
        [EffectTexts.HealedBy58] = "IS HEALED",
        [EffectTexts.HealedBy62] = "IS HEALED",
        // Curse's handler texts (our words; a Curse module's text/en.json holds the program's)
        [EffectTexts.CotabSnakes] = "STRUGGLES WITH SNAKES",
        [EffectTexts.CotabStupid] = "IS DIMWITTED",
        [EffectTexts.CotabLostSpell] = "LOSES A SPELL",
        [EffectTexts.CotabUnaffected] = "IS NOT AFFECTED",
        [EffectTexts.CotabRunsAway] = "FLEES",
        [EffectTexts.CotabConfused] = "IS BEWILDERED",
        [EffectTexts.CotabBerserk] = "FLIES INTO A RAGE",
        [EffectTexts.CotabEnraged] = "IS FURIOUS",
        [EffectTexts.CotabZapped] = "IS BURNED BY THE SHIELD",
        [EffectTexts.CotabDispelled] = "IS SENT AWAY",
        [EffectTexts.CotabResistsDispelEvil] = "WITHSTANDS THE DISPEL",
        [EffectTexts.CotabSuffocates] = "CHOKES TO DEATH",
        [EffectTexts.CotabGoesBerzerk] = "FLIES INTO A RAGE",
        [EffectTexts.CotabParalyzed] = "CANNOT MOVE",
        [EffectTexts.CotabEngulfs] = "SWALLOWS ",
        [EffectTexts.CotabHugs] = "CRUSHES ",
        [EffectTexts.CotabFlameType] = "SHIELD: ",
        [EffectTexts.CotabHotCold] = "HOT COLD",
        [EffectTexts.CotabAbortSpell] = "GIVE UP THE SPELL? ",
        [EffectTexts.CotabAbortYesNo] = "YES NO",
        [EffectTexts.CotabMiscasts] = "FUMBLES THE SPELL",
        [EffectTexts.CotabTeleports] = "STEPS THROUGH SPACE",
        [EffectTexts.CotabDeadlyCloud] = "CONJURES A DEADLY FOG",
        [EffectTexts.CotabTerror] = "PANICS AND RUNS",
        [EffectTexts.CotabClumsy] = "GROWS AWKWARD",
        [EffectTexts.CotabEntangled] = "IS CAUGHT IN THE VINES",
        [EffectTexts.CotabHighlighted] = "GLOWS IN THE DARK",
        [EffectTexts.CotabGazes] = "GAZES",
        [EffectTexts.CotabReflects] = "TURNS THE GAZE BACK",
        [EffectTexts.CotabStoned] = "TURNS TO STONE",
        [EffectTexts.CotabBreathes] = "BREATHES LIGHTNING",
        [EffectTexts.CotabSpitsAcid] = "SPITS ACID",
        [EffectTexts.CotabSpitsAndMisses] = "SPITS ACID WIDE",
        [EffectTexts.CotabBreathesAcid] = "BREATHES A CONE OF ACID",
        [EffectTexts.CotabBreathesFire] = "BREATHES A CONE OF FIRE",
        [EffectTexts.CotabBitesFire] = "SCORCHES WITH FIRE",
        [EffectTexts.CotabThrowsLightning] = "HURLS A BOLT",
        [EffectTexts.CotabIsParalyzed] = "IS FROZEN IN PLACE",
        [EffectTexts.CotabDisintegrateRay] = "SHOOTS A DISINTEGRATION BEAM",
        [EffectTexts.CotabDisintegrated] = "TURNS TO DUST",
        [EffectTexts.CotabStoneRay] = "SHOOTS A PETRIFYING BEAM",
        [EffectTexts.CotabRayStoned] = "TURNS TO STONE",
        [EffectTexts.CotabDeathRay] = "SHOOTS A DEATH BEAM",
        [EffectTexts.CotabRayKilled] = "DIES",
        [EffectTexts.CotabWoundsYou] = "SHOOTS A SEARING BEAM",
        [EffectTexts.SotsbSwallowed] = "IS SWALLOWED",
        [EffectTexts.SotsbBelches] = "LOOKS SATISFIED",
        [EffectTexts.SotsbDigested] = "IS GONE FOR GOOD",
        [EffectTexts.PodGatesIn] = "GATES IN",
        [EffectTexts.PodNotAnswered] = "SUMMONS IS NOT ANSWERED",
        // CoK's own handler texts, group D1 (our words)
        [CokEffectTexts.GoesMad] = "GOES WILD",
        [CokEffectTexts.NewForm] = "RISES IN ANOTHER SHAPE",
        [CokEffectTexts.Immolates] = "BURSTS INTO FLAME",
        [CokEffectTexts.Explodes] = "BLOWS APART",
        [CokEffectTexts.Stunned] = "IS DAZED",
        [CokEffectTexts.Zapped] = "IS JOLTED",
        [CokEffectTexts.BreathesPoison] = "EXHALES A POISON CLOUD",
        [CokEffectTexts.ThrowsFireball] = "HURLS A FIREBALL",
        [CokEffectTexts.Breathes] = "BREATHES A CONE OF ",
        [CokEffectTexts.WordCold] = "FROST",
        [CokEffectTexts.WordFire] = "FIRE",
        [CokEffectTexts.LosesWeapon] = "IS DISARMED",
        [CokEffectTexts.Reflects] = "TURNS THE SPELL BACK",
        // DKoK's own handler texts (our words)
        [DkkEffectTexts.Dispelled] = "IS BANISHED",
        [DkkEffectTexts.ResistsDispel] = "WITHSTANDS THE BANISHING",
        [DkkEffectTexts.Drained] = "LOSES LIFE FORCE",
        [DkkEffectTexts.DrainDies] = "IS DRAINED DRY AND DIES",
        [DkkEffectTexts.DrainCollapses] = "FALLS, DRAINED OF STRENGTH",
        [DkkEffectTexts.Smoke] = "CANNOT SEE FOR SMOKE",
        [DkkEffectTexts.Gazes] = "STARES!",
        [DkkEffectTexts.WordAcid] = "ACID",
        [DkkEffectTexts.WordDeath] = "DEATH",
        // CoK's own handler texts, group D4 (our words)
        [CokD4Texts.Stench] = "GIVES OFF A FOUL REEK",
        [CokD4Texts.Terrified] = "IS SEIZED BY TERROR",
        [CokD4Texts.Afraid] = "IS SHAKEN",
        [CokD4Texts.EnergyBolt] = "LOOSES A BOLT OF ENERGY",
        [CokD5Texts.Acid] = "MELTS INTO A POOL OF ACID",
        [CokD5Texts.AcidGone] = "- ITS POOL OF ACID SOAKS AWAY",
        [CokD5Texts.GatesIn] = "IS CALLED INTO THE FIGHT",
        // Death Knights' own spell texts (our words)
        [DkkSpellTexts.Is] = "IS ",
        [DkkSpellTexts.BlessedWord] = "GIVEN COURAGE",
        [DkkSpellTexts.BarkskinWords] = "SKINNED IN BARK",
        [DkkSpellTexts.RegainsIntellect] = "THINKS CLEARLY AGAIN",
        [DkkSpellTexts.NowEighteen] = "IS A YOUTH OF 18",
        [DkkSpellTexts.Younger] = "LOSES SOME YEARS",
        [DkkSpellTexts.CoveredInFlame] = "BURNS WITHOUT HARM",
        [DkkSpellTexts.Dances] = "CANNOT STOP DANCING",
        [DkkSpellTexts.WordAcid] = "ACID",
        [DkkSpellTexts.WordDeath] = "DEATH",
        // SotSB's own handler texts (our words; a SotSB module's text/en.json holds the program's)
        ["EffectMsg.SotsbTurnedToStone"] = "TURNS TO STONE",
        ["EffectMsg.SotsbParalyzedByPoison"] = "IS FROZEN BY VENOM",
        ["EffectMsg.SotsbTerrified"] = "IS STRUCK WITH FEAR",
        ["EffectMsg.SotsbStaresBlankly"] = "LOOKS ON VACANTLY",
        ["EffectMsg.SotsbSpits"] = "SPITS",
        ["EffectMsg.SotsbSpitsAndMisses"] = "SPITS WIDE",
        ["EffectMsg.SotsbWeakened"] = "SAPPED",
        ["EffectMsg.SotsbMadeStupid"] = "IS DIMWITTED",
        ["EffectMsg.SotsbAnItem"] = "SOMETHING",
        ["EffectMsg.SotsbIs"] = "IS ",
        ["EffectMsg.SotsbGains"] = "RECEIVES ",
        ["EffectMsg.SotsbPoisoned"] = "VENOMED",
        ["EffectMsg.SotsbHealed"] = "MENDED",
        ["EffectMsg.SotsbSlowed"] = "SLUGGISH",
        ["EffectMsg.SotsbGiantStrength"] = "A GIANT'S MIGHT",
        ["EffectMsg.SotsbBlessed"] = "BLESSED",
        ["EffectMsg.SotsbCursed"] = "HEXED",
        ["EffectMsg.SotsbAffected"] = "TOUCHED",
        ["EffectMsg.SotsbProtected"] = "WARDED",
        ["EffectMsg.SotsbResistCold"] = "WARDED FROM COLD",
        ["EffectMsg.SotsbFriendly"] = "AMIABLE",
        ["EffectMsg.SotsbShielded"] = "GUARDED",
        ["EffectMsg.SotsbHeld"] = "FROZEN",
        ["EffectMsg.SotsbResistFire"] = "WARDED FROM FIRE",
        ["EffectMsg.SotsbSilenced"] = "HUSHED",
        ["EffectMsg.SotsbCharmed"] = "BEGUILED",
        ["EffectMsg.SotsbDuplicated"] = "MIRRORED",
        ["EffectMsg.SotsbWeakenedSpell"] = "ENFEEBLED",
        ["EffectMsg.SotsbBlind"] = "SIGHTLESS",
        ["EffectMsg.SotsbDiseased"] = "SICKENED",
        ["EffectMsg.SotsbPrayer"] = "AIDED BY PRAYER",
        ["EffectMsg.SotsbBlinking"] = "FLICKERING",
        ["EffectMsg.SotsbHastened"] = "QUICKENED",
        ["EffectMsg.SotsbHighlighted"] = "OUTLINED",
        ["EffectMsg.SotsbInvisible"] = "UNSEEN",
        ["EffectMsg.SotsbConfused"] = "BEWILDERED",
        ["EffectMsg.SotsbStunned"] = "DAZED",
        // SotSB's ageing test tpov_0089:0387 (SotsbAging; our words, the module's text/en.json holds the program's)
        [SotsbAging.Warning] = "SHOWS GREAT AGE",
        [SotsbAging.Strain] = "THE FIGHT HAS TAKEN ITS TOLL ON ",
        [SotsbAging.StrainEnd] = ".",
        [SotsbAging.He] = "HE",
        [SotsbAging.She] = "SHE",
        [SotsbAging.Crumples] = " FALLS, NEVER TO RISE AGAIN.",
        [SotsbAging.Dies] = "DIES OF OLD AGE",
        [SotsbAging.Continue] = "PRESS ENTER TO GO ON",
        [SotsbAging.NoWitness] = "NO ONE SAW THE OLD HERO FALL.",
        [SotsbAging.Weeps] = " MOURNS AN OLD FRIEND.",
        [SotsbAging.Grief] = " THE PARTY GRIEVES, THEN SEARCHES ",
        [SotsbAging.Body] = " FOR ANYTHING OF VALUE.",
        ["EffectMsg.SotsbBlastGoesOff"] = "THE FIRE BEAD BURSTS",
        [SotsbEffectTexts.XpParty] = "THE PARTY EARNS EXPERIENCE", // ADD EP (our words; the module holds the program's)
        [SotsbEffectTexts.XpMember] = "WELL DONE, ",
        [SotsbEffectTexts.XpMemberEnd] = " EARNS EXPERIENCE",
        ["EffectMsg.SotsbBlastDelay"] = "DELAY IN SEGMENTS (0-50)? ",
        ["EffectMsg.SotsbBlastSet"] = "PLANTS A FIRE BEAD",
        ["EffectMsg.SotsbBreathes"] = "EXHALES ",
        ["EffectMsg.SotsbCold"] = "FROST",
        ["EffectMsg.SotsbFire"] = "FLAME",
    };

    private readonly Dictionary<string, string> _effects = [];
    private readonly Dictionary<CombatMsg, string> _texts = [];

    /// <summary>Our wordings only (no game files, or another version of GAME.OVR).</summary>
    public CombatText()
    {
    }

    public CombatText(PorProgramData? program)
    {
        if (program is null)
            return;
        foreach (var id in Table.Keys.Concat(StartTable.Keys))
            if (program.Text("CombatMsg." + id) is { } s)
                _texts[id] = s;
        // Curse's own keys come from a Curse module's texts (PoR's program has none of them)
        foreach (var key in EffectTexts.All.Concat(EffectTexts.CotabAll))
            if (program.Text(key) is { } s)
                _effects[key] = s;
    }

    /// <summary>A game without PoR's program (Curse): the module's texts by key (<paramref name="keyed"/>): the fight
    /// texts PoR's keys name at Curse's offsets (<c>CombatMsg.*</c>, CotabTextCatalog), the effect texts and Curse's own
    /// (<see cref="EffectTexts.CotabAll"/>); our wordings for any key the module lacks.</summary>
    public CombatText(IReadOnlyDictionary<string, string>? keyed)
    {
        if (keyed is null)
            return;
        foreach (var id in Table.Keys.Concat(StartTable.Keys))
            if (keyed.TryGetValue("CombatMsg." + id, out var s))
                _texts[id] = s;
        // The German Dark Queen marks Target with a capital inside the word. Keep the position before
        // the shell upper-cases the label, for both Aim and the manual cursor.
        if (keyed.ContainsKey("PodCombat.AimMenu"))
        {
            string target = Raw(CombatMsg.Target).Trim();
            TargetKeyIndex = Math.Max(0, target.IndexOf(PodHostScreens.MenuHotkeys([target])[0]));
        }
        foreach (var key in EffectTexts.All.Concat(EffectTexts.CotabAll).Concat(SotsbEffectTexts.All).Concat(SotsbAgingKeys))
            if (keyed.TryGetValue(key, out var s))
                _effects[key] = s;
        // PoD's handler texts by address (PodTextCatalog's PodFx.* keys, s187) and CoK's own (CokTextCatalog, s227)
        foreach (var (key, s) in keyed)
            if (PodEffectTexts.IsKey(key) || key.StartsWith("Gtsf.", StringComparison.Ordinal) // Gateway's by address (GtsfTextCatalog)
                || key.StartsWith("EffectMsg.Cok", StringComparison.Ordinal)
                || key.StartsWith("EffectMsg.Dkk", StringComparison.Ordinal)) // Death Knights' own (DkkTextCatalog)
                _effects[key] = s;
    }

    /// <summary>The keys of SotSB's ageing test (<see cref="SotsbAging"/>), shown through <see cref="Effect(string)"/>.</summary>
    public static readonly IReadOnlyList<string> SotsbAgingKeys =
    [
        SotsbAging.Warning, SotsbAging.Strain, SotsbAging.StrainEnd, SotsbAging.He, SotsbAging.She, SotsbAging.Crumples,
        SotsbAging.Dies, SotsbAging.NoWitness, SotsbAging.Weeps, SotsbAging.Grief, SotsbAging.Body, SotsbAging.Continue,
    ];

    /// <summary>How many of the effect messages came from the game files.</summary>
    public int EffectsFromGame => _effects.Count;

    /// <summary><see cref="Effect(string)"/> for one machine: DOS upper case, the Amiga the program's own case.</summary>
    public string Effect(string key) =>
        key.Contains(SotsbEffectTexts.Join) // SotSB's lines built from two strings ("is " + the word)
            ? string.Concat(key.Split(SotsbEffectTexts.Join).Select(k => Effect(k)))
            : GameText.Cased(_effects.TryGetValue(key, out var s) ? s : EffectTable.TryGetValue(key, out var t) ? t : key);

    /// <summary>True when the module's texts hold the effect text <paramref name="key"/> (a <c>PodFx.*</c> piece, …).</summary>
    public bool HasEffect(string key) => _effects.ContainsKey(key);

    /// <summary>Keys only Curse's program has (its own catalogue entries, <c>CotabTextCatalog.OwnKeys</c>): PoR finds none.</summary>
    public static readonly IReadOnlySet<CombatMsg> CotabOnly = new HashSet<CombatMsg>
    {
        CombatMsg.ViewHeal, CombatMsg.ViewCure, CombatMsg.ViewHealWhom, CombatMsg.ViewHealed, CombatMsg.ViewHealUnaffected,
        CombatMsg.ViewCureWhom, CombatMsg.ViewNotDiseased, CombatMsg.ViewCureAnyway, CombatMsg.ViewCured,
    };

    /// <summary>Keys only SotSB's program has (<c>SotsbTextCatalog</c>): PoR and Curse find none.</summary>
    public static readonly IReadOnlySet<CombatMsg> SotsbOnly = new HashSet<CombatMsg>
    {
        CombatMsg.SotsbMoveDone, CombatMsg.SotsbViewCuresHealthy, CombatMsg.SotsbViewDeposit, CombatMsg.SotsbItemsDeposit, CombatMsg.SotsbLeftInVault,
        CombatMsg.SotsbCannotTargetSelf,
        CombatMsg.SotsbWillYouDeposit, CombatMsg.SotsbScrollOops,
    };

    /// <summary>Keys only the Krynn programs have (<c>CokTextCatalog</c>, <c>DkkTextCatalog</c>, <c>DqkTextCatalog</c>): the others find none.</summary>
    public static readonly IReadOnlySet<CombatMsg> CokOnly =
        Enum.GetValues<CombatMsg>().Where(m => m.ToString() is var n && (n.StartsWith("Cok", StringComparison.Ordinal) || n.StartsWith("Dkk", StringComparison.Ordinal) ||
            n.StartsWith("Dqk", StringComparison.Ordinal) || m is CombatMsg.HandlerBladesEnd or CombatMsg.HandlerAcidDrains)).ToHashSet();

    /// <summary>Keys only Gateway's program has (GtsfTextCatalog).</summary>
    public static readonly IReadOnlySet<CombatMsg> GtsfOnly =
        new HashSet<CombatMsg> { CombatMsg.GtsfMazeClear, CombatMsg.GtsfMazeGoOn, CombatMsg.GtsfMazeEdge };

    /// <summary>How many of the texts came from the game files.</summary>
    public int FromGame => _texts.Count;

    /// <summary>The text as the screen draws it (spaces kept: the program's strings carry their own), in capitals.</summary>
    public string this[CombatMsg id] => GameText.Cased(Raw(id));

    /// <summary>A text in the program's own case.</summary>
    public string Raw(CombatMsg id) => _texts.TryGetValue(id, out var s) ? s : Table.TryGetValue(id, out var t) ? t : StartTable[id];

    private int TargetKeyIndex { get; }

    internal int AimKeyIndex(string word) =>
        TargetKeyIndex > 0 && word == this[CombatMsg.Target].Trim() ? TargetKeyIndex : 0;

    /// <summary>The effect handlers' own texts shown by START 0x16EC(creature, text, row 10, pause 1) (s60).</summary>
    internal static CombatMsg? HandlerMessage(EffectEvent e) => e switch
    {
        EffectEvent.StartsTraining => CombatMsg.HandlerStartsTraining,
        EffectEvent.Hardier => CombatMsg.HandlerHardier,
        EffectEvent.Silenced => CombatMsg.HandlerSilenced,
        EffectEvent.GainsItem => CombatMsg.HandlerGainsItem,
        EffectEvent.LostImage => CombatMsg.HandlerLostImage,
        EffectEvent.Coughing => CombatMsg.HandlerCoughing,
        EffectEvent.Ages => CombatMsg.HandlerAges,
        EffectEvent.MissileDodged => CombatMsg.HandlerAvoids,
        EffectEvent.Weakens => CombatMsg.HandlerWeakened,
        _ => null,
    };

    /// <summary>A spell routine's own text and whether it goes through START 0x2B8B with effect frames.</summary>
    internal static (CombatMsg Text, bool Animated)? SpellMessage(EffectEvent e) => e switch
    {
        EffectEvent.SpellStrengthened => (CombatMsg.HandlerStronger, false),
        EffectEvent.SpellReduced => (CombatMsg.SpellReduced, false),
        EffectEvent.SpellEffectRemoved => (CombatMsg.SpellEffectRemoved, false),
        EffectEvent.SpellCloudFormed => (CombatMsg.SpellCloudFormed, false),
        EffectEvent.SpellBlindnessCured => (CombatMsg.SpellBlindnessCured, true),
        EffectEvent.SpellMagicDispelled => (CombatMsg.SpellMagicDispelled, true),
        EffectEvent.SpellCurseLifted => (CombatMsg.SpellCurseLifted, true),
        EffectEvent.SpellItemUncursed => (CombatMsg.SpellItemUncursed, true),
        EffectEvent.SpellLevelRestored => (CombatMsg.SpellLevelRestored, false),
        _ => null,
    };

    /// <summary>The words of a menu text ("VIEW AIM " → VIEW, AIM): the program builds its menu lines from these.</summary>
    public IReadOnlyList<string> Words(CombatMsg id) => this[id].Split(' ', StringSplitOptions.RemoveEmptyEntries);
}

/// <summary>The spell names from the player's START.EXE (<see cref="PorSpellNames"/>), 1-based.</summary>
public sealed class SpellNames
{
    private readonly IReadOnlyList<string> _names = [];

    public int Count => _names.Count;

    /// <summary>The name of spell <paramref name="id"/> (1-based), or null.</summary>
    public string? this[int id] => id >= 1 && id <= _names.Count ? _names[id - 1] : null;

    public SpellNames()
    {
    }

    public SpellNames(IReadOnlyList<string>? names) => _names = names ?? [];

    /// <summary>Scans the unpacked START.EXE image.</summary>
    public SpellNames(byte[] image) => _names = PorSpellNames.Scan(image);
}

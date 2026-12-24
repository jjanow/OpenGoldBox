using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

public sealed partial class FightKit
{
    /// <summary>
    /// A PoD kit's fight gets PoD's AI unit (PoD <c>tpov_0062</c>, <see cref="PodAi"/>) as the AI's automatic turn, built
    /// with the step rows DS:08E8 (<see cref="AiSteps"/>), the spell table and <see cref="PodKitAiCalls"/>, which connects
    /// the calls other lanes have ported; lane D's aim port (<see cref="PodAim"/>) for the search, target test and
    /// area worth.
    /// </summary>
    /// <summary>PoD's stat recalculation <c>tpov_00ec:0ebf</c> for the kit's fights (<see cref="PodRecalc.Stat(EclCharacter, sbyte)"/>
    /// with the global byte 0x1B), set by GoldBox.Data's PoD kit; null = <see cref="Recalculate"/>'s.</summary>
    public PodRecalc? PodRecalc { get; init; }

    /// <summary>PoD's turn-undead table, the program's DS:09FB on (<see cref="PodTurnUndead"/>); null = none.</summary>
    public byte[]? PodTurnTable { get; init; }

    /// <summary>PoD's area shapes, DS:0A92..0AAA (<see cref="PodAim.AreaShape"/>); null = none.</summary>
    public byte[]? PodAreaShape { get; init; }

    private void AttachPod(Fight fight, MonsterAi ai)
    {
        fight.PodTurnTable = PodTurnTable;
        if (Recalculate is null && (PodRecalc ?? PodRecalcs) is { } recalc)
        {
            // PoD tpov_00ec:0ebf: the attacks' recalculations (tpov_00a1:1403, :18b9) and the effects' run PoD's
            fight.Recalculate = c =>
                recalc.Stat(c, (sbyte)(fight.Memory.PodGlobals is { Length: > 0x1B } g ? g[0x1B] : 0));
            if (fight.Effects is EffectHandlers fx)
                fx.Recalculate = fight.Recalculate;
        }
        if ((PodRecalcs ?? PodRecalc) is { } stats)
            // PoD tpov_00aa:1845 for the WEAPON SETS swaps (ours; the refusal shown as the menu's Ready shows it)
            fight.ReadyItem = (c, item) =>
            {
                if (fight.Effects is not EffectHandlers fx) // a port-only fallback: no PoD effects wired: nothing readied, so a refusal
                    return new ReadyResult(ReadyRefusal.WrongClass, null, false);
                var r = PodReady.ReadyInFight(c, item, stats, fx);
                return new ReadyResult(r.Refusal, r.InTheWay, r.Message != PodReady.Message.None);
            };
        if (Dqk) // a mage's level and range follow the moon (0x0B4E0), also before anybody has cast in this fight
            (fight.Spells as FightSpells)?.Bind(fight);
        var aim = new PodAim(fight, Spells);
        // PoD tpov_00bb:0d5b, the spell's range the aim reads (the AI's search, the area worth, the player's aim):
        // FightSpells.PodRange on the fight's spell unit (unwired it was 1 for every spell)
        aim.RangeSeam = s => fight.Spells is FightSpells fs ? fs.Range(s) : (byte)1;
        // PoD tpov_00a1:4334: the shape table and the global byte 0x21 (before s232 unset: every area a single row of squares)
        aim.AreaShape = PodAreaShape;
        aim.GlobalByte21 = () => fight.Memory.PodGlobals is { Length: > 0x21 } g ? g[0x21] : (byte)0;
        fight.State.NoMissiles = Dqk ? () => fight.DqkUnderWater : null;
        fight.PodAim = aim; // PoD's free attacks tpov_00a1:0979 and flee :0daa count and test through it
        ai.PodTurn = new PodAi(fight, new PodKitAiCalls(fight, aim)
        {
            Key = () => AiKey?.Invoke() ?? 0, Ai = ai, Stats = PodRecalcs ?? PodRecalc, Table = Spells,
        }, AiSteps, Spells);
        if ((PodRecalcs ?? PodRecalc) is { } wired)
            (fight.Spells as FightSpells)?.PodWire(wired); // PoD tpov_00e2:186e / :212c, Restoration tpov_00bb:4eb8 (FightSpells.PodWiring.cs)
    }

    /// <summary>Lane R's recalculations on the program's data segment (<see cref="PodRecalc"/>) for the fights this kit
    /// builds: the spell unit's and the handlers' recalculation, heal and Restoration (<see cref="FightSpells.PodWire"/>).
    /// Null: those calls are reported and skipped.</summary>
    public PodRecalc? PodRecalcs { get; set; }
}

/// <summary>
/// <see cref="PodAiCalls"/> as a PoD fight kit wires it: the calls whose PoD routine has a port. The rest keep
/// <see cref="PodAiCalls"/>'s stand-ins (docs/re/pod-combat-ai.md section 21).
/// </summary>
public sealed class PodKitAiCalls(Fight fight, PodAim aim) : PodAiCalls(fight, aim)
{
    /// <summary>The host's key check (<see cref="FightKit.AiKey"/>: the key waiting, an extended key as its second byte,
    /// 0 for none; the buffer emptied by the read); null: no key.</summary>
    public Func<byte>? Key { get; init; }

    /// <summary>PoD root:6977 / root:6887 (<c>tpov_0062:10d1</c>'s read): the host's key, 0 for none.</summary>
    public override byte ReadKey() => Key?.Invoke() ?? 0;

    /// <summary>PoD <c>tpov_00e2:0caf</c>(0, 0, creature) after the AI's step (PoD <c>tpov_0062:0bca</c>):
    /// <see cref="EffectHandlers.TerrainPod"/>.</summary>
    public override void Terrain(EclCharacter c)
    {
        if (Fight.Effects is EffectHandlers fx)
            fx.TerrainPod(c, Fight.State, false, false);
    }

    /// <summary>PoD <c>tpov_00a1:0979</c>(facing, creature), the free attacks before the AI's step
    /// (<see cref="FightMoves.FreeAttacksPod"/>); the step itself is <see cref="AfterMove"/>.</summary>
    public override void Move(EclCharacter c, byte facing)
    {
        if (Fight.OwnMoves is { } m)
            m.FreeAttacksPod(Fight, c, facing);
    }

    /// <summary>PoD <c>tpov_00a1:076d</c>(facing, creature), the one-square move with the guards <c>:067f</c>
    /// (SotSB's <see cref="FightMoves.MoveOneCotab"/> instruction for instruction).</summary>
    public override void AfterMove(EclCharacter c, byte facing)
    {
        if (Fight.OwnMoves is { } m)
            m.MoveOneCotab(Fight, c, facing);
    }

    /// <summary>PoD <c>tpov_00a1:0daa</c>(creature), the flee (<see cref="FightMoves.FleePod"/>); the program returns 1
    /// either way, so the AI's step ends after one try.</summary>
    public override bool Flee(EclCharacter c)
    {
        if (Fight.OwnMoves is { } m)
            m.FleePod(Fight, c);
        return true;
    }

    /// <summary>PoD <c>tpov_00a1:1329</c>(creature, var limit, var target), the AI's test (PoD <c>tpov_0062:02b4</c>): an
    /// undead to turn (<see cref="PodTurnUndead.Target"/>).</summary>
    public override bool HealTarget(EclCharacter c, ref byte b) =>
        PodTurnUndead.Target(Fight, Fight.PodTurn.Enemies(c), ref b, out _);

    /// <summary>PoD <c>tpov_00a1:10d8</c>(creature), turn undead (PoD <c>tpov_0062:02c7</c>; <see cref="PodTurnUndead.Run"/>).</summary>
    public override void Heal(EclCharacter c) => PodTurnUndead.Run(Fight, c, Fight.PodTurn);

    /// <summary>PoD <c>tpov_00e2:149c</c>(text, 4, creature), the surrender (read s186 lane S3): a creature in play
    /// (+0x1EE) leaves it with status 4 and 0 hit points (any status but 3), off its slot, its actions ended
    /// (<c>tpov_00ec:2cf6</c>) and PoD's drop list <c>:15a0</c>: <see cref="FightMoves.PutOutOfPlay"/>. The line and
    /// the redraws are display; the line (CS:11DC, before the rest, only in play) goes to <see cref="AiMessage.Surrenders"/>.</summary>
    public override void Surrender(EclCharacter c)
    {
        if (c[FightRules.InPlay] != 0)
            Ai?.Message?.Invoke(c, AiMessage.Surrenders);
        if (Fight.OwnMoves is { } m)
            m.PutOutOfPlay(Fight, c, CreatureStatus.Unconscious);
    }

    /// <summary>PoD <c>tpov_0102:1276</c>(creature, class): <see cref="PodRecalc.Level"/>.</summary>
    public override byte ClassLevel(EclCharacter c, byte cls) => PodRecalc.Level(c.Record, cls);

    /// <summary>PoD <c>tpov_00ec:12e6</c>(creature): <see cref="PodRoundStart.Movement"/> with the global byte 0x1B.</summary>
    public override byte Movement(EclCharacter c) => Fight.PodMovement(c);

    /// <summary>PoD <c>tpov_00a1:29d4</c>(creature): <see cref="PodFightRules.FastestEnemyMove"/> over the list.</summary>
    public override byte FastestEnemy(EclCharacter c) => PodFightRules.FastestEnemyMove(Fight.List, c, Movement);

    /// <summary>PoD <c>tpov_00a1:0e67</c>(creature): the attacks left (<see cref="FightRules.RecalcAttacksLeft"/>, pinned by
    /// PodRoundStartProgramTests).</summary>
    public override void AttacksLeft(EclCharacter c) =>
        FightRules.RecalcAttacksLeft(c, Fight.Record(c), Fight.Items, Fight.State, Fight.Effects, cotab: true);

    /// <summary>The global area byte n (VM $n+1): PoD's <see cref="EclMemory.PodGlobals"/>.</summary>
    public override byte Global(int n)
    {
        var g = Fight.Memory.PodGlobals;
        return n >= 0 && n < g.Length ? g[n] : (byte)0;
    }

    /// <summary>PoD <c>tpov_0130:03ec</c>: the sight walk (<see cref="CombatMap.PodSightWalk"/>).</summary>
    public override bool Sight(byte x, byte y, ref byte tx, ref byte ty, ref ushort length)
    {
        if (Fight.Geometry is not CombatMap map)
            return false;
        int ix = tx, iy = ty, range = length;
        bool ok = map.PodSightWalk(x, y, ref ix, ref iy, ref range);
        (tx, ty, length) = ((byte)ix, (byte)iy, (ushort)range);
        return ok;
    }

    /// <summary>The kit's AI (its screen hooks: <see cref="MonsterAi.Message"/>, <see cref="MonsterAi.PanelRedrawn"/>,
    /// <see cref="MonsterAi.ReadyNotice"/>, the Alt-X test <see cref="MonsterAi.AltX"/>); null: the lines are not shown.</summary>
    public MonsterAi? Ai { get; init; }

    /// <summary>Lane R's recalculations on the program's data segment (the ITEMS table and equipment slots Ready reads);
    /// null: readying is skipped.</summary>
    public PodRecalc? Stats { get; init; }

    /// <summary>The spell table (byte 0x0B "when", 0x0C casting time) the AI's cast reads.</summary>
    public SpellTable? Table { get; init; }

    /// <summary>The program's lines on the Client's AI message path (<see cref="MonsterAi.Message"/>): the guard's
    /// (PoD <c>tpov_00ec:2d45</c>) through <see cref="Fight.Guarded"/>; quick magic on / off (PoD <c>tpov_0062:10d1</c>,
    /// CS:10BE / CS:10C7).</summary>
    public override void Line(PodAiText text)
    {
        if (Fight.State.Current is not { } c)
            return;
        switch (text)
        {
            case PodAiText.Guard:
                Fight.Guarded?.Invoke(c);
                break;
            case PodAiText.MagicOn:
                Ai?.Message?.Invoke(c, AiMessage.QuickMagicOn);
                break;
            case PodAiText.MagicOff:
                Ai?.Message?.Invoke(c, AiMessage.QuickMagicOff);
                break;
        }
    }

    /// <summary>PoD <c>tpov_00ec:1b08</c>(creature, text, 10, 1): fleeing in panic (CS:0000) or forced to flee (CS:11CA)
    /// under the creature's name (<see cref="MonsterAi.Message"/>).</summary>
    public override void Say(EclCharacter c, PodAiText text)
    {
        if (text == PodAiText.Panic)
            Ai?.Message?.Invoke(c, AiMessage.FleesInPanic);
        else if (text == PodAiText.Forced)
            Ai?.Message?.Invoke(c, AiMessage.ForcedToFlee);
    }

    /// <summary>PoD <c>tpov_00ec:142f</c>: the step's prompt (<see cref="Fight.AiMoveStarting"/>, the Client's move line).</summary>
    public override void Prompt(EclCharacter c, byte moves) => Fight.AiMoveStarting?.Invoke(c);

    /// <summary>PoD <c>tpov_00ec:0c95</c>(creature): its panel drawn again after the readying
    /// (<see cref="MonsterAi.PanelRedrawn"/>).</summary>
    public override void Panel(EclCharacter c) => Ai?.PanelRedrawn?.Invoke(c);

    /// <summary>
    /// PoD <c>tpov_00a1:3d7e</c>, key 0x2D in the AI's turn: the program's debugging switch (ParamStr(3) against the word
    /// at CS:3D65). Only when the Client enables it (<see cref="MonsterAi.AltX"/>, as the menu's Alt-X): the line
    /// (CS:3D6A) and every side-1 creature out of play (<see cref="FightMenu.GodsIntervene"/>, PodAimRules.AltX's
    /// steps); else nothing (the AI prints no refusal).
    /// </summary>
    public override bool Gods()
    {
        if (Ai?.AltX?.Invoke() != true || Fight.State.Current is not { } c)
            return false;
        Ai.Message?.Invoke(c, AiMessage.GodsIntervene);
        FightMenu.GodsIntervene(Fight);
        return true;
    }

    /// <summary>
    /// PoD <c>tpov_00a1:24cd</c>(spell, 1, var done), the AI's cast (<see cref="PodCast.Cast"/> with flag 1): the spell
    /// cast now (PoD <c>tpov_00bb:121c</c> with the AI's pick <c>tpov_00a1:1f46</c>, <see cref="FightSpells.PodCastNowAi"/>)
    /// and the actions end, or begun (combat +0, the initiative lowered, the caster moved down PoD's turn order DS:AEED
    /// from DS:B011, which then runs that slot again). The done byte.
    /// </summary>
    public override byte CastAi(EclCharacter c, byte spell)
    {
        if (Fight.Spells is not FightSpells fs || Table is null)
            return 0;
        int at = Fight.PodSlot;
        bool done = PodCast.Cast(new AiCastHost(Fight, fs, spell), Fight, Table, spell, 1, Fight.PodOrder!, ref at);
        Fight.PodSlot = at;
        return (byte)(done ? 1 : 0);
    }

    /// <summary>PoD <c>tpov_00bb:121c</c>(spell, 1, 1, var done): a spell begun earlier (combat +0) cast now with the
    /// AI's pick (<see cref="FightSpells.PodCastNowAi"/>); the turn then ends its actions.</summary>
    public override void CastBegun(EclCharacter c, byte spell)
    {
        if (Fight.Spells is FightSpells fs)
            fs.PodCastNowAi(Fight, c, spell);
    }

    /// <summary>
    /// PoD <c>tpov_00aa:1845</c>(item) in the AI's readying (PoD <c>tpov_0062:14e5</c>): <see cref="PodReady.ReadyInFight"/>
    /// on the creature; a refusal it prints (only "already using", "It's Cursed", "Wrong Class": the hands-full line is
    /// not shown for a computer-run creature in a fight) through <see cref="MonsterAi.ReadyNotice"/>. A nil item does
    /// nothing (original-bugs.md "PoD AI readying a nil weapon").
    /// </summary>
    public override void Toggle(EclCharacter c, byte[]? item)
    {
        if (item is null || Stats is not { } recalc || Fight.Effects is not EffectHandlers fx)
            return;
        var r = PodReady.ReadyInFight(c, item, recalc, fx);
        if (r.Message != PodReady.Message.None)
            Ai?.ReadyNotice?.Invoke(c, FightItemScreens.Notice(r.Refusal), r.Refusal == ReadyRefusal.SlotTaken ? r.InTheWay : item);
    }

    /// <summary>PoD <c>tpov_00ec:33e6</c>(1) at a party-side creature's move: the first party-side dying creature in list
    /// order bandaged (<see cref="FightMenu.Bandage"/>: status 4, combat +0x0D = 0) with its line
    /// (<see cref="AiMessage.Bandaged"/>); true when there was one.</summary>
    public override bool PartyHolds()
    {
        var b = FightMenu.Bandage(Fight, true);
        if (b is not null)
            Ai?.Message?.Invoke(b, AiMessage.Bandaged);
        return b is not null;
    }

    // ---- PoD's own combat rows for the defaults that ran PoR / Curse code (s186 lane B) ----

    /// <summary>The readied pointers +0x1AB / +0x1AF / +0x1D7 / +0x1DB as PoD's stat pass rebuilds them
    /// (<see cref="PodCombatRows.Readied"/>: arrows type 0x1E, bolts 0x0C or 0x4A).</summary>
    public override byte[]? Readied(EclCharacter c, PodReadied slot)
    {
        var eq = PodCombatRows.Readied(c, Fight.Items);
        return slot switch
        {
            PodReadied.Weapon => eq[FightRules.SlotWeapon],
            PodReadied.OffHand => eq[FightRules.SlotOffHand],
            PodReadied.Arrows => eq[FightRules.SlotArrows],
            _ => eq[FightRules.SlotBolts],
        };
    }

    /// <summary>PoD <c>tpov_00ec:3280</c>: <see cref="PodCombatRows.HasRangedWeapon"/>.</summary>
    public override bool Ranged(EclCharacter c) => PodCombatRows.HasRangedWeapon(c, Fight.Items);

    /// <summary>PoD <c>tpov_00ec:32c3</c>: <see cref="PodCombatRows.HasThrowableWeapon"/>.</summary>
    public override bool Thrown(EclCharacter c) => PodCombatRows.HasThrowableWeapon(c, Fight.Items);

    /// <summary>PoD <c>tpov_00ec:330e</c>: <see cref="PodCombatRows.FindAmmo"/>.</summary>
    public override bool FindAmmo(EclCharacter c, out byte[]? ammo) => Fight.PodFindAmmo(c, out ammo);

    /// <summary>PoD <c>tpov_00ec:0e7a</c>: <see cref="PodCombatRows.IsHelpless"/> (effects 0x1F, 0x33, 0x34, 0x35).</summary>
    public override bool Helpless(EclCharacter c) => PodCombatRows.IsHelpless(c);

    /// <summary>PoD <c>tpov_00ec:2c22</c>: <see cref="CombatMap.DistancePod"/> (PoD's area search; the base's
    /// <see cref="CombatMap.Distance(EclCharacter, EclCharacter)"/> is PoR's list builder).</summary>
    public override byte Distance(EclCharacter c, EclCharacter target) =>
        Fight.Geometry is CombatMap { Pod: true } m ? (byte)m.DistancePod(c, target) : base.Distance(c, target);

    /// <summary>PoD <c>tpov_00ec:36c5</c>: <see cref="CombatMap.DirectionTowardPod(EclCharacter, EclCharacter)"/> (SotSB's
    /// strict diagonals).</summary>
    public override byte DirectionToward(EclCharacter c, EclCharacter? target) =>
        target is not null && Fight.Geometry is CombatMap { Pod: true } m
            ? (byte)m.DirectionTowardPod(c, target) : base.DirectionToward(c, target);

    /// <summary>What <see cref="PodCast.Cast"/> asks for the AI (flag 1): no spell menu and no cast screen.</summary>
    private sealed class AiCastHost(Fight fight, FightSpells fs, int spell) : IPodCastHost
    {
        public byte ChooseSpell() => 0; // flag 1 always passes the spell
        public void CannotCastHere() { } // not reached: the AI's list holds only spells castable in a fight (byte 0x0B)
        public void PlayerCastScreen(EclCharacter caster) { }
        public void CastNow(int cast, byte flag)
        {
            if (fight.State.Current is { } c)
                fs.PodCastNowAi(fight, c, cast);
        }
        public bool AfterCast(EclCharacter caster)
        {
            fight.EndActions(caster); // PoD tpov_00ec:2cf6
            return true;
        }
        public void Begins(EclCharacter caster) => fs.PodBeginsCasting(caster, spell);
        public int RollD2() => FightRules.Dice(fight.Random, 1, 2);
    }
}

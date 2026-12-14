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
        var aim = new PodAim(fight, Spells);
        fight.PodAim = aim; // PoD's free attacks tpov_00a1:0979 and flee :0daa count and test through it
        ai.PodTurn = new PodAi(fight, new PodKitAiCalls(fight, aim) { Key = () => AiKey?.Invoke() ?? 0 }, AiSteps, Spells);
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

    /// <summary>PoD <c>tpov_0102:1276</c>(creature, class): <see cref="PodRecalc.Level"/>.</summary>
    public override byte ClassLevel(EclCharacter c, byte cls) => PodRecalc.Level(c.Record, cls);

    /// <summary>PoD <c>tpov_00ec:12e6</c>(creature): <see cref="PodRoundStart.Movement"/> with the global byte 0x1B.</summary>
    public override byte Movement(EclCharacter c) => PodRoundStart.Movement(c, Global(PodRoundStart.PartyMoveByte), Fight.Items);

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

    /// <summary>The guard's line (PoD <c>tpov_00ec:2d45</c>) through <see cref="Fight.Guarded"/>.</summary>
    public override void Line(PodAiText text)
    {
        if (text == PodAiText.Guard && Fight.State.Current is { } c)
            Fight.Guarded?.Invoke(c);
    }
}

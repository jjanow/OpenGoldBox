using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// The fight's answers to Dark Queen's handler unit (DqkEffects): the same envelope as Pools' unit has (PodRun), the shared cells, and the
// calls Pools' handlers never make.
public sealed partial class EffectHandlers
{
    private DqkEffects? _dqkUnit;
    private PodEffects? _dqkUnitCells;

    /// <summary>Dark Queen's handler unit on the engine's cells (<see cref="PodEngine"/>); null without one.</summary>
    internal DqkEffects? DqkUnit
    {
        get
        {
            if (podEngine is { } p && !ReferenceEquals(p, _dqkUnitCells))
                (_dqkUnitCells, _dqkUnit) = (p, new DqkEffects(p, new DqkHost(this)));
            return podEngine is null ? null : _dqkUnit;
        }
    }

    /// <summary>The death blasts waiting: 154's (DS:C282), 188's (AD70), 189's (ADC4), and which run (DS:B257, C6F2, C6F3).</summary>
    private readonly List<EclCharacter>[] _dqkBlasts = [[], [], []];
    private readonly bool[] _dqkBlasting = new bool[3];

    /// <summary>Tests: how many wait.</summary>
    internal int DqkBlastsWaiting => _dqkBlasts.Sum(b => b.Count);

    /// <summary>0x5A2EC, called after an attack, a cast and a turn (the fight's flow) and by effects 166 and 182: every waiting death
    /// blast (<see cref="FightSpells.DqkBlasts"/>, proven by DqkSpellProgramTests).</summary>
    public void DqkDeathBlasts() => DqkSpells()?.DqkBlasts(); // tied to the fight: nobody may have cast yet

    /// <summary>The fight's spells, tied to it: a breath or a blast can come before anybody has cast.</summary>
    private FightSpells? DqkSpells()
    {
        if (_attached is not { Spells: FightSpells s } fight)
            return null;
        s.Bind(fight);
        return s;
    }

    private ushort DqkCountedDice(byte count, byte sides)
    {
        PodSetDiceCount(count);
        return FightRules.Dice(_random, count, sides);
    }

    private IReadOnlyList<EclCharacter?> DqkNear(EclCharacter c, byte range, byte size)
    {
        if (Geometry is not CombatMap { Pod: true } map)
        {
            Diag("Dark Queen's near list 0x30177 needs the combat map; nobody found");
            return [c];
        }
        int slot = map.Slot(c);
        var (x, y) = map.SlotPosition(slot);
        map.PodAreaSearch((sbyte)x, (sbyte)y, range, 0xFF, size != 0 ? size : slot == 0 ? map.SlotCount : map.SlotSize(slot));
        return map.Targets.Select(t => map.SlotCreature(t.Slot)).ToList();
    }

    /// <summary>A handler of <see cref="DqkEffects"/> with the cells carried in and out, as <see cref="PodRun"/> does.</summary>
    private void DqkRunUnit(byte id, EclCharacter c, byte[]? node, bool removed) => DqkRunUnit($"effect handler {id}", unit =>
    {
        if (!unit.Run(id, c, node ?? new byte[9], removed))
            Diag($"Dark Queen effect handler {id}: no routine in the table; nothing done");
    });

    /// <summary>A script's PROGRAM 3 (0x328CF, 0x4F66D): one level taken from the chosen character, with the drain's own lines.</summary>
    public void DqkScriptDrain(EclCharacter c) => DqkRunUnit("PROGRAM 3", unit => unit.Drain(c, 1));

    private void DqkRunUnit(string what, Action<DqkEffects> run)
    {
        if (podEngine is not { } p || DqkUnit is not { } unit)
        {
            Diag($"Dark Queen {what}: no handler engine");
            return;
        }
        var f = _fight;
        PodIn(p, f);
        p.Current = CurrentCharacter?.Invoke();
        unit.AttackPhase = f?.AttacksMade[1] ?? 0;
        _podDepth++;
        try
        {
            run(unit);
        }
        finally
        {
            if (--_podDepth == 0 && _podCombatView)
                PodCombatFlush();
        }
        PodOut(p, f);
    }

    /// <summary>0x50A0E: the acid a kapak leaves on one square.</summary>
    internal void DqkAcidPool(int x, int y, EclCharacter c)
    {
        byte rounds = FightRules.Dice(_random, 1, 6);
        if (Geometry is not CombatMap map)
            return;
        byte ground = map.GroundPod(x, y);
        var pool = new CotabCloud { Caster = c, X = x, Y = y, PodRounds = rounds, PodTerrain = DqkAcid };
        pool.Under[1] = ground;
        pool.Used[1] = ground > 0 && map.Tables.Cost(ground) < 0xFF;
        pool.Shown[1] = map.Arena[x, y];
        if (pool.Used[1])
            map.Arena[x, y] = DqkAcid;
        map.PodClouds.Insert(0, pool);
    }

    private sealed class DqkHost(EffectHandlers fx) : IDqkEffectCalls
    {
        private FightSpells? Spells => fx.DqkSpells();
        private CombatMap? Map => fx.Geometry as CombatMap;

        public bool HasCombat(EclCharacter c) => fx.InCombat;
        public IReadOnlyList<EclCharacter?> Near(EclCharacter c, byte range, byte size) => fx.DqkNear(c, range, size);
        public bool StandUp(EclCharacter c, byte hp, PodText text) => fx.PodNested(() => fx.CokEnterFight(c, hp, text.CatalogueKey));
        public void LeaveMap(EclCharacter c) => fx.LeaveMap?.Invoke(c);
        public void DeathBlasts() => fx.PodNested(fx.DqkDeathBlasts);
        public bool PlainFloor(int x, int y) => Map is { } m && m.Tables.Cost(m.Arena[x, y]) == 1;
        public byte Random(byte n) => (byte)fx._random(n);
        public byte Index(EclCharacter c) => (byte)(Map?.Slot(c) ?? 0);
        public EclCharacter? Combatant(byte index) => index == 0 || Map is not { } m || index > m.SlotCount ? null : m.SlotCreature(index);
        public byte MovementCount(EclCharacter c) =>
            fx._attached is { } fight ? fight.PodMovement(c) : // with the water and effect 178
            fx.PodItems() is { } items ? PodRoundStart.Movement(c, (byte)(fx.PodPartyModifier?.Invoke() ?? 0), items) : (byte)0;
        public void Attack(EclCharacter c, EclCharacter target) => fx.PodNested(() =>
        {
            if (fx._attached is { } fight)
                fight.MakeAttack(c, target);
            else
                fx.Diag("Dark Queen's effect 179 attacks in a fight only; nothing done");
        });

        public void AcidPool(int x, int y, EclCharacter c) => fx.DqkAcidPool(x, y, c);

        public void LoseWeapon(EclCharacter owner, byte[] weapon) => fx.PodNested(() =>
        {
            if (fx._attached is not { } fight)
                return;
            if (weapon[0x34] != 0 && fx.podRecalcs is { } r)
                PodReady.ReadyInFight(owner, weapon, r, fx);
            fight.Encounter.CokHeldItems.Add((owner, (byte[])weapon.Clone()));
            owner.Items.Remove(weapon);
        });

        public bool Pick(byte spell) => fx._attached is { } f && Spells is { } s && fx.PodNested(() => fx.PodFightPick(f, s, spell));

        public void Cone(EclCharacter c, byte width, byte length)
        {
            if (Spells is { } s && Map is { } m && m.OnMap(c))
                s.PodCone(length, width, m.Position(c));
        }

        public IReadOnlyList<EclCharacter?> Targets => Spells?.Targets ?? (IReadOnlyList<EclCharacter?>)[];
        public void Fly(EclCharacter c)
        {
            if (Spells is { } s)
                fx.PodFaceTarget(c, s);
        }

        public void Burst(EclCharacter c, byte rings, byte set)
        {
            // 0x4FFE2 reads the slot coordinates even after its size goes to zero.
            // The burst consumes random draws before the nearby damage rolls.
            if (Map is { } m)
                Spells?.DqkBurst(c, rings, set, m);
        }

        public sbyte StrengthToHit(EclCharacter c) => PodRecalc.StrHit(c.Pools);
        public sbyte MissileToHit(EclCharacter c) => SotsbRecalc.DexMissile(c.Pools[0x17]);
        private SpellInfo Row(byte spell) => (Spells?.Table ?? fx.SpellTable)?[spell] ?? default;
        public byte SpellClass(byte spell) => Row(spell).CastClass;
        public byte SpellLevel(byte spell) => Row(spell).Level;
        public byte SpellSave(byte spell) => Row(spell).Save;
        public byte SpellOffensive(byte spell) => Row(spell).Offensive;
        public byte SideCount(int side) => fx._fight?.TeamCount[side & 1] ?? 0;
        public IReadOnlyList<EclCharacter> Everybody => fx.List();
        public bool CountingPlayer => fx._fight?.CalculatingMovement ?? false;
        public bool Resting => fx.DqkResting;
        public int MoonPhase(EclCharacter c) =>
            (fx._attached?.Memory ?? fx.Session) is { } memory ? CokExploreRolls.MoonPhase(memory, c.Record[0x19D]) : 0;
        public bool InDeathBlast => fx._dqkBlasting.Any(b => b);
        public void QueueDeathBlast(byte effect, EclCharacter c)
        {
            var list = fx._dqkBlasts[effect switch { 154 => 0, 188 => 1, _ => 2 }];
            if (list.Count < 20)
                list.Add(c);
        }
    }

    /// <summary>The square type of the kapak's acid (0x50A0E), and of a blade barrier.</summary>
    public const byte DqkAcid = 0x46, PodBlades = 0x1B;

    /// <summary>The scan 0x2AEF1's own answer for acid: one of the squares the creature stands on is a pool.</summary>
    private bool DqkOnAcid(EclCharacter c)
    {
        if (Map is not { } map || map.Slot(c) is not (> 0 and var slot))
            return false;
        var (x, y) = map.SlotPosition(slot);
        for (int i = 0; i < map.IconCells; i++)
            if (map.IconCell(map.SlotSize(slot), i, out int dx, out int dy) && map.Contents(x + dx, y + dy).Terrain == DqkAcid)
                return true;
        return false;
    }

    /// <summary>DS:B7FB, one of the two rests of the camp's FIX runs (set and cleared only in 0x47280): green fire (196) hurts nobody
    /// meanwhile. A plain rest does not set it. The camp's to set.</summary>
    public bool DqkResting { get; set; }
}

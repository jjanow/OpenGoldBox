using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>The texts PoD's AI unit prints (by their source; docs/re/pod-combat-ai.md section 12).</summary>
public enum PodAiText
{
    /// <summary><c>tpov_0062:000f</c>: a creature fleeing, not forced to (CS:0000).</summary>
    Panic,
    /// <summary><c>tpov_0062:10d1</c>: quick magic on / off (CS:10BE / CS:10C7; key 0x32, Alt-M's scan code or '2').</summary>
    MagicOn, MagicOff,
    /// <summary><c>tpov_0062:11e7</c>: forced to flee (CS:11CA), surrenders (CS:11DC).</summary>
    Forced, Surrender,
    /// <summary><c>tpov_00ec:2d45</c>: the guard's line (tpov_00ec CS:2D3C).</summary>
    Guard,
}

/// <summary>
/// The calls Pools of Darkness's AI unit (<c>tpov_0062</c>, <see cref="PodAi"/>) makes out of the unit, one virtual per
/// routine, each with its PoD address. The defaults are stand-ins (all overridden by PodKitAiCalls in FightKit.PodWiring.cs) until the
/// fight kit wires the other units' ports; the oracle test (PodAiProgramTests) overrides every one with the program's
/// scripted answers and logs the calls.
/// </summary>
public class PodAiCalls
{
    public PodAiCalls(Fight fight, PodAim? aim = null)
    {
        Fight = fight;
        Aim = aim;
    }

    public Fight Fight { get; }

    /// <summary>Lane D's aiming port (search, target test, worth round a target); null = the stand-ins below.</summary>
    public PodAim? Aim { get; }

    /// <summary>PoD <c>tpov_00a1:3b4f</c>(creature, range, relaxed, new target, own side): the target search (sets the
    /// combat record's target).</summary>
    public virtual bool Search(EclCharacter c, byte range, bool relaxed, bool forceNew, bool own) =>
        Aim?.Search(c, range, own, forceNew, relaxed) ?? false;

    /// <summary>PoD root:6977 / root:6887: the key pressed, 0 for none (an extended key is read as its second byte).</summary>
    public virtual byte ReadKey() => 0;

    /// <summary>PoD root:6a11: the keyboard buffer emptied (every key check ends with it).</summary>
    public virtual void FlushKeys() { }

    /// <summary>PoD <c>tpov_00ec:1aac</c>(text): a line on the message row.</summary>
    public virtual void Line(PodAiText text) { }

    /// <summary>PoD <c>tpov_00a1:3d7e</c>: the gods intervene (key 0x2D: Alt-X's scan code, or '-'), the program's debugging
    /// switch; here nothing (<see cref="PodKitAiCalls.Gods"/> runs it when the Client enables Alt-X).</summary>
    public virtual bool Gods() => false;

    /// <summary>PoD <c>tpov_0108:167d</c>: the view brought up to date at the turn's start.</summary>
    public virtual void View() { }

    /// <summary>PoD <c>tpov_00ec:1bef</c>: the message rows cleared.</summary>
    public virtual void Clear() { }

    /// <summary>PoD <c>tpov_00ec:1b08</c>(creature, text, 10, 1): the creature's name and a line.</summary>
    public virtual void Say(EclCharacter c, PodAiText text) { }

    /// <summary>PoD <c>tpov_00bb:121c</c>(spell, 1, 1, var done): a spell begun earlier cast now.</summary>
    public virtual void CastBegun(EclCharacter c, byte spell) { }

    /// <summary>PoD <c>tpov_0102:1276</c>(creature, class): the creature's level in a class (0 cleric, 2 fighter, 3
    /// paladin, 4 ranger: PoD's class order); wired: PodKitAiCalls (PodRecalc.Level).</summary>
    public virtual byte ClassLevel(EclCharacter c, byte cls) => 0;

    /// <summary>PoD <c>tpov_00a1:1329</c>(creature, var a, var b): someone to heal (b = 0x0D in); wired in PodKitAiCalls; lane C2's
    /// unit, not wired.</summary>
    public virtual bool HealTarget(EclCharacter c, ref byte b) => false;

    /// <summary>PoD <c>tpov_00a1:10d8</c>(creature): the heal itself (lane C2's unit).</summary>
    public virtual void Heal(EclCharacter c) { }

    /// <summary>PoD <c>tpov_00a1:41ef</c>(creature, spell): the worth of casting round the creature (lane D's
    /// <see cref="PodAim.AreaWorth"/>).</summary>
    public virtual sbyte AreaWorth(EclCharacter c, byte spell) => Aim?.AreaWorth(c, spell) ?? 0;

    /// <summary>PoD <c>tpov_00a1:24cd</c>(spell, 1, var result): the AI's cast (aim and cast); the result byte.</summary>
    public virtual byte CastAi(EclCharacter c, byte spell) => 0;

    /// <summary>PoD <c>tpov_00e2:04dd</c>(var creature, trigger): the creature's effects for a trigger (the morale
    /// trigger 0x11 may change the morale cell DS:A7E1, <see cref="PodAi.Morale"/>).</summary>
    public virtual void Trigger(EclCharacter c, int trigger) => Fight.Effects.Trigger(trigger, c, Fight.State);

    /// <summary>PoD <c>tpov_00a1:29d4</c>(creature): the fastest enemy's movement / 2; wired: PodKitAiCalls.</summary>
    public virtual byte FastestEnemy(EclCharacter c) => 0;

    /// <summary>PoD <c>tpov_00ec:12e6</c>(creature): its movement; wired: PodKitAiCalls.</summary>
    public virtual byte Movement(EclCharacter c) => 0;

    /// <summary>PoD <c>tpov_00e2:149c</c>(creature, 4, text): the creature surrenders (status 4).</summary>
    public virtual void Surrender(EclCharacter c) { }

    /// <summary>PoD <c>tpov_00aa:1845</c>(item): an item readied or put away (the program passes nil in one place:
    /// original-bugs.md "PoD AI readying a nil weapon"; nothing happens for null).</summary>
    public virtual void Toggle(EclCharacter c, byte[]? item) { }

    /// <summary>PoD <c>tpov_00ec:0ebf</c>(creature): the stat recalculation.</summary>
    public virtual void Recalc(EclCharacter c) => Fight.RecalculateStats(c);

    /// <summary>PoD <c>tpov_00a1:0e67</c>(creature): the attacks left recounted (lane C2's unit).</summary>
    public virtual void AttacksLeft(EclCharacter c) { }

    /// <summary>PoD <c>tpov_00ec:0c95</c>(creature): the creature's panel drawn again.</summary>
    public virtual void Panel(EclCharacter c) { }

    /// <summary>PoD <c>tpov_00ec:2a6f</c>(creature, range, own side): the creatures of the other side (own: its side)
    /// within range, in slot order (the list DS:AE8E).</summary>
    public virtual IReadOnlyList<EclCharacter> Near(EclCharacter c, byte range, bool own) =>
        Aim?.NearList(c, range, own).OfType<EclCharacter>().ToList() ?? [];

    /// <summary>The readied pointers (+0x1AB weapon, +0x1AF off hand, +0x1D7 arrows, +0x1DB bolts) the stat
    /// recalculation keeps: here the readied items by their slot.</summary>
    public virtual byte[]? Readied(EclCharacter c, PodReadied slot)
    {
        var eq = FightRules.Equipment(c, Fight.Items);
        return slot switch
        {
            PodReadied.Weapon => eq[FightRules.SlotWeapon],
            PodReadied.OffHand => eq[FightRules.SlotOffHand],
            PodReadied.Arrows => eq[FightRules.SlotArrows],
            _ => eq[FightRules.SlotBolts],
        };
    }

    /// <summary>PoD <c>tpov_00ec:142f</c> / root:4b44: the step's prompt with the moves left (movement / 2).</summary>
    public virtual void Prompt(EclCharacter c, byte moves) { }

    /// <summary>PoD <c>tpov_00ec:36c5</c>(creature, target): the direction toward the target.</summary>
    public virtual byte DirectionToward(EclCharacter c, EclCharacter? target) =>
        target is null ? (byte)0 : (byte)(Fight.Geometry.DirectionToward(c, target) & 0xFF);

    /// <summary>PoD <c>tpov_0062:05e2</c>(creature, attempt, base direction, var edge): the step test
    /// (<see cref="MonsterAi.CanStepPod"/>; pinned by PodStepProgramTests).</summary>
    public virtual bool StepTest(EclCharacter c, int attempt, int baseDir, IReadOnlyList<byte> steps, out bool edge)
    {
        edge = false;
        if (Fight.Map is not CombatMap map)
            return false;
        var rec = Fight.Record(c);
        int row = rec[MonsterAi.StepRow];
        int i = row * 5 + attempt;
        int dir = ((i < steps.Count ? steps[i] : 0) + baseDir) % 8;
        return MonsterAi.CanStepPod(Fight, c, dir, map.ProbePod(c, dir), t => map.MoveCost((byte)t), out edge);
    }

    /// <summary>PoD <c>tpov_00a1:0daa</c>(creature): off the map at the edge (lane C2's unit); the result.</summary>
    public virtual bool Flee(EclCharacter c) => true;

    /// <summary>PoD <c>tpov_0135:0805</c>(creature, 0): whether the creature's square is in view.</summary>
    public virtual bool Seen(EclCharacter c) => true;

    /// <summary>PoD <c>tpov_0135:0baf</c>(creature, direction, 0, 0): the creature turned to face its step.</summary>
    public virtual void Face(EclCharacter c, byte dir) => Fight.Record(c)[CombatRecord.Facing] = Fight.DqkFacing(c, dir);

    /// <summary>PoD <c>tpov_00a1:0979</c>(creature, facing): the step itself (lane C2's unit).</summary>
    public virtual void Move(EclCharacter c, byte facing) => Fight.Moves.Step(Fight, c, facing);

    /// <summary>PoD <c>tpov_00a1:076d</c>(creature, facing): after a step with movement left (lane C2's unit).</summary>
    public virtual void AfterMove(EclCharacter c, byte facing) { }

    /// <summary>PoD <c>tpov_00ec:0e7a</c>(creature): helpless.</summary>
    public virtual bool Helpless(EclCharacter c) => FightRules.IsHelpless(c);

    /// <summary>PoD <c>tpov_00e2:0caf</c>(creature, 0, 0): the square's effects after a step.</summary>
    public virtual void Terrain(EclCharacter c) { }

    /// <summary>PoD <c>tpov_00ec:3280</c>(creature): a ranged weapon readied.</summary>
    public virtual bool Ranged(EclCharacter c) => FightRules.HasRangedWeapon(c, Fight.Items);

    /// <summary>PoD <c>tpov_00ec:32c3</c>(creature): a throwing weapon readied.</summary>
    public virtual bool Thrown(EclCharacter c) => FightRules.HasThrowableWeapon(c, Fight.Items);

    /// <summary>PoD <c>tpov_00ec:33e6</c>(1): asked for a party-side creature at the move's start (true: its initiative
    /// is cleared): the first party-side dying creature bandaged (<see cref="PodKitAiCalls.PartyHolds"/>); here none.</summary>
    public virtual bool PartyHolds() => false;

    /// <summary>PoD <c>tpov_00a1:0fae</c>(creature, target, own side): may the creature target it (lane D's
    /// <see cref="PodAim.CanTarget"/>).</summary>
    public virtual bool CanTarget(EclCharacter c, EclCharacter target, bool own) => Aim?.CanTarget(own, target, c) ?? true;

    /// <summary>PoD <c>tpov_0135:0ca2</c> / <c>:0cca</c>(creature): its square.</summary>
    public virtual (byte X, byte Y) Square(EclCharacter c)
    {
        var (x, y) = Fight.Map is CombatMap m ? m.SlotPosition(m.Slot(c)) : (0, 0);
        return ((byte)x, (byte)y);
    }

    /// <summary>PoD <c>tpov_0130:03ec</c>(x, y, var target x, var target y, var range): a line reaches the target
    /// within range; the length in <paramref name="length"/>.</summary>
    public virtual bool Sight(byte x, byte y, ref byte tx, ref byte ty, ref ushort length) => false;

    /// <summary>The arena's obstacle byte ([DS:A6E0] + 6) set to 0 before the move / attack's line (obstacles count).</summary>
    public virtual void ObstaclesOn()
    {
        if (Fight.Map is CombatMap map)
            map.Arena.LineMode = 0;
    }

    /// <summary>PoD <c>tpov_00ec:2c22</c>(creature, target): the distance.</summary>
    public virtual byte Distance(EclCharacter c, EclCharacter target) => (byte)Fight.Geometry.Distance(c, target);

    /// <summary>PoD <c>tpov_0135:0a4d</c>(x, y, 2, direction): the view scrolled toward the target.</summary>
    public virtual void ScrollView(byte x, byte y, byte dir) { }

    /// <summary>PoD <c>tpov_00a1:182a</c>(creature, target): before the attack (lane C2's unit).</summary>
    public virtual void BeforeAttack(EclCharacter c, EclCharacter target) { }

    /// <summary>PoD <c>tpov_00ec:330e</c>(creature, var ammunition): the ammunition for the readied weapon.</summary>
    public virtual bool FindAmmo(EclCharacter c, out byte[]? ammo) => FightRules.FindRangedAmmo(c, Fight.Items, out ammo);

    /// <summary>PoD <c>tpov_00a1:18b9</c>(creature, target, 0, ammunition, var done): the attack (lane C2's unit); the
    /// done byte.</summary>
    public virtual bool Attack(EclCharacter c, EclCharacter target, byte[]? ammo) => Fight.Attack(c, target, false, ammo).ActionsDone;

    /// <summary>The global area's byte <paramref name="n"/> (PoD [DS:87F8] + n, VM $n+1): 1 and 0x1A are read here.</summary>
    public virtual byte Global(int n) => (byte)Fight.Memory.Read((ushort)(n + 1));
}

/// <summary>The readied pointers of PoD's record (+0x1AB, +0x1AF, +0x1D7, +0x1DB).</summary>
public enum PodReadied
{
    Weapon, OffHand, Arrows, Bolts,
}

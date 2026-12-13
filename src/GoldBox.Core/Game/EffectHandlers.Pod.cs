using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// Pools of Darkness v1.10: the hook from the shared effect engine to PoD's handler unit tpov_007c (PodEffects,
// docs/re/pod-effects.md). PoD's class dispatch (tpov_00e2:04dd / :026d, EffectHandlers.PodDispatch.cs) calls its
// PodHandler delegate with an effect id; setting PodEngine (or UsePodEngine) points it at PodRun.
public sealed partial class EffectHandlers
{
    /// <summary>PoD: the handler unit tpov_007c (its cells, records and calls out); null for the other games. Setting it
    /// points the PoD dispatch's <see cref="PodHandler"/> at <see cref="PodRun"/>.</summary>
    public PodEffects? PodEngine
    {
        get => podEngine;
        set
        {
            podEngine = value;
            PodHandler = value is null ? null : PodRun;
            if (value is not null)
                value.SpellUnit = PodSpellUnitHandler; // PoD tpov_00bb's handlers (EffectHandlers.PodSpellUnit.cs)
        }
    }

    private PodEffects? podEngine;

    /// <summary>The PoD host's answers to the handler unit's calls the engine has no piece for (<see cref="PodEffectSeams"/>).</summary>
    public PodEffectSeams PodSeams { get; } = new();

    /// <summary>
    /// PoD's recalculations (<see cref="PodRecalc"/>) for the handlers' calls out and the effect removal: the stat
    /// recalculation PoD <c>tpov_00ec:0ebf</c> (with <see cref="PodPartyModifier"/>), the class recalculation
    /// <c>tpov_0102:02f5</c>, the heal <c>tpov_00e2:212c</c>, the level <c>tpov_0102:1276</c>, and the removal's
    /// ability reruns (PoD <c>tpov_00e2:0104</c>: 0x0E → Charisma, 0x0C / 0x26 → Strength). Setting it points the
    /// recalculations' effect undo (<see cref="PodRecalc.UndoHandler"/>, PoD <c>tpov_00e2:00bd</c>) at this engine's
    /// handlers. Null: those calls are reported in <see cref="Diagnostics"/>.
    /// </summary>
    public PodRecalc? PodRecalcs
    {
        get => podRecalcs;
        set
        {
            podRecalcs = value;
            if (value is not null)
                value.UndoHandler = (c, node) => CallHandler(node[0], c, node, true); // PoD tpov_00e2:00bd(id, c, node, 1)
        }
    }

    private PodRecalc? podRecalcs;

    /// <summary>PoD's training rules for the experience of a level (<c>tpov_0102:12d1</c>, <see cref="PodTraining.ExperienceFor"/>);
    /// null: reported.</summary>
    public PodTraining? PodTrainingRules { get; set; }

    /// <summary>The signed global byte 0x1B of DS:87F8's area the stat recalculation adds to the movement (the host's
    /// globals); 0 when unset.</summary>
    public Func<sbyte>? PodPartyModifier { get; set; }

    /// <summary>DS:880C = 5 (a fight) for the heal PoD <c>tpov_00e2:212c</c> (an unconscious creature healed outside a
    /// fight stands up); unset: a fight (the engine's usual place; a camp host sets it).</summary>
    public Func<bool>? PodInFight { get; set; }

    /// <summary>PoD <c>tpov_00e2:0104</c>'s tail after an effect leaves: the ability reruns (true: PoD's ran, Curse's
    /// must not).</summary>
    private bool PodRemoved(EclCharacter c, byte id)
    {
        if (!PodRolls || podRecalcs is not { } r)
            return false;
        if (id == 0x0E)
            r.Abilities(c, 5);
        else if (id is 0x0C or 0x26)
            r.Abilities(c, 0);
        return true;
    }

    /// <summary>Sets <see cref="PodEngine"/> to a PoD handler unit whose calls out run on this engine
    /// (<see cref="PodHost"/>); returns it for the host's other inputs (CombatOf, ItemsOf, tables).</summary>
    public PodEffects UsePodEngine()
    {
        var e = new PodEffects(new PodHost(this));
        PodEngine = e;
        return e;
    }

    /// <summary>PoD's handler of <paramref name="id"/> (PoD table DS:A7E6, built by tpov_007c:32f6) on carrier
    /// <paramref name="c"/> with its node (a nil node: an empty 9-byte record; id 0x7F needs its item). The shared
    /// cells are copied into PoD's DS:A7D0..A7E9 and back around the handler; an id without a PoD handler goes to
    /// <see cref="Diagnostics"/>.</summary>
    public void PodRun(byte id, EclCharacter c, byte[]? node, bool removed)
    {
        if (podEngine is not { } p)
        {
            Diagnostics.Add($"PoD handler {id}: no PoD engine");
            return;
        }
        var f = _fight;
        p.SaveRoll = Cells.SaveRoll;
        p.PendingEffect = Cells.PendingEffect;
        p.Spell = Cells.Spell;
        p.Lock = Cells.Lock;
        p.MultiTarget = Cells.MultiTarget;
        p.SaveType = Cells.SaveType;
        p.Other = Cells.Other;
        p.Current = CurrentCharacter?.Invoke();
        if (f is not null)
        {
            p.ElementMask = f.DamageFlags;
            p.Damage = (short)PodDamage(f); // DS:A7D8, the word (EffectHandlers.PodWord.cs)
            p.TargetBlocked = f.TargetBlocked;
            p.AttackRoll = (byte)f.AttackRoll;
            p.Morale = f.Morale;
        }
        p.Cell9CFE = SotsbCell7D44;
        _podDepth++;
        try
        {
            p.Handler(id, c, node ?? new byte[9], removed);
        }
        finally
        {
            if (--_podDepth == 0 && _podCombatView)
                PodCombatFlush();
        }
        SotsbCell7D44 = p.Cell9CFE; // PoD DS:9CFE, an age changed (handler 0x27, PoD tpov_007c:0eb6): the fight end's ageing
        Cells.SaveRoll = p.SaveRoll;
        Cells.PendingEffect = p.PendingEffect;
        Cells.Spell = p.Spell;
        Cells.Lock = p.Lock;
        Cells.MultiTarget = p.MultiTarget;
        Cells.SaveType = p.SaveType;
        Cells.Other = p.Other;
        if (f is not null)
        {
            // DS:A7D8 is a word; Core's damage cell a byte (as in tpov_00e2:1d19's port)
            f.DamageFlags = p.ElementMask;
            SetPodDamage(f, p.Damage);
            f.TargetBlocked = p.TargetBlocked;
            f.AttackRoll = (sbyte)p.AttackRoll;
            f.Morale = p.Morale;
        }
        foreach (var d in p.Diagnostics)
            Diagnostics.Add(d);
        p.Diagnostics.Clear();
    }

    // The combat record view (PodEffects.CombatOf): PoD's handlers read and write a creature's 0x16-byte combat record
    // (record +0x1E7, the far pointer +9 its other creature); the fight keeps ours (CombatRecord, PoD's raw byte r at our
    // ToModel(r), FightKit.Pod.cs). A view is made on first use in a handler run, shared by the nested handler calls;
    // when the outermost run ends, only the bytes (and the other creature) the handlers changed are written to the
    // fight's record, so what the fight itself did meanwhile (a creature downed: PoD tpov_0135:0f14 clears +3, +5, +6)
    // stays.
    private readonly Dictionary<EclCharacter, (CombatRecord Rec, PodCombat View, byte[] Was, EclCharacter? WasTarget)> _podCombat =
        new(ReferenceEqualityComparer.Instance);
    private int _podDepth;
    private bool _podCombatView;

    /// <summary>The handler unit's combat records (<see cref="PodEffects.CombatOf"/>) are views over the attached
    /// fight's (<see cref="Attach(Fight)"/>); the PoD fight host's choice (tests that script CombatOf leave it off).</summary>
    public void UsePodCombatView()
    {
        _podCombatView = true;
        if (podEngine is { } p)
            p.CombatOf = PodCombatOf;
    }

    /// <summary>Tests: the fight state the views read (as <see cref="Trigger"/> / <see cref="Attach(Fight)"/> set it).</summary>
    internal void PodUseFightState(FightState s) => _fight = s;

    private PodCombat PodCombatOf(EclCharacter c)
    {
        if (!_podCombat.TryGetValue(c, out var v))
        {
            var rec = _fight.Record(c);
            var raw = PodCombatRecord.Raw(rec);
            _podCombat[c] = v = (rec, new PodCombat((byte[])raw.Clone()) { Target = rec.Other }, raw, rec.Other);
        }
        return v.View;
    }

    private void PodCombatFlush()
    {
        foreach (var (rec, view, was, wasTarget) in _podCombat.Values)
        {
            for (int r = 0; r < PodCombatRecord.Size; r++)
                if (view.Bytes[r] != was[r])
                    rec[PodCombatRecord.ToModel(r)] = view.Bytes[r];
            if (!ReferenceEquals(view.Target, wasTarget))
                rec.Other = view.Target;
        }
        _podCombat.Clear();
    }

    /// <summary>
    /// The calls out of tpov_007c on this engine: dice, effect lookup / add / removal, saving throws, non-weapon
    /// damage and handler calls are the engine's; the display calls (messages, panels, icons, rays, delays) do nothing
    /// here (the Client's); the rest (DS:AB3E's pick, the item list, the level-drain bookkeeping) are reported in
    /// <see cref="Diagnostics"/> until their hosts exist.
    /// </summary>
    private sealed class PodHost(EffectHandlers fx) : IPodEffectCalls
    {
        private void Missing(string what) => fx.Diagnostics.Add($"PoD handler call {what}: no host yet");

        public byte Dice(byte count, byte sides) => FightRules.Dice(fx._random, count, sides);
        public byte Dice2(byte count, byte sides) => FightRules.Dice(fx._random, count, sides);
        public bool Save(EclCharacter c, byte type, byte modifier) => fx.SavingThrow(c, type, (sbyte)modifier);
        public void RemoveEffect(EclCharacter c, byte id, byte[]? node) => fx.RemoveEffect(c, id, node);
        public void AddEffect(EclCharacter c, byte id, ushort duration, byte param, byte removal) =>
            EffectHandlers.AddEffect(c, id, duration, param, removal != 0);
        // PoD tpov_00e2:2039 is Curse's effect add with its message (docs/re/pod-spells.md section 5): (a) the save-negates
        // byte, (b) saved; the text's catalogue key is not mapped from PoD's code offsets yet [?] (no message shown).
        public void AddEffectText(EclCharacter c, byte id, ushort duration, byte param, byte removal, byte a, byte b, PodText text) =>
            fx.AddEffectWithMessage(c, id, duration, param, removal != 0, a, b != 0, EffectEvent.EffectGained);
        public void Damage(EclCharacter c, ushort damage, byte reduction, byte saved) =>
            fx.PodNonWeaponDamage(c, damage, reduction, saved != 0);
        public void CallHandler(byte id, EclCharacter c, byte[]? node, byte removed) => fx.CallHandler(id, c, node, removed != 0);
        public bool Heal(EclCharacter c, byte amount, byte flag)
        {
            // PoD tpov_00e2:212c(record, amount, flag): in a fight when DS:880C = 5 (PodInFight)
            if (fx.podRecalcs is null)
            {
                Missing("tpov_00e2:212c");
                return false;
            }
            return PodRecalc.Heal(c.Record, amount, flag != 0, fx.PodInFight?.Invoke() ?? true);
        }
        public void CombatLine(EclCharacter c, byte a, PodText text) { }
        public byte[]? FindEffect(EclCharacter c, byte id) => EffectHandlers.FindEffect(c, id);
        public byte[]? FindAmmo(EclCharacter c) => null;
        public void Recalc(EclCharacter c)
        {
            if (fx.podRecalcs is { } r)
                r.Stat(c, fx.PodPartyModifier?.Invoke() ?? 0); // PoD tpov_00ec:0ebf
            else if (fx.PodSeams.Recalc is { } sr)
                sr(c);
            else
                Missing("tpov_00ec:0ebf");
        }
        public void EndActions(EclCharacter c) => PodCombatRows.EndActions(fx._fight.Record(c)); // PoD tpov_00ec:2cf6 (lane D3)
        public void CountTeams() { }
        public void Message(EclCharacter c, PodText text, byte colour, byte row) { }
        public void ClearMessages() { }
        public void EffectMessage(EclCharacter c, byte flag, PodText text) { }
        public void HealedMessage(EclCharacter c) { }
        public void Panel(EclCharacter c) { }
        public void Status(EclCharacter c, byte isCurrent) { }
        public void ForgetSpell(EclCharacter c, byte spell) => Missing("tpov_00ec:186d");
        public byte Distance(EclCharacter a, EclCharacter b)
        {
            if (fx.Geometry is CombatMap { Pod: true } map)
                return (byte)map.DistancePod(a, b); // PoD tpov_00ec:2c22 (lane D3's CombatMap.DistancePod)
            Missing("tpov_00ec:2c22");
            return 0xFF;
        }
        public byte Side(EclCharacter c) => c[0x1EF];
        public byte StrengthBonus(EclCharacter c)
        {
            Missing("tpov_00ec:1712");
            return 0;
        }
        public byte MapX(EclCharacter c) => 0;
        public byte MapY(EclCharacter c) => 0;
        public byte MapIcon(EclCharacter c) => 0;
        public void DrawIcon(byte x, byte y, ushort a, byte b, byte icon) { }
        public byte Roll1276(EclCharacter c, byte n) => PodRecalc.Level(c.Record, n); // PoD tpov_0102:1276(class, record)
        public void WindowText(byte a, byte b, byte d, byte e, byte f, byte g, byte h, PodText text) { }
        public EclCharacter? Pick(byte a, byte b, bool intoB16C)
        {
            if (fx.PodSeams.Pick is { } p)
                return p(a, b, intoB16C);
            Missing("DS:AB3E");
            return null;
        }
        public void IconFlash(byte n) { }
        public void Ray(ushort x1, ushort y1, ushort x2, ushort y2, byte a, byte b) { }
        // PoD tpov_00ec:18ef the item off the member's list, as ROB's port takes it (PodRob.Items; the weight recount
        // around it is the caller's [?]).
        public void RemoveItem(EclCharacter c, byte[] item) => c.Items.Remove(item);
        public void AddItem(EclCharacter c, byte[] item)
        {
            if (fx.PodSeams.AddItem is { } a)
                a(c, item);
            else
                Missing("tpov_00ec:19de");
        }
        public void ReadyItem(byte[] item)
        {
            if (fx.PodSeams.ReadyItem is { } r)
                r(item);
            else
                Missing("tpov_00aa:1845");
        }
        public int LevelXp(EclCharacter c, byte level, byte cls)
        {
            if (fx.PodTrainingRules is { } tr)
                return tr.ExperienceFor(cls, level); // PoD tpov_0102:12d1(record, level, class)
            if (fx.PodSeams.LevelXp is { } x)
                return x(c, level, cls);
            Missing("tpov_0102:12d1");
            return 0;
        }
        public void LevelLost(EclCharacter c, byte classByte, byte classes, byte z)
        {
            if (fx.PodSeams.LevelLost is { } l)
                l(c, classByte, classes, z);
            else
                Missing("tpov_00aa:36ba");
        }
        public void ClassRecalc(EclCharacter c)
        {
            if (fx.podRecalcs is { } r)
                r.Class(c); // PoD tpov_0102:02f5
            else if (fx.PodSeams.ClassRecalc is { } sr)
                sr(c);
            else
                Missing("tpov_0102:02f5");
        }
        public void Delay() { }
    }
}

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

    /// <summary>
    /// The level drain's calls out on PoD's path (s186 lane S5): the hit points PoD <c>tpov_00aa:36ba</c>(raise, count,
    /// mask, creature) (<see cref="PodEffectSeams.LevelLost"/>: the lowering <see cref="PodTraining.HitPointsLower"/>
    /// with the most hit points <c>tpov_00aa:3975</c> (<see cref="PodModify.MaxHp"/>), the raise
    /// <see cref="PodTraining.HitPoints"/>; this engine's rolls), and the tables the drain reads: the experience longs
    /// DS:71AE and the class bits DS:6DB9 (<see cref="PodTraining.ClassBits"/>). Seams and tables already set are kept.
    /// </summary>
    public void PodWireLevelDrain(byte[] ds, PodTraining training)
    {
        PodSeams.LevelLost ??= (c, mask, count, raise) =>
        {
            Func<int, int> roll = n => _random((ushort)n);
            if (raise != 0)
                training.HitPoints(c, count, mask, roll);
            else
                training.HitPointsLower(c, count, mask, roll, r => new PodModify(c, ds, NoModifyCalls.Instance).MaxHp(r));
        };
        if (podEngine is { } e)
        {
            e.XpTable ??= ds.AsSpan(PodTraining.Experience, 0xC00).ToArray(); // zeros on Dark Queen's segment: her drain asks LevelXp
            e.ClassTable ??= ds.AsSpan(training.T.ClassBits, 8).ToArray();
        }
    }

    /// <summary><see cref="PodModify"/>'s calls for <see cref="PodModify.MaxHp"/> alone: nothing drawn.</summary>
    private sealed class NoModifyCalls : IPodModifyCalls
    {
        public static readonly NoModifyCalls Instance = new();
        public void Page() { }
        public void Draw(int field, bool lit) { }
        public void Recalc(EclCharacter c) { }
        public void PagePart() { }
        public void Kept(EclCharacter c) { }
    }

    /// <summary>Sets <see cref="PodEngine"/> to a PoD handler unit whose calls out run on this engine
    /// (<see cref="PodHost"/>); returns it for the host's other inputs (CombatOf, ItemsOf, tables).</summary>
    public PodEffects UsePodEngine()
    {
        var e = new PodEffects(new PodHost(this));
        PodEngine = e;
        return e;
    }

    /// <summary>Handler 0x7F, an item's power put on or taken off: with DS:AE80 set PoD <c>tpov_00e2:00bd</c> (Dark Queen's
    /// 0x53775) always runs it, whatever effect the item has; it adds or removes that effect (item +0x3D).</summary>
    public const byte PodItemPower = 0x7F;

    /// <summary>PoD's handler of <paramref name="id"/> (PoD table DS:A7E6, built by tpov_007c:32f6) on carrier
    /// <paramref name="c"/> with its node (a nil node: an empty 9-byte record; id 0x7F needs its item). The shared
    /// cells are copied into PoD's DS:A7D0..A7E9 and back around the handler; an id without a PoD handler goes to
    /// <see cref="Diagnostics"/>.</summary>
    public void PodRun(byte id, EclCharacter c, byte[]? node, bool removed)
    {
        if (DqkOwns(id))
        {
            DqkHandler(id, c, node, removed); // EffectHandlers.Dqk.cs
            return;
        }
        if (podEngine is not { } p)
        {
            Diagnostics.Add($"PoD handler {id}: no PoD engine");
            return;
        }
        var f = _fight;
        PodIn(p, f);
        p.Current = CurrentCharacter?.Invoke();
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
        PodOut(p, f);
    }

    /// <summary>The engine's cells (Core's <see cref="Cells"/> and the fight state) into the handler unit's
    /// DS:A7D0..A7E9 and its other inputs (<see cref="PodFeed"/>).</summary>
    private void PodIn(PodEffects p, FightState? f)
    {
        p.SaveRoll = Cells.SaveRoll;
        p.PendingEffect = Cells.PendingEffect;
        p.Spell = Cells.Spell;
        p.Lock = Cells.Lock;
        p.MultiTarget = Cells.MultiTarget;
        p.SaveType = Cells.SaveType;
        p.Other = Cells.Other;
        if (f is not null)
        {
            p.ElementMask = f.DamageFlags;
            p.Damage = (short)PodDamage(f); // DS:A7D8, the word (EffectHandlers.PodWord.cs)
            p.TargetBlocked = f.TargetBlocked;
            p.AttackRoll = (byte)f.AttackRoll;
            p.Morale = f.Morale;
            p.SetCell(0xA7DF, f.HitsMade[1]); // DS:A7DF, a dodge (0x29) takes one off
        }
        p.Cell9CFE = SotsbCell7D44;
        PodFeed(p, f);
    }

    /// <summary>The handler unit's cells back into the engine's (after a handler, and before a call out of the unit
    /// that may run handlers again: the program's cells are one set, s186 lane S3).</summary>
    private void PodOut(PodEffects p, FightState? f)
    {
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
            f.DamageDice = p.Cell(0xA7D6); // DS:A7D6, the dice count (tpov_00e2:13bf)
            // DS:A7D8 is a word; Core's damage cell a byte (as in tpov_00e2:1d19's port)
            f.DamageFlags = p.ElementMask;
            SetPodDamage(f, p.Damage);
            f.TargetBlocked = p.TargetBlocked;
            f.AttackRoll = (sbyte)p.AttackRoll;
            f.Morale = p.Morale;
            f.HitsMade[1] = p.Cell(0xA7DF);
        }
        foreach (var d in p.Diagnostics)
            Diagnostics.Add(d);
        p.Diagnostics.Clear();
    }

    /// <summary>A call out of the handler unit that may run handlers (a saving throw's class 0x0C, damage's classes 6
    /// and 0x14, an effect added or removed, a handler call): the unit's cells go to the engine first and come back
    /// after, as the program's one set of DS cells would.</summary>
    private T PodNested<T>(Func<T> call)
    {
        if (podEngine is not { } p)
            return call();
        PodOut(p, _fight);
        try
        {
            return call();
        }
        finally
        {
            PodIn(p, _fight);
        }
    }

    private void PodNested(Action call) => PodNested(() => { call(); return 0; });

    /// <summary>
    /// The handler unit's inputs from the game that PoD's program has in its data segment (s186 lane S3): DS:A7D6 the
    /// dice count (<c>tpov_00e2:13bf</c>, <see cref="FightState.DamageDice"/>), DS:A7E9 the natural 17+ hit
    /// (<see cref="Fight.PodHighRoll"/>, read by <c>tpov_007c:2e7e</c>), the readied weapon (record +0x1AB,
    /// <see cref="PodCombatRows.Readied"/>), DS:AE8D the round counter (<see cref="FightState.RoundCounter"/>, handler
    /// 0x59 <c>tpov_007c:2003</c>), the item type table DS:94DD + 16·type (byte 7 of the base item table), the
    /// experience table DS:71AE and the class bits DS:6DB9 (the level drain <c>tpov_007c:24f9</c>) from the
    /// recalculations' data segment. A table the host set itself is kept.
    /// </summary>
    private void PodFeed(PodEffects p, FightState? f)
    {
        if (f is not null)
        {
            p.SetCell(0xA7D6, f.DamageDice);
            p.CellAE8D = f.RoundCounter; // DS:AE8D, the fight's round counter (Fight.Pod, tpov_00bb:6874's first-round test)
            p.CellAED7 = f.AttacksMade[1]; // DS:AED7, the phase-1 attacks made (cleared and counted by tpov_00a1:1403)
        }
        PodFeedSave(p);
        p.SetCell(0xA7E9, _attached is { PodHighRoll: true } ? 1 : 0);
        var items = PodItems();
        if (items is not null)
        {
            if (!p.HasWeaponOf)
                p.WeaponOf = c => PodItems() is { } t ? PodCombatRows.Readied(c, t)[FightRules.SlotWeapon] : null;
            p.ItemTable ??= items.Raw[7..].ToArray();
        }
        if (podRecalcs is { } r)
        {
            p.XpTable ??= r.Bytes(PodTraining.Experience, 0xC00);
            p.ClassTable ??= r.Bytes(r.T.ClassBits, 8);
        }
    }

    /// <summary>
    /// DS:A7E7, the last saving throw made (written only by <c>tpov_00e2:12c9</c>; Curse's DS:6FC2,
    /// <see cref="EffectCells.SaveSucceeded"/>), read by handler 0x32 <c>tpov_007c:1237</c>. Handler 0x36
    /// <c>tpov_007c:126e</c> reads DS:94D5 in the same place, the start menu's "game saved" flag: an original bug (Curse's
    /// pair reads the save for both), fixed: it gets the save too (docs/re/original-bugs.md).
    /// </summary>
    private void PodFeedSave(PodEffects p)
    {
        p.SetCell(0xA7E7, Cells.SaveSucceeded);
        p.Cell94D5 = Cells.SaveSucceeded;
    }

    /// <summary>PoD <c>tpov_00e2:13bf</c>'s DS:A7D6 = count, in the handler unit's cells.</summary>
    private void PodSetDiceCount(byte count)
    {
        podEngine?.SetCell(0xA7D6, count);
        if (_fight is { } f)
            f.DamageDice = count;
    }

    /// <summary>The base item table the handler unit reads: the attached fight's, else the recalculations' DS:94D6.</summary>
    private BaseItemTable? PodItems() =>
        _attached?.Items ?? Items ?? (podRecalcs is { } r ? new BaseItemTable(r.Bytes(PodRecalc.ItemTable, PodRecalc.ItemTableSize)) : null);

    /// <summary>The event of PoD <c>tpov_00e2:0000</c> by the status it sets; the line itself is the handler's own text
    /// (<see cref="StatusText"/>).</summary>
    private static EffectEvent PodStatusEvent(byte status) => status switch
    {
        6 => EffectEvent.FallsDead,
        7 => EffectEvent.Stoned,
        8 => EffectEvent.DeadForever,
        _ => EffectEvent.Collapses,
    };

    /// <summary>A no-op page for PoD's hit-point maximum <c>tpov_00aa:3975</c> (<see cref="PodModify.MaxHp"/>).</summary>
    private sealed class PodNoModifyCalls : IPodModifyCalls
    {
        public void Page() { }
        public void Draw(int field, bool lit) { }
        public void Recalc(EclCharacter c) { }
        public void PagePart() { }
        public void Kept(EclCharacter c) { }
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
    /// here (the Client's); in a fight the map squares and size bytes, DS:AB3E's pick (PoD <c>tpov_00a1:1f46</c>), the
    /// ready <c>tpov_00aa:1845</c> and the forget <c>tpov_00ec:186d</c> are the fight's; the rest come from
    /// <see cref="PodSeams"/> or are reported in <see cref="Diagnostics"/>.
    /// </summary>
    private sealed class PodHost(EffectHandlers fx) : IPodEffectCalls
    {
        private void Missing(string what) => fx.Diagnostics.Add($"PoD handler call {what}: no host yet");

        public byte Dice(byte count, byte sides) => FightRules.Dice(fx._random, count, sides);
        public byte Dice2(byte count, byte sides)
        {
            fx.PodSetDiceCount(count); // PoD tpov_00e2:13bf: DS:A7D6 = count, then :1374
            return FightRules.Dice(fx._random, count, sides);
        }
        // DS:A7E7, written by tpov_00e2:12c9, comes back with the cells (PodFeedSave)
        public bool Save(EclCharacter c, byte type, byte modifier) =>
            fx.PodNested(() => fx.SavingThrow(c, type, (sbyte)modifier));
        public void RemoveEffect(EclCharacter c, byte id, byte[]? node) => fx.PodNested(() => fx.RemoveEffect(c, id, node));
        public void AddEffect(EclCharacter c, byte id, ushort duration, byte param, byte removal) =>
            fx.PodNested(() => EffectHandlers.AddEffect(c, id, duration, param, removal != 0));
        // PoD tpov_00e2:2039 is Curse's effect add with its message (docs/re/pod-spells.md section 5): (a) the save-negates
        // byte, (b) saved; the text (PoD's own string, PodText.CatalogueKey) through tpov_00ec:2601(creature, 1, text)
        // and :1bef, the front end's effect message
        public void AddEffectText(EclCharacter c, byte id, ushort duration, byte param, byte removal, byte a, byte b, PodText text) =>
            fx.PodNested(() => fx.AddEffectWithMessage(c, id, duration, param, removal != 0, a, b != 0, EffectEvent.EffectGained,
                text.CatalogueKey));
        public void Damage(EclCharacter c, ushort damage, byte reduction, byte saved) =>
            fx.PodNested(() => fx.PodNonWeaponDamage(c, damage, reduction, saved != 0));
        public void CallHandler(byte id, EclCharacter c, byte[]? node, byte removed) =>
            fx.PodNested(() => fx.CallHandler(id, c, node, removed != 0));
        public bool Heal(EclCharacter c, byte amount, byte flag)
        {
            // PoD tpov_00e2:212c(record, amount, flag): in a fight when DS:880C = 5 (PodInFight)
            if (fx.podRecalcs is null)
            {
                Missing("tpov_00e2:212c");
                return false;
            }
            return PodRecalc.Heal(c, amount, flag != 0, fx.PodInFight?.Invoke() ?? true);
        }
        // PoD tpov_00e2:0000(creature, status, text): the status set (EffectHandlers.PodInflictStatus)
        public void CombatLine(EclCharacter c, byte a, PodText text) =>
            fx.PodNested(() => fx.PodInflictStatus(c, a, PodStatusEvent(a), text.CatalogueKey));
        public byte[]? FindEffect(EclCharacter c, byte id) => EffectHandlers.FindEffect(c, id);
        // PoD tpov_00ec:330e(creature, var item) (PodCombatRows.FindAmmo)
        public byte[]? FindAmmo(EclCharacter c) =>
            fx._attached is { Dqk: true } f ? f.PodFindAmmo(c, out var hers) ? hers : null
                : fx.PodItems() is { } items && PodCombatRows.FindAmmo(c, items, out var ammo) ? ammo : null;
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
        public void CountTeams() => FightRules.CountTeams(fx.List(), fx._fight); // PoD tpov_00ec:2a17 (DS:AE8E)
        // PoD tpov_00ec:1b08(creature, text, row, pause): Curse's tpov_00ed:1788, the front end's handler line
        public void Message(EclCharacter c, PodText text, byte row, byte pause) => fx.CotabLine(c, text.CatalogueKey, row, pause != 0);
        public void ClearMessages() { }
        // PoD tpov_00ec:2601(creature, flag, text): the line from row 10 with the effect frames (Curse's tpov_00ed:218a);
        // the handler unit always passes flag 1 (the effect picture 0x15, speed + 1 rounds); flag 0 (the damage picture
        // 0x17 once) comes only from the non-weapon damage tpov_00e2:1d19 (PodNonWeaponDamage)
        public void EffectMessage(EclCharacter c, byte flag, PodText text)
        {
            fx.PodEffectMessageSound(flag);
            fx.CotabEffectMessage(c, text.CatalogueKey);
        }
        // PoD tpov_00ec:296e(creature): "fully" when HP 0x1FC = the maximum 0xB2, else "partially" (CS:294A / CS:295A,
        // the catalogue's CombatMsg.FullyHealed / PartiallyHealed), tpov_00ec:1b08(creature, text, 10, 1)
        public void HealedMessage(EclCharacter c) => fx.Emit(c, EffectEvent.Healed);
        public void Panel(EclCharacter c) { }
        public void Status(EclCharacter c, byte isCurrent) { }
        public void ForgetSpell(EclCharacter c, byte spell) => FightSpells.RemoveSpell(c, spell, fx.KeepCastSpells); // PoD tpov_00ec:186d
        public byte Distance(EclCharacter a, EclCharacter b)
        {
            if (fx.Geometry is CombatMap { Pod: true } map)
                return (byte)map.DistancePod(a, b); // PoD tpov_00ec:2c22 (lane D3's CombatMap.DistancePod)
            Missing("tpov_00ec:2c22");
            return 0xFF;
        }
        public byte Side(EclCharacter c) => PodAim.OtherSide(c); // tpov_00ec:29f3 gives the side against it, not its own
        public byte StrengthBonus(EclCharacter c) => (byte)PodRecalc.StrDamage(c.Record); // PoD tpov_00ec:1712 (signed)
        // PoD tpov_0135:0ca2 / :0cca / :0cf2(creature): its slot's square and size byte (slot 0's when it has none; the
        // size of slot 0 is the slot count), as PodAim.Square / CombatMap.DistancePod read them
        public byte MapX(EclCharacter c) => MapSlot(c) is var (m, s) ? (byte)m.SlotPosition(s).X : Off("tpov_0135:0ca2");
        public byte MapY(EclCharacter c) => MapSlot(c) is var (m, s) ? (byte)m.SlotPosition(s).Y : Off("tpov_0135:0cca");
        public byte MapIcon(EclCharacter c) =>
            MapSlot(c) is var (m, s) ? (byte)(s == 0 ? m.SlotCount : m.SlotSize(s)) : Off("tpov_0135:0cf2");
        private (CombatMap Map, int Slot)? MapSlot(EclCharacter c) =>
            fx.Geometry is CombatMap { Pod: true } map ? (map, map.Slot(c)) : null;
        private byte Off(string what)
        {
            Missing(what);
            return 0;
        }
        // PoD tpov_0130:08d7(x, y, range, filter, size), the area search (not a drawing: s186 lane B read tpov_007c:1c42's
        // call), sorted with the creature itself first; DS:A6E8 is entry 2's slot (the list DS:A6E2 + 3k), the nearest
        // other creature, which handlers 0x4D / 0x6B take as the new target through the slot pointers DS:A583 + 4k
        public void DrawIcon(byte x, byte y, ushort a, byte b, byte icon)
        {
            if (fx.Geometry is not CombatMap { Pod: true } map || fx.podEngine is not { } unit)
            {
                Missing("tpov_0130:08d7");
                return;
            }
            map.PodAreaSearch((sbyte)x, (sbyte)y, a, b, icon);
            unit.CellA6E8 = (byte)map.TargetAt(2).Slot; // past the count the program reads the list's leftover entry too
            unit.Combatant = s => map.SlotCreature(s);
        }
        public byte Roll1276(EclCharacter c, byte n) => PodRecalc.Level(c.Record, n); // PoD tpov_0102:1276(class, record)
        public void WindowText(byte a, byte b, byte d, byte e, byte f, byte g, byte h, PodText text) { }
        public EclCharacter? Pick(byte a, byte b, bool intoB16C)
        {
            if (fx.PodSeams.Pick is { } p)
                return p(a, b, intoB16C);
            // DS:AB3E entry 0 in a fight: PoD tpov_00a1:1f46(var found, ai 1, spell) (PodFightPick); found → DS:AD3B,
            // the first target
            if (fx.InCombat && fx.PodRolls && fx._attached is { Spells: FightSpells s } f)
                return fx.PodFightPick(f, s, a) && s.Targets.Count > 0 ? s.Targets[0] : null;
            Missing("DS:AB3E");
            return null;
        }
        public void IconFlash(byte n) { }
        public void Ray(ushort x1, ushort y1, ushort x2, ushort y2, byte a, byte b) { }
        // PoD tpov_00ec:18ef the item off the member's list: unlinked, its link cleared, freed; no count or weight
        // change. The callers recount with tpov_00ec:0ebf (the hammer tpov_007c:068b, DESTROY ITEMS tpov_0040:2066);
        // 111's loop tpov_00bb:5545 does not (read s215).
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
            else if (fx.podRecalcs is { } recalc && fx.podEngine?.Current is { } cur)
                PodReady.ReadyInFight(cur, item, recalc, fx); // PoD tpov_00aa:1845 on the current character
            else
                Missing("tpov_00aa:1845");
        }
        public int LevelXp(EclCharacter c, byte level, byte cls)
        {
            if (fx.PodTrainingRules is { } tr)
                return tr.ExperienceFor(c.Record, cls, level); // PoD tpov_0102:12d1(record, level, class)
            if (fx.PodSeams.LevelXp is { } x)
                return x(c, level, cls);
            if (fx.podRecalcs is { } recalc)
                return recalc.Training().ExperienceFor(c.Record, cls, level);
            Missing("tpov_0102:12d1");
            return 0;
        }
        public void LevelLost(EclCharacter c, byte classByte, byte classes, byte z)
        {
            if (fx.PodSeams.LevelLost is { } l)
                l(c, classByte, classes, z);
            else if (fx.podRecalcs is { } r)
            {
                // PoD tpov_00aa:36ba(0, count, mask, creature), the lowering, with the most tpov_00aa:3975
                var ds = r.Bytes(0, 0x10000);
                r.Training().HitPointsLower(c, classes, classByte, m => fx._random((ushort)m),
                    new PodModify(c, ds, new PodNoModifyCalls()).MaxHp);
            }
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

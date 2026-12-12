using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// The routines SotSB's effect handlers call out to (docs/re/sotsb-party.md section 6, read s156), one member each, so the
/// handlers read as the program's and a test can stand in for them (as <c>tools/scripts/sotsb_handler_oracle.py</c> traps
/// them). <see cref="EffectHandlers.SotsbEngineCalls"/> runs them on the engine.
/// </summary>
public interface ISotsbEffectCalls
{
    /// <summary><c>tpov_0145:1137(modifier, type, creature)</c>: the saving throw; true when saved.</summary>
    bool Save(EclCharacter c, int type, int modifier);
    /// <summary><c>tpov_0145:00a6(record, id, creature)</c>: the record given, or the first of the id, leaves the list.</summary>
    void Remove(EclCharacter c, byte id, byte[]? node);
    /// <summary><c>tpov_0145:0000(text, status, creature)</c>: the message, then the status (PoR's 0xECB3).</summary>
    void Status(EclCharacter c, byte status, string text);
    /// <summary><c>tpov_0145:1235(on removal, param, minutes, id, creature)</c>: a record at the list's end.</summary>
    void Add(EclCharacter c, byte id, ushort minutes, byte param, bool onRemove);
    /// <summary><c>tpov_0145:20c8(text, saved, negates, on removal, param, minutes, id, creature)</c>: the effect add
    /// with its message (<see cref="EffectHandlers.SotsbAddEffectWithMessage"/>).</summary>
    void AddWithMessage(EclCharacter c, byte id, ushort minutes, byte param, bool onRemove, bool saved, bool negates,
        string text);
    /// <summary><c>tpov_0145:1d84(saved, reduction, damage, creature)</c>: non-weapon damage.</summary>
    void Damage(EclCharacter c, byte damage, byte reduction, bool saved);
    /// <summary><c>tpov_0151:173f(pause, row, text, creature)</c>: the message line.</summary>
    void Line(EclCharacter c, string text, int row, bool pause);
    /// <summary><c>tpov_0151:270f(text, flag, creature)</c>: the effect message (in a fight with the creature's flash).</summary>
    void Message(EclCharacter c, string text, bool flag);
    /// <summary><c>tpov_0151:1827</c>: the message area cleared.</summary>
    void ClearMessage();
    /// <summary><c>tpov_0151:2d10(a, b)</c>: the distance in squares between two creatures on the combat map.</summary>
    int Distance(EclCharacter a, EclCharacter b);
    /// <summary><c>tpov_0151:2141(creature)</c>: the stat recalculation.</summary>
    void Recalculate(EclCharacter c);
    /// <summary><c>tpov_0151:0c8f(creature)</c>: the current character's panel redrawn: nothing to do in Core
    /// (rule (b) display: the Client draws the panel from the record on every frame).</summary>
    void Redisplay(EclCharacter c);
    /// <summary><c>tpov_0151:2b1c</c>: the creatures in play counted per side (DS:87CC / 87CD).</summary>
    void Teams();
    /// <summary><c>tpov_0145:0423(removed, record, creature, id)</c>: a handler called.</summary>
    void CallHandler(byte id, EclCharacter c, byte[]? node, bool removed);
    /// <summary><c>tpov_0145:11c6(sides, count)</c> for several dice at once: their sum.</summary>
    byte Roll(int count, int sides);
    /// <summary><c>tpov_0186:08d1</c>(range 0xFF, every direction) from the creature's square, then DS:86D6, its second entry (DS:8571 + 4·slot):
    /// the nearest other creature, either side, which the berserk handlers turn on (read s156).</summary>
    EclCharacter? NearestFoe(EclCharacter c);
    /// <summary>The display calls a handler makes between its logic (<c>tpov_0151:1a11</c> the delay,
    /// <c>:1a5e</c> the missile, <c>tpov_018b:0bb0</c> / <c>:0bd8</c> the squares): nothing for the rules.</summary>
    void Missile(EclCharacter from, EclCharacter to, int picture);
    /// <summary>The target pick DS:8A8E(var found, 1, spell) the gaze and breath handlers call (set by the fight,
    /// <c>tpov_0089:0112</c> / <c>:012e</c>, and the spell table's builder <c>tpov_0113:67aa</c>): true when a target
    /// was picked; the target is DS:8C67.</summary>
    bool Pick(EclCharacter c, byte spell, out EclCharacter? target);
    /// <summary><c>tpov_0151:38c8(to, from)</c>: the direction 0–7 from one creature towards another.</summary>
    int Direction(EclCharacter from, EclCharacter to);
    /// <summary><c>tpov_018b:0ab9(0, 1, direction, creature)</c>'s display (the icon turned); the facing itself
    /// (combat record +9) is the handler's.</summary>
    void Face(EclCharacter c, int direction);
    /// <summary><c>tpov_0151:0987(current, creature)</c>: the party panel redrawn with the creature's line.</summary>
    void Panel(EclCharacter c, bool current);
    /// <summary><c>tpov_0145:21bf(only below maximum, amount, creature)</c>: healing (Curse's on SotSB's offsets, <see cref="EffectHandlers.SotsbRestoreHitPoints"/>); true when
    /// healed.</summary>
    bool Heal(EclCharacter c, byte amount, bool onlyBelowMaximum);
    /// <summary><c>tpov_0151:2a75(creature)</c>: the healed line ("fully" at the maximum) and, outside a fight, the
    /// panel.</summary>
    void Healed(EclCharacter c);
    /// <summary><c>tpov_0151:149f(spell, creature)</c>: the spell being cast is lost with its memorised copy.</summary>
    void LoseSpell(EclCharacter c, byte spell);
    /// <summary><c>tpov_0113:1910</c>(length, width, aim, the creature's square): the cone from the creature's square
    /// towards the aimed square DS:8D8B / 8D8C into the target list DS:8C66 (the current creature DS:7D38 left out);
    /// the targets. None by default.</summary>
    IReadOnlyList<EclCharacter> Cone(EclCharacter c, int length, int width) => [];
}

public sealed partial class EffectHandlers
{
    private ISotsbEffectCalls? _sotsbCalls;

    /// <summary>SotSB's handlers' call-outs (<see cref="ISotsbEffectCalls"/>); the engine's by default.</summary>
    public ISotsbEffectCalls SotsbCalls
    {
        get => _sotsbCalls ??= new SotsbEngineCalls(this);
        set => _sotsbCalls = value;
    }

    /// <summary>The engine's side of <see cref="ISotsbEffectCalls"/>.</summary>
    public sealed class SotsbEngineCalls(EffectHandlers fx) : ISotsbEffectCalls
    {
        public bool Save(EclCharacter c, int type, int modifier) => fx.SavingThrow(c, type, modifier);

        public void Remove(EclCharacter c, byte id, byte[]? node) => fx.RemoveEffect(c, id, node);

        public void Status(EclCharacter c, byte status, string text)
        {
            fx.EffectText = text;
            try
            {
                fx.Emit(c, EffectEvent.HandlerLine);
            }
            finally
            {
                fx.EffectText = null;
            }
            fx.StatusAfterMessage(c, status);
        }

        public void Add(EclCharacter c, byte id, ushort minutes, byte param, bool onRemove) =>
            AddEffect(c, id, minutes, param, onRemove);

        public void AddWithMessage(EclCharacter c, byte id, ushort minutes, byte param, bool onRemove, bool saved,
            bool negates, string text) =>
            fx.SotsbAddEffectWithMessage(c, id, minutes, param, onRemove, saved, negates, text);

        public void Damage(EclCharacter c, byte damage, byte reduction, bool saved) =>
            fx.NonWeaponDamage(c, damage, reduction, saved); // tpov_0145:1d84 (SotsbNonWeaponDamage, matched s156)

        public void Line(EclCharacter c, string text, int row, bool pause) => fx.CotabLine(c, text, row, pause);

        public void Message(EclCharacter c, string text, bool flag) => fx.CotabEffectMessage(c, text);

        public void ClearMessage()
        {
        }

        public int Distance(EclCharacter a, EclCharacter b)
        {
            if (fx.Geometry is { } g)
                return g.Distance(a, b);
            fx.Diag("(b) a host without that part (play wires it): SotSB handler distance needs the combat map (IFightGeometry); skipped");
            return 0;
        }

        public void Recalculate(EclCharacter c) => fx.Recalculate?.Invoke(c);

        public void Redisplay(EclCharacter c)
        {
        }

        public void Teams() => FightRules.CountTeams(fx.List(), fx.F);

        public void CallHandler(byte id, EclCharacter c, byte[]? node, bool removed) => fx.CallHandler(id, c, node, removed);

        public byte Roll(int count, int sides) => fx.Dice(count, sides);

        /// <summary>The berserk handlers' call <c>tpov_0186:08d1</c>(x, y, range 0xFF, every direction 0xFF, size, map) is
        /// the area search (<see cref="FightSearch.Nearby"/>: the reachable slots, sorted by <c>tpov_0186:002e</c>, the
        /// creature itself first at distance 0); DS:86D6 is the slot of its second entry: the nearest other creature,
        /// of either side. With fewer than two entries DS:86D6 is what the last search left (rule (b), a stale
        /// cell): none here.</summary>
        public EclCharacter? NearestFoe(EclCharacter c)
        {
            if (fx._attached is not { } f)
            {
                fx.Diag("(b) a host without that part (play wires it): SotSB handler: the area search tpov_0186:08d1 needs the fight; skipped");
                return null;
            }
            var found = FightSearch.Nearby(f, c, 0xFF);
            if (found.Count >= 2)
                return found[1];
            fx.Diag("(b) degenerate: SotSB handler: the area search found no other creature (DS:86D6 left as it was)");
            return null;
        }

        public void Missile(EclCharacter from, EclCharacter to, int picture)
        {
        }

        public int Direction(EclCharacter from, EclCharacter to)
        {
            if (fx.Geometry is CombatMap m)
                return m.DirectionTowardSotsb(from, to); // tpov_0151:38c8 (matched with the attack, s156)
            if (fx.Geometry is { } g)
                return g.DirectionToward(from, to);
            fx.Diag("(b) a host without that part (play wires it): SotSB handler direction needs the combat map (IFightGeometry); skipped");
            return 0;
        }

        public void Face(EclCharacter c, int direction)
        {
        }

        public void Panel(EclCharacter c, bool current)
        {
        }

        public bool Heal(EclCharacter c, byte amount, bool onlyBelowMaximum) =>
            fx.RestoreHitPoints(c, amount, onlyBelowMaximum); // tpov_0145:21bf (SotsbRestoreHitPoints, sotsb_temple_oracle.py)

        public void Healed(EclCharacter c) => fx.Emit(c, EffectEvent.Healed);

        public void LoseSpell(EclCharacter c, byte spell) => fx.SpellLost?.Invoke(c, spell);

        /// <summary>DS:8A8E(var found, 1, spell): in a fight <c>tpov_00c9:1fa1</c> with ai = 1
        /// (<see cref="FightSpells.SotsbPick"/>) for the current creature DS:7D38 (the fight's current; the handler's
        /// creature when none is set: never in a fight); the target is the list's first (DS:8C67; with none listed the
        /// program reads what the last pick left there: none here). Outside a fight (<c>tpov_0113:1253</c>) unreachable
        /// (s160): the handlers that pick (0x3A, 0x46, 0x50, 0x51, the breaths 0x53 / 0x68) are trigger class 14, which only
        /// the AI's move / attack <c>tpov_0090:0cd6</c> dispatches; the four return on a removal, and only monsters carry
        /// them (MON1SPC, 0 minutes), freed with the fight.</summary>
        public IReadOnlyList<EclCharacter> Cone(EclCharacter c, int length, int width)
        {
            if (fx._attached is not { Spells: FightSpells s } f)
            {
                fx.Diag("(b) a host without that part (play wires it): SotSB handler: the cone tpov_0113:1910 needs the fight; skipped");
                return [];
            }
            return s.SotsbCone(f, c, length, width);
        }

        public bool Pick(EclCharacter c, byte spell, out EclCharacter? target)
        {
            target = null;
            if (fx._attached is not { Spells: FightSpells s } f)
            {
                fx.Diag("(b) unreachable: SotSB handler: the target pick DS:8A8E outside a fight (tpov_0113:1253) is unreachable in a game (no fight attached)");
                return false;
            }
            bool found = s.SotsbPick(f, f.State.Current ?? c, spell, ai: true);
            target = s.Targets.Count > 0 ? s.Targets[0] : null;
            return found;
        }
    }

    /// <summary>
    /// <c>tpov_0145:20c8(text, saved, negates, on removal, param, minutes, id, creature)</c>: DS:87D3 := id and the
    /// creature's class 9 (immunities); with DS:87D3 cleared, or saved with <paramref name="negates"/>, the line
    /// "unaffected" (<c>tpov_0151:173f</c>) and nothing else. Else a record of the id already there (<c>tpov_0151:28c8</c>)
    /// keeps its place and only gets the longer duration (when its minutes are not 0 and below the new ones; PoR and
    /// Curse remove it and add a new one); without one the record is added (<c>tpov_0145:1235</c>). Then a non-empty text
    /// shows (<c>tpov_0151:270f</c> with flag 1, then <c>:1827</c>).
    /// </summary>
    public void SotsbAddEffectWithMessage(EclCharacter c, byte id, ushort minutes, byte param, bool onRemove,
        bool saved, bool negates, string? text)
    {
        Cells.PendingEffect = id;
        Trigger(9, c, F);
        if (Cells.PendingEffect == 0 || (saved && negates))
        {
            Emit(c, EffectEvent.Unaffected);
            return;
        }
        if (FindEffect(c, Cells.PendingEffect) is { } old)
        {
            ushort left = (ushort)(old[1] | (old[2] << 8));
            if (left != 0 && left < minutes)
            {
                old[1] = (byte)minutes;
                old[2] = (byte)(minutes >> 8);
            }
        }
        else
            AddEffect(c, id, minutes, param, onRemove);
        if (!string.IsNullOrEmpty(text))
            CotabEffectMessage(c, text);
    }
}

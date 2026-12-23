using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Casting outside a fight: the cast routine GAME.OVR 0x27C38 with DS:49F3 ≠ 5 (the camp's Magic → Cast 0x17CD2, the
/// Items page's Use 0x222F0 → 0x22AC4, the loot menu's D 0x6605) with the non-combat target handler 0x27AA9, on Core's
/// spell routines (<see cref="FightSpells.Routine"/>) with the effect engine out of combat. `spells-effects.md` "Cast".
/// </summary>
public sealed class CampCast
{
    public enum Outcome
    {
        /// <summary>Table byte 7 (target mode) = 0: combat only. The question was asked (or, through <see cref="Cast"/>
        /// without hooks, is left to the caller).</summary>
        CombatOnly,
        /// <summary>No target picked, or a target mode the handler does not take (not 1, 2 or 4): nothing happens.</summary>
        NoTarget,
        Cast,
        /// <summary>(b) degenerate: no routine for the id (outside the game's table, or Curse's Restoration without the
        /// experience table, a module from before s116): nothing is cast and the spell stays.</summary>
        NotModelled,
        /// <summary>Curse (tpov_00c2:12e1): the caster carries effect 0x4A and 1d2 gave 1: the miscast message, nothing
        /// cast, the spell kept.</summary>
        Miscast,
        /// <summary>SotSB (tpov_0113:1403): the caster carries effect 0x44 and no item casts: nothing cast, the spell
        /// kept, no message.</summary>
        CannotCast,
    }

    /// <summary>The display and answers 0x27C38 asks for outside a fight (all optional).</summary>
    public sealed class Hooks
    {
        /// <summary>0x27C75–0x27D30, table byte 7 = 0: (spell, item = DS:6DBF ≠ 0) → the two lines at (1, 19) / (1, 20)
        /// and the yes/no (0x2D9A0 with 10, 15, 13): the spell's "Lose it?" or the item's "Use it?". True = Y.</summary>
        public Func<int, bool, bool>? CombatOnly { get; init; }
        /// <summary>0x27D48: the cast message 0x2A332 (caster, spell), once before the pick; only with the announce
        /// argument ≠ 0 and DS:6DBF = 0.</summary>
        public Action<EclCharacter, int>? Announce { get; init; }
        /// <summary>0x27AA9 mode 2: the member pick (START 0x37E8) from the remembered target; null = given up.</summary>
        public Func<EclCharacter?, EclCharacter?>? PickMember { get; init; }
        /// <summary>0x27F44: START 0x2383 on every way out (outside a fight it clears (1, 18)–(38, 22)).</summary>
        public Action? End { get; init; }
        /// <summary>[Test seam] Replaces the target handler 0x27AA9 (spell → done), as the oracle's scripted pick.</summary>
        public Func<int, bool>? Pick { get; init; }
        /// <summary>[Test seam] Replaces the call of the spell's routine (DS:6B84 + 4·spell).</summary>
        public Action<int>? Routine { get; init; }
    }

    public FightSpells Spells { get; }
    private readonly EclParty _party;

    /// <summary>DS:6DB5: the remembered target, cleared when the cast menu opens and when the camp ends. A program
    /// global (<see cref="SpellGlobals.Ds6DB5"/>, on <see cref="FightSpells.Globals"/>): every cast of the run that
    /// shares the game's globals sees the same one.</summary>
    public EclCharacter? Remembered
    {
        get => Spells.Globals.Ds6DB5;
        set => Spells.Globals.Ds6DB5 = value;
    }

    public CampCast(FightSpells spells, EclParty party)
    {
        Spells = spells;
        _party = party;
        spells.Effects.InCombat = false;
        spells.Effects.CampSpells = spells; // a handler that picks or casts outside a fight (Curse's specials)
        spells.Effects.List = () => _party.Members;
        spells.Effects.CurrentCharacter = () => _party.Current;
        spells.UsingItem = false;
    }

    /// <summary>The target mode, table byte 7: 1 the caster, 2 one party member, 4 every creature of the list.</summary>
    public int TargetMode(int spell) => Spells.Table[spell].Target;

    /// <summary>
    /// 0x27C38 outside a fight for the current character's memorised <paramref name="spell"/> (DS:6DBF = 0) without the
    /// combat-only question: mode 0 → <see cref="Outcome.CombatOnly"/> (the caller asks, <see cref="Lose"/>). Else as
    /// <see cref="Run"/> with <paramref name="pick"/> as the member pick.
    /// </summary>
    public Outcome Cast(int spell, Func<EclCharacter?, EclCharacter?> pick)
    {
        if (TargetMode(spell) == 0)
            return _party.Current is null ? Outcome.NoTarget : Outcome.CombatOnly;
        bool done = false;
        return Run(spell, announce: false, new Hooks { PickMember = pick }, ref done);
    }

    /// <summary>
    /// 0x27C38(spell, ai, announce, var done) with DS:49F3 ≠ 5, whole (read s49), the caster being DS:5D92 (the current
    /// character). DS:6DBF (<see cref="FightSpells.UsingItem"/>) says whether an item casts. Table byte 7 = 0 (combat
    /// only): the two lines and the question (<see cref="Hooks.CombatOnly"/>); a spell's Yes removes the memorised copy
    /// (START 0x202B), an item's Yes sets <paramref name="done"/> := 1 (its caller then spends the charge with no
    /// effect); either way no cast. Else: with <paramref name="announce"/> and no item the cast message, then the target
    /// handler 0x27AA9 (it sets done := 1, mode 2 given up and modes other than 1, 2, 4 set done := 0); picked → the
    /// caster's invisibility goes (0x2BEBC), the memorised copy is removed unless an item casts, DS:681B = spell, the
    /// spell's routine (DS:6B84 + 4·spell), DS:681B = DS:6820 = 0; not picked → nothing (no question, nothing lost,
    /// outside a fight). Every way out ends with START 0x2383 (<see cref="Hooks.End"/>). The ai argument matters only
    /// in a fight.
    /// </summary>
    public Outcome Run(int spell, bool announce, Hooks hooks, ref bool done)
    {
        if (_party.Current is not { } caster)
            return Outcome.NoTarget;
        return RunFor(Spells, caster, _party.Members, spell, announce, hooks, ref done);
    }

    /// <summary><see cref="Run"/> for <paramref name="caster"/> (DS:6520) with <paramref name="list"/> as the creature
    /// list (mode 4), on <paramref name="spells"/>: also what an effect handler that casts outside a fight runs (Curse's
    /// rays 0x57 through <c>tpov_00c2:12e1</c>, <see cref="EffectHandlers.CampSpells"/>).</summary>
    internal static Outcome RunFor(FightSpells spells, EclCharacter caster, IReadOnlyList<EclCharacter> list, int spell,
        bool announce, Hooks hooks, ref bool done)
    {
        bool item = spells.UsingItem;
        try
        {
            if (spells.Table[spell].Target == 0)
            {
                bool yes = hooks.CombatOnly?.Invoke(spell, item) ?? false;
                if (yes)
                {
                    if (item)
                        done = true; // 0x27D3C
                    else
                        FightSpells.RemoveSpell(caster, spell, spells.Effects.KeepCastSpells ?? (spells.Pod || spells.Dkk)); // 0x27CD7: START 0x202B; PoD tpov_00ec:186d and DKoK tpov_00cf:17c4 keep it pending (bit 7)
                }
                // Curse's miscast test follows the refusal too (its draw is made, its message shown on a 1); SotSB's
                // effect-0x44 test draws nothing
                if (spells.Cotab && !spells.Sotsb && !spells.Pod && !spells.Dkk) // PoD's cast tpov_00bb:121c has no effect test
                    spells.CotabMiscasts(caster, spell);
                return Outcome.CombatOnly;
            }
            if (spells.Sotsb && !spells.Pod) // Pools' tpov_00bb:121c and Dark Queen's 0x5B73B don't test for 0x44
            {
                if (spells.SotsbCannotCast(caster))
                    return Outcome.CannotCast;
            }
            else if (spells.Cotab && !spells.Pod && !spells.Dkk && spells.CotabMiscasts(caster, spell))
                return Outcome.Miscast;
            if (announce && !item)
                hooks.Announce?.Invoke(caster, spell);
            if (hooks.Routine is null && !spells.ModelledHere(spell))
                return Outcome.NotModelled;
            done = hooks.Pick is { } scripted ? scripted(spell) : PickFor(spells, spell, caster, list, hooks.PickMember);
            if (!done)
                return Outcome.NoTarget;
            spells.Effects.RemoveInvisibility(caster);
            if (!item)
                FightSpells.RemoveSpell(caster, spell, spells.Effects.KeepCastSpells ?? (spells.Pod || spells.Dkk)); // PoD tpov_00bb:121c → tpov_00ec:186d: bit 7
            spells.Effects.Cells.Spell = (byte)spell;
            if (hooks.Routine is { } routine)
                routine(spell);
            else
                spells.Routine(spell, caster);
            spells.Effects.Cells.Spell = 0;
            spells.Effects.Cells.MultiTarget = 0;
            return Outcome.Cast;
        }
        finally
        {
            hooks.End?.Invoke();
        }
    }

    /// <summary>
    /// 0x27AA9 (DS:6B84 entry 0 outside a fight): DS:6DB5 defaults to the caster; the target list is the caster and done
    /// := 1; mode 1: so; mode 2: the member pick from DS:6DB5 (given up: the list and DS:6DB5 cleared, done := 0);
    /// mode 4: every creature of the list DS:5D96; other modes: done := 0.
    /// </summary>
    internal bool Pick(int spell, EclCharacter caster, Func<EclCharacter?, EclCharacter?>? pick) =>
        PickFor(Spells, spell, caster, _party.Members, pick);

    /// <summary>
    /// The pick of <see cref="Pick"/> on <paramref name="spells"/> with <paramref name="list"/> as the creature list.
    /// Curse's <c>tpov_00c2:114d</c>(spell, ai, var done) is the same routine (read s112; its ai argument unused): the
    /// remembered target DS:756F (<see cref="SpellGlobals.Ds6DB5"/>) defaults to the current character DS:6520, the
    /// list DS:744E / 744F is the caster and done := 1; by the target mode DS:37E3 + 16·spell: 1 so; 2 the redraw
    /// <c>tpov_00ed:2a29</c> and the member pick <c>tpov_00ed:2e23</c>(DS:756F, 1, prompt), given up: the list and
    /// DS:756F nil, done := 0; 4 the list from DS:6524 along +0x189 (entry 1 on); other modes done := 0, the list
    /// left as the caster. Confirmed under emulation through Curse's specials outside a fight
    /// (<c>cotab_handler_oracle.py</c> camp cases).
    /// </summary>
    internal static bool PickFor(FightSpells spells, int spell, EclCharacter caster, IReadOnlyList<EclCharacter> list,
        Func<EclCharacter?, EclCharacter?>? pick)
    {
        if (spells.Pod)
            return spells.PodPick(spell, caster, list, pick);
        var g = spells.Globals;
        g.Ds6DB5 ??= caster;
        var t = spells.Targets;
        t.Clear();
        t.Add(caster);
        int mode = spells.Table[spell].Target;
        // SotSB's tpov_0113:1253: mode 3 is the whole list (DS:7D3C along +0x19D, entry 1 on) and mode 4 is not picked
        if ((spells.Sotsb || spells.Dkk) && mode is 3 or 4) // DKoK tpov_00a3:1182 the same
            mode = mode == 3 ? 4 : 0;
        switch (mode)
        {
            case 1:
                return true;
            case 2:
                g.Ds6DB5 = pick?.Invoke(g.Ds6DB5);
                t.Clear();
                if (g.Ds6DB5 is null)
                    return false;
                t.Add(g.Ds6DB5);
                return true;
            case 4:
                t.Clear();
                t.AddRange(list);
                return true;
            default:
                return false;
        }
    }

    /// <summary>The combat-only spell's question answered yes (0x27C38 → START 0x202B).</summary>
    public void Lose(int spell)
    {
        if (_party.Current is { } c)
            FightSpells.RemoveSpell(c, spell, Spells.Effects.KeepCastSpells ?? (Spells.Pod || Spells.Dkk));
    }

    /// <summary>
    /// 0x22AC4 outside a fight (the Items page's Use 0x222F0, DS:49F3 = 2–4; read s49), the user being the current
    /// character. DS:6DBF = 0. A scroll (0x2A255): DS:6B80 = the item and the spell is the one picked from its list
    /// (0x239D6 mode 2, <paramref name="scrollSpell"/>: the row's byte AND 0x7F, 0 = none). Else an item with power
    /// 0x3D &gt; 0 and kind 0x3E &lt; 0x80: DS:6DBF = 1, spell = power. No spell → nothing. A power item: above 0x38
    /// the spell is power − 0x17, then its message (<paramref name="itemMessage"/>: the user's name and words through
    /// START 0x16EC, the item's name on row 22, PauseOnly, START 0x2383). Then DS:6DBF = 1 (scrolls too) and the cast
    /// <see cref="Run"/>(spell, ai = 0x10F, announce 0); DS:6DBF = 0. When done (cast, or the combat-only "Use it?"
    /// answered yes): <see cref="FightSpells.SpendItem"/> (a scroll loses the spell, a charged item a charge).
    /// Returns done; 0x222F0 then clears it outside a fight, so the Items page stays.
    /// Curse and CoK (<see cref="FightSpells.Cotab"/>; <c>tpov_00af:2478</c>, <c>tpov_00a8:24d7</c>, one routine in and
    /// out of a fight): the spell is power AND 0x7F with no shift, and a scroll casts only when the user can read it
    /// (<see cref="FightSpells.CanReadScrollCotab(EclCharacter, Func{ushort, ushort})"/>), else the "cannot read" line
    /// (<paramref name="readFailed"/>) and nothing is spent. <paramref name="cast"/> (spell) → done replaces the cast, for
    /// tests.
    /// </summary>
    public bool UseItem(BaseItemTable items, byte[] item, Func<int> scrollSpell, Action<EclCharacter, byte[]>? itemMessage,
        Hooks hooks, Action<EclCharacter>? readFailed = null, Func<int, bool>? cast = null)
    {
        if (_party.Current is not { } user)
            return false;
        if (Spells.Sotsb)
            return UseItemSotsb(user, item, _ => scrollSpell(), itemMessage, readFailed, hooks);
        bool cotab = Spells.Cotab;
        Spells.UsingItem = false;
        bool scroll = FightSpells.IsScroll(items, item);
        int spell = 0;
        if (scroll)
            spell = scrollSpell();
        else if (item[FightSpells.ItemPower] > 0 && item[FightSpells.ItemKind] < 0x80)
        {
            Spells.UsingItem = true;
            spell = cotab ? item[FightSpells.ItemPower] & 0x7F : item[FightSpells.ItemPower];
        }
        if (spell == 0)
        {
            Spells.UsingItem = false;
            return false;
        }
        if (Spells.UsingItem)
        {
            if (spell > 0x38 && !cotab)
                spell -= 0x17;
            itemMessage?.Invoke(user, item);
        }
        Spells.UsingItem = true;
        bool done = false;
        try
        {
            if (cotab && scroll && !FightSpells.CanReadScrollCotab(user, Spells.Random))
                readFailed?.Invoke(user);
            else if (cast is not null)
                done = cast(spell);
            else
                Run(spell, announce: false, hooks, ref done);
        }
        finally
        {
            Spells.UsingItem = false;
        }
        if (done)
            FightSpells.SpendItem(user, item, scroll, spell);
        return done;
    }

    /// <summary>
    /// SotSB's item use <c>tpov_0100:27b6</c>(item, var done) outside a fight (DS:67E7 ≠ 5), the user being the current
    /// character DS:7D38. DS:8D99 = 0. Not a scroll (<see cref="SotsbScrolls.Readable"/>, <c>tpov_0113:6440</c>): with
    /// +0x3D ≠ 0 and +0x3E &lt; 0x80 DS:8D99 = 1 and the spell is +0x3D AND 0x7F. A scroll: DS:8A8A = the item and the
    /// spell is the one picked from its list (<paramref name="scrollSpell"/>(kind): <c>tpov_0100:3b5a</c> with kind 7
    /// for a bundle, 2 for the others, <see cref="SotsbItemHandler.ScrollListKind"/>; 0 = none). No spell: not done.
    /// An item that casts: its message (<paramref name="itemMessage"/>). Then DS:8D99 = 1 and the cast
    /// <c>tpov_0113:1403</c>(spell, ai = +0x1A9, announce 0, var done) (<see cref="Run"/>); a scroll only when the
    /// reader can read it (<see cref="SotsbItemHandler.CanReadScroll(EclCharacter, Func{ushort, ushort})"/>: the class
    /// tests and the thief's 1d100), else the "cannot read" line (<paramref name="readFailed"/>) and not done. DS:8D99 =
    /// 0. When done: a scroll loses the spell (<see cref="SotsbScrolls.Spend"/>, <c>tpov_0113:647f</c>); another item
    /// with charges +0x3C ≠ 0 loses one from a single item (none left: it leaves the list) or one of a stack's count.
    /// The caller's done is 0 on entry (the Items page's loop <c>tpov_0100:136a</c> runs only while it is), so a scroll
    /// not read spends nothing. <paramref name="cast"/> (spell, ai) → done replaces the cast, for tests.
    /// </summary>
    public bool UseItemSotsb(EclCharacter user, byte[] item, Func<int, int> scrollSpell, Action<EclCharacter, byte[]>? itemMessage,
        Action<EclCharacter>? readFailed, Hooks hooks, Func<int, bool, bool>? cast = null)
    {
        Spells.UsingItem = false;
        bool scroll = SotsbScrolls.Readable(item);
        int spell = 0;
        if (!scroll)
        {
            if (item[FightSpells.ItemPower] != 0 && item[FightSpells.ItemKind] < 0x80)
            {
                Spells.UsingItem = true;
                spell = item[FightSpells.ItemPower] & 0x7F;
            }
        }
        else
            spell = scrollSpell(SotsbItemHandler.ScrollListKind(item));
        if (spell == 0)
        {
            Spells.UsingItem = false;
            return false;
        }
        if (Spells.UsingItem)
            itemMessage?.Invoke(user, item);
        Spells.UsingItem = true;
        bool done = false;
        try
        {
            if (scroll && !SotsbItemHandler.CanReadScroll(user, Spells.Random))
                readFailed?.Invoke(user);
            else if (cast is not null)
                done = cast(spell, user[CombatRules.AutoCombat] != 0);
            else
                Run(spell, announce: false, hooks, ref done);
        }
        finally
        {
            Spells.UsingItem = false;
        }
        if (done)
        {
            if (scroll)
                SotsbScrolls.Spend(user, item, spell);
            else
                FightSpells.SpendItem(user, item, false, spell);
        }
        return done;
    }
}

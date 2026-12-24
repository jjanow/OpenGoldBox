using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// The computer's side of casting (docs/re/combat-ai.md "Casts by the AI", "Item use"): the cure-target test 0x143F3,
// the AI branch of the aim 0x14611, the AI's target pick (0x148BE with ai = 1), the cast 0x14C0F / 0x27C38 with ai = 1,
// and the item use 0x22AC4 (shared with the player's Use screen). GAME.OVR file offsets; START = the unpacked START.EXE.

public sealed partial class FightSpells
{
    /// <summary>Creature bytes: maximum hit points 0x32, item readied 0x34, charges / power / kind 0x3C–0x3E,
    /// stack count 0x39 (item record).</summary>
    public static readonly CreatureRef MaxHp = CreatureField.HpMax;
    public const int ItemCharges = 0x3C, ItemPower = 0x3D, ItemKind = 0x3E, ItemCount = 0x39;

    /// <summary>DS:6DB9 / DS:6DBA: the square the last aim chose (0x148BE starts it at the caster's square); the same
    /// cell the cast's facing (CastNow) reads.</summary>
    public (int X, int Y) AimedSquare
    {
        get => Aim;
        set => Aim = value;
    }

    // ---- Cure target (0x143F3) --------------------------------------------------------------------------------------

    /// <summary>
    /// 0x143F3: the creature Cure Light Wounds would heal, or null. The nine cells around the caster's square (directions
    /// 0–7, then the square itself, DS:2736 / DS:273F) are looked at (0x30BF8). A creature on one (its slot cell) that is
    /// on the caster's side (0x10E equal) and below its maximum HP (0x11B &lt; 0x32, unsigned) is the best so far when
    /// its HP is below the best's (starting at 255), or when it is the caster itself with HP &lt; max shr 1. An empty
    /// cell of ground 0x1F (a body) is matched against the bodies list (DS:66D6 + 7k, k = 1..DS:6715): an entry still
    /// set, whose creature's status 0x10C is not 6, 7 or 8 and whose square is this cell; the last match is kept. No
    /// side test for bodies. Result: the body's creature when one was found and the best HP is 8 or more (or no living
    /// candidate), else the best living one.
    /// </summary>
    public EclCharacter? CureTarget(Fight fight, EclCharacter caster)
    {
        if (fight.Geometry is not CombatMap map)
        {
            Diag("(b) a host without that part (play wires it): the cure test 0x143F3 needs the combat map; skipped");
            return null;
        }
        var (cx, cy) = map.Position(caster);
        EclCharacter? best = null;
        int bestHp = int.MaxValue;
        EclCharacter? body = null;
        for (int dir = 0; dir <= 8; dir++)
        {
            int x = (sbyte)(byte)(cx + CombatTables.DirDx[dir]), y = (sbyte)(byte)(cy + CombatTables.DirDy[dir]);
            var (slot, ground) = map.Contents(x, y);
            if (slot > 0)
            {
                if (map.SlotCreature(slot) is not { } c)
                    continue;
                if (c[FightRules.Hostile] != caster[FightRules.Hostile] || c.Hp >= c.HpMax)
                    continue;
                if (c.Hp < bestHp || (ReferenceEquals(c, caster) && c.Hp < c.HpMax >> 1))
                {
                    best = c;
                    bestHp = c.Hp;
                }
            }
            else if (CombatMap.IsBodyGround(ground, fight.Sotsb)) // SotSB tpov_00c9:1b5d: 0x1E or 0x1C
            {
                foreach (var b in map.Bodies)
                    if (b is not null && b.Creature[FightRules.Status] is not (6 or 7 or 8) && b.X == x && b.Y == y)
                        body = b.Creature;
            }
        }
        return bestHp < 8 || body is null ? best : body;
    }

    /// <summary>0x143F3 as the AI's should-cast test 0xAEAB asks it (spell 3): a cure target exists.</summary>
    public bool FindCureTarget(Fight fight, EclCharacter caster) => CureTarget(fight, caster) is not null;

    // ---- The AI's aim (0x14611, ai ≠ 0) -----------------------------------------------------------------------------

    /// <summary>
    /// 0x14611 for the computer (ai ≠ 0), the caster being the current creature. A spell whose table byte 14 is 0: the
    /// target is the caster, or for spell 3 the cure target (0x143F3; none → the aim fails). Otherwise up to 20 tries,
    /// each a target search 0x15FDF(range 0x27741, not relaxed, forget the old target) — so +0x0A of the caster is the
    /// creature found, or nil — rejected when the target list around its square with radius byte 15 (0x3045B, size 1)
    /// holds a creature not on the side the caster fights (START 0x2F57), or when it is helpless (START 0x1713) and the
    /// spell's effect (byte 10) is one of the helpless effects (DS:286C–286F). On success the aimed square
    /// (DS:6DB9 / 6DBA) is the target's square. The program's square mode argument does not matter here.
    /// </summary>
    public bool AimAuto(Fight fight, EclCharacter caster, int spell, out EclCharacter? target)
    {
        Bind(fight);
        target = null;
        var info = Table[spell];
        if (info.Offensive == 0)
        {
            var t = (Gtsf ? GtsfHeals(spell) : spell == 3) ? CureTarget(fight, caster) : caster;
            if (t is null)
                return false;
            target = t;
            AimedSquare = SquareOf(fight, t);
            return true;
        }
        var rec = fight.Record(caster);
        if (Cotab)
        {
            // Curse's aim tpov_008d:201c with ai ≠ 0: one search (:3e44, the spell's range, not relaxed, a new
            // target), refused when the target is helpless (tpov_00ed:0bdb) and the spell's effect (+0x0A) is one of
            // DS:27CC–27CF; no ally test around the target and no second try (PoR's 0x14611 makes 20).
            // Dimension Door: the search finds only a taken square, so no target (original bug, fixed, decided s111)
            if (spell == FightMenu.CotabAimNoCreatureSpell && !CotabAsProgram)
                return false;
            int range = Range(fight, caster, spell);
            if (!(CokAimSeam?.Invoke(caster, range) ?? MonsterAi.AcquireTarget(fight, caster, range, false, true)))
                return false;
            var ct = rec.Other!;
            if (FightRules.IsHelpless(ct) && FightRules.HelplessEffects.Contains(info.Effect))
                return false;
            target = ct;
            AimedSquare = SquareOf(fight, ct);
            return true;
        }
        byte side = FightSearch.EnemySide(caster);
        for (int tries = 20; tries > 0; tries--)
        {
            bool ok = true;
            if (!MonsterAi.AcquireTarget(fight, caster, Range(fight, caster, spell), false, true))
                continue;
            var t = rec.Other!;
            if (info.AiRadius > 0)
            {
                var (tx, ty) = SquareOf(fight, t);
                foreach (var o in Around(fight, (tx, ty), info.AiRadius))
                    if (o[FightRules.Hostile] != side)
                        ok = false;
            }
            if (FightRules.IsHelpless(t) && FightRules.HelplessEffects.Contains(info.Effect))
                ok = false;
            if (ok)
            {
                target = t;
                AimedSquare = SquareOf(fight, t);
                return true;
            }
        }
        return false;
    }

    /// <summary>Tests only: answers the target search <c>tpov_0088:3f9f</c>(caster, range) in its place, leaving the
    /// creature found in the caster's +0x0A (CokSpellPickProgramTests).</summary>
    internal Func<EclCharacter, int, bool>? CokAimSeam { get; set; }

    private static (int X, int Y) SquareOf(Fight fight, EclCharacter c) => fight.Map?.Position(c) ?? (0, 0);

    // ---- The AI's target pick (0x148BE, ai = 1) ---------------------------------------------------------------------

    /// <summary>
    /// 0x148BE with ai = 1: picked = true, list and DS:6820 cleared, aimed square = the caster's. Area mode (byte 6 AND
    /// 0x0F): 0 → the caster. 0x0F → aim (<see cref="AimAuto"/>); then the caster's remembered target +0x0A when set
    /// (the aim of a byte-14 = 0 spell does not set it, so an old target is taken), else the list around the aimed
    /// square with radius (mode shr 4) = 0, DS:6820 = 1; a failed aim → not picked. 8–0x0E → aim; the list around the
    /// aimed square with radius area AND 7, DS:6820 = 1; a failed aim → not picked. 1–7 → (area AND 3) + 1 picks, each
    /// an aim: its creature is added unless already listed; a repeat or a failed aim uses up the pick. Not picked when
    /// the list stays empty.
    /// </summary>
    public bool PickAuto(Fight fight, EclCharacter caster, int spell)
    {
        Bind(fight);
        if (Dkk && fight.DkkAim is { } aim)
            return PickAutoDkk(aim, spell); // DKoK tpov_0089:1ff7 (FightSpells.DkkAim.cs)
        if (Pod)
            return Effects.PodFightPick(fight, this, spell); // PoD tpov_00a1:1f46; its casts come here by PodCastNowAi already
        if (Sotsb)
            // SotSB tpov_00c9:1fa1 with ai = 1: Curse's pick on SotSB's record (the budget's costs) and with the caster refused
            // for three spells and in the budget mode. Dimension Door as below: the fix of s111.
            return (spell != FightMenu.CotabAimNoCreatureSpell || CotabAsProgram) && SotsbPick(fight, caster, spell, ai: true);
        Targets.Clear();
        Effects.Cells.MultiTarget = 0;
        AimedSquare = SquareOf(fight, caster);
        int area = Table[spell].Area, mode = area & 0x0F;
        if (mode == 0)
        {
            Targets.Add(caster);
            return true;
        }
        if (Gtsf && mode == 3)
        {
            Targets.AddRange(fight.List.Where(c => c[FightRules.Hostile] == caster[FightRules.Hostile])); // tpov_0097:24af
            return true;
        }
        if (mode == 0x0F)
        {
            if (!AimAuto(fight, caster, spell, out _))
                return false;
            if (fight.Record(caster).Other is { } other)
                Targets.Add(other);
            else
            {
                Targets.AddRange(Around(fight, AimedSquare, mode >> 4));
                Effects.Cells.MultiTarget = 1;
            }
            return true;
        }
        if (mode >= 8)
        {
            if (!AimAuto(fight, caster, spell, out _))
                return false;
            Targets.AddRange(Around(fight, AimedSquare, area & 7));
            Effects.Cells.MultiTarget = 1;
            return true;
        }
        if (Cotab && mode == CotabBudgetMode)
        {
            // Curse tpov_008d:2231 mode 5 (Faerie Fire, Charm Monsters): the budget pick; the aim is the last one added.
            // CoK tpov_0088:2337 leaves the square of the last creature aimed at, also one already listed (AimAuto set it).
            Targets.AddRange(CotabBudgetPick(spell, true, () => AimAuto(fight, caster, spell, out var a) ? a : null));
            if (!Cok)
                AimedSquare = SquareOf(fight, Targets.Count > 0 ? Targets[^1] : caster);
            return true;
        }
        if (Cotab)
        {
            // Curse tpov_008d:2231 and CoK tpov_0088:2337: a failed aim ends the picks (the pick count set to 0 and
            // the loop left; PoR's uses one up); a creature
            // already listed, or in CoK the caster for spells 0x17 and 0x31 (CokPickRefuses), uses one up; the aimed
            // square is the last listed creature's. CokSpellPickProgramTests (cok_h_oracle.py).
            for (int picks = (area & 3) + 1; picks > 0; picks--)
            {
                if (!AimAuto(fight, caster, spell, out var t))
                    break;
                if (!Targets.Contains(t) && !(Cok && CokPickRefuses(spell, caster, t!)))
                    Targets.Add(t);
            }
            if (Targets.Count > 0)
                AimedSquare = SquareOf(fight, Targets[^1]!);
            return Targets.Count > 0;
        }
        for (int picks = (area & 3) + 1; picks > 0; picks--)
            if (AimAuto(fight, caster, spell, out var t) && !Targets.Contains(t))
                Targets.Add(t);
        return Targets.Count > 0;
    }

    /// <summary>0x14C0F with ai = 1 (the AI's cast 0xB105): as <see cref="Cast"/>, the target pick being
    /// <see cref="PickAuto"/> when the spell is cast now.</summary>
    public bool CastAuto(Fight fight, EclCharacter caster, int spell) =>
        Gtsf ? CastAutoGtsf(fight, caster, spell) : Begin(fight, caster, spell, () => PickAuto(fight, caster, spell));

    /// <summary>0xACEE: the AI's turn of a creature that began casting: 0x27C38(spell, ai = 1) picks with
    /// <see cref="PickAuto"/>; the actions end (START 0x31D7).</summary>
    public bool ContinueCastingAuto(Fight fight, EclCharacter caster)
    {
        Bind(fight);
        var rec = fight.Record(caster);
        int spell = rec[CombatRecord.SpellCast];
        if (spell == 0)
            return false;
        if (Gtsf)
            CastNowGtsf(fight, caster, spell);
        else
            CastNow(fight, caster, spell, () => PickAuto(fight, caster, spell));
        FightRules.EndActions(rec);
        return true;
    }

    // ---- Item use (0x22AC4) -----------------------------------------------------------------------------------------

    /// <summary>0x2A255: a scroll (base item slot 11–13). SotSB's <c>tpov_0113:6440</c>: type 0x27, 0x28 or 0x49;
    /// CoK's <c>tpov_00ba:5728</c>: type 0x27 or 0x28 (<see cref="BaseItemTable.ScrollTypes"/>).</summary>
    public static bool IsScroll(BaseItemTable items, byte[] item) => items.ScrollTypes is { } types
        ? types.Contains(item[0x2E])
        : items[item[0x2E], BaseItemTable.Slot] is >= 11 and <= 13;

    /// <summary>An item the Use command can use: a scroll, or power 0x3D &gt; 0 with kind 0x3E &lt; 0x80.</summary>
    public static bool IsUsable(BaseItemTable items, byte[] item) =>
        IsScroll(items, item) || (item[ItemPower] > 0 && item[ItemKind] < 0x80);

    /// <summary>0x22AC4 for the AI's item pick (0xAFA4): the user is computer-controlled, so the cast aims by itself.</summary>
    public void UseItem(Fight fight, EclCharacter user, byte[] item) => UseItemNow(fight, user, item);

    /// <summary>
    /// 0x22AC4 in a fight, the user being the current creature. DS:6DBF = 0. A scroll (0x2A255): the spell is the one
    /// picked from it (the spell list 0x239D6, <paramref name="scrollSpell"/>; 0 = none). Otherwise an item with power
    /// 0x3D &gt; 0 and kind 0x3E &lt; 0x80: DS:6DBF = 1, spell = power (above 0x38: − 0x17). No spell → nothing, not done.
    /// Then DS:6DBF = 1 (for scrolls too: casting level 6, no memorised copy lost) and the cast 0x27C38(spell, ai = the
    /// user's 0x10F) runs at once (no casting time): the computer aims itself (<see cref="PickAuto"/>), a player through
    /// <paramref name="playerPick"/>(spell) (the aim 0x14611 / 0x15D53 and the pick; null = not picked). DS:6DBF = 0. "Done" = picked; in a
    /// fight a spell whose table byte 11 ≠ 0 ends the actions (START 0x31D7) and done = 1 even when the aim failed.
    /// When done: a scroll loses the spell (0x2A2A2); else with charges 0x3C &gt; 0 a stack (count 0x39 &gt; 1) loses one,
    /// a single item one charge, and at 0 charges the item leaves the list (START 0x20A9; 0xC7 is not rewritten here).
    /// <paramref name="cast"/> replaces the cast (spell, ai) → picked, for tests.
    /// </summary>
    public bool UseItemNow(Fight fight, EclCharacter user, byte[] item, int scrollSpell = 0, Func<int, bool>? playerPick = null,
        Func<int, bool, bool>? cast = null)
    {
        Bind(fight);
        UsingItem = false;
        bool cotab = fight.Program == FightProgram.Cotab;
        bool scroll = IsScroll(fight.Items, item);
        int spell = 0;
        if (scroll)
            spell = scrollSpell;
        else if (item[ItemPower] > 0 && item[ItemKind] < 0x80)
        {
            UsingItem = true;
            // Curse (tpov_00af:2478): the power's low 7 bits, no shift past 0x38 (Curse's spell ids are its own).
            spell = cotab ? item[ItemPower] & 0x7F : item[ItemPower];
        }
        if (spell == 0)
            return false;
        if (UsingItem && spell > 0x38 && !cotab)
            spell -= 0x17;
        if (UsingItem)
            ItemUsed?.Invoke(user, item);
        UsingItem = true;
        bool ai = user[CombatRules.AutoCombat] != 0;
        bool done;
        try
        {
            if (cotab && scroll && !(fight.Sotsb ? SotsbItemHandler.CanReadScroll(fight, user) : CanReadScrollCotab(fight, user)))
            {
                ScrollFailed?.Invoke(user);
                done = false;
            }
            else
                done = cast is not null
                    ? cast(spell, ai)
                    : CastNow(fight, user, spell, ai ? () => PickAuto(fight, user, spell) : () => playerPick?.Invoke(spell) ?? false);
        }
        finally
        {
            UsingItem = false;
        }
        if (Table[spell].WhenCast != 0)
        {
            FightRules.EndActions(fight.Record(user));
            done = true;
        }
        if (!done)
            return false;
        // SotSB (tpov_0100:27b6): a scroll's spend is tpov_0113:647f (a bundle's pieces, +0x2F below 100)
        if (fight.Sotsb && scroll)
            SotsbScrolls.Spend(user, item, spell);
        else
            SpendItem(user, item, scroll, spell);
        return true;
    }

    /// <summary>Curse: a scroll read failed (<see cref="CanReadScrollCotab"/>; its message, <c>tpov_00ed:1788</c>).</summary>
    public Action<EclCharacter>? ScrollFailed { get; set; }

    /// <summary>
    /// Curse's scroll test in <c>tpov_00af:2478</c>: when neither the first old class (<c>tpov_00fe:12aa</c>) nor the
    /// first class (<c>:1306</c>) is magic-user (5) or cleric (0) and the user has no magic-user (+0x10E) or cleric
    /// (+0x109) level, only a thief of level 10 and up (+0x10F &gt; 9) reads it, on 1d100 &lt; 76; anyone else reads it.
    /// </summary>
    public static bool CanReadScrollCotab(Fight fight, EclCharacter user) => CanReadScrollCotab(user, fight.Random);

    /// <summary>The same test on the generator alone (the camp's use, <see cref="CampCast.UseItem"/>).</summary>
    public static bool CanReadScrollCotab(EclCharacter user, Func<ushort, ushort> random)
    {
        // Death Knights (tpov_0092:1dd7) looks at the levels only.
        bool levelsOnly = ReferenceEquals(user.Layout, CreatureLayout.Dkk);
        int old = levelsOnly ? 0x11 : FirstClassCotab(user, CreatureField.LevelsOld), now = levelsOnly ? 0x11 : FirstClassCotab(user, CreatureField.Levels);
        if (old == 5 || now == 5 || old == 0 || now == 0)
            return true;
        if ((sbyte)user[CreatureField.Levels + 5] >= 1 || (sbyte)user[CreatureField.Levels] >= 1)
            return true;
        return (sbyte)user[CreatureField.Levels + 6] > 9 && FightRules.Dice(random, 1, 100) < 0x4C;
    }

    /// <summary><c>tpov_00fe:1306</c> (levels +0x109) / <c>:12aa</c> (old levels +0x111): for a human (+0x74 = 7) the
    /// index of the first non-zero level byte (0..7), 0x11 when that byte is not above 0; 0x11 for other races. A CoK
    /// record (its layout) is human at race 6 (<c>tpov_00f7:0e4f</c> / <c>:0df3</c>, <see cref="CokRecordRules.FirstClass"/>).</summary>
    public static int FirstClassCotab(EclCharacter c, CreatureField levels)
    {
        if (c[CreatureField.Race] != (ReferenceEquals(c.Layout, CreatureLayout.Cok) ? 6 : 7))
            return 0x11;
        int k = 0;
        while (k < 7 && c[levels + k] == 0)
            k++;
        return (sbyte)c[levels + k] < 1 ? 0x11 : k;
    }

    /// <summary>
    /// 0x22C4D–0x22CBF, the end of the item use 0x22AC4 when done: a scroll loses the spell (0x2A2A2); else with charges
    /// 0x3C &gt; 0 a stack (count 0x39 &gt; 1) loses one, a single item one charge, and at 0 charges the item leaves the
    /// list (START 0x20A9; 0xC7 is not rewritten here).
    /// </summary>
    public static void SpendItem(EclCharacter user, byte[] item, bool scroll, int spell)
    {
        if (scroll)
            RemoveScrollSpell(user, item, spell);
        else if (item[ItemCharges] > 0)
        {
            if (item[ItemCount] > 1)
                item[ItemCount]--;
            else if (--item[ItemCharges] == 0)
                user.Items.Remove(item);
        }
    }

    /// <summary>
    /// 0x2A2A2: the last of the scroll's spell bytes 0x3C–0x3E whose low 7 bits are the spell's (low 7 bits) is cleared
    /// and name word 0x30 drops by one; below 0xD2 the scroll leaves the list (START 0x20A9). A CoK user
    /// (<see cref="CreatureLayout.Cok"/>): <see cref="CokRemoveScrollSpell"/>.
    /// </summary>
    public static void RemoveScrollSpell(EclCharacter user, byte[] scroll, int spell)
    {
        if (KrynnRecord.IsKrynn(user)) // Death Knights' tpov_00a3:54b1 is the same
        {
            CokRemoveScrollSpell(user, scroll, (byte)spell);
            return;
        }
        int found = 0;
        for (int i = 1; i <= 3; i++)
            if ((scroll[0x3B + i] & 0x7F) == (spell & 0x7F))
                found = i;
        if (found == 0)
            return;
        scroll[0x3B + found] = 0;
        scroll[0x30]--;
        if (scroll[0x30] < 0xD2)
            user.Items.Remove(scroll);
    }

    /// <summary>
    /// CoK's <c>tpov_00ba:575d</c>(spell, item, creature), Curse's 0x2A2A2 with its item layout: the last of the spell
    /// bytes +0x3C..+0x3E whose low 7 bits equal the spell byte is cleared and the byte +0x2F drops by one; below 100
    /// the item leaves the list (<c>tpov_00e6:1697</c>, as Sell's). No match: nothing.
    /// </summary>
    public static void CokRemoveScrollSpell(EclCharacter user, byte[] scroll, byte spell)
    {
        int found = 0;
        for (int i = 1; i <= 3; i++)
            if ((scroll[0x3B + i] & 0x7F) == spell)
                found = i;
        if (found == 0)
            return;
        scroll[0x3B + found] = 0;
        scroll[0x2F]--;
        if (scroll[0x2F] < 100)
            user.Items.Remove(scroll);
    }
}

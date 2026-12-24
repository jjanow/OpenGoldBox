using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// Curse of the Azure Bonds v1.3: the spell routines of ids below 65 that are Curse's own or PoR's on Curse's record
// (unit tpov_00c2, docs/re/cotab-spells.md section 8 and section 14), each confirmed under emulation (cotab_spell_oracle.py, kind
// lowroutine; CotabLowSpellTests).
public sealed partial class FightSpells
{
    /// <summary>The routines of this file (<see cref="CotabLowRoutine"/>).</summary>
    private static readonly HashSet<ushort> CotabLow =
    [
        0x2306, 0x2444, 0x2748, 0x27EB, 0x2C5B, 0x2E19, 0x30DC, 0x31E4, 0x3605, 0x3782, 0x3CD9, 0x3D68, 0x3F6D, 0x3FB7, 0x403C, 0x40C2,
    ];

    private static bool CotabLowOwn(ushort r) => CotabLow.Contains(r);

    /// <summary>Runs the routine at <paramref name="r"/> when it is one of this file's; false otherwise.</summary>
    private bool CotabLowRoutine(ushort r, int spell, EclCharacter caster)
    {
        switch (r)
        {
            case 0x2306: // 21 Sleep: PoR's 0x28533 on the Curse record (DS:4CCD budget, DS:4CCE cost)
                Sleep(spell, caster);
                return true;
            case 0x2444: // 23, 49, 94 Hold Person
                CotabHoldPerson(spell);
                return true;
            case 0x2748: // 32 Mirror Image
                CotabMirrorImage(spell, caster);
                return true;
            case 0x27EB: // 34 Stinking Cloud
                CotabStinkingCloud(spell, caster);
                return true;
            case 0x3782: // 47, 64 Fireball
                CotabFireball(spell, caster);
                return true;
            case 0x3CD9: // 51 Lightning Bolt: (casting level)d6 on the aimed square, then a bolt of 7 squares with the bonus
            {
                byte d = Dice(CasterLevel(spell), 6);
                bool unused = false; // (b) stack residue: the program passes an unset local; the flag it gets back is not read
                CotabBoltHit(ref unused, 0, 4, d, Aim.X, Aim.Y);
                CotabBolt(true, 4, d, 7);
                return true;
            }
            case 0x403C: // 60: 1d6 + 20 on the aimed square, then a bolt of 3 squares doing 20, no bonus
            {
                bool unused = false;
                CotabBoltHit(ref unused, 0, 4, (byte)(Dice(1, 6) + 0x14), Aim.X, Aim.Y);
                CotabBolt(false, 4, 0x14, 3);
                return true;
            }
            case 0x2C5B: // 35 Strength
                CotabStrength(spell);
                return true;
            case 0x2E19: // 36, 90 Animate Dead: PoR's 0x29087 on the Curse record
                AnimateDead(spell, caster);
                return true;
            case 0x30DC: // 39 Cure Disease: PoR's 0x29347 (:3037 = PoR's 0x292A2)
                CureDisease();
                return true;
            case 0x31E4: // 41, 46 Dispel Magic
                CotabDispelMagic(spell);
                return true;
            case 0x3605: // 43, 89 Remove Curse: the temple's port (CotabVenues.RemoveCurse, cotab-shops.md section 4)
                if (First is { } t)
                    CotabVenuesFor().RemoveCurse(t);
                return true;
            case 0x3D68: // 56 Restoration
                CotabRestoration(spell);
                return true;
            case 0x3F6D: // 58
                if (Targets.Count != 0)
                {
                    byte heal = (byte)(Dice(2, 8) + 1);
                    if (First is { } t58 && Effects.CotabRestoreHitPoints(t58, heal, false))
                        Event?.Invoke(t58, spell, EffectEvent.Healed); // tpov_00ed:24f7
                }
                return true;
            case 0x3FB7: // 59
                CotabStrength21(spell);
                return true;
            case 0x40C2: // 62
            {
                // The program does not test the count: 2d4 is drawn and DS:744F healed even with no target (a stale
                // pointer then); Core draws and heals nobody, as PoR's port (s53).
                byte heal = (byte)(Dice(2, 4) + 2);
                if (First is { } t62 && Effects.CotabRestoreHitPoints(t62, heal, false))
                    CotabHealedMessage(t62, spell); // tpov_00ed:218a
                return true;
            }
        }
        return false;
    }

    private CotabVenues? _cotabVenues;

    /// <summary>The temple's routines that the spells share (Remove Curse <c>tpov_00c2:3605</c>, the heal
    /// <c>tpov_00e3:23d5</c>) on this engine; their messages become spell events.</summary>
    private CotabVenues CotabVenuesFor() =>
        _cotabVenues ??= new CotabVenues(Effects, n => _random((ushort)n), new SpellVenueCalls(this), null);

    private sealed class SpellVenueCalls(FightSpells s) : ICotabTempleCalls
    {
        public void MemberMessage(EclCharacter c, CotabVenues.Said text, CotabVenues.Cure cure, int row, bool pause) =>
            s.Event?.Invoke(c, 0, EffectEvent.SpellEffectRemoved);
        public bool YesNo(CotabVenues.Asked question, CotabVenues.Cure cure) => true;
        public void ClearBox() { }
        public void PriceText(CotabVenues.Cure cure, ushort price) { }
        public void NoMoney() { }
        public void SpellMessage(EclCharacter c, EffectEvent e) => s.Event?.Invoke(c, s.Effects.Cells.Spell, e);
    }

    /// <summary>
    /// tpov_00c2:2444 (ids 23, 49, 94): the save modifier by the number of targets DS:744E: 1 → −2 for id 23, else −3;
    /// 2 → −1; 3 or 4 → 0; then <see cref="CotabHoldTargets"/>. Other counts would leave it unset, but the fight's
    /// pick gives these ids at most 3 (23, pick mode 6) or 4 (49, 94, mode 7) targets and none is cast in camp
    /// (DS:37E3 = 0), so it is not reached (0 here).
    /// </summary>
    private void CotabHoldPerson(int spell)
    {
        int n = Targets.Count;
        sbyte mod = n switch { 1 => spell == 0x17 ? (sbyte)-2 : (sbyte)-3, 2 => -1, 3 or 4 => 0, _ => 0 };
        if (n > 4)
            Diag("Hold Person with more than 4 targets (the program's pick gives at most 4): save modifier 0 taken");
        CotabHoldTargets(spell, mod);
    }

    /// <summary>
    /// tpov_00c2:1b24(text, modifier) (PoR's 0x28670 loop): from the last target to the first (nil slots skipped):
    /// a further target gets the cast's flight from the caster (display); for ids 0x4F and 0x51 the last target
    /// counts as saved with the save byte 1 (their budget pick <see cref="CotabBudgetPick"/> ends by listing the creature
    /// that passes the budget). The program does so however the pick ended (Exit, no target left, the AI's repeats,
    /// budget 0), so a target within the budget is lost: an original bug, fixed (decided s108, docs/re/original-bugs.md
    /// "Curse: Faerie Fire and Charm Monsters lose their last target"): only when the pick went over the budget
    /// (<see cref="CotabPickOverBudget"/>; <see cref="CotabAsProgram"/> keeps the program's way). Any other target gets
    /// a saving throw of type +9 with the modifier and the table's save
    /// byte +8; a target of type +0x11A or size +0xDE above 1 counts as saved, except for id 0x5E; then the table's
    /// effect +10 with its message for the duration (drawn first), the casting level, no removal call.
    /// </summary>
    /// <summary>CoK's race byte (+0x5A, docs/re/cok-records.md).</summary>
    private const int CokRace = 0x5A;

    internal void CotabHoldTargets(int spell, sbyte mod)
    {
        if (Sotsb)
        {
            SotsbHoldTargets(spell, mod); // tpov_0113:1cc8 (FightSpells.SotsbRoutines.cs)
            return;
        }
        int n = Targets.Count;
        var info = Table[spell];
        bool lastOver = CotabAsProgram || CotabPickOverBudget;
        CotabPickOverBudget = false;
        for (int i = n - 1; i >= 0; i--)
        {
            if (Targets[i] is not { } t)
                continue;
            if (i < n - 1)
            {
                F.Sound.BeginResident();
                F.Sound.Cue(Sound.SoundCue.Cast);
                if (F.Flight is { } fly && _fight?.Geometry is CombatMap hm && Current is { } hc && hm.OnMap(hc) && hm.OnMap(t))
                {
                    var (fx, fy) = hm.Position(hc);
                    var (tx, ty) = hm.Position(t);
                    fly(FlightAnimation.Spell(fx, fy, tx, ty));
                }
                F.Sound.EndResident();
            }
            bool saved;
            byte saveByte;
            if (spell is 0x4F or 0x51 && i == n - 1 && lastOver)
            {
                saved = true;
                saveByte = 1;
            }
            else
            {
                saved = Effects.SavingThrow(t, info.SaveType, mod);
                saveByte = info.Save;
            }
            if (Cok)
            {
                // CoK's tpov_00ba:1cbd: no type / size test; race (+0x5A) 7 counts as saved against ids 0x17 and 0x31
                // (Hold Person); checked under emulation (cok_d3_oracle.py, CokD3OracleTests)
                if ((Dkk ? t[CreatureField.Race] : t[CokRace]) == 7 && spell is 0x17 or 0x31)
                    saved = true;
            }
            else if ((t[EffectHandlers.CreatureType] > 1 || t[EffectHandlers.Size] > 1) && spell != 0x5E)
                saved = true;
            ushort minutes = Duration(spell);
            byte param = Dkk && spell == 0x51 ? DkkCharmLevel(spell, Current) : CasterLevel(spell); // tpov_00a3:1b20
            Effects.AddEffectWithMessage(t, info.Effect, minutes, param, false, saveByte, saved,
                EffectEvent.EffectGained, SpellText(spell));
        }
    }

    /// <summary>tpov_00c2:2748 Mirror Image: the plain resolution with strength 1d4 × 16 + the casting level (the
    /// images in the high nibble; PoR's 0x28AA2: 1d4).</summary>
    private void CotabMirrorImage(int spell, EclCharacter caster)
    {
        byte images = Dice(1, 4);
        byte strength = (byte)((images << 4) | CasterLevel(spell));
        Resolve(spell, strength, false, 0, 0, caster);
    }

    /// <summary>
    /// tpov_00c2:2c5b Strength on the first target (DS:744F), class tests on the current level (+0x109 + k, signed,
    /// above 0) or the old one (+0x111 + k) above the level at the change (+0xE6): a magic-user gains 1d4, then a
    /// cleric or thief 1d6, then a fighter 1d8, each roll replacing the last. None of these (a monster or NPC with no
    /// such level): the program adds an unset byte (stack residue); an original bug, fixed (decided s108): the creature
    /// counts as a fighter, 1d8 and the fighter's exceptional Strength (docs/re/original-bugs.md "Curse: Strength on a
    /// creature with no class"). The new Strength = the <b>current</b> Strength (+0x11) + gain; above 18 a fighter, paladin or ranger
    /// (current or old level as above) gets 18 / (current exceptional +0x1C + (Str − 18) × 10, at most 100), others
    /// 18 / 0. Raised (<c>tpov_00e3:1728</c> against the permanent bytes +0x10 / +0x1D): effect 0x26 for the duration
    /// with param gain + 100 (not the code), removal on, then the Strength recalculated (<c>18d9(0)</c>). Not raised:
    /// nothing (no duration drawn). PoR added the effect always, with the code.
    /// </summary>
    private void CotabStrength(int spell)
    {
        if (First is not { } t)
            return;
        sbyte at = (sbyte)t[CreatureField.LevelAtChange];
        bool Has(int k) => L(t, k) > 0 || at < Old(t, k);
        byte gain = 0;
        bool rolled = false;
        if (Gtsf)
        {
            // Gateway tpov_00d3:2ea8: a fighter, paladin or ranger 1d8, else a cleric or thief 1d6, else 1d4; one roll
            bool Is(int k) => TurnUndead.LevelGtsf(t, k) > 0;
            gain = Dice(1, Is(2) || Is(3) || Is(4) ? (byte)8 : Is(0) || Is(6) ? (byte)6 : (byte)4);
            rolled = true;
        }
        else if (Has(5))
        {
            gain = Dice(1, 4);
            rolled = true;
        }
        if (!Gtsf && (Has(0) || Has(6)))
        {
            gain = Dice(1, 6);
            rolled = true;
        }
        if (!Gtsf && Has(2))
        {
            gain = Dice(1, 8);
            rolled = true;
        }
        if (!rolled)
            gain = Dice(1, 8); // original bug, fixed (s108): the program's gain is an unset byte; as a fighter
        byte str = (byte)(t[CreatureField.Abilities] + gain);
        byte exc = 0;
        if (str > 0x12)
        {
            if (rolled && !Has(2) && !Has(3) && !Has(4))
                str = 0x12;
            else
            {
                exc = (byte)(t[CreatureField.StrengthExceptional] + (str - 0x12) * 10);
                if (exc > 100)
                    exc = 100;
                str = 0x12;
            }
        }
        if (!CotabRaises(t, str, exc))
            return;
        EffectHandlers.AddEffect(t, 0x26, Duration(spell), (byte)(gain + 100), true);
        Effects.CotabRecalculate(0, t);
    }

    /// <summary><c>tpov_00e3:1728</c>: the permanent Strength (+0x10) below <paramref name="str"/>, or 18 with the
    /// permanent exceptional (+0x1D) below <paramref name="exc"/>.</summary>
    internal static bool CotabRaises(EclCharacter t, byte str, byte exc) =>
        t[CreatureField.AbilitiesPermanent] < str || (str == 0x12 && t[CreatureField.StrengthExceptionalPermanent] < exc);

    /// <summary>
    /// tpov_00c2:3fb7 (id 59) on the first target: raised to Strength 21 (<c>tpov_00e3:1728</c>, the code 121) → its
    /// message; then, raised or not, effect 0x92 for 1d4 × 10 + 40 minutes with the code, removal on, and the Strength
    /// recalculated (<c>18d9(0)</c>). Not raised (permanent Strength 21 or more), the code is an unset byte
    /// (1728 writes it only when it raises): rule (b) stack residue, Core gives 121.
    /// </summary>
    private void CotabStrength21(int spell)
    {
        var t = First;
        byte code = EffectHandlers.StrengthCode(0x15, 0);
        if (t is not null)
        {
            if (CotabRaises(t, 0x15, 0))
                Event?.Invoke(t, spell, EffectEvent.SpellStrengthened);
            else
                Diag("(b) stack residue: spell 59 on Strength 21 or more: the program's effect code is an unset byte; 121 taken");
        }
        ushort minutes = (ushort)(Dice(1, 4) * 10 + 0x28);
        if (t is null)
            return; // the program adds to a stale DS:744F; nobody here
        EffectHandlers.AddEffect(t, 0x92, minutes, code, true);
        Effects.CotabRecalculate(0, t);
    }

    /// <summary>
    /// tpov_00c2:31e4 Dispel Magic. DS:6FB7 = 1, level = the casting level. Once per target in the list, always on the
    /// <b>first</b> target (as PoR's): each effect record with param other than 255 (the next one taken first): DS:4CCE
    /// = param AND 0x0F, chance DS:4CCD = 50 + 5 × (level − that) when the caster is higher, 50 − 2 × (that − level)
    /// when lower, else 50 (a byte); 1d100 ≤ chance → the record goes (<c>tpov_00e3:010a</c>). Any gone → message.
    /// Then the clouds (<see cref="CotabDispelClouds"/>).
    /// </summary>
    private void CotabDispelMagic(int spell)
    {
        Effects.Cells.MultiTarget = 1;
        byte lvl = CasterLevel(spell);
        int count = Targets.Count;
        for (int i = 1; i <= count; i++)
        {
            if (First is not { } t)
            {
                Diag("(b) degenerate: Dispel Magic with a dropped first target reads a nil pointer; nothing done");
                break;
            }
            // PoR's walk (DispelWalk): each record's next read before the test, a record a handler freed skipped (an
            // original bug, fixed)
            bool any = DispelWalk(t, cur =>
            {
                if (cur[3] == 0xFF)
                    return false;
                Globals.Ds4845 = (byte)(cur[3] & 0x0F);
                Globals.Ds4844 = CotabDispelChance(lvl, Globals.Ds4845);
                return Dice(1, 100) <= Globals.Ds4844;
            });
            if (any)
                Event?.Invoke(t, spell, EffectEvent.SpellMagicDispelled);
        }
        if (Effects.Sotsb)
            SotsbDispelClouds(lvl); // tpov_0113:3337: three lists, SotSB's square types
        else
            CotabDispelClouds(lvl);
    }

    /// <summary>The chance of Dispel Magic (<c>tpov_00c2:31e4</c>, <c>:3126</c>): 50 + 5 × (caster − level) when the
    /// caster is higher, 50 − 2 × (level − caster) when lower, else 50, a byte.</summary>
    private static byte CotabDispelChance(byte caster, byte level) =>
        level < caster ? (byte)((caster - level) * 5 + 0x32)
        : caster < level ? (byte)(0x32 - (level - caster) * 2) : (byte)0x32;

    /// <summary>[Test seam] Dispel Magic's cloud test with the program's cells for the second list (the original bug
    /// <see cref="CotabDispelClouds"/> fixes).</summary>
    internal bool CotabDispelCellsAsProgram { get; set; }

    /// <summary>
    /// tpov_00c2:31e4's clouds: DS:7761 = 0..8 walks the aimed square and then its eight neighbours (north first,
    /// clockwise). A square whose terrain (<c>tpov_0121:0505</c>) is 0x1C walks the second cloud list (DS:7579, 9
    /// cells), 0x1E the first (DS:7575, 4 cells); every cloud of the list with a cell i on the square (whether or not
    /// clouded) and +0x1D = 0 is tested (<c>:3126</c>: DS:4CCE = the cloud caster's magic-user level + its old one ×
    /// <c>tpov_00fe:13d1</c> of the <b>current</b> creature; DS:4CCD the chance against the dispeller's casting level as
    /// above; 1d100): failed → +0x1D = 1 (never tested again); passed → the cloud caster's first effect 0x5B (for 0x1C)
    /// or 0x28 (for 0x1E) whose param ÷ 16 is the cloud's number is removed (<c>tpov_00e3:010a</c>; its handler 91 / 40
    /// ends the cloud). The program places the cells of both lists by DS:27D9 + i (the first list's): for the second
    /// list cells 2..9 are the wrong ones, so three squares of a cloudkill (south-west, west, north-west) are never
    /// dispelled: an original bug, fixed (each cell by its own list's table; <see cref="CotabDispelCellsAsProgram"/>).
    /// After a removal the program reads the next cloud from the node it freed: rule (b), a read of freed heap memory;
    /// Core walks on to the node that followed (the link taken before the removal).
    /// </summary>
    private void CotabDispelClouds(byte lvl)
    {
        if (Effects.CotabClouds.Count == 0 && Effects.CotabClouds2.Count == 0)
            return; // no cloud: the probe's squares find nothing to test
        if (_fight?.Geometry is not CombatMap map)
        {
            Diag("(b) a host without that part (play wires it): Dispel Magic's cloud test needs the combat map; skipped");
            return;
        }
        int ax = (sbyte)(byte)Aim.X, ay = (sbyte)(byte)Aim.Y, x = ax, y = ay;
        for (int step = 0; step <= 8; step++)
        {
            switch (step)
            {
                case 0: x = ax; y = ay; break;
                case 1: y = ay - 1; break;
                case 2: x = ax + 1; break;
                case 3: y = ay; break;
                case 4: y = ay + 1; break;
                case 5: x = ax; break;
                case 6: x = ax - 1; break;
                case 7: y = ay; break;
                case 8: y = ay - 1; break;
            }
            int terrain = map.Contents(x, y).Terrain;
            if (terrain is not (0x1C or 0x1E) || (Cok && terrain == 0x1C))
                continue; // CoK (tpov_00ba:320f) tests 0x1E squares only: it has one cloud list
            bool second = terrain == 0x1C;
            var list = second ? Effects.CotabClouds2 : Effects.CotabClouds;
            int cells = second ? 9 : 4;
            var table = second && !CotabDispelCellsAsProgram ? CotabCloud.Cells2 : CotabCloud.Cells1Extended;
            int at = 0;
            while (at < list.Count)
            {
                var k = list[at];
                CotabCloud? next = at + 1 < list.Count ? list[at + 1] : null;
                for (int i = 1; i <= cells; i++)
                {
                    if (x != k.X + CombatTables.DirDx[table[i]] || y != k.Y + CombatTables.DirDy[table[i]] ||
                        k.DispelTried)
                        continue;
                    if (!CotabDispelCloudRoll(lvl, k.Caster))
                    {
                        k.DispelTried = true;
                        continue;
                    }
                    byte id = second ? (byte)0x5B : (byte)0x28;
                    var node = k.Caster.Effects.FirstOrDefault(e => e[0] == id && e[3] >> 4 == k.Index);
                    if (node is not null)
                    {
                        int ki = list.IndexOf(k);
                        if (ki >= 0)
                            next = ki + 1 < list.Count ? list[ki + 1] : null;
                        Effects.RemoveEffect(k.Caster, id, node);
                    }
                }
                // the next node: the one after this cloud, or the one that followed it when it was removed
                int kk = list.IndexOf(k);
                if (kk >= 0)
                    next = kk + 1 < list.Count ? list[kk + 1] : null;
                int ni = next is null ? -1 : list.IndexOf(next);
                at = ni >= 0 ? ni : list.Count;
            }
            if (Cok)
                CokDispelRedrawSeen?.Invoke((byte)Aim.X, (byte)Aim.Y); // tpov_00ba:320f: tpov_0116:096b(8, 3, aim y, aim x)
        }
    }

    /// <summary><c>tpov_00c2:3126</c>: DS:4CCE = the cloud caster's magic-user level (+0x10E) + its old one (+0x116) ×
    /// <c>tpov_00fe:13d1</c>(the current creature DS:6520); DS:4CCD the chance (<see cref="CotabDispelChance"/>);
    /// 1d100 ≤ it.</summary>
    private bool CotabDispelCloudRoll(byte lvl, EclCharacter cloudCaster)
    {
        var cur = Current ?? cloudCaster;
        int a = EclMemory.CotabSecondClassActive(cur);
        Globals.Ds4845 = (byte)(cloudCaster[CreatureField.Levels + 5] + cloudCaster[CreatureField.LevelsOld + 5] * a);
        Globals.Ds4844 = CotabDispelChance(lvl, Globals.Ds4845);
        return Dice(1, 100) <= Globals.Ds4844;
    }

    /// <summary>Curse's experience table DS:4293 (8 rows of <see cref="CotabExperienceStride"/> bytes, signed dwords
    /// from level 0; <see cref="FightKit.CotabExperienceRows"/>); null = not carried (a module imported
    /// without the table; Curse's import carries it): Restoration is not run (rule (b)).</summary>
    public byte[]? CotabExperienceRows { get; set; }

    /// <summary>The bytes per class of Curse's experience table (v1.3: 0x63).</summary>
    public const int CotabExperienceStride = 0x63;

    /// <summary>The last level whose threshold Curse's experience table holds (+ 4·12; the bytes after it are other
    /// flags).</summary>
    public const int CotabExperienceLastLevel = 12;

    /// <summary>
    /// tpov_00c2:3d68 Restoration (PoR's 0x29C5B on the Curse record) on the first target with drained levels (+0xE7
    /// above 0): g = drained HP +0xE8 ÷ +0xE7; max HP +0x78, HP +0x1A4 and rolled HP +0x12C + g, +0xE8 − g, +0xE7 − 1.
    /// Over classes 0..7: a level (+0x109 + k, signed) above 0 and not above the best so far (from 13) whose next
    /// level's experience (the signed dword at DS:4293 + 0x63·k + 4·(level + 1)) is above 0 and below the lowest so
    /// far (from 10,000,000), and that the race allows (<c>tpov_00ed:3138</c>, <see cref="EffectHandlers.RaceLevelLimit"/>),
    /// is chosen; it gains a level and the experience +0x127 rises to that threshold when below. Then the class
    /// recalculation <c>tpov_00fe:03c6</c> (<see cref="EffectHandlers.LevelStats"/>) and the message. With no class
    /// chosen (every level 0, past 13, at the race's limit or without a next level) the program adds 1 at +0x109 + an
    /// unset index and raises the experience to 10,000,000, the search's starting value: an original bug, fixed
    /// (docs/re/original-bugs.md "Curse: Restoration with no class to restore"): no level and no experience change
    /// (the hit points come back, the recalculation and the message as the program). A level of 12 or 13 reads the
    /// flag bytes past the table as its next threshold: an original bug, fixed (no next level past level 12;
    /// <see cref="CotabAsProgram"/> keeps the program's read).
    /// </summary>
    private void CotabRestoration(int spell)
    {
        if (First is { } t)
            CotabRestore(t, spell);
    }

    /// <summary>
    /// Curse's Restoration (<c>tpov_00c2:3d68</c>, <see cref="CotabRestoration"/>) on <paramref name="t"/>: one drained
    /// level back, as the spell gives it (the party tools' FIX DRAIN on a Curse game, docs/party-tools.md). False when
    /// <paramref name="t"/> has no drained level or the experience table is not carried.
    /// </summary>
    public bool CotabRestore(EclCharacter t, int spell = 56)
    {
        if (t[CreatureField.DrainLevels] == 0)
            return false;
        if (CotabExperienceRows is not { } xp)
        {
            Diag("(b) a host without that part (play wires it): Curse's Restoration needs the experience table DS:4293 (FightKit.CotabExperienceRows); skipped");
            return false;
        }
        int g = t.DrainedHp / t[CreatureField.DrainLevels];
        t.HpMax += g;
        t.Hp += g;
        t.HpRolled += g;
        t.DrainedHp -= g;
        t[CreatureField.DrainLevels]--;
        int best = 0x0D, cls = -1, min = 0x989680;
        for (int k = 0; k < 8; k++)
        {
            int lvl = L(t, k);
            if (lvl <= 0 || lvl > best)
                continue;
            int at = CotabExperienceStride * k + 4 * (lvl + 1);
            int thr = at + 4 <= xp.Length ? System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(xp.AsSpan(at)) : 0;
            // Original bug, fixed (docs/re/original-bugs.md "Curse: Restoration past the experience table"): the table
            // ends with level 12's threshold; a level 12 or 13 reads the flag bytes that follow as the next level's
            // (1 or 0x10000 for classes 0 and 5), so the program raises such a class past its table. Here a level
            // past the table has no next level (as a module, which carries no such bytes, always read).
            if (lvl >= CotabExperienceLastLevel && !CotabAsProgram)
                thr = 0;
            if (thr <= 0 || thr >= min)
                continue;
            if (Effects.RaceLevelLimit is { } lim ? lim(t, k) : NoRaceLimit())
                continue;
            best = lvl;
            cls = k;
            min = thr;
        }
        if (cls >= 0)
        {
            t[CreatureField.Levels + cls]++;
            if ((int)t.DWord(CreatureField.Experience) < min)
                t.SetDWord(CreatureField.Experience, (uint)min);
        }
        if (Effects.LevelStats is { } ls)
            ls(t);
        else
            Diag("(b) a host without that part (play wires it): Curse's class recalculation tpov_00fe:03c6 not wired; the recalculation skipped, the level restored");
        Event?.Invoke(t, spell, EffectEvent.SpellLevelRestored);
        return true;
    }

    /// <summary>VM $4BE6 (the area word [DS:4FB2] + 0x1CC; PoR's $49E6): 0 makes Fireball rebuild its target list with
    /// range 2; 1 lets a bolt rebound.</summary>
    public const ushort CotabFireballRangeCell = 0x4BE6;

    /// <summary>
    /// tpov_00c2:3782 Fireball (ids 47 and 64; PoR's 0x29683, the same code): DS:6FB7 = 1; dice = 1d3 × 2 + 1 for the
    /// wand (64), else the casting level. When VM $4BE6 is 0 the target list is rebuilt around the aimed square
    /// (<c>tpov_011c:08d8</c> = PoR's 0x3045B: range 2, no cone, icon size 1; every listed slot in order). The drawing
    /// (<c>tpov_0121:09dd</c>), then the resolution with (dice)d6 (<c>tpov_00e3:13cc</c>, the count to DS:6FB2),
    /// element 9.
    /// </summary>
    private void CotabFireball(int spell, EclCharacter caster)
    {
        if (_fight is { GtsfUnderWater: true })
        {
            Effects.GtsfPlainLine(caster, "Gtsf.00d3.3af3"); // Gateway tpov_00d3:3b05: no fireball under water
            return;
        }
        Effects.Cells.MultiTarget = 1;
        byte dice = spell == 0x40 ? (byte)(Dice(1, 3) * 2 + 1) : CasterLevel(spell);
        if (_fight is { } f && f.Memory.Read(CotabFireballRangeCell) == 0)
        {
            if (f.Geometry is CombatMap map)
            {
                map.BuildTargetList(Aim.X, Aim.Y, 2, 0xFF, 1);
                Targets.Clear();
                foreach (var tg in map.Targets)
                    Targets.Add(map.SlotCreature(tg.Slot));
            }
            else
                Diag("(b) a host without that part (play wires it): Fireball's range-2 target list (tpov_011c:08d8) needs the combat map; the list kept as it is");
        }
        F.DamageDice = dice;
        byte d = Dice(dice, 6);
        if (Dkk && spell == 108)
            d = (byte)(d + dice); // tpov_00a3:3241: Delayed Blast Fireball, a point a die
        Resolve(spell, 0, false, d, 9, caster);
    }

    /// <summary>[Test seam] Stinking Cloud's and Cloud Kill's terrain check <c>tpov_00e3:0e47(1, c)</c>; null = the engine's
    /// (<see cref="EffectHandlers.TerrainCotab(EclCharacter, bool)"/>).</summary>
    internal Action<EclCharacter>? CotabCloudTerrain { get; set; }

    /// <summary>
    /// tpov_00c2:27eb Stinking Cloud (PoR's 0x28B29 on Curse's cloud list DS:7575): DS:6FB7 = 1. A new zeroed node goes
    /// at the end of the first cloud list (<see cref="EffectHandlers.CotabClouds"/>), numbered by the clouds the
    /// current character has there, not counting the list's last node (the walk stops on it, as PoR's); the current
    /// character gets effect 0x28 for (casting level) minutes, param = number × 16 + level, removal on (handler 40 ends
    /// the cloud). The node: caster, number +0x1C, the aimed square +0x1A / +0x1B. For its four cells (DS:27D9 + i: the
    /// aimed square, east, south-east, south): the slot there is kept; a cell whose terrain is not 0 and whose move cost
    /// is not 0xFF is clouded (+0x10 + i). The terrain kept under a cell (+7 + i) is its own, except under a cloud
    /// (0x1E) that of the last other node of the list with that cell clouded whose kept terrain is not 0x1E, and under
    /// a body (0x1F) the terrain of the last body entry on it (DS:6E6C + 7k, k = 1..DS:6EAB). Clouded cells become
    /// 0x1E. (Message, drawing, pause.) Then the slots found are made unique (a later cell's equal slot dropped) and
    /// each creature gets the terrain check <c>tpov_00e3:0e47(1, c)</c>.
    /// </summary>
    private void CotabStinkingCloud(int spell, EclCharacter caster)
    {
        Effects.Cells.MultiTarget = 1;
        byte lvl = CasterLevel(spell);
        var cur = Current ?? caster;
        var list = Effects.CotabClouds;
        int n = list.Take(Math.Max(0, list.Count - 1)).Count(k => ReferenceEquals(k.Caster, cur));
        EffectHandlers.AddEffect(cur, 0x28, lvl, (byte)(lvl + n * 16), true);
        var cloud = new CotabCloud { Caster = cur, Index = n, X = (sbyte)(byte)Aim.X, Y = (sbyte)(byte)Aim.Y };
        list.Add(cloud);
        if (_fight?.Geometry is not CombatMap map)
        {
            Diag("(b) a host without that part (play wires it): Curse's Stinking Cloud needs the combat map; skipped");
            return;
        }
        // SotSB's tpov_0113:29c5 is this routine with its own square types (EffectHandlers.LayCloud).
        var slots = EffectHandlers.LayCloud(map, cloud, CotabCloud.Cells1, list, list, CloudTypes, kill: false);
        Event?.Invoke(cur, spell, EffectEvent.SpellCloudFormed);
        for (int i = 2; i <= 4; i++)
            for (int j = 1; j <= 4; j++)
                if (slots[i] == slots[j] && i != j)
                    slots[i] = 0;
        for (int i = 1; i <= 4; i++)
            if (slots[i] != 0 && map.SlotCreature(slots[i]) is { } c)
            {
                if (CotabCloudTerrain is { } hook)
                    hook(c);
                else if (Effects.Sotsb)
                    Effects.TerrainSotsb(c, true);
                else
                    Effects.TerrainCotab(c, true);
            }
    }

    /// <summary>The cloud spells' square types: Curse's, or SotSB's when the effects are SotSB's
    /// (<see cref="EffectHandlers.Sotsb"/>).</summary>
    private CloudTerrains CloudTypes => Effects.Sotsb ? CloudTerrains.Sotsb : CloudTerrains.Cotab;

    /// <summary>
    /// Curse's line walk (<c>tpov_011c:01a5</c> start, <c>:024c</c> step; PoR's 0x2FCF2 / 0x2FE1E are another algorithm):
    /// words +0 / +2 start, +4 / +6 end, +8 the error (from 0), +0x0A / +0x0C |dx| / |dy|, +0x0E / +0x10 the current
    /// cell, +0x12 / +0x14 the signs; +0x16 the walked distance (a byte: 2 a step, 3 a diagonal one).
    /// </summary>
    private struct CotabLineWalk
    {
        public int Ex, Ey, Err, Adx, Ady, Cx, Cy, StepX, StepY;
        public byte Dist;

        public static CotabLineWalk Start(int sx, int sy, int ex, int ey) => new()
        {
            Ex = (short)ex, Ey = (short)ey, Cx = (short)sx, Cy = (short)sy, Adx = Math.Abs((short)(ex - sx)),
            Ady = Math.Abs((short)(ey - sy)), StepX = Math.Sign((short)(ex - sx)), StepY = Math.Sign((short)(ey - sy)),
        };

        /// <summary><c>:024c</c>: |dx| below |dy| steps along y (the error + 2|dx|; at |dy| or more − 2|dy| and a step
        /// along x), else along x the same way; false at the end of the major axis.</summary>
        public bool Next()
        {
            if (Adx < Ady)
            {
                if (Cy == Ey)
                    return false;
                Cy = (short)(Cy + StepY);
                Err = (short)(Err + 2 * Adx);
                Dist += 2;
                if (Ady <= Err)
                {
                    Err = (short)(Err - 2 * Ady);
                    Cx = (short)(Cx + StepX);
                    Dist++;
                }
                return true;
            }
            if (Cx == Ex)
                return false;
            Cx = (short)(Cx + StepX);
            Err = (short)(Err + 2 * Ady);
            Dist += 2;
            if (Adx <= Err)
            {
                Err = (short)(Err - 2 * Adx);
                Cy = (short)(Cy + StepY);
                Dist++;
            }
            return true;
        }
    }

    /// <summary>Told of each <see cref="CotabBoltHit"/> ("hit": element DS:6FAF, last slot, save type, damage, x, y) and
    /// <see cref="CotabBolt"/> ("bolt": element, bonus, save type, damage, length) call on entry; the oracle tests
    /// compare them with the program's (<c>CokSpellVariantTests</c>). Null in play.</summary>
    internal Action<string, int[]>? BoltObserver { get; set; }

    /// <summary>
    /// <c>tpov_00c2:3986</c>(var rebound, last slot, save type, damage, y, x), Curse's bolt hit: the cell
    /// (<c>tpov_0121:0505</c>); rebound := a terrain that is not 0, whose move cost is 0xFF, with VM $4BE6 = 1 and
    /// rebound 0 on entry (PoR: any wall); a creature there other than the last slot hit: DS:6FAF = 0x0C, a saving
    /// throw of the type (modifier 0), the damage as non-weapon damage halved when saved, DS:6FAF = 0.
    /// </summary>
    internal void CotabBoltHit(ref bool rebound, int lastSlot, int saveType, int damage, int x, int y)
    {
        BoltObserver?.Invoke("hit", [F.DamageFlags, lastSlot, saveType, damage, x, y]);
        if (_fight?.Geometry is not CombatMap map)
        {
            Diag("(b) a host without that part (play wires it): Curse's Lightning Bolt needs the combat map; skipped");
            return;
        }
        var (slot, terrain) = map.Contents(x, y);
        rebound = terrain != 0 && map.Tables.Cost(terrain) == 0xFF && _fight.Memory.Read(CotabFireballRangeCell) == 1 && !rebound;
        if (slot != 0 && slot != lastSlot && map.SlotCreature(slot) is { } c)
        {
            if (!Cok) // CoK's tpov_00ba:39bb leaves DS:6B31 to the spell routine (FightSpells.CokE.cs)
                F.DamageFlags = 0x0C;
            bool saved = Effects.SavingThrow(c, saveType, 0);
            Effects.NonWeaponDamage(c, damage, 2, saved);
            if (!Cok)
                F.DamageFlags = 0;
        }
    }

    /// <summary>
    /// <c>tpov_00c2:3a44</c>(bonus, save type, damage, length), Curse's bolt from the aimed square away from the caster
    /// (DS:6520's square). Nothing when the caster stands on the aimed square. DS:6FB7 = 1; left = 2 × length; the
    /// slot on the aimed square is the last one hit. While left: a line (<see cref="CotabLineWalk"/>, distance from 0)
    /// from the aimed square towards aim + (aim − caster) × direction × left; step until the line ends, a slot other
    /// than 0 and the last one hit, terrain 0, a move cost of 2 or more, or the walked distance reaching what is left (a
    /// cell of move cost 1 crossed clears the rebound flag); terrain 0 leaves nothing; the hit (<see cref="CotabBoltHit"/>,
    /// which skips the last slot hit); that slot becomes the last one hit. On a rebound the aim moves to the cell, a line
    /// is walked to the caster and, with the bonus, a walk under 9 adds 8 to the distance; the direction reverses, no
    /// further bonus, no last slot. Left goes down by the distance walked since the last subtraction (a byte: on a new
    /// line, whose distance starts again from 0, the difference wraps and usually ends the bolt — as read). The walk goes
    /// on along the same line until a rebound or nothing left. DS:6FB7 = 0 at the end.
    /// </summary>
    internal void CotabBolt(bool bonus, int saveType, int damage, int length)
    {
        BoltObserver?.Invoke("bolt", [F.DamageFlags, bonus ? 1 : 0, saveType, damage, length]);
        if (Dkk)
        {
            DkkBolt(bonus, saveType, damage, length); // tpov_00a3:354a
            return;
        }
        if (_fight?.Geometry is not CombatMap map || Current is not { } cur || !map.OnMap(cur))
        {
            Diag("(b) a host without that part (play wires it): Curse's Lightning Bolt needs the combat map; skipped");
            return;
        }
        bool rebound = false;
        int lastSlot = map.Contents(Aim.X, Aim.Y).Slot;
        byte lastDist = 0;
        int dir = 1;
        var (sx, sy) = map.Position(cur);
        sx = (sbyte)(byte)sx;
        sy = (sbyte)(byte)sy;
        int ax0 = (sbyte)(byte)Aim.X, ay0 = (sbyte)(byte)Aim.Y;
        if (sx == ax0 && sy == ay0)
            return;
        byte left = (byte)(length * 2);
        Effects.Cells.MultiTarget = 1;
        while (left != 0)
        {
            int ax = (sbyte)(byte)Aim.X, ay = (sbyte)(byte)Aim.Y;
            var line = CotabLineWalk.Start(ax, ay, ax + (ax - sx) * dir * left, ay + (ay - sy) * dir * left);
            int slot = 0, terrain = 0;
            do
            {
                int fx = line.Cx, fy = line.Cy;
                if (ax != line.Ex || ay != line.Ey)
                {
                    bool ok;
                    do
                    {
                        ok = line.Next();
                        (slot, terrain) = map.Contents(line.Cx, line.Cy);
                        if (map.Tables.Cost(terrain) == 1)
                            rebound = false;
                    }
                    while (ok && (slot == 0 || slot == lastSlot) && terrain != 0 && map.Tables.Cost(terrain) < 2 &&
                           line.Dist < left);
                }
                if (terrain == 0)
                    left = 0;
                F.Flight?.Invoke(FlightAnimation.Bolt(fx, fy, line.Cx, line.Cy));
                CotabBoltHit(ref rebound, lastSlot, saveType, damage, line.Cx, line.Cy);
                lastSlot = slot;
                if (rebound)
                {
                    Aim = ((byte)line.Cx, (byte)line.Cy);
                    var back = CotabLineWalk.Start((sbyte)(byte)line.Cx, (sbyte)(byte)line.Cy, sx, sy);
                    while (back.Next())
                    {
                    }
                    if (bonus && back.Dist < 9)
                        line.Dist += 8;
                    dir = -dir;
                    bonus = false;
                    lastSlot = 0;
                }
                byte walked = (byte)(line.Dist - lastDist);
                left = walked < left ? (byte)(left - walked) : (byte)0;
                lastDist = line.Dist;
            }
            while (!rebound && left != 0);
        }
        Effects.Cells.MultiTarget = 0;
    }
}

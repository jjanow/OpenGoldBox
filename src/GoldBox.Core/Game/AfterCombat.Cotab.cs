using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;

namespace GoldBox.Core.Game;

/// <summary>
/// Curse of the Azure Bonds v1.3's after-combat step (unit <c>tpov_0045</c>, docs/re/cotab-after-combat.md): the top
/// <c>:17a2</c>, the results <c>:0556</c>, the share <c>:0037</c>, the award <c>:036a</c>, the monster removal
/// <c>:13c7</c> and the state part of the summary <c>:0abc</c>. The VM cells are Curse's ($7EC7, $7EC8, $7EE3, $7EE6,
/// $7F3E, $7F70–$7F72: PoR's + 0x1100, read and written in the area as the program does, <see cref="EncounterHost.ReadCell"/>).
/// </summary>
public sealed partial class AfterCombat
{
    /// <summary>
    /// The effects each party member loses after a fight (DS:02AA–02BC, nineteen ids, removed by <c>tpov_00e3:010a</c>:
    /// the first record of each, its handler run with "removed" when the record's byte 4 is set).
    /// </summary>
    public static readonly byte[] CotabEndedEffects =
        [0x03, 0x0B, 0x0D, 0x15, 0x17, 0x1B, 0x23, 0x28, 0x33, 0x34, 0x35, 0x3A, 0x5B, 0x88, 0x89, 0x8B, 0x8E, 0x90, 0x1F];

    /// <summary>
    /// SotSB's list (DS:1B42–1B4C, eleven ids, removed by <c>tpov_0145:002a</c> in its results <c>tpov_0072:0518</c>, the
    /// loop 1..11 where Curse's runs 1..19; docs/re/sotsb-town.md section 3).
    /// </summary>
    public static readonly byte[] SotsbEndedEffects = [0x03, 0x0B, 0x15, 0x17, 0x1B, 0x23, 0x28, 0x1F, 0x33, 0x34, 0x35];

    /// <summary>Curse's step, and SotSB's: <c>tpov_0072:17b8</c> is Curse's <c>tpov_0045:17a2</c> in shape (survey-sotsb.md
    /// section 11e) with its own list of ended effects (<see cref="SotsbEndedEffects"/>); run whole under
    /// <c>tools/scripts/sotsb_after_oracle.py</c> (s157, sotsb-town.md section 3).</summary>
    private bool IsCotab => EclProfiles.IsCurse(_memory.Profile) || _memory.Profile.Name == EclProfiles.Sotsb13Name || IsCok;

    private byte[] EndedEffects => IsGtsf ? GtsfEndedEffects : IsDkk ? DkkEndedEffects : IsCok ? CokEndedEffects
        : _memory.Profile.Name == EclProfiles.Sotsb13Name ? SotsbEndedEffects : CotabEndedEffects;

    /// <summary>Curse DS:4FD5, the demo flag: the step then only removes the monsters (<c>:17a2</c>).</summary>
    public bool Demo { get; init; }

    /// <summary>
    /// Curse <c>tpov_00e3:010a(0, 0, id, c)</c>: the first effect <paramref name="id"/> leaves <c>c</c>, its handler run
    /// with "removed" when its byte 4 is set (<see cref="EffectHandlers.RemoveEffect"/>). Null: the record leaves and a
    /// handler that would run is noted as not run.
    /// </summary>
    public Action<EclCharacter, byte>? RemoveEffect { get; init; }

    /// <summary>Curse's stat recalculation <c>tpov_00ed:0c20</c>, run on every creature left after the removal.</summary>
    public Action<EclCharacter>? Recalculate { get; init; }

    /// <summary>What Curse's step set that the screens read (DS:4804, 4805, 8B71, 8B76).</summary>
    public CotabFlags Flags { get; internal set; } = new();

    /// <summary>Curse's after-combat flags: DS:4804 any monster removed or counted, 4805 fled, 8B71 out of play, 8B76 won, 4FE0 destroyed.</summary>
    public sealed record CotabFlags(bool HostileFound = false, bool Fled = false, int NotInPlay = 0, bool Won = false,
        bool Defeated = false);

    private ushort Get(ushort porCell) => EncounterHost.ReadCell(_memory, porCell);
    private void Set(ushort porCell, ushort value) => EncounterHost.WriteCell(_memory, porCell, value);

    /// <summary>
    /// <c>tpov_0045:17a2</c> up to the screens: $7EC7 = 0, DS:4804 = 0; unless in the demo the results <c>:0556</c>;
    /// DS:4FD3 = 6; the removal <c>:13c7</c>; unless in the demo the stat recalculation of every creature left and, on
    /// the loot path (party not destroyed, or a duel) after a flight, the treasure list freed. The caller then runs the
    /// NPC share, <see cref="CotabSummary"/> and the loot menu, or the defeat screen, and <see cref="Finish"/>.
    /// </summary>
    private AfterCombatOutcome RunCotab()
    {
        if (IsCok && !IsDkk)
            ReturnHeldCok(); // CoK tpov_0047:1968 calls :185f first
        Set(CombatResult, ResultWon);
        _hostileFound = false;
        bool defeated = false, fled = false, won = false;
        int notInPlay = 0;
        if (!Demo)
            (defeated, fled, won, notInPlay) = ResultsCotab();
        _memory.GameMode = 6;
        int removed = CleanupCotab();
        if (!Demo)
        {
            foreach (var c in List)
                Recalculate?.Invoke(c);
            if ((!defeated || _state.Duel) && fled)
                _state.TreasureItems.Clear(); // 17a2: DS:6FA6 freed while DS:4805 is set
            if (IsGtsf && (!defeated || _state.Duel))
                GtsfBeforeLoot();
        }
        Flags = new CotabFlags(_hostileFound, fled, notInPlay, won, defeated);
        return new AfterCombatOutcome(defeated, fled, won, _hostileFound, _state.CotabLastShare, removed);
    }

    /// <summary><c>tpov_0045:0556</c>: who won, the experience, the effects that end, what happens to the party members.</summary>
    private (bool Defeated, bool Fled, bool Won, int NotInPlay) ResultsCotab()
    {
        var list = List;
        int notInPlay = 0; // DS:8B71
        bool defeated = true; // DS:4FE0
        bool fled = false; // DS:4805
        foreach (var c in list.TakeWhile(c => !NotParty(c)))
            if (StatusOf(c) == CreatureStatus.Fled)
                fled = true;
        bool enemyStands = !IsGtsf || list.Any(c => c[CombatRules.Hostile] == 1 && StatusOf(c) == CreatureStatus.Okay);
        bool standing = list.Any(c => c[CombatRules.InPlay] != 0
            || StatusOf(c) is CreatureStatus.Unconscious or CreatureStatus.Fled or CreatureStatus.Dying);
        bool nonLethal = Get(MirrorDuel) != 0; // $7EE6
        if (_state.Duel || (nonLethal && standing))
            defeated = false;
        if (EndMindEffects && !Demo && (IsCok || IsSotsb))
            foreach (var c in list.TakeWhile(c => !NotParty(c)).ToList())
                foreach (var id in MindEffects)
                    RemoveEndedEffect(c, id);
        bool won = false; // DS:8B76
        if (!_state.Duel || !Demo)
        {
            foreach (var c in list.TakeWhile(c => !NotParty(c)).ToList())
            {
                var s = StatusOf(c);
                if (s is CreatureStatus.Fled or CreatureStatus.Animated or CreatureStatus.Okay
                    && c[CombatRules.Hostile] == 0 && c[CombatRules.Npc] < 0x80)
                    defeated = false;
                if (s is CreatureStatus.Animated or CreatureStatus.Okay)
                {
                    won = true;
                    fled = false;
                }
                if (c[CombatRules.InPlay] == 0 || s == CreatureStatus.Animated)
                    notInPlay++;
                foreach (var id in EndedEffects)
                    for (int n = IsGtsf ? c.Effects.Count(e => e[0] == id) : 1; n > 0; n--)
                        RemoveEndedEffect(c, id);
            }
            if (won)
            {
                _state.CotabLastShare = IsCok ? ShareCok((byte)notInPlay)
                    : IsSotsb ? ShareSotsb((byte)notInPlay) : ShareCotab((byte)notInPlay);
                if (IsSotsb || IsCok) // CoK tpov_0047:0379 is SotSB's award
                    AwardSotsb(list, _state.CotabLastShare);
                else
                    AwardCotab(list, _state.CotabLastShare);
            }
            if (!defeated)
            {
                for (int i = 0; i < list.Count && !NotParty(list[i]);)
                {
                    var c = list[i];
                    if (IsGtsf && c[CombatRules.Hostile] == 1)
                    {
                        RemoveCotab(i, decrementPartySize: true); // a member still charmed stays with the enemy
                        continue;
                    }
                    if (!fled)
                    {
                        switch (StatusOf(c))
                        {
                            case CreatureStatus.Fled:
                                SetOkay(c);
                                break;
                            case CreatureStatus.Dying when nonLethal:
                                Revive(c);
                                break;
                            case CreatureStatus.Dying:
                                c[CombatRules.Status] = (byte)CreatureStatus.Unconscious;
                                break;
                            case CreatureStatus.Unconscious when c.Hp != 0:
                                SetOkay(c);
                                break;
                            case CreatureStatus.Unconscious when nonLethal:
                                Revive(c);
                                break;
                        }
                        i++;
                    }
                    else
                    {
                        if (enemyStands) // Gateway: only while some enemy is unhurt by status
                            Set(CombatResult, ResultFled);
                        if (StatusOf(c) == CreatureStatus.Fled)
                        {
                            SetOkay(c);
                            i++;
                        }
                        else if (IsGtsf && GtsfCell(Fight.GtsfSpecialCell) != 0)
                            i++; // a special fight leaves nobody behind (the program stays on this member for ever: original bug, fixed)
                        else
                        {
                            RemoveCotab(i, decrementPartySize: true); // tpov_00a7:3a25(1, 0)
                        }
                    }
                }
            }
            else
            {
                while (list.Count > 0 && !NotParty(list[0]))
                    RemoveCotab(0, decrementPartySize: true);
                Set(PartySize, 0);
            }
        }
        else
        {
            // Read, never reached: :17a2 calls :0556 only with DS:4FD5 = 0, and this branch needs DS:8B70 and DS:4FD5.
            foreach (var c in list)
            {
                if (c[CombatRules.InPlay] == 1 && StatusOf(c) == CreatureStatus.Okay && c[CombatRules.Hostile] != 1)
                {
                    won = true;
                    _state.CotabLastShare = IsCok ? ShareCok((byte)notInPlay)
                        : IsSotsb ? ShareSotsb((byte)notInPlay) : ShareCotab((byte)notInPlay);
                    if (IsSotsb || IsCok)
                        AwardSotsb(list, _state.CotabLastShare);
                    else
                        AwardCotab(list, _state.CotabLastShare);
                }
            }
            foreach (var c in list)
            {
                if (StatusOf(c) is CreatureStatus.Okay or CreatureStatus.Animated)
                    c[CombatRules.InPlay] = 1;
                if (StatusOf(c) == CreatureStatus.Dying)
                    c[CombatRules.Status] = (byte)CreatureStatus.Unconscious;
            }
        }
        return (defeated, fled, won, notInPlay);
    }

    /// <summary>A member brought back after a fight with $7EE6 set (the brawl): okay, in play, 1 HP.</summary>
    private static void Revive(EclCharacter c)
    {
        SetOkay(c);
        c.Hp = 1;
    }

    private void RemoveEndedEffect(EclCharacter c, byte id)
    {
        if (RemoveEffect is { } remove)
        {
            remove(c, id);
            return;
        }
        int i = c.Effects.FindIndex(e => e.Length > 0 && e[0] == id);
        if (i < 0)
            return;
        if (c.Effects[i].Length > 4 && c.Effects[i][4] != 0)
            _diagnostics.Add($"(b) a host without that part (play wires RemoveEffect): after combat, effect 0x{id:X2}'s removal handler not run");
        c.Effects.RemoveAt(i);
    }

    /// <summary>
    /// <c>tpov_0045:0037</c>: the share. A duel (DS:8B70): 100 × the current creature's highest level (+0xE5, signed),
    /// 16-bit product sign-extended. Else every hostile creature that is neither okay (0) nor fled (3) adds its coins to
    /// the pool and its experience, and unless $7EE3 = 1 every one of its items goes to the treasure list (no value test,
    /// no roll: PoR took an item of no value on 1d10 ≤ 3, at most 8). Then the pool and the items' plus (400 × plus, 16-bit
    /// and sign-extended: plus 82 and up gives a negative amount; no shipped item has more than plus 10), divided by
    /// ($7F3E − members out of play) as an unsigned word, as a longint. A divisor of 0 halts the original (run-time error
    /// 200): fixed as share 0 (original-bugs.md). Each item is first named by <c>tpov_00ed:0466</c> into its name cache
    /// (bytes 0–0x28), which the engine does not keep: names are composed when shown (<see cref="ItemNames"/>).
    /// </summary>
    private int ShareCotab(byte notInPlay)
    {
        if (_state.Duel)
        {
            var cur = _memory.Party?.Current;
            return cur is null ? 0 : (short)(ushort)((sbyte)cur[CombatRules.LevelHighest] * 100);
        }
        int total = 0;
        foreach (var c in List)
        {
            var s = StatusOf(c);
            if (c[CombatRules.Hostile] != 1 || s == CreatureStatus.Okay || s == CreatureStatus.Fled)
                continue;
            _hostileFound = true;
            for (int k = 0; k < 7; k++)
                _state.Money[k] += c.Word(CombatRules.Money + k * 2);
            total = unchecked(total + CombatRules.CreatureExperience(c));
            if (Get(NoCombatItems) == 1)
                continue;
            foreach (var item in c.Items)
            {
                if (IsGtsf && GtsfNotTreasure.Contains(item[0x2E]))
                    continue;
                var copy = (byte[])item.Clone();
                copy[CombatRules.ItemEquipped] = 0;
                _state.TreasureItems.Insert(0, copy); // each copy becomes the new head (DS:6FA6)
            }
        }
        total = unchecked(total + CombatRules.PoolExperience(_state.Money));
        foreach (var item in _state.TreasureItems)
        {
            if (ReferenceEquals(item, _state.LastThrownItem)) // DS:6528
                break;
            total = unchecked(total + CombatRules.ItemExperience(item));
        }
        int divisor = (ushort)(Get(PartySize) - notInPlay);
        if (divisor == 0)
        {
            // Original bug (docs/re/original-bugs.md): the party won with every member out of play or animated, so
            // $7F3E - DS:8B71 = 0; the long division (System 08F7:0A2D) ends the program with run-time error 200. Fixed:
            // the share is 0.
            _diagnostics.Add("after combat: the experience share divides by 0 (the original halts, run-time error 200); share 0");
            return 0;
        }
        return total / divisor;
    }

    /// <summary>
    /// What one creature gets of a share in Curse (<c>tpov_0045:036a</c>), by class (+0x75, signed): cleric (0) with
    /// Wisdom &gt; 15, fighter (2) with Strength, paladin (3) with Strength and Wisdom, ranger (4) with Strength,
    /// Intelligence and Wisdom, magic-user (5) with Intelligence, thief (6) with Dexterity: share / 10 + share (the
    /// current ability bytes); 8, 10–14 and 16: share / 2; 9 and 15: share / 3; any other: the share.
    /// </summary>
    public static int ExperienceForCotab(EclCharacter c, int share)
    {
        bool P(CreatureRef a) => c[a] > 15;
        int bonus = share / 10 + share;
        return (sbyte)c[CombatRules.Class] switch
        {
            0 => P(CombatRules.Wis) ? bonus : share,
            2 => P(CombatRules.Str) ? bonus : share,
            3 => P(CombatRules.Str) && P(CombatRules.Wis) ? bonus : share,
            4 => P(CombatRules.Str) && P(CombatRules.Int) && P(CombatRules.Wis) ? bonus : share,
            5 => P(CombatRules.Int) ? bonus : share,
            6 => P(CombatRules.Dex) ? bonus : share,
            8 or (>= 10 and <= 14) or 16 => share / 2,
            9 or 15 => share / 3,
            _ => share,
        };
    }

    /// <summary><c>tpov_0045:036a</c>: every creature in the list in play (≠ 0) and not animated gets its part (+0x127).</summary>
    private static void AwardCotab(List<EclCharacter> list, int share)
    {
        foreach (var c in list)
        {
            if (c[CombatRules.InPlay] == 0 || c[CombatRules.Status] == (byte)CreatureStatus.Animated)
                continue;
            c.SetDWord(CombatRules.Experience, unchecked(c.DWord(CombatRules.Experience) + (uint)ExperienceForCotab(c, share)));
        }
    }

    /// <summary>
    /// <c>tpov_0045:13c7</c>: $7EC8 = 0; every creature that is not a party member (combat record +0x13) or is hostile
    /// sets DS:4804, counts in $7EC8 when out of play (≠ 1) and is removed (<c>tpov_00a7:3a25(1, +0x13 = 1)</c>: $7F3E − 1
    /// for a hostile party member); the others lose their combat record. The head of the list becomes current.
    /// </summary>
    private int CleanupCotab()
    {
        var list = List;
        int count = 0;
        bool first = true; // SotSB tpov_0072:12b7, [bp-9]: only the first creature removed
        Set(MonstersDefeated, 0);
        for (int i = 0; i < list.Count;)
        {
            var c = list[i];
            bool notParty = NotParty(c);
            if (notParty || (!IsGtsf && c[CombatRules.Hostile] == 1))
            {
                _hostileFound = true;
                if (c[CombatRules.InPlay] != 1)
                {
                    count++;
                    if ((IsSotsb || IsCok) && first) // CoK tpov_0047:1493 is SotSB's removal
                        _memory.Cells4900[SotsbFirstOutCell - 0x4B00] = 1; // tpov_0072:1319 (no reader: s160)
                }
                if ((IsSotsb || IsCok) && StatusOf(c) == CreatureStatus.Fled && Get(CombatResult) == 0)
                    Set(CombatResult, 1); // tpov_0072:1324: a fled creature leaves $7EC7 = 1 (scripts only test 128: s160)
                first = false;
                RemoveCotab(i, decrementPartySize: !notParty);
            }
            else
            {
                i++;
            }
        }
        Set(MonstersDefeated, (ushort)count);
        _state.NotParty.Clear();
        if (_memory.Party is { } p)
            p.CurrentIndex = p.Members.Count > 0 ? 0 : -1;
        return count;
    }

    /// <summary><c>tpov_00a7:3a25</c>: unlink and free a creature (its icon freed first); unless told otherwise, $7F3E − 1.</summary>
    private void RemoveCotab(int index, bool decrementPartySize)
    {
        var c = List[index];
        List.RemoveAt(index);
        _state.Monsters.Remove(c);
        _state.NotParty.Remove(c);
        if (decrementPartySize)
            Set(PartySize, (ushort)(Get(PartySize) - 1));
    }

    /// <summary>
    /// The state part of the summary <c>tpov_0045:0abc</c> (the screen is the caller's): no monster removed or counted
    /// (DS:4804) and no duel: found treasure, the share shown. Else, not fled: with no duel or a winner, and a winner or
    /// $7EE6 = 0: the party (or the duelist) won; otherwise lost: $7EC7 = 0x80, share 0. Fled: the treasure list is
    /// freed and the pool emptied, share 0. Returns the outcome with the line and the share the screen shows.
    /// </summary>
    public AfterCombatOutcome CotabSummary(AfterCombatOutcome outcome)
    {
        int share = _state.CotabLastShare;
        AfterCombatSummary line;
        if (!Flags.HostileFound && !_state.Duel)
            line = AfterCombatSummary.FoundTreasure;
        else if (!Flags.Fled)
        {
            if ((!_state.Duel || Flags.Won) && (Flags.Won || Get(MirrorDuel) == 0))
                line = _state.Duel ? AfterCombatSummary.WonDuel : AfterCombatSummary.PartyWon;
            else
            {
                Set(CombatResult, ResultDestroyed);
                line = AfterCombatSummary.Lost;
                share = 0;
            }
        }
        else
        {
            line = AfterCombatSummary.PartyFled;
            share = 0;
            _state.TreasureItems.Clear();
            Array.Clear(_state.Money);
        }
        return outcome with { ExperienceShare = share, Summary = line };
    }

    /// <summary>
    /// The end of <c>tpov_0045:17a2</c> (not in the demo): on the loot path the treasure list is freed, else $7EC7 = 0x80
    /// (the defeat screen is the caller's); DS:4FE2 = 1 (texts type again); $7F70–$7F72, $7EE3 and $7EE6 = 0.
    /// </summary>
    private void FinishCotab(AfterCombatOutcome outcome)
    {
        if (Demo)
            return;
        if (!outcome.PartyDefeated || _state.Duel)
            _state.TreasureItems.Clear();
        else
            Set(CombatResult, ResultDestroyed);
        _memory.TypesText = true;
        foreach (var a in ClearedAtEnd)
            Set(a, 0);
        if (IsCok)
            _memory.StoreRaw(SotsbNoExperienceCell, 0); // CoK :1968 also clears $4CF5 (DS:4B59 = 1 is TypesText)
    }
}

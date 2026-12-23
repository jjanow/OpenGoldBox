using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// The party tools on a Pools of Darkness game (docs/party-tools.md section 6c): each tool repeats PoD's own routine.
/// GBC has no PoD rule of its own (GBC 2.65 levels every game the same way), so LEVEL UP is PoD's training
/// PoD <c>tpov_0075:4638</c> (<see cref="PodTraining"/>), FIX STATS its class recalculation PoD <c>tpov_0102:02f5</c>,
/// ENCAMP-FIX its heal PoD <c>tpov_00e2:212c</c>, FIX DRAIN its Restoration PoD <c>tpov_00bb:4eb8</c>, and after each
/// tool the stat recalculation PoD <c>tpov_00ec:0ebf</c> (<see cref="PodRecalc"/>). RACE HACK, INVENTORY COPY and
/// AUTO-AMMO go through <see cref="PartyTools"/> with PoD's race and ammunition codes.
/// </summary>
public static class PodPartyTools
{
    /// <summary>PoD's human race code (0xAD: 0 elf, 1 half-elf, 2 dwarf, 3 gnome, 4 halfling, 5 human, 6 monster).</summary>
    public const byte Human = 5;

    /// <summary>
    /// PoD's ammunition types: arrows 0x1E (the stat recalculation's slot 11), bolts 0x0C and type 0x4A (both slot 12 of
    /// PoD <c>tpov_00ec:0ebf</c>, so a launcher adds its plus; 0x4A's ITEMS row is the bolt's but for bytes 8 and 12, its
    /// a bolt by its name words: ITEM0 template 46, words 0x0C and 0x4C, two to a bundle) and darts 5 (the item word of type 5).
    /// </summary>
    public static readonly byte[] AmmoTypes = [0x1E, 0x0C, 0x4A, 0x05];

    /// <summary>GBC's highest plus AUTO-AMMO tops up on PoD (its <c>Configuration.txt</c>: 2).</summary>
    public const int AutoAmmoMaxPlus = 2;

    /// <summary>The level every PoD class stops at (<see cref="PodTraining.TopLevel"/>; the experience table goes on to
    /// 40 for every class, 0x7FFFFFFF from 41).</summary>
    public const int LastLevel = PodTraining.TopLevel;

    /// <summary>
    /// The classes <see cref="PodTraining.Check"/> lets rise at the start menu's Train (not Create): the member is
    /// conscious (0x1ED = 0), the class's next threshold is reached, the race limit (<see cref="PodTraining.AtRaceLimit"/>)
    /// does not stop it. 0: none. Needs the engine's training (<see cref="PodTraining.CutBeforeQuestion"/> false), whose
    /// check writes nothing.
    /// </summary>
    public static byte Trainable(EclCharacter c, PodTraining tr)
    {
        if (tr.CutBeforeQuestion)
            throw new InvalidOperationException("the tool needs the engine's training (the cut on Yes only)");
        var check = tr.Check(c, creating: false);
        return check.Refusal != PodTraining.Refusal.None || check.Out ? (byte)0 : check.Mask;
    }

    /// <summary>The classes that would rise and the level each becomes (the tool's member list).</summary>
    public static IReadOnlyList<(int Class, int Level)> CanRise(EclCharacter c, PodTraining tr) =>
        Trainable(c, tr) is var mask and not 0 ? tr.Lines(c, mask) : [];

    /// <summary>
    /// PoD's learn list, <c>tpov_00bb:09de</c> mode 4 (shown by <c>tpov_00aa:30f3</c>): the spells 1..0x7E of the
    /// table DS:651A whose class byte is 2 (magic-user), whose level has a magic-user slot (0x18E + level ≠ 0) and that
    /// the member does not know (0xB2 + id = 0), in id order.
    /// </summary>
    public static IReadOnlyList<int> Learnable(PodRecordView r, PodRecalc recalc)
    {
        if (r.IsDqk)
            return recalc.DqkLearnable(r.Bytes);
        var list = new List<int>();
        for (int id = 1; id <= 0x7E; id++)
        {
            byte cls = recalc.D(PodRecalc.Spells + id * 16), level = recalc.D(PodRecalc.Spells + id * 16 + 1);
            if (cls == 2 && r[0x18E + level] != 0 && r[0xB2 + id] == 0)
                list.Add(id);
        }
        return list;
    }

    /// <summary>
    /// LEVEL UP ANYWHERE on PoD: while some class can rise (<see cref="Trainable"/>), PoD's training
    /// (<see cref="PodTraining.Train"/>, the start menu's path, its gate and question answered yes): each class raised
    /// +1, the class recalculation, the learn list when the magic-user level rose or the ranger is above 8
    /// (<paramref name="learn"/> picks one of <see cref="Learnable"/>; asked only when the list has spells), a dual
    /// class's ranger / paladin effects, the hit points, the can-train flag. Unlike Train: the experience cut the
    /// program makes on Yes (one below the level after next) is undone, so several levels come at once and none is
    /// lost. PoD's training has no fee. Then the stat recalculation. Returns the trainings done.
    /// </summary>
    public static int LevelUp(EclCharacter c, PodTraining tr, PodRecalc recalc, Func<int, int> random,
        Func<IReadOnlyList<int>, int> learn, sbyte partyModifier = 0)
    {
        PodRecordView r = c.Record;
        var calls = new Calls(recalc, learn);
        var classPass = recalc.ClassWithSlots(() => partyModifier); // a fresh copy gets its slots first (PoD tpov_00ec:0ebf)
        int n = 0;
        while (n < 7 * LastLevel && Trainable(c, tr) != 0)
        {
            uint xp = r.DWord(0x172);
            var (_, trained) = tr.Train(c, creating: false, random, classPass, calls);
            r.SetDWord(0x172, xp); // no experience cap: the cut undone
            if (!trained)
                break;
            n++;
        }
        if (n > 0)
            Recalculate(c, recalc, partyModifier);
        return n;
    }

    /// <summary>
    /// The after-tool recalculation: PoD's stat recalculation <c>tpov_00ec:0ebf</c>, the class recalculation
    /// <c>tpov_0102:02f5</c> (which unreadies what the classes may not use, by the slots the stat pass built) and, when
    /// that unreadied an item, the stat pass again (as SotSB's load fix: the program would keep the unreadied item's
    /// stats until the next pass).
    /// </summary>
    public static void Recalculate(EclCharacter c, PodRecalc recalc, sbyte partyModifier = 0)
    {
        var readied = c.Items.Select(i => i[0x34]).ToArray();
        recalc.Stat(c, partyModifier);
        recalc.Class(c);
        if (c.Items.Where((it, i) => it[0x34] != readied[i]).Any())
            recalc.Stat(c, partyModifier);
    }

    /// <summary>FIX STATS on PoD: the class recalculation <c>tpov_0102:02f5</c> (THAC0 base, highest level, attack
    /// rate, spell slots, known spells, saves, thief skills, usability) with the stat pass around it
    /// (<see cref="Recalculate"/>).</summary>
    public static void FixStats(EclCharacter c, PodRecalc recalc, sbyte partyModifier = 0) =>
        Recalculate(c, recalc, partyModifier);

    /// <summary>ENCAMP-FIX on PoD: the heal <c>tpov_00e2:212c</c> one point at a time, only below the maximum (its
    /// flag), outside a fight (<see cref="PartyTools.EncampFix"/>): statuses 0, 1, 4 and 5 only. No time passes and
    /// none of PoD's camp FIX cures (memorised spells) run. Returns the hit points healed.</summary>
    public static int EncampFix(EclCharacter c) =>
        PartyTools.EncampFix(c, m => PodRecalc.Heal(m, 1, flag: true, inFight: false));

    /// <summary>
    /// FIX DRAIN on PoD: Restoration <c>tpov_00bb:4eb8</c> (<see cref="PodRestoration"/>, spell 102) while a class is
    /// below its level before the drain (0x15F + k): one level each, the HP share, the experience, the class
    /// recalculation; then the stat pass. Returns the levels given back.
    /// </summary>
    public static int FixDrain(EclCharacter c, PodTraining tr, PodRecalc recalc, sbyte partyModifier = 0)
    {
        int n = 0;
        while (n < 7 * LastLevel && PodRestoration.Drained(c.Record) && PodRestoration.Restore(c, tr, recalc))
            n++;
        if (n > 0)
            Recalculate(c, recalc, partyModifier);
        return n;
    }

    /// <summary>The training's calls with no screen: the gate and question yes, the learn list through the tool's
    /// page, the effects as the start menu adds them (<c>tpov_00e2:13e5(0, 0xFF, 0, id)</c>).</summary>
    private sealed class Calls(PodRecalc recalc, Func<IReadOnlyList<int>, int> learn) : IPodTrainingCalls
    {
        public bool Gate() => true;
        public void Refused(PodTraining.Refusal why) { }
        public bool Ask(EclCharacter c, IReadOnlyList<(int Class, int Level)> lines) => true;
        public void Congratulated() { }

        public (int Spell, bool More) Learn(EclCharacter c)
        {
            var list = Learnable(c.Record, recalc);
            return list.Count == 0 ? (0, false) : (learn(list), true);
        }

        public bool HasEffect(EclCharacter c, byte id) => c.HasEffect(id);
        public void AddEffect(EclCharacter c, byte id) => c.Effects.Add([id, 0, 0, 0xFF, 0, 0, 0, 0, 0]);
    }
}

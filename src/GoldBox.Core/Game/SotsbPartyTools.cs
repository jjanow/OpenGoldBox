using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// The party tools' LEVEL UP ANYWHERE on a Secret of the Silver Blades game (docs/party-tools.md "On SotSB"): SotSB's own
/// training <c>tpov_00ef:4a8e</c> (<see cref="SotsbTraining"/>) in the hall's mode, instead of PoR's hall or Curse's. GBC
/// has no SotSB rule of its own (GBC 2.65 levels every game the same way), so the tool repeats the program's level-up
/// with every class's hall (mask 0xFF), answers its question yes and takes its learn list, free, until no class can rise.
/// </summary>
public static class SotsbPartyTools
{
    /// <summary>The hall byte that trains every class (each class bit of DS:4C99 set).</summary>
    public const byte EveryHall = 0xFF;

    /// <summary>
    /// The last level SotSB's experience table holds a threshold for, for class <paramref name="cls"/>: the level before
    /// the first cell from level 2 on that is not above 0 (−1 in v1.30; the table's 0xBB bytes per class go on past it
    /// with other data, some of it above 0, which the tool must not read as thresholds).
    /// </summary>
    public static int LastLevel(SotsbTraining tr, int cls)
    {
        int level = 2;
        while (level < SotsbTraining.ExperienceStride / 4 && tr.ExperienceFor(cls, level) > 0)
            level++;
        return level - 1;
    }

    /// <summary>
    /// The classes <see cref="SotsbTraining.Check"/> lets rise in a hall of every class, not free (DS:8DBC 0, so the
    /// experience is not raised): the character is okay (0x1A6 = 0), the class's next threshold is reached and above 0
    /// (the table's end: a −1 cell stops it), the race limit does not stop it, less any class at <see cref="LastLevel"/>
    /// or above (an edited or imported record). 0: none. With
    /// <see cref="SotsbTraining.CutBeforeQuestion"/> false (the engine's) the check writes nothing.
    /// </summary>
    public static byte Trainable(EclCharacter c, SotsbTraining tr)
    {
        if (tr.CutBeforeQuestion)
            throw new InvalidOperationException("the tool needs the engine's training (the cut on Yes only)");
        var check = tr.Check(c, EveryHall, free: false, creating: false);
        if (check.Refusal != SotsbTraining.Refusal.None || check.Out)
            return 0;
        byte mask = check.Mask;
        for (int k = 0; k < 7; k++)
            if ((sbyte)c.Record[0x111 + k] >= LastLevel(tr, k))
                mask &= (byte)~tr.Bit(k); // its next threshold would be read past the table's end
        return mask;
    }

    /// <summary>The classes that would rise and the level each becomes (the tool's member list).</summary>
    public static IReadOnlyList<(int Class, int Level)> CanRise(EclCharacter c, SotsbTraining tr) =>
        Trainable(c, tr) is var mask and not 0 ? tr.Lines(c, mask) : [];

    /// <summary>
    /// LEVEL UP ANYWHERE on SotSB: while some class can rise (<see cref="Trainable"/>), <see cref="SotsbTraining.Train"/>
    /// in the hall's mode (the level-up, a pending drain 0xF0 / 0xF1 paid one step per class raised, the class
    /// recalculation <paramref name="classRecalc"/> <c>tpov_0164:0366</c>, the learn list when the magic-user level rose
    /// or the ranger is above 8, the paladin / ranger effects of a dual class, the hit points), its question answered
    /// yes. <paramref name="learn"/> picks one of <see cref="SotsbTraining.Learnable"/> (asked only when the list has
    /// spells). Unlike the hall: the experience cap the hall writes on Yes (one below the level after next) is undone,
    /// so several levels come at once and no experience is lost. SotSB's hall has no fee. Returns the trainings done.
    /// </summary>
    public static int LevelUp(EclCharacter c, SotsbTraining tr, Action<EclCharacter> classRecalc, Func<int, int> random,
        Func<IReadOnlyList<int>, int> learn)
    {
        var r = c.Record;
        var calls = new Calls(tr, learn);
        int n = 0;
        while (n < 40 && Trainable(c, tr) != 0)
        {
            var xp = r.AsSpan(0x12C, 4).ToArray();
            var (_, trained) = tr.Train(c, EveryHall, free: false, creating: false, random, classRecalc, calls);
            xp.CopyTo(r, 0x12C); // no experience cap: the hall's cut undone
            if (!trained)
                break;
            n++;
        }
        return n;
    }

    /// <summary>The hall's calls with no screen: yes to the question, the learn list through the tool's page, the
    /// effects as the start menu adds them (<c>tpov_0145:1235(0, 0xFF, 0, id)</c>).</summary>
    private sealed class Calls(SotsbTraining tr, Func<IReadOnlyList<int>, int> learn) : ISotsbTrainingCalls
    {
        public void Refused(SotsbTraining.Refusal why) { }
        public bool Ask(EclCharacter c, IReadOnlyList<(int Class, int Level)> lines) => true;
        public void Congratulated() { }

        public (int Spell, bool More) Learn(EclCharacter c)
        {
            var list = tr.Learnable(c.Record);
            return list.Count == 0 ? (0, false) : (learn(list), true);
        }

        public bool HasEffect(EclCharacter c, byte id) => c.HasEffect(id);
        public void AddEffect(EclCharacter c, byte id) => EffectHandlers.AddEffect(c, id, 0, 0xFF, false);
    }
}

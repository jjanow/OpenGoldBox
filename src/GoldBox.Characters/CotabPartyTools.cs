using GoldBox.Core.Ecl;

namespace GoldBox.Characters;

/// <summary>
/// The party tools' LEVEL UP ANYWHERE on a Curse of the Azure Bonds game (docs/party-tools.md "On Curse"): Curse's own
/// training <c>tpov_00a7:4d07</c> (<see cref="CotabTraining"/>) instead of PoR's hall. GBC has no Curse rule of its own
/// (GBC 2.65 levels every game the same way), so the tool repeats the program's level-up as Create runs it
/// (<see cref="CotabTraining.TrainOnce"/>: every trainable class at once, the hall mask 0xFF) and takes the hall's
/// learn list after it, free, until no class can rise.
/// </summary>
public static class CotabPartyTools
{
    /// <summary>The last level Curse's experience table holds a threshold for (DS:4293, levels 0..12; the bytes after it
    /// are other flags: <see cref="GoldBox.Core.Game.FightSpells.CotabExperienceLastLevel"/>).</summary>
    public const int LastLevel = GoldBox.Core.Game.FightSpells.CotabExperienceLastLevel;

    /// <summary>
    /// The classes <see cref="CotabTraining.Trainable"/> lets rise, less any class already at
    /// <see cref="LastLevel"/>: its next threshold would be read past the table.
    /// </summary>
    public static int Trainable(byte[] r, CotabProgram ds)
    {
        int bits = CotabTraining.Trainable(r, ds);
        for (int i = 0; i <= 7; i++)
            if ((sbyte)r[0x109 + i] >= LastLevel)
                bits &= ~ds.At(CotabTraining.ClassBits + i);
        return bits & 0xFF;
    }

    /// <summary>
    /// LEVEL UP ANYWHERE on Curse: while the character is okay (status 0x195 = 0, the hall's first test) and some class
    /// can rise (<see cref="Trainable"/>: the experience reaches the next level, the race limit does not stop it, the
    /// table goes on), <see cref="CotabTraining.LevelUp"/> on those classes (the hall's path, not Create's fixed spells),
    /// then, as the hall's Yes does, the learn list when the magic-user level rose or the ranger is above 8:
    /// <paramref name="learn"/> picks one of <see cref="CotabTraining.Learnable"/> (none when it is empty). Unlike the
    /// hall: no fee, no experience cap written (so several levels come at once and no experience is lost). Returns the
    /// trainings done.
    /// </summary>
    public static int LevelUp(EclCharacter c, CotabProgram ds, Func<ushort, ushort> random,
        Func<IReadOnlyList<int>, int> learn, CotabTraining.Fixes fixes)
    {
        var r = c.Record;
        if (r[0x195] != 0)
            return 0;
        int n = 0;
        while (n < 40 && Trainable(r, ds) is var mask and not 0)
        {
            int mageBefore = CotabTraining.LevelUp(r, ds, random, mask, creating: false, fixes, c);
            if ((sbyte)mageBefore < (sbyte)r[0x10E] || (sbyte)r[0x10D] > 8)
            {
                var list = CotabTraining.Learnable(r, ds);
                if (list.Count > 0)
                    r[0x78 + learn(list)] = 1;
            }
            n++;
        }
        return n;
    }

    /// <summary>The classes that would rise and the level each becomes (the tool's member list).</summary>
    public static IReadOnlyList<(int Class, int Level)> CanRise(EclCharacter c, CotabProgram ds) =>
        c.Record[0x195] != 0 ? [] : CotabTraining.Lines(c.Record, ds, Trainable(c.Record, ds));
}

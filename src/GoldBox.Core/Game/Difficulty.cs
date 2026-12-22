using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// The difficulty level of Secret of the Silver Blades (camp Alter > Level, docs/re/sotsb-difficulty.md): the value
/// is the program's own (the word at ECL $4CF4, 0–4). Standard in every game since s193 (the 1992 shell's LEVEL); PoR and
/// Curse had none, and VETERAN (×1, no to-hit term) plays them as they were.
/// </summary>
public enum DifficultyLevel
{
    Novice = 0,
    Squire = 1,
    Veteran = 2,
    Adept = 3,
    Champion = 4,
}

/// <summary>Where the fields LOADMON's scaling touches sit in a creature record.</summary>
/// <param name="Hostile">The enemy-side byte (scaled only when it is exactly 1).</param>
/// <param name="HpMax">Maximum hit points.</param>
/// <param name="HpCurrent">Current hit points.</param>
public readonly record struct DifficultyRecord(int Hostile, int HpMax, int HpCurrent)
{
    /// <summary>PoR's 285-byte record (docs/re/character-format.md): 0x10E, 0x32, 0x11B.</summary>
    public static DifficultyRecord Por { get; } = new(0x10E, 0x32, 0x11B);

    /// <summary>SotSB's 439-byte record: 0x1A8, 0x70, 0x1B5 (the program's own offsets).</summary>
    public static DifficultyRecord Sotsb { get; } = new(0x1A8, 0x70, 0x1B5);

    /// <summary>
    /// The fields of <paramref name="c"/>'s own layout (<see cref="CreatureLayout"/>: PoR 0x10E / 0x32 / 0x11B, Curse
    /// 0x197 / 0x78 / 0x1A4). Curse has no difficulty level of its own: the option applies SotSB's rule there too.
    /// </summary>
    public static DifficultyRecord For(EclCharacter c) =>
        c.Layout is { } l ? new(l.Offset(CreatureField.Hostile), l.Offset(CreatureField.HpMax), l.Offset(CreatureField.Hp)) : Por;
}

/// <summary>
/// The game's difficulty level as the shell's Alter > LEVEL reads and sets it (backlog step 18b, merge step 3): SotSB's
/// word $4CF4, CoK's (the same cell, 1–5), PoD's global byte 0x26 (<see cref="Pod"/>), the DIFFICULTY setting on PoR and Curse (the module's
/// <c>difficulty.default</c> while none is chosen). What a level does stays the game's rule (<see cref="DifficultyRules.ScaleMonster"/>, PoD's to-hit).
/// </summary>
public sealed record DifficultyRule(Func<DifficultyLevel> Get, Action<DifficultyLevel> Set)
{
    /// <summary>Pools of Darkness: global byte 0x26 (1 Novice .. 5 Champion, <c>tpov_006b:156e</c>,
    /// <see cref="PodDifficulty"/>); a value outside 1..5 reads as the nearest level.</summary>
    public static DifficultyRule Pod(EclMemory m) => new(
        () => (DifficultyLevel)Math.Clamp(m.PodGlobals[PodDifficulty.DifficultyGlobal] - 1, 0, 4),
        l => m.PodGlobals[PodDifficulty.DifficultyGlobal] = (byte)((int)l + 1));
}

public static class DifficultyRules
{
    /// <summary>
    /// SotSB LOADMON (GAME.OVR 0x1019, tpov_0050:046f–:050b), applied to the record the monster loader gave before the
    /// copies are made (so every copy carries it): when the record is hostile (byte = 1) and the level is below 5,
    /// maximum and current HP each become HP · (level + 2) / 4 (integer division: NOVICE ½, SQUIRE ¾, VETERAN ×1,
    /// ADEPT 5/4, CHAMPION 6/4); then, when either is 0, both are set to 1.
    /// Fixed original bug (docs/re/original-bugs.md): the program stores the low byte of the result, so above 255
    /// (ADEPT from 205 HP, CHAMPION from 171) it wraps; here HP has no cap (wide HP, backlog step 20,
    /// docs/re/wide-hp.md): the scaled values go through <see cref="EclCharacter.Hp"/> / <see cref="EclCharacter.HpMax"/>
    /// (above 255 the record byte holds 255). No shipped SotSB or PoR monster gets there. <paramref name="at"/> must be
    /// <paramref name="c"/>'s own layout (<see cref="DifficultyRecord.For"/>); its HP offsets are the properties'.
    /// </summary>
    public static void ScaleMonster(EclCharacter c, DifficultyLevel level, DifficultyRecord at)
    {
        int l = (int)level;
        if (c[at.Hostile] != 1 || l is < 0 or >= 5)
            return;
        c.Hp = Scale(c.Hp, l);
        c.HpMax = Scale(c.HpMax, l);
        if (c.Hp == 0 || c.HpMax == 0)
        {
            c.Hp = 1;
            c.HpMax = 1;
        }
    }

    /// <summary>HP · (level + 2) / 4 with no cap (the program wraps instead: <see cref="ScaleAsProgram"/>).</summary>
    public static int Scale(int hp, int level) => hp * (level + 2) / 4;

    /// <summary>The program's own result (the low byte, wrapping above 255), for comparison with it.</summary>
    public static byte ScaleAsProgram(byte hp, int level) => (byte)(hp * (level + 2) / 4);
}

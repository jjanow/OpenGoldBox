using GoldBox.Data.Por;

namespace GoldBox.Characters;

/// <summary>
/// Curse of the Azure Bonds DOS v1.3's data segment, read from the player's <c>START.EXE</c> (EXEPACK expanded, the
/// Turbo Pascal DS found from the entry point, as for PoR). The rules tables the character manager uses are read from
/// it at their v1.3 offsets (docs/re/cotab-por-import.md "CotAB legality"); nothing of the game is in our code.
/// </summary>
public sealed class CotabProgram
{
    public const int RaceLimits = 0x3F88, ClassesByRace = 0x3FFA, ClassMinimums = 0x4174, AlignmentsByClass = 0x41DA,
        Experience = 0x4293, Thac0 = 0x3E3A, ClassItemMask = 0x3EA2, ThiefBase = 0x3EC0, ThiefRace = 0x3F20,
        ThiefDex = 0x3F33, Spells = 0x37DC, SlotGain = 0x42BC, Saves = 0x45BE;

    private readonly byte[] _ds;

    public CotabProgram(byte[] startExe)
    {
        var (img, cs, ip) = PorProgram.LoadImage(startExe);
        int ds = PorProgram.FindDataSegment(img, cs, ip) ?? throw new FormatException("START.EXE: no data segment found");
        _ds = img[ds..];
        // the human row of the race limits holds Str 3..18 for both genders
        if (!(At(RaceLimits + 7 * 16) == 3 && At(RaceLimits + 7 * 16 + 1) == 3 && At(RaceLimits + 7 * 16 + 2) == 18
              && At(RaceLimits + 7 * 16 + 3) == 18))
            throw new FormatException("START.EXE is not Curse of the Azure Bonds DOS v1.3 (no race limits at DS:3F88)");
    }

    /// <summary>The program in the game folder <paramref name="dir"/> (START.EXE, any case).</summary>
    public static CotabProgram Open(string dir) =>
        new(File.ReadAllBytes(PorCharacterFiles.Find(dir, "START.EXE") ?? throw new FileNotFoundException($"{dir}: no START.EXE")));

    public byte At(int offset) => offset >= 0 && offset < _ds.Length ? _ds[offset] : (byte)0;

    public sbyte S8(int offset) => (sbyte)At(offset);
}

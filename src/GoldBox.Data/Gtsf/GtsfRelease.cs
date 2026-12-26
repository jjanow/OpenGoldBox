using System.Globalization;
using GoldBox.Data.Por;

namespace GoldBox.Data.Gtsf;

/// <summary>
/// Gateway to the Savage Frontier DOS v1.00's program, laid out as v1.2's (docs/re/gtsf-tables.md section 7): the readers, tables and texts are
/// named by their places in v1.2. The two data segments are the same bytes but for one debug line and three bytes; the overlay is lined up in runs, which
/// agree at the texts and readers used here. Compare the original overlays before this remapping (docs/re/gtsf-verification.md).
/// </summary>
internal static class GtsfRelease
{
    /// <summary>Size of v1.00's GAME.OVR.</summary>
    public const int V100OverlaySize = 346335;

    /// <summary>DS:xxxx = this + xxxx in v1.00's unpacked GAME.EXE image.</summary>
    private const int V100DataSegmentImage = 0x4C50;

    /// <summary>The version line v1.00's image starts with is a character longer than v1.2's; the title words follow it.</summary>
    private const int VersionLine = 13, TitleWords = 0xE, TitleWordsSize = 11;

    /// <summary>"No fireball under water" in v1.2's overlay, a rule v1.00 does not have: it plays by v1.2's with its own line of the same
    /// words, at this place in v1.00. The other line it lacks (<c>Gtsf.006a.3791</c>) belongs to effect 0xA1, which none of its monsters has.</summary>
    private const int UnderWaterLine = 0x385D6, OwnLine = 0x1731C;

    /// <summary>Where v1.00 has v1.2's code, "v1.2 start-end:shift" (found by stretches of 12 equal bytes); what lies between is left zero.</summary>
    private const string Runs =
        "6-4A27:0 4A43-4E7D:-13 4E7E-70F4:-15 713A-714F:-14 7156-7467:-87 7471-E3B7:-93 E3CB-E42A:-94 E44B-EE75:-108 EEC5-12E46:-110 "
        + "12E58-12EDA:-117 12EF7-14305:-124 14309-14319:-716 14342-15339:-124 15BB4-15C99:-279 15EBD-15FD9:-267 15FFF-1B055:-293 "
        + "1B082-1E645:-303 1E6AB-1E6C2:-411 1E6C6-1E7F6:-416 1E841-1E9FD:-445 1EA86-1EC2E:-505 1EC9A-20EFC:-517 21063-21076:-440 "
        + "210AE-210C1:-515 210F1-21101:-553 21116-21415:-1034 21435-2146D:-1035 2148A-215BF:-1045 21680-21CCF:-1069 21D61-25964:-1083 "
        + "259B5-26C67:-1099 26CA4-2C0B6:-1137 2C33D-2CC61:-1139 2CC62-2CCC1:-653 2CCCB-37DCC:-1139 37E1F-385C5:-1149 38673-39D1D:-1201 "
        + "39D35-39D50:-1139 39D7E-39D8E:-1150 39DB1-3BC41:-1201 3C033-3CF73:-1205 3CF7F-3DA22:-1218 3DA3B-3DA4D:-1223 3DA54-4A353:-1228 "
        + "4A353-4A365:-1276 4A36B-53B0D:-1228 53B1D-53C0B:-1230 53CA6-53D6D:-1279 53DB2-549A7:-1287 549A8-54A07:-902 54A07-54DE6:-1287";

    /// <summary>v1.00's program in v1.2's shape.</summary>
    public static PorProgram Shape(byte[] exe, byte[] overlay)
    {
        var own = new PorProgram(exe, overlay);
        if (own.DataSegment != V100DataSegmentImage)
            throw new FormatException("GAME.EXE: not v1.00's");
        var image = new byte[GtsfTextCatalog.DataSegmentImage + own.Ds.Length];
        own.Ds.CopyTo(image.AsSpan(GtsfTextCatalog.DataSegmentImage));
        image[0] = VersionLine;
        own.Image.AsSpan(1, VersionLine).CopyTo(image.AsSpan(1));
        own.Image.AsSpan(1 + own.Image[0], TitleWordsSize).CopyTo(image.AsSpan(TitleWords));

        var ovr = new byte[GtsfTextCatalog.V12OverlaySize];
        foreach (string run in Runs.Split(' '))
        {
            var at = run.Split('-', 2);
            var end = at[1].Split(':');
            int start = Hex(at[0]);
            overlay.AsSpan(start + int.Parse(end[1], CultureInfo.InvariantCulture), Hex(end[0]) - start).CopyTo(ovr.AsSpan(start));
        }
        overlay.AsSpan(OwnLine, overlay[OwnLine] + 1).CopyTo(ovr.AsSpan(UnderWaterLine));
        return new PorProgram(image, GtsfTextCatalog.DataSegmentImage, ovr);
    }

    private static int Hex(string s) => int.Parse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
}

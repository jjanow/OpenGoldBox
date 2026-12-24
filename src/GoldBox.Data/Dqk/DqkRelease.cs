using System.Globalization;

namespace GoldBox.Data.Dqk;

/// <summary>
/// A release of The Dark Queen of Krynn's DQK.EXE and where it has what v1.1 has (docs/re/dqk-program-tables.md section 6): the importer names
/// instructions, lines and tables by their places in v1.1, and this turns a place into the release's own. The tables of all three are the same
/// bytes; only their places and the words differ. Runs are "v1.1 offset:shift", good up to the next offset; x = the release has no such text.
/// Made by <c>tools/scripts/dqk_release_map.py</c>.
/// </summary>
public sealed class DqkRelease
{
    private readonly (int Start, int? Shift)[] _code, _lines;

    private readonly (int Start, int End, int Shift)[] _tables;

    public string Version { get; }

    /// <summary>The program's length, which tells the releases apart.</summary>
    public int Size { get; }

    /// <summary>Where the data segment starts in the file.</summary>
    public int DataSegment { get; }

    private DqkRelease(string version, int size, int dataSegment, string code, string lines, string tables)
    {
        (Version, Size, DataSegment, _code, _lines) = (version, size, dataSegment, Runs(code), Runs(lines));
        _tables = [.. tables.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(t => t.Split('-', 2))
            .Select(t => (Hex(t[0]), Hex(t[1].Split(':')[0]), int.Parse(t[1].Split(':')[1], CultureInfo.InvariantCulture)))];
    }

    public static IReadOnlyList<DqkRelease> All { get; } =
    [
        new("1.1", DqkProgram.V11Size, DqkProgram.DataSegment, "0:0", "0:0", ""),
        new("1.0", 448564, 0x635E0,
            "637C:-16 80D9:-30 8360:-24 972E:-53 BC51:-57 D409:-21 E5ED:-4 12D6C:x 225B2:-192 28D74:-221 2C47E:-208 2DF49:-224 2EF5E:-253 "
            + "3193A:-272 325EE:-277 3488A:-290 349AD:-283 351B4:-286 37CA4:-673 3ABDB:-811 3EEC3:-763 41270:-768 43D27:-778 44D7D:-784 4D3FD:-794 "
            + "4DEDA:-800 4F3D8:-827 4F685:-830 516BB:-819 523BA:-852 523EE:-854 52565:-888 537FA:-960 56589:-1018 56E1B:-1067 5CBE1:-1072 "
            + "61DA1:-1094",
            "117:1 41E9:-30 693F:-11 8304:-10 83E9:-9 8401:-8 87F6:-13",
            "28C-1CB3:0 25C7-27EF:-30 27FF-3407:-30 3F55-41C1:-30 5A6A-5AF9:-36 5D0B-5DB4:-40 5DB4-5DDE:-40 6189-631B:-10 6359-6524:-11 "
            + "9134-915C:-12"),
        new("1.0-de", 449402, 0x63880,
            "637C:-16 80D9:-30 8360:-24 972E:-53 BC51:-57 D409:-21 E5ED:131 12D6C:x 225B2:1008 23081:1023 232CE:1135 28D74:1106 29DC7:1104 "
            + "2C47E:1120 2DF49:1104 2EF5E:1075 3193A:937 325EE:932 3488A:919 349AD:926 351B4:923 37CA4:543 3ABDB:309 3EEC3:357 41270:352 43D27:238 "
            + "44D7D:224 4515F:221 49290:208 4BB08:139 4D3FD:129 4DEDA:128 4F3D8:101 4F685:98 516BB:109 523BA:76 523EE:74 52565:40 537FA:-32 "
            + "55FDC:-34 56589:-92 56E1B:-141 5C440:-151 5CBE1:-176 5F0E9:-182 5FA5E:-185 5FA87:-226 61DA1:-305",
            "117:0 208:32 212:34 41E9:118 41FF:121 4214:133 4221:134 422B:136 452B:41 5286:111 52CF:131 52D8:133 52EC:129 5306:131 531D:132 "
            + "55F4:196 693F:107 6947:105 69D2:106 6A42:102 6A73:117 6ABC:115 6B15:93 6BAC:148 6CF6:160 6D11:166 8304:-162 830D:-164 8322:-165 "
            + "8333:-164 8341:-160 834F:-153 8354:-151 835E:-147 836A:-144 8373:-143 8380:-137 8393:-141 83A2:-149 83AD:-147 83B3:-146 83BC:-147 "
            + "83E9:-144 8401:-142 8412:-120 841C:-123 8427:-120 843D:-114 8447:-109 8458:-105 846D:-102 8481:-100 848B:-99 8495:-97 84A0:-95 "
            + "84AD:-91 84B9:-93 84D0:-104 84D8:-100 84E7:-105 84F2:-101 84FD:-103 8507:-101 8519:-96 8532:-100 8548:-79 8551:-82 8590:-73 "
            + "85AA:-77 85B6:-76 85C7:-164 85E2:-111 85F8:-106 8606:-768 860C:-112 863D:-124 865C:-118 8674:-121 867A:-120 8686:-125 86B1:-128 "
            + "86BD:-127 86CA:-124 86DF:-126 86F2:-131 8702:-135 870F:-128 871B:-123 872A:-126 873A:-131 8753:-136 8758:-135 8762:-137 8767:-136 "
            + "876C:-135 8772:-137 877E:-140 8798:-142 879E:-141 87AA:-139 87B7:-138 87C9:-137 87F6:-125 881E:-114 882A:-267 8836:-123 8843:-118 "
            + "884B:-114 885D:-118 8869:-116 8876:-114 8890:-113 889C:-110 88B2:-111 88BB:-108 88CE:-106 88E0:-157 88F2:-119 88FB:-102 8929:-95 "
            + "8946:-56 8950:-49 895A:-43 8964:-36 8971:-37 8985:-36 89B5:-16 89BF:-9 89C8:-3 89D5:-1 89E4:10 89FA:14 8A0A:-747 8A17:1 8A21:5 "
            + "8A2B:10 8A42:13 8A4F:31 8A5E:47 8A69:52 8A8A:73 8AA0:80 8AB3:120 8AC7:124 8ADE:125 8B0A:164",
            "28C-1CB3:40 25C7-27EF:14 27FF-3407:14 3F55-41C1:118 5A6A-5AF9:46 5D0B-5DB4:76 5DB4-5DDE:76 6189-631B:108 6359-6524:107 "
            + "9134-915C:154"),
    ];

    /// <summary>The release of a program this long, or null for one that is not known.</summary>
    public static DqkRelease? Of(byte[] exe) => All.FirstOrDefault(r => r.Size == exe.Length);

    /// <summary>The file offset of v1.1's instruction at <paramref name="v11"/>, or null when the release has none.</summary>
    public int? Code(int v11) => Shifted(_code, v11);

    /// <summary>The data segment offset of v1.1's line at <paramref name="v11"/>.</summary>
    public int? Line(int v11) => Shifted(_lines, v11);

    /// <summary>v1.1's offset of the table this release has at <paramref name="own"/>, or null for one outside the known tables.</summary>
    public int? Table(int own) =>
        _tables.Length == 0 ? own : _tables.Where(t => own >= t.Start + t.Shift && own < t.End + t.Shift).Select(t => (int?)(own - t.Shift)).FirstOrDefault();

    /// <summary>The data segment laid out as v1.1's, with the tables only (zero elsewhere); v1.1's own as it is.</summary>
    public byte[] Shape(byte[] exe)
    {
        var own = exe.AsSpan(DataSegment);
        if (_tables.Length == 0)
            return own.ToArray();
        var ds = new byte[DqkProgram.V11Size - DqkProgram.DataSegment];
        foreach (var (start, end, shift) in _tables)
            own[(start + shift)..(end + shift)].CopyTo(ds.AsSpan(start));
        return ds;
    }

    private static int? Shifted((int Start, int? Shift)[] runs, int v11)
    {
        int k = Array.FindLastIndex(runs, r => r.Start <= v11);
        return k < 0 ? null : v11 + runs[k].Shift;
    }

    private static (int, int?)[] Runs(string runs) =>
        [.. runs.Split(' ').Select(r => r.Split(':')).Select(r => (Hex(r[0]), r[1] == "x" ? (int?)null : int.Parse(r[1], CultureInfo.InvariantCulture)))];

    private static int Hex(string s) => int.Parse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
}

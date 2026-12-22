using GoldBox.Core.Explore;
using GoldBox.Data.Games;
using GoldBox.Data.Por;

namespace GoldBox.Data.Dkk;

/// <summary>
/// The 3D view's tables in Death Knights' START.EXE (docs/re/dkk-view3d.md section 1): the wall-piece table DS:06C6 found by PoR's
/// structure in the expanded image, the sky list 0x30 bytes before it (DS:0696, Champions' spacing), and the explore command
/// line, which is in the data segment here (DS:3421; Champions' is in its overlay).
/// </summary>
public static class DkkView
{
    private const int SkyListBefore = 0x06C6 - 0x0696;

    /// <summary>The tables of the program in <paramref name="dir"/>, or null without a START.EXE that holds them.</summary>
    public static PorViewTables? Read(DaxGameDirectory dir) =>
        dir.Find("START.EXE") is { } exe ? Read(new PorProgram(File.ReadAllBytes(exe), null)) : null;

    public static PorViewTables? Read(PorProgram program)
    {
        try
        {
            var (layout, at) = PorStartExe.FindLayout(program.Image);
            if (at < SkyListBefore)
                return null;
            var sky = program.Image.AsSpan(at - SkyListBefore, 16).ToArray();
            return sky.Any(c => c > 15) ? null : new PorViewTables(layout, sky, CommandLine(program.Image));
        }
        catch (FormatException)
        {
            return null;
        }
    }

    /// <summary>
    /// The explore command line, by structure: the only Pascal string of seven capitalised words in 38 characters that starts
    /// with the word Move; null when it is missing or there are several.
    /// </summary>
    private static IReadOnlyList<string>? CommandLine(ReadOnlySpan<byte> b)
    {
        string? found = null;
        ReadOnlySpan<byte> start = [0x26, (byte)'M', (byte)'o', (byte)'v', (byte)'e', (byte)' '];
        for (int p = 0; p + 0x27 <= b.Length;)
        {
            int next = b[p..].IndexOf(start);
            if (next < 0 || p + next + 0x27 > b.Length)
                break;
            p += next;
            var s = System.Text.Encoding.ASCII.GetString(b.Slice(p + 1, 0x26));
            var words = s.Split(' ');
            if (words.Length == 7 && words.All(w => w.Length > 0 && char.IsUpper(w[0])))
            {
                if (found is not null && found != s)
                    return null;
                found = s;
            }
            p++;
        }
        return found?.Split(' ');
    }
}

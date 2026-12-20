using GoldBox.Core.Game;
using GoldBox.Data.Pod;

namespace GoldBox.Data.Module.Pod;

/// <summary>
/// <c>art/dos/vace/vace.json</c>: PoD's two VACE animations as imported (docs/re/pod-vace.md): the introduction that
/// CONTROL.EXE runs before the game and the ending it runs when the game quits with code 17h (pod-end-game.md
/// section 1). The script and bitmap files are copied byte for byte (<see cref="PodVaceScript"/>,
/// <see cref="PodVaceBitmaps"/> read them); Core's <c>PodVacePlayer</c> plays them.
/// </summary>
public sealed record PodVaceDocument
{
    public const string RelativePath = "art/dos/vace/vace.json";

    public List<PodVaceAnimation> Animations { get; init; } = [];
}

/// <summary>One animation: <c>intro</c> or <c>ending</c>.</summary>
public sealed record PodVaceAnimation
{
    public string Id { get; init; } = "";
    /// <summary>The player's file the script came from (INTRO.ACF, FINAL.ACF) and its module copy.</summary>
    public string Script { get; init; } = "";
    public string ScriptFile { get; init; } = "";
    public string Bitmaps { get; init; } = "";
    public string BitmapsFile { get; init; } = "";
    /// <summary>Op 8's song file (P1.SMS, P3.SMS) and number, and the MUSIC.DAX block with the same bytes
    /// (audio/dos/music/songN.glbr), or null when none matches.</summary>
    public string? SongFile { get; init; }
    public int SongNumber { get; init; }
    public int? MusicBlock { get; init; }
    public int Sequences { get; init; }
    public int Frames { get; init; }
    /// <summary>Whether a key can end it (an op 13 in the script).</summary>
    public bool Skippable { get; init; }
}

public static class PodVaceImport
{
    /// <summary>(module id, the player's base name): CONTROL.EXE runs <c>vace … INTRO …</c> and <c>vace … FINAL …</c>.</summary>
    public static readonly (string Id, string Name)[] Animations = [("intro", "INTRO"), ("ending", "FINAL")];

    internal static void Import(string gameDir, PodProgramImportResult result, Func<string, string> output)
    {
        string? Find(string name) => Directory.Exists(gameDir)
            ? Directory.EnumerateFiles(gameDir).FirstOrDefault(f => Path.GetFileName(f).Equals(name, StringComparison.OrdinalIgnoreCase))
            : null;
        var doc = new PodVaceDocument();
        var dax = Find("MUSIC.DAX") is { } md ? Dax.DaxFile.Open(md) : null;
        foreach (var (id, name) in Animations)
        {
            if (Find(name + ".ACF") is not { } acfPath || Find(name + ".BMA") is not { } bmaPath)
            {
                result.Notes.Add($"no {name}.ACF / {name}.BMA: the {id} animation not imported");
                continue;
            }
            var acf = File.ReadAllBytes(acfPath);
            var bma = File.ReadAllBytes(bmaPath);
            PodVaceScript script;
            PodVaceBitmaps bitmaps;
            try
            {
                script = PodVaceScript.Parse(acf);
                bitmaps = new PodVaceBitmaps(bma);
            }
            catch (InvalidDataException e)
            {
                result.Notes.Add($"{name}: {e.Message}; not imported");
                continue;
            }
            result.Read.Add(name + ".ACF");
            result.Read.Add(name + ".BMA");
            var acfRel = $"art/dos/vace/{id}.acf";
            var bmaRel = $"art/dos/vace/{id}.bma";
            File.WriteAllBytes(output(acfRel), acf);
            File.WriteAllBytes(output(bmaRel), bma);
            var song = script.Song();
            int? block = null;
            if (song is { } s && Find(s.File + ".SMS") is { } sms && dax is not null)
            {
                var bytes = File.ReadAllBytes(sms);
                result.Read.Add(s.File.ToUpperInvariant() + ".SMS");
                block = dax.Entries.Where(e => e.Id != PodSound.DriverBlock)
                    .Where(e => dax.Decode(e).AsSpan().SequenceEqual(bytes)).Select(e => (int?)e.Id).FirstOrDefault();
                if (block is null)
                    result.Notes.Add($"{s.File}.SMS matches no MUSIC.DAX block");
            }
            var seqs = script.Sequences();
            if (seqs.Count != bitmaps.Sequences.Count || seqs.Sum(q => q.Frames) != bitmaps.FrameCount)
                result.Notes.Add($"{name}: the script's sequences do not match {name}.BMA's (presentation, not chased: s193)");
            doc.Animations.Add(new PodVaceAnimation
            {
                Id = id,
                Script = name + ".ACF",
                ScriptFile = acfRel,
                Bitmaps = name + ".BMA",
                BitmapsFile = bmaRel,
                SongFile = song is { } so ? so.File + ".SMS" : null,
                SongNumber = song?.Number ?? 0,
                MusicBlock = block,
                Sequences = bitmaps.Sequences.Count,
                Frames = bitmaps.FrameCount,
                Skippable = script.Commands.Any(c => c.Kind == PodVaceOp.KeysEnd),
            });
        }
        if (doc.Animations.Count > 0)
            ModuleJson.Write(output(PodVaceDocument.RelativePath), doc);
    }
}

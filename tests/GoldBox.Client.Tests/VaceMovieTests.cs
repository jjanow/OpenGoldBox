using GoldBox.Client.Play;
using GoldBox.Core.Game;
using GoldBox.Core.Sound;

namespace GoldBox.Client.Tests;

/// <summary>A VACE film's song (docs/re/pod-vace.md section 2, ops 8 to 10): started, and stopped by op 10, the end or a key.</summary>
public class VaceMovieTests
{
    private sealed class NoFrames : IPodVaceFrames
    {
        public int FrameCount => 2;
        public void Draw(int frame, Span<byte> screen) { }
    }

    private sealed class Output : IPodSoundOutput
    {
        public List<string> Calls { get; } = [];
        public void LoadSong(int block) => Calls.Add($"load {block}");
        public void MusicCall(int function) => Calls.Add($"call {function}");
        public bool DigPakPresent => true;
        public void PlaySample(int block) { }
    }

    private static PodVaceCommand Op(PodVaceOp op, params ushort[] words) => new(0, (int)op, words);

    private static (VaceMovie Movie, Output Out, List<string> Closed) Film(bool stop)
    {
        List<PodVaceCommand> script =
        [
            Op(PodVaceOp.Sequence, 0, 2, 0), Op(PodVaceOp.Song, 3 << 8), Op(PodVaceOp.KeysEnd), Op(PodVaceOp.Rate, 1),
            Op(PodVaceOp.SongStart), Op(PodVaceOp.Frame), Op(PodVaceOp.Frame),
        ];
        if (stop)
            script.Add(Op(PodVaceOp.SongStop));
        script.Add(Op(PodVaceOp.End));
        var o = new Output();
        var closed = new List<string>();
        return (new VaceMovie(new PodVacePlayer(script, new NoFrames(), true), null, () => closed.Add("closed"),
            new PodSoundUnit(o) { Mode = 3 }), o, closed);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_song_starts_once_and_stops_with_the_film(bool stop)
    {
        var (movie, o, closed) = Film(stop);
        movie.Advance(TimeSpan.FromSeconds(0.1));
        movie.Advance(TimeSpan.FromSeconds(0.1));
        Assert.Equal(["load 3", "call 1"], o.Calls);
        movie.Advance(TimeSpan.FromSeconds(30));
        Assert.True(movie.Done);
        movie.Closed();
        Assert.Equal(["load 3", "call 1", "call 3"], o.Calls);
        Assert.Equal(["closed"], closed);
    }

    [Fact]
    public void A_key_that_ends_the_film_stops_the_song()
    {
        var (movie, o, _) = Film(true);
        movie.Advance(TimeSpan.FromSeconds(0.1));
        movie.Key();
        Assert.True(movie.Done);
        Assert.Equal(["load 3", "call 1", "call 3"], o.Calls);
    }
}

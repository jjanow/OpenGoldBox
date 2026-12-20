using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// The s211 wiring of PoD's combat pictures: <see cref="FlightAnimation.MissilePod"/> against the program-checked
/// <see cref="PodAimRules.Missile"/> (<c>tpov_00a1:27fa</c>), <see cref="FlightAnimation.PodTurned"/> against Curse's
/// arrow, and <see cref="PodBurstRecorder"/> against <see cref="PodBurst.Run"/> (<c>tpov_00ec:3b46</c>).
/// </summary>
public class PodBurstWiringTests
{
    private sealed class MissileHost(byte dir) : IPodMissileHost
    {
        public readonly List<FlightFrame> Frames = [];
        public int Delay;
        public byte Direction(EclCharacter from, EclCharacter to) => dir;
        public void DirectedPicture(byte set, byte d) => Frames.Add(FlightAnimation.PodTurned(set, d));
        public void Picture(byte n) => Frames.AddRange(FlightAnimation.Burst(n - 0x0D));
        public void Frame(byte a, byte b, byte c, byte d) => Frames.Add(new(a - 0x0D, b != 0, d != 0));
        public void Sound(bool arrow) { }
        public void Fly(int fromX, int fromY, int toX, int toY, byte frames, byte delay)
        {
            Assert.Equal(frames, Frames.Count);
            Delay = delay;
        }
    }

    [Fact]
    public void The_missile_pictures_follow_tpov_00a1_27fa()
    {
        var a = new EclCharacter(new byte[0x200]);
        var b = new EclCharacter(new byte[0x200]);
        for (int type = 0; type < 0x80; type++)
            for (byte d = 0; d < 8; d++)
            {
                var host = new MissileHost(d);
                PodAimRules.Missile(host, a, b, (byte)type, c => c == a ? (1, 2) : (5, 6));
                var f = FlightAnimation.MissilePod(1, 2, 5, 6, (byte)type, d);
                Assert.Equal(host.Frames, f.Frames);
                Assert.Equal(host.Delay, f.DelayMs);
            }
    }

    [Fact]
    public void The_turned_picture_is_curses_arrow_on_any_slot()
    {
        for (int d = 0; d < 8; d++)
        {
            Assert.Equal(FlightAnimation.MissileCotab(0, 0, 1, 1, 9, d).Frames[0], FlightAnimation.PodTurned(0x0D, d));
            var arrow = FlightAnimation.PodTurned(0x0D, d);
            Assert.Equal(arrow with { Block = arrow.Block + 0x11 }, FlightAnimation.PodTurned(0x1E, d));
        }
    }

    private sealed class DrawLog : IPodBurstHost
    {
        public readonly List<List<(int C, int R, byte Item)>> Rings = [[]];
        public readonly (byte Set, byte A, byte B, byte C)[] Items = new (byte, byte, byte, byte)[4];
        public void View(byte x, byte y) { }
        public void Sound(byte sound) { }
        public void Frame(byte set, byte a, byte b, byte c) => Items[b] = (set, a, b, c);
        public void Draw(int column, int row, byte item) => Rings[^1].Add((column, row, item));
        public void Flush() => Rings.Add([]);
    }

    [Theory]
    [InlineData(10u, 1, 0x17, 20, 10)]
    [InlineData(99u, 3, 0x19, 1, 1)]
    [InlineData(1234u, 2, 0x18, 0x30, 0x17)]
    public void The_recorded_burst_is_the_programs_draws(uint seed, byte rings, byte set, byte x, byte y)
    {
        var log = new DrawLog();
        var r1 = new TurboPascalRandom(seed);
        PodBurst.Run(log, r1, 11, set, rings, x, y);
        var sounds = new List<int>();
        var rec = new PodBurstRecorder(sounds.Add);
        var r2 = new TurboPascalRandom(seed);
        PodBurst.Run(rec, r2, 11, set, rings, x, y);
        Assert.Equal(r1.Next(1000), r2.Next(1000));
        Assert.Equal([11], sounds);
        var pic = rec.Picture;
        Assert.Equal((x, y), (pic.X, pic.Y));
        Assert.Equal(log.Rings.Count(r => r.Count > 0), pic.Rings.Count(r => r.Count > 0));
        int ox = PodBurst.OffsetX(x), oy = PodBurst.OffsetY(y);
        for (int i = 0; i < pic.Rings.Count; i++)
        {
            Assert.Equal(log.Rings[i].Count, pic.Rings[i].Count);
            for (int j = 0; j < pic.Rings[i].Count; j++)
            {
                var (c, r, item) = log.Rings[i][j];
                var it = log.Items[item & 3];
                Assert.Equal((c - 9 - ox, r - 9 - oy, new FlightFrame(it.Set - 0x0D, it.A != 0, it.C != 0)), pic.Rings[i][j]);
            }
        }
    }
}

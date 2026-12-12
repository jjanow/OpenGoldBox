namespace GoldBox.Core.Sound;

/// <summary>Renders <paramref name="buffer"/>.Length samples of the sound in time order.</summary>
public delegate void SampleRender(Span<float> buffer);

/// <summary>
/// Places sound calls made on the logic thread in an audio stream rendered ahead in buffers, so the gap between two
/// calls in the stream is never shorter than their gap in time (docs/re/sound.md section 6.3, Curse). An output renders a
/// buffer whenever its queue runs low, two or three buffers ahead of what is heard, and a call applied at once lands
/// at that render cursor: two calls 33 ms apart can come out 16.7 ms apart when the queue is one buffer shorter at
/// the second, and Curse's step tune restarted inside the last one's first 8 ticks sounds as a broken pulse (the
/// speaker's gate still on, sound.md section 6.3 "D, the demo fight"). Here a call made within <see cref="Fresh"/> of the last one is applied
/// that many samples after it, never before the cursor and never more than <see cref="MaxLead"/> samples past it; a
/// call after a longer pause, or the first, is applied at the cursor (as before). The calls stay in their order.
/// </summary>
public sealed class SoundCallTimeline
{
    private readonly int _rate;
    private readonly Queue<(double At, Action Apply)> _calls = new();
    private long _cursor;
    private long _due = -1;          // the head call's sample, once placed
    private long _lastSample;
    private double _lastAt = double.NegativeInfinity;

    /// <summary>A call this long after the last one (seconds) keeps no gap: it is applied at the cursor.</summary>
    public const double Fresh = 0.25;

    public SoundCallTimeline(int sampleRate, int maxLead)
    {
        _rate = sampleRate;
        MaxLead = maxLead;
    }

    /// <summary>The most samples past the render cursor a call waits (the output's queue: its lead over what is heard).</summary>
    public int MaxLead { get; }

    /// <summary>Samples rendered so far.</summary>
    public long Cursor => _cursor;

    /// <summary>Calls not applied yet.</summary>
    public int Pending => _calls.Count;

    /// <summary>The sample each call was applied at, in order (tests, the sound log).</summary>
    public Action<long, double>? Applied { get; set; }

    /// <summary>Adds a call made at <paramref name="at"/> seconds (the caller's clock).</summary>
    public void Add(double at, Action apply) => _calls.Enqueue((at, apply));

    /// <summary>Applies every waiting call now, in order (before anything that must follow them: a device change, a cut).</summary>
    public void Flush()
    {
        while (_calls.Count > 0)
            Apply(_cursor);
    }

    /// <summary>Drops the waiting calls (the player they were for is gone).</summary>
    public void Clear()
    {
        _calls.Clear();
        _due = -1;
        _lastAt = double.NegativeInfinity;
    }

    /// <summary>Renders <paramref name="buffer"/>, applying each waiting call at its sample.</summary>
    public void Render(Span<float> buffer, SampleRender render)
    {
        int done = 0;
        while (done < buffer.Length)
        {
            long at = _cursor + done;
            while (_calls.Count > 0 && Place(at) <= at)
                Apply(at);
            int n = buffer.Length - done;
            if (_calls.Count > 0)
                n = (int)Math.Min(n, _due - at);
            render(buffer.Slice(done, n));
            done += n;
        }
        _cursor += buffer.Length;
    }

    private long Place(long cursor)
    {
        if (_due >= 0)
            return _due;
        double at = _calls.Peek().At, since = at - _lastAt;
        _due = since is >= 0 and < Fresh
            ? Math.Clamp(_lastSample + (long)Math.Round(since * _rate), cursor, cursor + MaxLead)
            : cursor;
        return _due;
    }

    private void Apply(long sample)
    {
        var (at, apply) = _calls.Dequeue();
        _due = -1;
        _lastSample = sample;
        _lastAt = at;
        apply();
        Applied?.Invoke(sample, at);
    }
}

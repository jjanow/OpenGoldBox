namespace GoldBox.Core.Sound;

/// <summary>
/// The effects PoD's fight passes to root:5a00 (the words of the table DS:3DE8: word DS:3DE8 + 2k holds k − 1;
/// docs/re/sound.md section 11.3), by the call sites read in the program (pod110, s192). An effect e plays ZOUNDS.DAX
/// block e − 1.
/// </summary>
public static class PodSoundWords
{
    /// <summary>DS:3DEE: a cast's flight (<c>tpov_00bb:142c</c>, any spell but 0x2F / 0x33) and Hold's further
    /// targets (<c>tpov_00bb:1b52</c>).</summary>
    public const int Cast = 2;
    /// <summary>DS:3DF4: a creature downed (<c>tpov_0135:0f25</c>, <c>:0fc4</c>).</summary>
    public const int Downed = 5;
    /// <summary>DS:3DF8: a hit (<c>tpov_00a1:145a</c>, <c>:16f1</c>).</summary>
    public const int Hit = 7;
    /// <summary>DS:3DFA: Lightning Bolt's flight (<c>tpov_00bb:1421</c>, spell 0x33).</summary>
    public const int BoltCast = 8;
    /// <summary>DS:3DFC: a miss (<c>tpov_00a1:17a7</c>) and anything thrown that is not an arrow
    /// (<c>tpov_00a1:2877</c>, <c>:28b8</c>, <c>:28ed</c>).</summary>
    public const int Thrown = 9;
    /// <summary>DS:3DFE: a step (the 3D move <c>tpov_0068:00ab</c>, a fight step <c>tpov_00a1:093d</c>).</summary>
    public const int Step = 10;
    /// <summary>DS:3E00: Fireball's flight (<c>tpov_00bb:1412</c>, spell 0x2F) and every burst
    /// (<c>tpov_00ec:3b46</c> from <c>tpov_00bb:1462</c> … <c>:14cb</c> and <c>:5fbc</c>).</summary>
    public const int Burst = 11;
    /// <summary>DS:3E02: an arrow's flight (<c>tpov_00a1:284f</c>).</summary>
    public const int Arrow = 12;

    /// <summary>The cast's flight sound by spell (<c>tpov_00bb:1407</c>–<c>:142c</c>): 0x2F DS:3E00, 0x33 DS:3DFA, any
    /// other DS:3DEE.</summary>
    public static int CastFor(int spell) => spell switch { 0x2F => Burst, 0x33 => BoltCast, _ => Cast };

    /// <summary>The spells whose cast draws a burst after the flight (<c>tpov_00bb:1451</c>–<c>:14cb</c>): 0x22, 0x5B,
    /// 0x40, 0x2F, 0x73, 0x57; each burst starts with DS:3E00.</summary>
    public static bool CastBursts(int spell) => spell is 0x22 or 0x5B or 0x40 or 0x2F or 0x73 or 0x57;
}

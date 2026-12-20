namespace GoldBox.Core.Game;

/// <summary>Champions of Krynn v1.2's turn undead on the fight (s220 lane T; <see cref="CokTurnUndead"/>).</summary>
public sealed partial class Fight
{
    /// <summary>CoK's turn-undead table from DS:0444 (13-byte rows, <see cref="FightKit.CokTurnUndead"/>), set by the CoK
    /// kit; null = none.</summary>
    public byte[]? CokTurnTable { get; set; }

    /// <summary>The calls CoK's turn undead makes (<see cref="CokTurnUndead.Run"/>); a seam for the oracle tests.</summary>
    public CokTurnCalls CokTurn
    {
        get => _cokTurn ??= new CokTurnCalls(this, i => CokTurnTable is { } t && i >= 0 && i < t.Length
            ? (sbyte)t[i]
            : throw new InvalidOperationException($"(b) CoK's turn-undead table: entry {i} outside the bytes given (the program reads the memory past DS:0444's 13 rows)"));
        set => _cokTurn = value;
    }
    private CokTurnCalls? _cokTurn;
}

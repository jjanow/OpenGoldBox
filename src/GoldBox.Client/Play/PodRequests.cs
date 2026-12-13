namespace GoldBox.Client.Play;

/// <summary>PoD's horizontal menu <c>tpov_0108:1009</c> that hands back extended keys (<see cref="Data.Pod.IPodPlayer.KeyMenu"/>):
/// answered with (word, false) or (scan code, true).</summary>
public sealed record PodKeyMenuRequest(string? Prompt, IReadOnlyList<string> Items) : PlayerRequest;

/// <summary>One raw key (root:6887's ReadKey, <see cref="Data.Pod.IPodPlayer.ReadKey"/>): answered with (ASCII, scan).</summary>
public sealed record PodRawKeyRequest : PlayerRequest;

namespace GoldBox.Client.Play;

/// <summary>PoD's horizontal menu <c>tpov_0108:1009</c> that hands back extended keys (<see cref="Data.Pod.IPodPlayer.KeyMenu"/>):
/// answered with (word, false) or (scan code, true). <paramref name="Members"/>: its extended keys go to the member keys
/// <c>tpov_00aa:2f7b</c> (<see cref="Data.Pod.IPodPlayer.MemberKeyMenu"/>), so the screen also answers its member keys
/// (Home / End, the pad's triggers) as Up / Down and a click on party member k as PodMemberKeys.Click + k.</summary>
public sealed record PodKeyMenuRequest(string? Prompt, IReadOnlyList<string> Items, bool Members = false) : PlayerRequest;

/// <summary>One raw key (root:6887's ReadKey, <see cref="Data.Pod.IPodPlayer.ReadKey"/>): answered with (ASCII, scan).</summary>
public sealed record PodRawKeyRequest : PlayerRequest;

/// <summary>One raw key for PoD's amount question <c>tpov_00b5:019b</c> (<see cref="Core.Game.PodAmountInput"/>): the
/// screen shows <paramref name="Input"/>'s prompt and digits on row 24 and answers keys as <see cref="PodRawKeyRequest"/>.</summary>
public sealed record PodAmountRequest(Core.Game.PodAmountInput Input) : PlayerRequest;

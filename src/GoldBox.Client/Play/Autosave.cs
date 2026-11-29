using GoldBox.Core.Ecl;

namespace GoldBox.Client.Play;

/// <summary>
/// QoL AUTOSAVE (off by default; no Gold Box game and not GBC has it, docs/saves-qol.md "Autosave"): rotating saves
/// written only from the command line's state, the one point where a save is what a camp Save would write (the
/// scripts are between commands, as at the camp). At each command prompt the screen calls <see cref="Prompt"/>, which
/// keeps a snapshot of the game (<see cref="ClientPlayer.SaveSnapshot"/>: memory put back, play unchanged):
/// <list type="bullet">
/// <item><b>Area change:</b> the first prompt in another area script than the last prompt's writes that prompt's
/// snapshot (the party in the new area, before its first command).</item>
/// <item><b>Before a fight:</b> when a fight starts (<see cref="FightStarting"/>), the snapshot of the prompt before the
/// command that led to it is written (once per command): loading it puts the party back before that command.</item>
/// </list>
/// A save from inside a running script (the fight's own moment) is never written: its load would run the area's
/// entry instead of going on in the script. A loaded or new game starts afresh (no area-change save for its first
/// prompt).
/// </summary>
public sealed class Autosave(ClientSettings settings)
{
    private (byte[] Bytes, EclParty Party)? _snapshot;
    private object? _game;
    private int _script = -1;
    private bool _fightWritten;
    private ClientPlayer? _player;

    /// <summary>The kinds written into the qol section <c>saves</c>.</summary>
    public const string AreaKind = "auto-area", FightKind = "auto-fight";

    /// <summary>The command line waits for a command in <paramref name="game"/>.</summary>
    public void Prompt(ClientPlayer player, GoldBox.Data.Por.PorGame game)
    {
        if (settings.Autosaves <= 0 || player.Saves is not { } book)
        {
            _snapshot = null;
            _game = null;
            return;
        }
        int script = game.Vm.CurrentScript;
        var snap = player.SaveSnapshot('1'); // the stems' letter is never used (SaveBook.Finish)
        if (snap is null)
            return;
        bool changed = ReferenceEquals(game, _game) && script != _script;        _player = player;
        _game = game;
        _script = script;
        _snapshot = snap;
        _fightWritten = false;
        if (changed)
            player.WriteAutosave(snap.Value, book.NextAutosave(), AreaKind);
    }

    /// <summary>A fight starts (on the logic thread): the last prompt's snapshot is written, once per command.</summary>
    public void FightStarting()
    {
        if (settings.Autosaves <= 0 || _fightWritten || _snapshot is not { } snap || _player?.Saves is not { } book)
            return;
        _fightWritten = true;
        _player.WriteAutosave(snap, book.NextAutosave(), FightKind);
    }
}

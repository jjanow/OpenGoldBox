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
    /// <summary>The last prompt's snapshot as a writer (slot, kind): PoR's bytes and party, or the other games' engine save.</summary>
    private Action<char, string>? _snapshot;
    private object? _game;
    private int _script = -1;
    private bool _fightWritten;
    private ClientPlayer? _player;

    /// <summary>The kinds written into the qol section <c>saves</c>.</summary>
    public const string AreaKind = "auto-area", FightKind = "auto-fight";

    /// <summary>The command line waits for a command in <paramref name="game"/>.</summary>
    public void Prompt(ClientPlayer player, GoldBox.Data.Games.IGameSession game)
    {
        // A module that forbids saving anywhere (features.saveAnywhere, step 18c) gets no autosaves either: they are saves
        // made outside camp.
        if (settings.Autosaves <= 0 || player.Saves is not { } book || !player.Features.SaveAnywhere)
        {
            _snapshot = null;
            _game = null;
            return;
        }
        int script = game.Vm.CurrentScript;
        Action<char, string>? snap = null;
        if (player.SaveSnapshot('1') is { } por) // the stems' letter is never used (SaveBook.Finish)
            snap = (slot, kind) => player.WriteAutosave(por, slot, kind);
        else if (player.CotabSnapshot('1') is { } cotab)
            snap = (slot, kind) => player.WriteAutosave(cotab, slot, kind);
        else if (player.SotsbSnapshot('1') is { } sotsb)
            snap = (slot, kind) => player.WriteAutosave(sotsb, slot, kind);
        else if (player.CokSnapshot('1') is { } cok)
            snap = (slot, kind) => player.WriteAutosave(cok, slot, kind);
        else if (game is GoldBox.Data.Pod.PodGame { Memory.Party.Members.Count: > 0 } pod && pod.Save(SaveBook.BuildLetter('1')) is var save)
            snap = (slot, kind) => player.WriteAutosave(save, slot, kind);
        if (snap is null)
            return;
        bool changed = ReferenceEquals(game, _game) && script != _script;
        _player = player;
        _game = game;
        _script = script;
        _snapshot = snap;
        _fightWritten = false;
        if (changed)
            snap(book.NextAutosave(), AreaKind);
    }

    /// <summary>A fight starts (on the logic thread): the last prompt's snapshot is written, once per command.</summary>
    public void FightStarting()
    {
        if (settings.Autosaves <= 0 || _fightWritten || _snapshot is not { } snap || _player?.Saves is not { } book)
            return;
        _fightWritten = true;
        snap(book.NextAutosave(), FightKind);
    }
}

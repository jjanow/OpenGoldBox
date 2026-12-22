using GoldBox.Characters;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;
using GoldBox.Data.Module.Cok;
using GoldBox.Data.Por;

namespace GoldBox.Client.Play;

/// <summary>
/// Champions of Krynn's Add <c>tpov_00a4:37a2</c>, Remove (R in <c>tpov_00a4:01b4</c>) and Drop <c>:2668</c> on the
/// shell's hall (docs/re/cok-party.md, read s221; oracle <c>CokStartMenuProgramTests</c>).
/// </summary>
public sealed partial class PartyMenuFlow
{
    /// <summary>A CoK module text (<c>PartyMsg.</c> + <paramref name="key"/>, <see cref="Data.Cok.CokTextCatalog"/>).</summary>
    private string? KT(string key) => Cok?.Texts.TryGetValue("PartyMsg." + key, out var s) == true ? s : null;

    /// <summary>The game the menu's party lives in: the loaded one, else a new game's state
    /// (<see cref="CokMenuHooks.NewGame"/>; the program's start-up state, tpov_0061:005b / :0843).</summary>
    private PorGame? CokGame()
    {
        if (_cokGame is null && Cok?.NewGame is { } make)
        {
            _cokGame = make(Party);
            _cokGame.Memory.GameMode = 0;
        }
        if (_cokGame is { } g)
        {
            g.Memory.Party = Party;
            GameMemory = g.Memory;
        }
        return _cokGame;
    }

    /// <summary>
    /// Add <c>tpov_00a4:37a2</c>: the roster's <c>*.WHO</c> (409 bytes; the list <c>tpov_009e:0453</c> leaves out NPCs,
    /// <see cref="CokStartMenu.RosterNpcByte"/>: the program's 0xF7 is an original bug), each pick through LoadChar
    /// <c>tpov_009e:11e5</c>, the join test (<see cref="CokStartMenu.AddTest"/>, its paladin and evil flags carried
    /// across one Add) and the join <c>tpov_009e:1989</c> (with an empty party $7F3E := 0 first). The list ends at six
    /// PCs counted or $7F3E 8.
    /// </summary>
    private void CokAdd()
    {
        var hooks = Cok!;
        if (hooks.RosterFolder is not { } folder || CokGame() is not { } g)
        {
            _notice = texts.NotBuilt("ADD");
            return;
        }
        bool missing = false;
        var state = new CokStartMenu.AddState();
        RunAdd(
            [
                new AddSource(ShellAdd.Krynn, () =>
                    [.. SotsbRosterFiles.List(folder, ".WHO", CokSaveGame.RecordFileSize, CokStartMenu.RosterNpcByte(), PartyNames)
                        .Select(e => new AddRow(e.Shown.TrimEnd(), "", () => SotsbRosterFiles.Read(folder, e.File) is not { } f ? null
                            : CokSaveGame.LoadChar(g.Vm, f.Record, f.Items, f.Effects, ref missing)))]),
                // the first Krynn game takes no other game's characters: the manager's own ones only
                .. ManagerSource(CokCharacterCodec.FormatId, null, "",
                    c => CokSaveGame.LoadChar(g.Vm, c.Native.Record, Joined(c.Native.Items), Joined(c.Native.Effects), ref missing)),
            ],
            c =>
            {
                var size = Data.Module.Sotsb.SotsbSaveGame.Stored(g.Memory, CokSaveGame.PartySizeCell);
                var (joins, why, name, pcs) = CokStartMenu.AddTest(Party.Members, c, size, state);
                if (joins)
                {
                    if (Party.Members.Count == 0)
                        Data.Module.Sotsb.SotsbSaveGame.Store(g.Memory, CokSaveGame.PartySizeCell, 0);
                    CokSaveGame.Join(g.Vm, Party, c, ref missing);
                }
                if (missing)
                    Console.Error.WriteLine("cok add: a recalculation hook is not attached (tpov_00e6:0d20 / tpov_00f7:0433)");
                return new AddOutcome(joins, why switch
                {
                    AddRefusal.SecondOfKind => KT("AddPaladinEvil") ?? "paladins do not join with evil",
                    AddRefusal.TooMany => KT("AddRangers") ?? "too many rangers in party",
                    AddRefusal.Conflict => System.Text.Encoding.Latin1.GetString(name!, 1, name![0])
                        + (KT("AddNoEvil") ?? " will tolerate no evil!"),
                    _ => null,
                }, pcs >= 6 || Data.Module.Sotsb.SotsbSaveGame.Stored(g.Memory, CokSaveGame.PartySizeCell) >= 8);
            });
    }

    /// <summary>R in <c>tpov_00a4:01b4</c>: after the gate, a PC is written to the roster (<c>tpov_009e:0bed</c>,
    /// <see cref="WriteWho"/>) and removed (<c>:3b0a</c>(1, 0): $7F3E − 1); an NPC goes to Drop.</summary>
    private void CokRemove()
    {
        if (Party.Current is not { } cur || CokGame() is not { } g)
            return;
        if (CokStartMenu.RemoveDrops(cur))
            CokDrop();
        else if (Cok!.RosterFolder is { } folder && WriteWho(folder, KT, cur))
            g.Vm.PartyRules.RemoveCurrent(countDown: true);
    }

    /// <summary>
    /// Drop <c>tpov_00a4:2668</c>: "Drop NAME forever? ", "Are you sure? "; on two Y the notice
    /// (<see cref="CokStartMenu.Drop"/>: +0x189 = 0 "You dump NAME out back.", else "NAME bids you farewell.") and the
    /// removal <c>:3b0a</c>(1, 0); else "NAME breathes a sigh of relief.". The program's roster erase
    /// <c>tpov_009e:0a80</c> is not followed (the roster keeps every character, user s193).
    /// </summary>
    private void CokDrop()
    {
        if (Party.Current is not { } c || CokGame() is not { } g)
            return;
        string T(string key, Func<string> fallback) => KT(key) ?? fallback();
        bool sure = YesNo(KT("Drop") is { } d && KT("Forever") is { } fe ? d + c.NameInText + fe : texts.DropForever(c.NameInText))
            && YesNo(T("AreYouSure", () => texts.AreYouSure));
        _notice = CokStartMenu.Drop(c, sure) switch
        {
            CokStartMenu.DropNotice.Dump => KT("YouDump") is { } yd && KT("OutBack") is { } ob ? yd + c.NameInText + ob : texts.DumpOutBack(c.NameInText),
            CokStartMenu.DropNotice.Farewell => KT("BidsFarewell") is { } bf ? c.NameInText + bf : texts.BidsFarewell(c.NameInText),
            _ => KT("SighOfRelief") is { } sr ? c.NameInText + sr : texts.SighOfRelief(c.NameInText),
        };
        if (sure)
            g.Vm.PartyRules.RemoveCurrent(countDown: true);
    }
}

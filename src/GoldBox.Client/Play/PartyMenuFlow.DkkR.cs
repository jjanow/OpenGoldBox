using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;
using GoldBox.Data.Module.Dkk;
using GoldBox.Data.Module.Sotsb;
using GoldBox.Data.Por;

namespace GoldBox.Client.Play;

/// <summary>
/// Death Knights of Krynn's hall (<c>tpov_0061:010b</c>) where it differs from Champions' (docs/re/dkk-party.md section 5): Add
/// <c>:343c</c> from its own roster files and Champions' characters. The rest is Champions' flow on the record's own
/// layout and tables.
/// </summary>
public sealed partial class PartyMenuFlow
{
    /// <summary>The hall is Death Knights' (<see cref="CokMenuHooks.Dkk"/>).</summary>
    private bool IsDkk => Cok is { Dkk: true };

    /// <summary>The program tables of <see cref="CokMenuHooks.Program"/> from Death Knights' content (a module or the game folder), or
    /// null without them.</summary>
    internal static CokProgramTables? DkkProgramTables(GoldBox.Data.Games.IGameContent content) =>
        GoldBox.Data.Dkk.DkkRecalcRules.SegmentOf(content) is { } ds
            && PorFight.Kit(content) is { Dkk: true, CokRecalc: { } recalc, CokTraining: { } training }
            ? new CokProgramTables(ds, recalc, training) : null;

    /// <summary>LoadChar's strength step <c>tpov_00c5:16d8(0, record)</c> (<see cref="DkkSaveGame.LoadChar"/>).</summary>
    private static void DkkStrength(EclCharacter c) => CokAbilities.Recalculate(0, c);

    /// <summary>The menu's own recalculation reads the area cell $7F72 of the menu's game, as the game's own does.</summary>
    private void DkkMovementCell()
    {
        if (IsDkk && Cok!.Program?.Invoke() is { } t)
            t.Recalc.PartyMovement = () => (byte)(_cokGame?.Memory.Read(CokRecalc.PartyMovementCell) ?? 0);
    }

    private void DkkAdd()
    {
        var hooks = Cok!;
        if (hooks.RosterFolder is not { } folder || CokGame() is not { } g)
        {
            _notice = texts.NotBuilt("ADD");
            return;
        }
        bool missing = false;
        RunAdd(
            [
                new AddSource("DEATH KNIGHTS", () => [.. DkkRosterFiles.List(folder, PartyNames)
                    .Select(e => new AddRow(e.Shown.TrimEnd(), "", () => DkkRosterFiles.Read(folder, e.File) is not { } f ? null
                        : DkkSaveGame.LoadChar(g.Vm, f.Record, f.Caster, f.Items, f.Effects, DkkStrength, ref missing)))]),
                .. DkkChampionSources(g),
            ],
            c =>
            {
                int Size() => SotsbSaveGame.Stored(g.Memory, DkkSaveGame.PartySizeCell);
                var (joins, why, pcs) = CokStartMenu.DkkAddTest(Party.Members, c, Size());
                if (joins)
                {
                    if (Party.Members.Count == 0)
                        SotsbSaveGame.Store(g.Memory, DkkSaveGame.PartySizeCell, 0);
                    DkkSaveGame.Join(g.Vm, Party, c, ref missing);
                }
                if (missing)
                    Console.Error.WriteLine("dkk add: a recalculation hook is not attached (tpov_00cf:0e46 / tpov_00e5:050b)");
                return new AddOutcome(joins, why == AddRefusal.TooMany ? KT("AddRangers") ?? "too many rangers in party" : null,
                    pcs >= 6 || Size() >= 8);
            });
    }
}

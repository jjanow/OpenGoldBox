using GoldBox.Data.Module;
using GoldBox.Data.Pod;

namespace GoldBox.Client.Play;

/// <summary>
/// Attaches the PoD host's screens (<see cref="PodHostScreens"/>), the Client's parts (the VGA view, the sound output,
/// the save) to a <see cref="PodClient"/> before its game starts (docs/re/pod-explore.md "Host wiring", s176). A hook a
/// lane already set stays.
/// </summary>
public static class PodClientWiring
{
    /// <summary>The view drawn now (null: the module has no view tables), for the smoke checks.</summary>
    public static PodClientView? View { get; private set; }

    /// <summary>PoD's sound unit (DS:92A8 and the song state) on the Client's output; Ctrl-S toggles it.</summary>
    public static GoldBox.Core.Sound.PodSoundUnit? Sound { get; private set; }

    /// <summary>The vault files of PoD's saves live beside them (<c>saves/pod/VAULTx.DAT</c>, <c>tmpVault.dat</c>).</summary>
    public static string VaultPath(string savesRoot, string name) =>
        Path.Combine(ClientGame.SavesFolder(ClientGameKind.Pod, savesRoot), name);

    /// <summary>
    /// Load > Secret's slot <paramref name="letter"/> (PoD <c>tpov_006e:203e</c>, DS:AE83 = 0: <c>savgam?.dat</c> in the
    /// SotSB directory DS:92D4): the Client's own SotSB save (<c>saves/sotsb/x.json</c>, its original files rebuilt by
    /// <see cref="GoldBox.Data.Module.Sotsb.SotsbEngineSave.ToOriginalFiles"/>), else <c>SAVGAMx.DAT</c> in SotSB's game
    /// folder (<paramref name="sotsbGameDir"/>, the library's) with the members' files beside it; null when neither is there.
    /// </summary>
    public static (byte[] Savgam, Func<string, byte[]?> Read)? SecretSave(char letter, string savesRoot, string? sotsbGameDir)
    {
        var own = Path.Combine(ClientGame.SavesFolder(ClientGameKind.Sotsb, savesRoot),
            GoldBox.Data.Module.Por.PorEngineSave.FileName(letter));
        if (File.Exists(own))
        {
            try
            {
                var doc = GoldBox.Data.Module.Por.PorEngineSave.Read(own);
                if (GoldBox.Data.Module.Sotsb.SotsbEngineSave.IsSotsb(doc))
                {
                    var files = GoldBox.Data.Module.Sotsb.SotsbEngineSave.ToOriginalFiles(doc, letter);
                    return (files[0].Bytes, PodSecretLoad.Reader(files));
                }
            }
            catch (Exception x) when (x is IOException or FormatException or System.Text.Json.JsonException or UnauthorizedAccessException)
            {
                // not a SotSB save the Client can read: the game folder's below
            }
        }
        if (sotsbGameDir is null || !Directory.Exists(sotsbGameDir))
            return null;
        var read = PodSecretLoad.FolderReader(sotsbGameDir);
        return read(GoldBox.Data.Module.Sotsb.SotsbSaveGame.FileName(letter)) is { Length: GoldBox.Data.Module.Sotsb.SotsbSaveGame.Size } dat
            ? (dat, read) : null;
    }

    /// <summary>
    /// PoD <c>tpov_006e:203e</c>(0), the start menu's Load Saved Game: "load from where?" and the slot menu
    /// (<see cref="PodSaveMenus.LoadSlot"/>) over the slots that have a save: Pools the Client's PoD saves
    /// (<see cref="PodClient.SavePath"/>, the reader <see cref="PodGame.LoadSave"/>), Secret Silver Blades' saves
    /// (<see cref="SecretSave"/>, the party import <see cref="PodSecretLoad"/>).
    /// </summary>
    public static void LoadSaved(PodClient client, PodGame g, string savesRoot, string? sotsbGameDir, IPodRoster? roster = null)
    {
        if (PodSaveMenus.LoadSlot(g, (source, letter) => source == PodSaveMenus.Pools
                ? client.SavePath(letter.ToString(), savesRoot) is not null
                : SecretSave(letter, savesRoot, sotsbGameDir) is not null) is not { } pick)
            return;
        if (pick.Source == PodSaveMenus.Secret)
        {
            if (SecretSave(pick.Letter, savesRoot, sotsbGameDir) is { } secret)
            {
                PodSecretLoad.Load(g, secret.Savgam, secret.Read);
                if (roster is not null)
                    PodRosterErase.Members(roster, g.Memory.Party); // :09f2 per member after the joins (:26d3; ROSTER DELETES)
            }
        }
        else if (client.SavePath(pick.Letter.ToString(), savesRoot) is { } path)
        {
            g.LoadSave(path);
            if (roster is not null)
                PodRosterErase.Members(roster, g.Memory.Party); // the loader's :09f2 per member (ROSTER DELETES)
        }
    }

    /// <summary>PoD's roster beside the saves (null: no saves folder); its erase only under ROSTER DELETES.</summary>
    public static IPodRoster? Roster { get; private set; }

    /// <summary>The Client's palette (the full-screen pictures load their DAC into it).</summary>
    public static ScreenPalette? Palette { get; private set; }

    /// <summary>Silver Blades' roster in the Client (<c>NAME.WHO</c> / <c>.STF</c> / <c>.SFX</c>, the folder SotSB's
    /// characters are saved to: <c>saves/sotsb/characters</c>): Add > Secret's folder DS:92D4 (s186).</summary>
    public static string SotsbRosterFolder(string savesRoot) =>
        Path.Combine(ClientGame.SavesFolder(ClientGameKind.Sotsb, savesRoot), "characters");

    public static void Attach(PodClient client, ScreenPalette? palette, string? savesRoot = null, char slot = 'A',
        Audio.ClientAudio? audio = null, string? gameDir = null, string? sotsbGameDir = null, Func<bool>? rosterDeletes = null)
    {
        Palette = palette;
        Sound = new PodClientSound(audio, client.ModuleDirectory).Unit();
        PodHostScreens.AttachSound(client.Hooks, Sound);
        // PoD tpov_006e:2989 (the start menu's and the camp's Save): the slot menu A..J (PodSaveMenus), then the writer;
        // a failed write shows DS:2059 "can't save.  disk is full." (the room test's message) and writes nothing
        // The roster (.pc) beside the saves; its erase tpov_006e:09f2 (Drop, the writer, the loads) only under ROSTER
        // DELETES (decided s61, off by default), in that folder only.
        var podRoster = Roster = savesRoot is null ? null : new PodRosterFolder(ClientGame.SavesFolder(ClientGameKind.Pod, savesRoot),
            SotsbRosterFolder(savesRoot), rosterDeletes);
        Action<PodGame>? save = savesRoot is null ? null : g =>
        {
            if (PodSaveMenus.SaveSlot(g) is not { } letter)
                return;
            try
            {
                var path = PodClient.WriteSave(g, letter, savesRoot);
                Console.Error.WriteLine($"PoD save {letter}: {path}");
            }
            catch (Exception x) when (x is IOException or UnauthorizedAccessException)
            {
                g.Player.Print(g.Content.ModuleTexts()?.GetValueOrDefault("PodSave.DiskFull") ?? "can't save.  disk is full.", true);
                g.Player.WaitKey();
                return;
            }
            PodRosterErase.Members(podRoster!, g.Memory.Party); // the writer's :09f2 per member (:2e9e), after its files
        };
        PodHostScreens.Attach(client.Hooks, save);
        // SHOP's stock tables live in GAME.EXE (not in the module yet): known when the game folder is PoD's.
        var program = gameDir is not null && Directory.Exists(gameDir) ? PodProgram.Open(gameDir) : null;
        client.Recalc ??= program is not null ? PodProgram.RecalcFor(gameDir!) : null;
        PodVaultFiles? vault = savesRoot is null ? null : new(
            name => File.Exists(VaultPath(savesRoot, name)) ? File.ReadAllBytes(VaultPath(savesRoot, name)) : null,
            (name, bytes) =>
            {
                Directory.CreateDirectory(ClientGame.SavesFolder(ClientGameKind.Pod, savesRoot));
                File.WriteAllBytes(VaultPath(savesRoot, name), bytes);
            });
        PodHostScreens.AttachTown(client.Hooks, program, vault);
        // The start menu and the end game (lane W2): the roster (.pc) beside the saves, the slot menus for Load / Save,
        // slot Z (engine save "z") for PROGRAM 1's restart; Add > Secret reads SotSB's roster folder.
        if (savesRoot is not null)
        {
            var files = new PodStartFiles(podRoster!,
                // PoD tpov_006e:203e: "load from where?" (Pools: the Client's saves of PoD; Secret: Silver Blades' saves,
                // SecretSave), the slots that have a save, the reader (Pools) or the party import (Secret, PodSecretLoad)
                Load: g => LoadSaved(client, g, savesRoot, sotsbGameDir, podRoster),
                Save: save);
            client.Flow ??= g => new PodGameFlow(g, files, program)
            {
                SaveSlotZ = game =>
                {
                    var path = PodClient.WriteSave(game, 'Z', savesRoot);
                    PodRosterErase.Members(podRoster!, game.Memory.Party); // the same writer's :09f2 (ROSTER DELETES)
                    return path;
                },
                EraseSlotZ = path => File.Delete(path),
            };
        }
        if (client.Content is GameModule module)
        {
            View = PodClientView.Open(module, palette);
            Screens.PodExploreScreen.ViewDrawer = View is { } v ? v.Draw : null;
        }
    }
}

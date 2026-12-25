namespace GoldBox.Client;

/// <summary>The GENERAL rows that are not game options: the self-updater (docs/updates.md) and the Amiga folder.</summary>
public sealed partial class SettingToggle
{
    /// <summary>CHECK UPDATES AT START: ON (default) or OFF (<see cref="ClientSettings.CheckUpdatesAtStart"/>).</summary>
    public static SettingToggle CheckUpdates(ClientSettings settings, Action? saved = null) =>
        new("CHECK UPDATES AT START", ["ON", "OFF"], () => settings.CheckUpdatesAtStart ? 0 : 1, i =>
        {
            settings.CheckUpdatesAtStart = i == 0;
            (saved ?? settings.Save)();
        }, ["ASK GITHUB FOR A NEW RELEASE AT EACH", "START (RELEASE BUILDS ONLY)"])
        {
            Explanation = "ON: AT EACH START THE GAME ASKS GITHUB FOR THE LATEST RELEASE. IF A NEWER ONE HAS A " +
                "DOWNLOAD FOR THIS SYSTEM, THE UPDATE SCREEN SHOWS ITS NOTES WITH UPDATE NOW AND LATER; NOTHING " +
                "CHANGES UNLESS YOU PICK UPDATE NOW. OFF: NO CHECK. RELEASE BUILDS ONLY. OURS: NO GOLD BOX GAME HAS " +
                "IT.",
        };

    /// <summary>UPDATE NOW: shows the running version; Confirm opens the update screen, which checks at once.</summary>
    public static SettingToggle UpdateNow(Func<Core.Explore.TextFont, Screens.IScreenHost, Screens.IScreen> open) =>
        new("UPDATE NOW", _ => "V" + Updates.AppVersion.Text.ToUpperInvariant(), open,
            ["CHECK FOR A NEW RELEASE NOW; NOTHING", "CHANGES UNLESS YOU PICK UPDATE NOW"])
        {
            Explanation = "SHOWS THE RUNNING VERSION. CONFIRM CHECKS FOR A NEW RELEASE AT ONCE AND OPENS THE UPDATE " +
                "SCREEN, OR SAYS THE GAME IS UP TO DATE. UPDATE NOW THERE DOWNLOADS AND INSTALLS IT, THEN RESTARTS " +
                "THE GAME: SAVE FIRST. IF ANYTHING FAILS, EVERY FILE IS PUT BACK. OURS: NO GOLD BOX GAME HAS IT.",
        };

    /// <summary>
    /// AMIGA FOLDER: the running game's unpacked Amiga disks (<see cref="ClientSettings.CurrentAmigaDirectory"/>, its
    /// library entry's; as
    /// <c>--amiga DIR</c>), NONE for DOS art only. Confirm opens the folder picker, which refuses a folder without the
    /// Amiga <c>program</c> and <c>pic.dax</c>. The art is imported on the next start; until then the row says so.
    /// </summary>
    public static SettingToggle AmigaFolder(ClientSettings settings, string? running, Action? saved = null) =>
        new("AMIGA FOLDER",
            w =>
            {
                var shown = settings.CurrentAmigaDirectory is { Length: > 0 } d ? d : null;
                bool changed = !string.Equals(shown, running, StringComparison.Ordinal);
                var tail = changed ? " (NEXT START)" : "";
                int room = Math.Max(4, w - tail.Length);
                return (shown is null ? "NONE" : FolderBrowser.Shorten(shown, room)) + tail;
            },
            (font, host) => new Screens.FolderPickerScreen(font, host,
                settings.CurrentAmigaDirectory is { Length: > 0 } f && Directory.Exists(f) ? f
                    : settings.CurrentGameDirectory is { Length: > 0 } g && Directory.GetParent(g) is { } p ? p.FullName
                    : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                chosen =>
                {
                    settings.CurrentAmigaDirectory = chosen is null ? null : Path.GetFullPath(chosen);
                    (saved ?? settings.Save)();
                },
                title: "AMIGA GAME FOLDER", defaultLabel: "NONE (DOS ART ONLY)", writable: false, newFolder: false,
                refuse: LooksLikeAmiga),
            ["THE UNPACKED AMIGA DISKS, FOR THE", "AMIGA ART; IMPORTED ON THE NEXT START"])
        {
            Explanation = "THE UNPACKED AMIGA DISKS OF THE GAME YOU PLAY (POOL OF RADIANCE, CURSE, SILVER BLADES, THE KRYNN GAMES OR GATEWAY), FOR THE " +
                "AMIGA ART (POOLS OF DARKNESS: ITS AMIGA SOUND). CONFIRM OPENS A FOLDER PICKER, WHICH REFUSES A FOLDER WITHOUT THE AMIGA PROGRAM AND ART. " +
                "NONE: DOS ART ONLY. IMPORTED ON THE NEXT START. THE SAME AS --AMIGA.",
        };

    /// <summary>Null when <paramref name="dir"/> holds the unpacked Amiga disks; else the picker's note.</summary>
    public static string? LooksLikeAmiga(string dir)
    {
        try
        {
            Data.Module.Por.PorAmigaArt.Locate(dir);
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            // Curse of the Azure Bonds' and Secret of the Silver Blades' Amiga disks have no PIC.DAX: their program and
            // art libraries.
            return LooksLikeCotabAmiga(dir) is null || LooksLikeSotsbAmiga(dir) is null || LooksLikePodAmiga(dir) is null
                || LooksLikeCokAmiga(dir) is null || LooksLikeDkkAmiga(dir) is null || LooksLikeGtsfAmiga(dir) is null
                    ? null : "NO AMIGA PROGRAM AND PIC.DAX HERE";
        }
    }

    /// <summary>
    /// Null when <paramref name="dir"/> holds Pools of Darkness Amiga v1.0's unpacked disks as the Client reads them (the
    /// program <c>Pools of Darkness</c>, disk 1's <c>SOUNDS.GLB</c> and <c>pod.mx</c>: its sound, docs/re/sound.md
    /// section 12); else why not.
    /// </summary>
    public static string? LooksLikePodAmiga(string dir)
    {
        try
        {
            if (!Directory.Exists(dir))
                return "NO POOLS OF DARKNESS HERE";
            foreach (var name in Data.Module.Pod.PodAmigaSoundImport.InputFiles)
                if (Data.Module.Cotab.CotabAmigaSoundImport.Find(dir, name) is null)
                    return "NO " + name.ToUpperInvariant() + " HERE";
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return "FOLDER NOT READABLE";
        }
    }

    /// <summary>Null when <paramref name="dir"/> holds Gateway to the Savage Frontier's unpacked Amiga disks (its program <c>GateWay</c>, the
    /// two sound libraries and the art libraries; the three disks may be subfolders), else what is missing.</summary>
    public static string? LooksLikeGtsfAmiga(string dir)
    {
        try
        {
            if (!Directory.Exists(dir))
                return "NO GATEWAY TO THE SAVAGE FRONTIER HERE";
            foreach (var name in Data.Module.Gtsf.GtsfAmigaSoundImport.InputFiles)
                if (Data.Module.Cotab.CotabAmigaSoundImport.Find(dir, name) is null)
                    return "NO " + name.ToUpperInvariant() + " HERE";
            return Data.Module.Gtsf.GtsfAmigaArtImport.Missing(dir) is [var library, ..] ? "NO " + library + " HERE" : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return "FOLDER NOT READABLE";
        }
    }

    /// <summary>Null when <paramref name="dir"/> holds Death Knights of Krynn's unpacked Amiga disks (its program <c>game</c>, the monsters'
    /// <c>MON1WIZ.DAX</c>, which Champions has not, and the art files), else what is missing.</summary>
    public static string? LooksLikeDkkAmiga(string dir)
    {
        try
        {
            if (!Directory.Exists(dir))
                return "NO DEATH KNIGHTS OF KRYNN HERE";
            foreach (var name in new[] { "game", "MON1WIZ.DAX" })
                if (Data.Module.Cotab.CotabAmigaSoundImport.Find(dir, name) is null)
                    return "NO " + name.ToUpperInvariant() + " HERE";
            return Data.Module.Dkk.DkkAmigaArtImport.Missing(dir) is [var picture, ..] ? "NO " + picture + " HERE" : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return "FOLDER NOT READABLE";
        }
    }

    /// <summary>
    /// Null when <paramref name="dir"/> holds Champions of Krynn Amiga v1.0's unpacked disks as the Client reads them: disk
    /// one's program <c>game</c> and its <c>Sound</c> drawer (<c>soundData</c>, the song <c>krynn</c>; docs/re/sound.md section
    /// 14), and every picture file the art import reads (docs/re/cok-amiga-art.md). The three disks may be subfolders or one
    /// merged folder. Else why not.
    /// </summary>
    public static string? LooksLikeCokAmiga(string dir)
    {
        try
        {
            if (!Directory.Exists(dir))
                return "NO CHAMPIONS OF KRYNN HERE";
            foreach (var name in new[] { "game", "soundData", "krynn" })
                if (Data.Module.Cotab.CotabAmigaSoundImport.Find(dir, name) is null)
                    return "NO " + name.ToUpperInvariant() + " HERE";
            return Data.Module.Cok.CokAmigaArtImport.Missing(dir) is [var picture, ..] ? "NO " + picture + " HERE" : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return "FOLDER NOT READABLE";
        }
    }

    /// <summary>
    /// Null when <paramref name="dir"/> holds Secret of the Silver Blades' unpacked Amiga disks (the program
    /// <c>Secret</c>, <c>SECRET.SLB</c> or <c>SECRET.FON</c>, and the art libraries with <c>ALWAYS.TLB</c> and
    /// <c>PIC.TLB</c>, as the SotSB import reads them; docs/re/sotsb-amiga-art.md); else why not.
    /// </summary>
    public static string? LooksLikeSotsbAmiga(string dir)
    {
        try
        {
            if (!Directory.Exists(dir) || !Directory.EnumerateFiles(dir, "Secret", new EnumerationOptions
                    { RecurseSubdirectories = true, MaxRecursionDepth = 3, MatchCasing = MatchCasing.CaseInsensitive }).Any())
                return "NO SECRET HERE";
            if (!Data.Dax.CotabAmigaArt.IsSotsb(dir))
                return "NO SECRET.SLB HERE";
            var tlb = Data.Dax.CotabAmigaArt.Files(dir).Select(Path.GetFileName).ToList();
            foreach (var name in new[] { "ALWAYS.TLB", "PIC.TLB" })
                if (!tlb.Contains(name, StringComparer.OrdinalIgnoreCase))
                    return "NO " + name + " HERE";
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return "FOLDER NOT READABLE";
        }
    }

    /// <summary>
    /// Null when <paramref name="dir"/> holds Curse of the Azure Bonds' unpacked Amiga disks (the program <c>Curse</c>,
    /// its sound files and <c>ALWAYS.TLB</c>, as <see cref="Data.Module.Cotab.CotabImporter"/> reads them); else why not.
    /// </summary>
    public static string? LooksLikeCotabAmiga(string dir)
    {
        try
        {
            foreach (var name in Data.Module.Cotab.CotabAmigaSoundImport.InputFiles)
                if (Data.Module.Cotab.CotabAmigaSoundImport.Find(dir, name) is null)
                    return "NO " + name.ToUpperInvariant() + " HERE";
            return Data.Dax.CotabAmigaArt.Files(dir).Any(p => Path.GetFileName(p).Equals("ALWAYS.TLB", StringComparison.OrdinalIgnoreCase))
                ? null : "NO ALWAYS.TLB HERE";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return "FOLDER NOT READABLE";
        }
    }
}

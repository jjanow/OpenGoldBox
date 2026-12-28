using System.Formats.Tar;
using System.IO.Compression;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using GoldBox.Client.Input;
using GoldBox.Client.Screens;
using GoldBox.Client.Updates;
using GoldBox.Core.Explore;

namespace GoldBox.Client.Tests;

/// <summary>The self-updater (docs/updates.md): the release check, the download, putting a build over the install, the screen, the options; and the AMIGA FOLDER row.</summary>
public sealed class UpdateTests : IDisposable
{
    private readonly string _dir = GoldBox.Core.Tests.Support.TestTemp.Track(Path.Combine(Path.GetTempPath(), "goldbox-tests", "update-" + Guid.NewGuid().ToString("N")[..8]));

    public UpdateTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        if (Directory.Exists(_dir))
            Directory.Delete(_dir, recursive: true);
    }

    private const string ReleaseJson = """
        {"tag_name":"v1.2.0","html_url":"https://github.com/o/r/releases/tag/v1.2.0","body":"## What's new\r\n\r\n* **Faster** saves\r\n- `fix` one",
         "assets":[
          {"name":"OpenGoldBox-1.2.0-win-x64.zip","browser_download_url":"https://dl/win","size":10},
          {"name":"OpenGoldBox-1.2.0-linux-x64.tar.gz","browser_download_url":"https://dl/linux","size":5},
          {"name":"OpenGoldBox-1.2.0-osx-arm64.tar.gz","browser_download_url":"https://dl/mac","size":7}]}
        """;

    private static JsonElement Release(string json = ReleaseJson) => JsonDocument.Parse(json).RootElement;

    [Theory]
    [InlineData("v1.2.0", 1, 2, 0)]
    [InlineData("1.2", 1, 2, 0)]
    [InlineData("V10.0.3", 10, 0, 3)]
    public void TryParse_ReadsTags(string tag, int a, int b, int c) => Assert.Equal(new Version(a, b, c), AppVersion.TryParse(tag));

    [Theory]
    [InlineData("1.2.0-beta")]
    [InlineData("nightly")]
    [InlineData("")]
    public void TryParse_RefusesPreReleasesAndJunk(string tag) => Assert.Null(AppVersion.TryParse(tag));

    [Fact]
    public void Strip_DropsTheCommitSuffix() => Assert.Equal("1.0.0", AppVersion.Strip("1.0.0+abc123"));

    [Fact]
    public void LocalBuild_IsNotARelease()
    {
        Assert.Equal("0.0.0-dev", AppVersion.Text); // the test run uses a local build
        Assert.False(AppVersion.IsRelease);
    }

    [Fact]
    public void PlatformId_CoversTheThreeSystems()
    {
        Assert.Equal("win-x64", AppVersion.ComputePlatformId("win", Architecture.X64));
        Assert.Equal("osx-arm64", AppVersion.ComputePlatformId("osx", Architecture.Arm64));
        Assert.Equal("linux-x64", AppVersion.ComputePlatformId("linux", Architecture.X64));
        Assert.Null(AppVersion.ComputePlatformId("linux", Architecture.X86));
        Assert.Null(AppVersion.ComputePlatformId(null, Architecture.X64));
    }

    [Fact]
    public void Evaluate_NewerRelease_PicksThisMachinesArchive()
    {
        var r = UpdateService.Evaluate(Release(), new Version(1, 0, 0), "linux-x64");
        Assert.Equal(UpdateCheckOutcome.Available, r.Outcome);
        Assert.Equal("OpenGoldBox-1.2.0-linux-x64.tar.gz", r.Release!.AssetName);
        Assert.Equal("https://dl/linux", r.Release.AssetUrl);
        Assert.Equal(5, r.Release.AssetSize);
        Assert.Equal(new Version(1, 2, 0), r.Release.Version);
    }

    [Fact]
    public void Evaluate_SameOrOlder_IsUpToDate()
    {
        Assert.Equal(UpdateCheckOutcome.UpToDate, UpdateService.Evaluate(Release(), new Version(1, 2, 0), "win-x64").Outcome);
        Assert.Equal(UpdateCheckOutcome.UpToDate, UpdateService.Evaluate(Release(), new Version(2, 0, 0), "win-x64").Outcome);
    }

    [Fact]
    public void Evaluate_NoArchiveForThisMachine()
    {
        var r = UpdateService.Evaluate(Release(), new Version(1, 0, 0), "osx-x64");
        Assert.Equal(UpdateCheckOutcome.NoBuildForPlatform, r.Outcome);
        Assert.Equal(new Version(1, 2, 0), r.Latest);
    }

    [Theory]
    [InlineData("OpenGoldBox-1.0.0-osx-x64.tar.gz", "osx-x64", true)]
    [InlineData("OpenGoldBox-1.0.0-osx-x64.tar.gz", "osx-arm64", false)]
    [InlineData("OpenGoldBox-1.0.0-win-x64.zip", "win-x64", true)]
    [InlineData("OpenGoldBox-1.0.0-win-x64.zip.sha256", "win-x64", false)]
    [InlineData("Other-1.0.0-win-x64.zip", "win-x64", false)]
    public void IsAssetFor_MatchesNameEnd(string name, string platform, bool expected) =>
        Assert.Equal(expected, UpdateService.IsAssetFor(name, platform));

    private sealed class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Seen { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Seen.Add(request);
            return Task.FromResult(respond(request));
        }
    }

    [Fact]
    public async Task Check_AsksTheLatestReleaseOfTheRepository()
    {
        var handler = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(ReleaseJson) });
        var service = new UpdateService(new HttpClient(handler), "o/r", new Version(1, 0, 0), "win-x64");
        var r = await service.CheckAsync();
        Assert.Equal("https://api.github.com/repos/o/r/releases/latest", handler.Seen.Single().RequestUri!.ToString());
        Assert.Equal(UpdateCheckOutcome.Available, r.Outcome);
    }

    [Fact]
    public async Task Check_NoReleaseYet_IsUpToDate()
    {
        var handler = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        var service = new UpdateService(new HttpClient(handler), "o/r", new Version(1, 0, 0), "win-x64");
        Assert.Equal(UpdateCheckOutcome.UpToDate, (await service.CheckAsync()).Outcome);
    }

    [Fact]
    public async Task Check_ServerError_Throws()
    {
        var handler = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError));
        var service = new UpdateService(new HttpClient(handler), "o/r", new Version(1, 0, 0), "win-x64");
        await Assert.ThrowsAsync<HttpRequestException>(() => service.CheckAsync());
    }

    [Fact]
    public async Task Download_WritesTheFile_AndChecksTheSize()
    {
        var bytes = Encoding.ASCII.GetBytes("12345");
        var handler = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) });
        var service = new UpdateService(new HttpClient(handler), "o/r", new Version(1, 0, 0), "linux-x64");
        var release = new UpdateRelease(new Version(1, 2, 0), "v1.2.0", "", "", "a.tar.gz", "https://dl/linux", 5);
        var path = Path.Combine(_dir, "dl", "a.tar.gz");
        var seen = new List<double>();
        await service.DownloadAsync(release, path, new Progress(seen));
        Assert.Equal(bytes, File.ReadAllBytes(path));
        Assert.Equal(1.0, seen[^1]);

        await Assert.ThrowsAsync<IOException>(() => service.DownloadAsync(release with { AssetSize = 6 }, path, null));
    }

    private sealed class Progress(List<double> seen) : IProgress<double>
    {
        public void Report(double value) => seen.Add(value);
    }

    // ---- the installer ----------------------------------------------------------------------------------------------

    private string Install(params (string Rel, string Text)[] files)
    {
        var root = Path.Combine(_dir, "install");
        foreach (var (rel, text) in files)
        {
            var p = Path.Combine(root, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(p)!);
            File.WriteAllText(p, text);
        }
        return root;
    }

    private string Zip(string name, params (string Rel, string Text)[] files)
    {
        var path = Path.Combine(_dir, name);
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var (rel, text) in files)
        {
            using var w = new StreamWriter(zip.CreateEntry(rel).Open());
            w.Write(text);
        }
        return path;
    }

    private string TarGz(string name, params (string Rel, string Text)[] files)
    {
        var path = Path.Combine(_dir, name);
        using var file = File.Create(path);
        using var gz = new GZipStream(file, CompressionLevel.Fastest);
        using var tar = new TarWriter(gz, TarEntryFormat.Pax);
        foreach (var (rel, text) in files)
        {
            var entry = new PaxTarEntry(TarEntryType.RegularFile, rel)
            {
                DataStream = new MemoryStream(Encoding.UTF8.GetBytes(text)),
                Mode = rel.EndsWith("GoldBox.Client") ? (UnixFileMode)0b111_101_101 : (UnixFileMode)0b110_100_100,
            };
            tar.WriteEntry(entry);
        }
        return path;
    }

    [Fact]
    public void InstallRoot_IsTheFolder_OrTheAppBundle()
    {
        Assert.Equal(Path.GetFullPath("/games/ogb"), UpdateInstaller.InstallRoot("/games/ogb/"));
        Assert.Equal(Path.GetFullPath("/Applications/OpenGoldBox.app"),
            UpdateInstaller.InstallRoot("/Applications/OpenGoldBox.app/Contents/MacOS/"));
        Assert.Equal(Path.GetFullPath("/Applications/OpenGoldBox.app"),
            UpdateInstaller.InstallRoot("/Applications/OpenGoldBox.app/Contents/Resources/app/"));
        Assert.Equal(Path.GetFullPath("/games/Contents/Resources/app"), UpdateInstaller.InstallRoot("/games/Contents/Resources/app/"));
    }

    /// <summary>From 8.0.2 (all files beside the program) to a bundle with only the program there.</summary>
    [Fact]
    public void AppBundle_FromTheOldLayout_LosesOnlyTheMovedFiles()
    {
        var root = Path.Combine(Install(("OpenGoldBox.app/Contents/MacOS/GoldBox.Client", "old"),
            ("OpenGoldBox.app/Contents/MacOS/GoldBox.Client.dll", "old dll"), ("OpenGoldBox.app/Contents/MacOS/de/x.dll", "old de"),
            ("OpenGoldBox.app/Contents/MacOS/mine.txt", "keep")), "OpenGoldBox.app");
        var tgz = TarGz("u.tar.gz", ("OpenGoldBox.app/Contents/MacOS/GoldBox.Client", "new"),
            ("OpenGoldBox.app/Contents/Resources/app/GoldBox.Client.dll", "new dll"),
            ("OpenGoldBox.app/Contents/Resources/app/de/x.dll", "new de"));
        UpdateInstaller.CleanUp(root); // the old layout alone: nothing goes
        Assert.True(File.Exists(Path.Combine(root, "Contents/MacOS/GoldBox.Client.dll")));

        UpdateInstaller.Install(tgz, root, "Contents/MacOS/GoldBox.Client");
        UpdateInstaller.CleanUp(root);

        var beside = Path.Combine(root, "Contents/MacOS");
        Assert.Equal(["GoldBox.Client", "mine.txt"], Directory.EnumerateFiles(beside, "*", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(beside, f)).Order(StringComparer.Ordinal));
        Assert.Equal("new", File.ReadAllText(Path.Combine(beside, "GoldBox.Client")));
        Assert.Equal("new dll", File.ReadAllText(Path.Combine(root, "Contents/Resources/app/GoldBox.Client.dll")));
        Assert.Equal("new de", File.ReadAllText(Path.Combine(root, "Contents/Resources/app/de/x.dll")));
    }

    [Fact]
    public void Install_Zip_WithATopFolder_ReplacesAndAddsFiles_KeepsOthers()
    {
        var root = Install(("GoldBox.Client.exe", "old exe"), ("GameData/a.json", "old a"), ("mine.txt", "keep"));
        var zip = Zip("u.zip", ("OpenGoldBox/GoldBox.Client.exe", "new exe"), ("OpenGoldBox/GameData/a.json", "new a"),
            ("OpenGoldBox/GameData/b.json", "new b"));

        Assert.Equal(3, UpdateInstaller.Install(zip, root, "GoldBox.Client.exe"));

        Assert.Equal("new exe", File.ReadAllText(Path.Combine(root, "GoldBox.Client.exe")));
        Assert.Equal("new a", File.ReadAllText(Path.Combine(root, "GameData/a.json")));
        Assert.Equal("new b", File.ReadAllText(Path.Combine(root, "GameData/b.json")));
        Assert.Equal("keep", File.ReadAllText(Path.Combine(root, "mine.txt")));
        Assert.Equal("old exe", File.ReadAllText(Path.Combine(root, "GoldBox.Client.exe" + UpdateInstaller.OldSuffix)));
        Assert.False(Directory.Exists(Path.Combine(root, UpdateInstaller.WorkFolder)));

        UpdateInstaller.CleanUp(root);
        Assert.Empty(Directory.EnumerateFiles(root, "*" + UpdateInstaller.OldSuffix, SearchOption.AllDirectories));
        Assert.Equal("keep", File.ReadAllText(Path.Combine(root, "mine.txt")));
    }

    [Fact]
    public void Install_TarGz_AppBundle_KeepsTheProgramExecutable()
    {
        var root = Install(("Contents/MacOS/GoldBox.Client", "old"), ("Contents/Info.plist", "old plist"));
        var tgz = TarGz("u.tar.gz", ("OpenGoldBox.app/Contents/MacOS/GoldBox.Client", "new"),
            ("OpenGoldBox.app/Contents/Info.plist", "new plist"));

        UpdateInstaller.Install(tgz, root, "Contents/MacOS/GoldBox.Client");

        var program = Path.Combine(root, "Contents/MacOS/GoldBox.Client");
        Assert.Equal("new", File.ReadAllText(program));
        Assert.Equal("new plist", File.ReadAllText(Path.Combine(root, "Contents/Info.plist")));
        if (!OperatingSystem.IsWindows())
            Assert.True(File.GetUnixFileMode(program).HasFlag(UnixFileMode.UserExecute));
    }

    [Fact]
    public void Install_ArchiveWithoutTheProgram_ChangesNothing()
    {
        var root = Install(("GoldBox.Client", "old"));
        var zip = Zip("u.zip", ("Other/Other", "x"));
        Assert.Throws<InvalidDataException>(() => UpdateInstaller.Install(zip, root, "GoldBox.Client"));
        Assert.Equal("old", File.ReadAllText(Path.Combine(root, "GoldBox.Client")));
    }

    [Fact]
    public void Apply_FailureHalfway_PutsEveryFileBack()
    {
        var root = Install(("a.txt", "old a"), ("b.txt", "old b"));
        var payload = Path.Combine(_dir, "payload");
        Directory.CreateDirectory(Path.Combine(payload, "c.txt")); // c.txt: a folder in the payload where nothing sits…
        File.WriteAllText(Path.Combine(payload, "a.txt"), "new a");
        File.WriteAllText(Path.Combine(payload, "b.txt"), "new b");
        File.WriteAllText(Path.Combine(payload, "new.txt"), "added");
        File.WriteAllText(Path.Combine(root, "c.txt"), "a file"); // …and a file in the install: the folder can't be made
        File.WriteAllText(Path.Combine(payload, "c.txt", "inner.txt"), "x");

        Assert.ThrowsAny<IOException>(() => UpdateInstaller.Apply(payload, root));

        Assert.Equal("old a", File.ReadAllText(Path.Combine(root, "a.txt")));
        Assert.Equal("old b", File.ReadAllText(Path.Combine(root, "b.txt")));
        Assert.False(File.Exists(Path.Combine(root, "new.txt")));
        Assert.Empty(Directory.EnumerateFiles(root, "*" + UpdateInstaller.OldSuffix));
    }

    [Fact]
    public void CanWrite_TrueForAWritableFolder() => Assert.True(UpdateInstaller.CanWrite(Install(("x", "y"))));

    // ---- the screen -------------------------------------------------------------------------------------------------

    private sealed class Host : IScreenHost
    {
        public int Pops, Quits;
        public List<IScreen> Pushed { get; } = [];
        public void Push(IScreen screen) => Pushed.Add(screen);
        public void Pop() => Pops++;
        public void Quit() => Quits++;
        public void SaveBindings() { }
    }

    private static TextFont Font() => new(new byte[177 * 8]);

    private static readonly UpdateRelease Found = new(new Version(1, 2, 0), "v1.2.0",
        "## New\n\n* **one** thing\n* two\n\n**Full Changelog**: https://github.com/o/r/compare/v1.0.0...v1.2.0",
        "", "OpenGoldBox-1.2.0-linux-x64.tar.gz", "u", 1);

    private static UpdateCheckResult Available => new(UpdateCheckOutcome.Available, Found, Found.Version);

    private static void Press(IScreen s, ActionInput input, GameAction a)
    {
        input.Update(default, default, default, TimeSpan.Zero, _ => null);
        input.Inject(a);
        s.Update(input);
    }

    private static void Idle(IScreen s, ActionInput input)
    {
        input.Update(default, default, default, TimeSpan.Zero, _ => null);
        s.Update(input);
    }

    private static void Settle(UpdateScreen s, ActionInput input, UpdateScreen.State until)
    {
        for (var i = 0; i < 500 && s.Current != until; i++)
        {
            Thread.Sleep(10);
            Idle(s, input);
        }
        Assert.Equal(until, s.Current);
    }

    private static UpdateScreen Screen(Host host, Func<CancellationToken, Task<UpdateCheckResult>>? check = null,
        Func<UpdateRelease, IProgress<double>, Task>? install = null, bool isRelease = true, Action? restart = null,
        UpdateCheckResult? found = null) =>
        new(Font(), host, check ?? (_ => Task.FromResult(new UpdateCheckResult(UpdateCheckOutcome.UpToDate, null, null))),
            install ?? ((_, _) => Task.CompletedTask), isRelease, restart ?? (() => { }), found);

    [Fact]
    public void Screen_LocalBuild_SaysSo_AndDoesNotCheck()
    {
        bool asked = false;
        var s = Screen(new Host(), check: _ => { asked = true; return Task.FromResult(Available); }, isRelease: false);
        Assert.Equal(UpdateScreen.State.DevBuild, s.Current);
        Assert.False(asked);
    }

    [Fact]
    public void Screen_CheckUpToDate_ThenConfirmCloses()
    {
        var host = new Host();
        var input = new ActionInput(InputBindings.Defaults());
        var s = Screen(host);
        Settle(s, input, UpdateScreen.State.UpToDate);
        Press(s, input, GameAction.Confirm);
        Assert.Equal(1, host.Pops);
    }

    [Fact]
    public void Screen_CheckFails_ShowsTheReason()
    {
        var input = new ActionInput(InputBindings.Defaults());
        var s = Screen(new Host(), check: _ => Task.FromException<UpdateCheckResult>(new HttpRequestException("offline")));
        Settle(s, input, UpdateScreen.State.Failed);
        s.Draw(new IndexedFrame(320, 200), input); // draws without a font glyph for every character
    }

    [Fact]
    public void Screen_Available_UpdateNow_Installs_ThenRestartsAndQuits()
    {
        var host = new Host();
        var input = new ActionInput(InputBindings.Defaults());
        UpdateRelease? installed = null;
        int restarts = 0;
        var s = Screen(host, install: (r, p) => { installed = r; p.Report(1); return Task.CompletedTask; },
            restart: () => restarts++, found: Available);
        Assert.Equal(UpdateScreen.State.Available, s.Current);
        Assert.Equal(0, s.Cursor);
        Press(s, input, GameAction.Confirm);
        Settle(s, input, UpdateScreen.State.Installed);
        Assert.Same(Found, installed);
        Assert.Equal(0, restarts);
        Press(s, input, GameAction.Confirm);
        Assert.Equal(1, restarts);
        Assert.Equal(1, host.Quits);
    }

    [Fact]
    public void Screen_Available_Later_ByKey_Pad_Or_Click_Closes_And_Installs_Nothing()
    {
        bool installed = false;
        Func<UpdateRelease, IProgress<double>, Task> install = (_, _) => { installed = true; return Task.CompletedTask; };
        var input = new ActionInput(InputBindings.Defaults());

        var host = new Host();
        var s = Screen(host, install: install, found: Available);
        Press(s, input, GameAction.MenuDown);
        Assert.Equal(1, s.Cursor);
        Press(s, input, GameAction.Confirm);
        Assert.Equal(1, host.Pops);

        host = new Host();
        s = Screen(host, install: install, found: Available);
        Press(s, input, GameAction.Cancel);
        Assert.Equal(1, host.Pops);

        host = new Host();
        s = Screen(host, install: install, found: Available);
        input.Update(default, default, default, TimeSpan.Zero, _ => null);
        if (s.MapClick(new ScreenClick(40, 19 * 8 + 4, false)) is { } a) // LATER's row
            input.Inject(a);
        s.Update(input);
        Assert.Equal(1, host.Pops);
        Assert.False(installed);
    }

    [Fact]
    public void Screen_InstallFails_SaysSo_AndStaysOpen()
    {
        var host = new Host();
        var input = new ActionInput(InputBindings.Defaults());
        var s = Screen(host, install: (_, _) => Task.FromException(new IOException("disk full")), found: Available);
        Press(s, input, GameAction.Confirm);
        Settle(s, input, UpdateScreen.State.Failed);
        Assert.Equal(0, host.Pops);
        Assert.Equal(0, host.Quits);
    }

    [Fact]
    public void Notes_DropMarkdown_AndTheChangelogLink_AndWrapWithoutCutting()
    {
        Assert.Equal(["NEW", "", "- ONE THING", "- TWO"], UpdateScreen.Notes(Found.Notes));
        Assert.Equal(["SEE THE PAGE"], UpdateScreen.Notes("See [the page](https://x/y)"));
        var longLine = string.Join(' ', Enumerable.Repeat("word", 30));
        var lines = UpdateScreen.Notes(longLine);
        Assert.All(lines, l => Assert.True(l.Length <= 36));
        Assert.Equal(30, string.Join(' ', lines).Split(' ').Length);
    }

    [Fact]
    public void Screen_LongNotes_PageWithPgDn_AndBack()
    {
        var notes = string.Join("\n", Enumerable.Range(1, 25).Select(i => $"* line {i}"));
        var input = new ActionInput(InputBindings.Defaults());
        var s = Screen(new Host(), found: new(UpdateCheckOutcome.Available, Found with { Notes = notes }, Found.Version));
        Assert.Equal(0, s.Scroll);
        Press(s, input, GameAction.NextMember);
        Assert.Equal(10, s.Scroll);
        Press(s, input, GameAction.NextMember);
        Assert.Equal(15, s.Scroll); // the last page ends on the last line
        Press(s, input, GameAction.PreviousMember);
        Assert.Equal(5, s.Scroll);
    }

    // ---- the OPTIONS rows -------------------------------------------------------------------------------------------

    [Fact]
    public void CheckUpdates_IsOnByDefault_AndFlips()
    {
        var settings = new ClientSettings();
        Assert.True(settings.CheckUpdatesAtStart);
        var t = SettingToggle.CheckUpdates(settings, () => { });
        Assert.Equal("CHECK UPDATES AT START: ON", t.Row);
        t.Flip();
        Assert.False(settings.CheckUpdatesAtStart);
        Assert.Equal("CHECK UPDATES AT START: OFF", t.Row);
        Assert.True(ClientSettings.FromJson("{}").CheckUpdatesAtStart); // an older settings file: on
    }

    [Fact]
    public void UpdateNow_ShowsTheVersion_AndOpensTheScreen()
    {
        var host = new Host();
        IScreen? opened = null;
        var t = SettingToggle.UpdateNow((f, h) => opened = Screen((Host)h, isRelease: false));
        Assert.Equal("UPDATE NOW: V0.0.0-DEV", t.Row);
        Assert.NotNull(t.Opens);
        t.Opens!(Font(), host);
        Assert.IsType<UpdateScreen>(opened);
    }

    [Fact]
    public void AmigaFolder_TakesSilverBladesDisks()
    {
        // docs/re/sotsb-amiga-art.md: the program Secret, DISK1's SECRET.SLB and ALWAYS.TLB, DISK2's PIC.TLB.
        var amiga = Path.Combine(_dir, "sotsb-amiga");
        Directory.CreateDirectory(Path.Combine(amiga, "a", "DISK1"));
        Directory.CreateDirectory(Path.Combine(amiga, "b", "DISK2"));
        Assert.Equal("NO SECRET HERE", SettingToggle.LooksLikeSotsbAmiga(amiga));
        File.WriteAllText(Path.Combine(amiga, "a", "Secret"), "");
        Assert.Equal("NO SECRET.SLB HERE", SettingToggle.LooksLikeSotsbAmiga(amiga));
        File.WriteAllText(Path.Combine(amiga, "a", "DISK1", "SECRET.SLB"), "");
        File.WriteAllText(Path.Combine(amiga, "a", "DISK1", "ALWAYS.TLB"), "");
        Assert.Equal("NO PIC.TLB HERE", SettingToggle.LooksLikeSotsbAmiga(amiga));
        Assert.NotNull(SettingToggle.LooksLikeAmiga(amiga));
        File.WriteAllText(Path.Combine(amiga, "b", "DISK2", "PIC.TLB"), "");
        Assert.Null(SettingToggle.LooksLikeSotsbAmiga(amiga));
        Assert.Null(SettingToggle.LooksLikeAmiga(amiga));
        Assert.NotNull(SettingToggle.LooksLikeCotabAmiga(amiga));
    }

    // docs/re/sound.md section 12: the program, DISK1's SOUNDS.GLB and pod.mx.
    [Fact]
    public void AmigaFolder_TakesPoolsOfDarknessDisks()
    {
        var amiga = Path.Combine(_dir, "pod-amiga");
        Directory.CreateDirectory(Path.Combine(amiga, "a", "DISK1"));
        Assert.Equal("NO POOLS OF DARKNESS HERE", SettingToggle.LooksLikePodAmiga(amiga));
        File.WriteAllText(Path.Combine(amiga, "a", "Pools of Darkness"), "");
        Assert.Equal("NO SOUNDS.GLB HERE", SettingToggle.LooksLikePodAmiga(amiga));
        File.WriteAllText(Path.Combine(amiga, "a", "DISK1", "SOUNDS.GLB"), "");
        Assert.Equal("NO POD.MX HERE", SettingToggle.LooksLikePodAmiga(amiga));
        Assert.NotNull(SettingToggle.LooksLikeAmiga(amiga));
        File.WriteAllText(Path.Combine(amiga, "a", "DISK1", "pod.mx"), "");
        Assert.Null(SettingToggle.LooksLikePodAmiga(amiga));
        Assert.Null(SettingToggle.LooksLikeAmiga(amiga));
        Assert.Equal(GoldBox.Data.Games.GameProfiles.Pod.Id, GameLibraryScan.AmigaGame(amiga));
        // the Amiga program's dispatcher words (h0:20640): song k is word k + 13, effect e word e + 1
        Assert.Equal(14, GoldBox.Client.Audio.ClientAudio.PodAmigaSongWord(1));
        Assert.Equal(21, GoldBox.Client.Audio.ClientAudio.PodAmigaSongWord(8));
        Assert.Equal(3, GoldBox.Client.Audio.ClientAudio.PodAmigaEffectWord(2));
        Assert.Equal(13, GoldBox.Client.Audio.ClientAudio.PodAmigaEffectWord(12));
    }

    [Fact]
    public void AmigaFolder_RefusesAFolderWithoutTheDisks_AndSaysNextStartOnceChanged()
    {
        var amiga = Path.Combine(_dir, "amiga");
        Directory.CreateDirectory(Path.Combine(amiga, "disk2"));
        Assert.NotNull(SettingToggle.LooksLikeAmiga(amiga));
        File.WriteAllText(Path.Combine(amiga, "program"), "");
        Assert.NotNull(SettingToggle.LooksLikeAmiga(amiga)); // no pic.dax yet
        File.WriteAllText(Path.Combine(amiga, "disk2", "PIC.DAX"), "");
        Assert.Null(SettingToggle.LooksLikeAmiga(amiga));

        var settings = new ClientSettings { CurrentGame = "por" };
        var t = SettingToggle.AmigaFolder(settings, running: null, () => { });
        Assert.Equal("AMIGA FOLDER: NONE", t.Row);
        settings.CurrentAmigaDirectory = amiga; // the running game's library entry
        Assert.EndsWith("(NEXT START)", t.Row);
        Assert.Equal("AMIGA FOLDER: NONE", SettingToggle.AmigaFolder(new ClientSettings(), running: null, () => { }).Row);
    }
}

using GoldBox.Client.Play;
using GoldBox.Core.Doors;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Qol;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Por;
using Xunit.Abstractions;

namespace GoldBox.Client.Tests;

/// <summary>
/// Cover walks of every stitched area (docs/automap.md "Cover walks", s189): <see cref="AutomapCover"/> walks the real
/// area loop from the fixture saves until nothing is left to try, and the big map's squares stood on must be every
/// square <c>tools/scripts/sotsb_stitch_check.py cover</c> (SotSB) or the offline walk of s170 / s171 (Curse) finds.
/// With <c>GOLDBOX_AUTOMAP_COVER_OUT</c> set, each walk also writes its EXPORT PNG (the Client's own,
/// <see cref="AutomapSession.ExportStitched"/>, MAP EVERYWHERE on) as <c>area-KEY.png</c> and an engine save
/// <c>area-KEY.json</c> holding the walked automap, which the Client loads (<c>--save</c>) to export the same picture.
/// Needs GOLDBOX_SOTSB_DIR / GOLDBOX_COTAB_DIR and tests/fixtures-private.
/// </summary>
public class StitchedAutomapCoverTests(ITestOutputHelper output)
{
    private static string? SotsbFixtures =>
        CotabData.Fixtures is { } c && Path.Combine(c, "..", "sotsb", "dosbox-v1.3") is var s && Directory.Exists(s) ? s : null;

    public sealed class SotsbCoverTheoryAttribute : TheoryAttribute
    {
        public SotsbCoverTheoryAttribute()
        {
            if (!SotsbData.Present || SotsbFixtures is null)
                Skip = SotsbData.SkipReason + " and tests/fixtures-private/sotsb/dosbox-v1.3";
        }
    }

    public sealed class CotabCoverTheoryAttribute : TheoryAttribute
    {
        public CotabCoverTheoryAttribute()
        {
            if (!CotabData.Present)
                Skip = "needs GOLDBOX_COTAB_DIR and tests/fixtures-private/cotab";
        }
    }

    private sealed class NoUi : IAreaUi
    {
        public DoorAction? ChooseDoorAction(DoorBarrier barrier, IReadOnlyList<DoorAction> choices) => null;
        public void Bump() { }
        public void Hold(TimeSpan time) { }
        public void Message(AreaMessage message) { }
        public bool Camp() => false;
    }

    private static readonly string? Out = Environment.GetEnvironmentVariable("GOLDBOX_AUTOMAP_COVER_OUT") is { Length: > 0 } o ? o : null;

    private static AutomapSession Session(QolSaveSections qol) =>
        new(new ClientSettings { Automap = true, AutomapEverywhere = true, AutomapExportFolder = Out ?? Path.GetTempPath() }, qol, () => { });

    /// <summary>SotSB areas: key, the entries (fixture folder/slot, lift menu answer, keys after the entry, cells), the
    /// big squares stood on: the cover model's (`sotsb_stitch_check.py cover`, from the same entries), except blocks 32
    /// and 81 (no model: this walk's count, s189; block 32 1375 with the real arrivals from block 80 and the mines,
    /// s190) and level 8 (the model's 503 less the five squares past 10,2 E at
    /// 34,31, where block 50 always sends the party to level 9's teleport square). Block 80's walk goes through the
    /// remorhaz's push-back (L8D09 keeps the pair a square off; the automap's anchor corrects it, s190). Cells: $4C85 = 1 the ring of Tyr (the lizard men's
    /// barricade, level 6, and Oswulf's tomb, level 8), $4C86 = 1 the staff of Oswulf (block 82's castle gate).</summary>
    public static TheoryData<int, string, int> SotsbAreas => new()
    {
        { 80, "saves-stitch2/E;saves-stitch/C::U", 819 },
        { 81, "saves-stitch/C", 246 },
        { 82, "saves-stitch/G:::4C86=1", 416 },
        { 32, "saves-stitch/J;saves-stitch3/H::U;saves-stitch3/I:0+1", 1375 },
        { 49001, "saves-stitch/F:2", 499 },
        { 49002, "saves-stitch/F:3", 499 },
        { 49003, "saves-stitch/F:4", 489 },
        { 49004, "saves-stitch/F:5", 493 },
        { 50005, "saves-stitch/D:6", 499 },
        { 50006, "saves-stitch/D:7::4C85=1", 503 },
        { 50007, "saves-stitch/D:8", 477 },
        { 50008, "saves-stitch/D:9::4C85=1", 498 },
        { 51009, "saves-stitch/E:10", 400 },
        { 51010, "saves-stitch/D:11;saves-stitch2/D::U", 284 },
        { 51000, "saves-stitch/F:1;saves-stitch2/C::U", 26 },
    };

    [SotsbCoverTheory]
    [MemberData(nameof(SotsbAreas))]
    public void Sotsb_area_walked_whole(int area, string entries, int model)
    {
        var content = new GoldBox.Data.Games.SotsbGameDirectory(SotsbData.Dir!);
        var art = PorViewArt.Load(content);
        var qol = new QolSaveSections();
        var session = Session(qol);
        var cover = new AutomapCover((host, combat, e) =>
        {
            var g = PorGame.LoadSotsbSave(content, art, e.Save, new PorPlayer(host, new ScriptedEncounterUi(), combat, new NoUi()), 1);
            g.RunSotsbBegin();
            e.Prepare?.Invoke(g);
            return g;
        }, session, 0x4C05, 0x4C6B, 0x4C69) { Trace = Traced(area), Hardy = true };
        var list = Entries(SotsbFixtures!, entries);
        if (area == 32)
            // Block 32's entries 5, 6 and 13 (its init's tables $9D8B–$9DE5 by $4C4C), which entry 0's walk never reaches:
            // save J, then the init run again as after another script's NEWECL ($4BF2 = 35, no rule of the init's; the
            // init exits at once when $4BF2 = 32) with $4C4C = the entry, and $4BF2 = 32 put back as the switch does. Its
            // other entries are squares entry 0's walk stands on with the table's pair and turn 0, except entry 9.
            list.AddRange(new[] { 5, 6, 13 }.Select(k => list[0] with
            {
                Prepare = g =>
                {
                    GoldBox.Data.Module.Sotsb.SotsbSaveGame.Store(g.Memory, 0x4BF2, 35);
                    g.Memory.Write(0x4C4C, (byte)k);
                    g.Vm.RunVector(g.Vm.Profile.InitVector);
                    GoldBox.Data.Module.Sotsb.SotsbSaveGame.Store(g.Memory, 0x4BF2, 32);
                },
            }));
        var r = cover.Walk(area, list);
        Report(r, model);
        Write(session, qol, cover.Game!, r, g =>
        {
            var files = g.SaveSotsb('A');
            return GoldBox.Data.Module.Sotsb.SotsbEngineSave.FromOriginal(files.Savgam, files.Read, PorEngineSave.Identity(g.Content),
                new SourceRef { Container = files.SaveName });
        });
        Assert.True(r.Complete, "the walk stopped before everything was tried");
        Assert.Equal(model, r.Visited);
    }

    /// <summary>Curse's areas: key, entries (fixture slots in cotab/stitched), the squares stood on: the offline walks'
    /// (s170, `cotab_block53_check.py cover … --no-dest0`), except block 53 part 2 level 2 (the model's 181 less four
    /// squares past 11,10 W, which leaves the caves for script 80) and block 69 part 1 (its two pieces fold; this walk's
    /// count, s189). Doors to destination 0 are left out (<see cref="AutomapCover.Avoid"/>).</summary>
    public static TheoryData<int, string, int> CotabAreas => new()
    {
        { 21000, "B", 187 },
        { 21001, "D", 181 },
        { 69000, "G;F", 153 },
        { 69001, "K", 115 },
        { 53010, "N", 112 },
        { 53011, "P", 177 },
    };

    [CotabCoverTheory]
    [MemberData(nameof(CotabAreas))]
    public void Cotab_area_walked_whole(int area, string entries, int model)
    {
        var dir = CotabData.Dir!;
        var program = GoldBox.Characters.CotabProgram.Open(dir);
        var content = new GoldBox.Data.Games.CotabGameDirectory(dir);
        var art = PorViewArt.Load(content);
        var qol = new QolSaveSections();
        var session = Session(qol);
        var cover = new AutomapCover((host, combat, e) =>
            PorGame.FromCotabSave(content, art, e.Save, new PorPlayer(host, new ScriptedEncounterUi(), combat, new NoUi(),
                ConfigureVm: vm => GoldBox.Characters.CotabVmHooks.Attach(vm, program, faithful: true)), 1),
            session, 0x4C05, 0x4C07, 0x4C08)
        {
            // Destination 0 (block 69 part 1, block 53 part 2 level 2): a door onto square 0,0, whose piece leads only
            // back into itself while the pair runs on (docs/automap.md "Curse's stitched areas"): left out.
            Avoid = area is 69000 or 53011 ? (from, to) => to == (0, 0) && Math.Abs(from.X - to.X) + Math.Abs(from.Y - to.Y) > 1 : null,
            FoldLimit = 4,
        };
        var r = cover.Walk(area, Entries(Path.Combine(CotabData.Fixtures!, "stitched"), entries, cotab: true));
        Report(r, model);
        Write(session, qol, cover.Game!, r, g =>
        {
            var files = g.SaveCotab('A', 2);
            return GoldBox.Data.Module.Cotab.CotabEngineSave.FromOriginal(files.Savgam, files.Read, PorEngineSave.Identity(g.Content),
                g.Content.LoadBlock, new SourceRef { Container = files.SaveName });
        });
        Assert.True(r.Complete, "the walk stopped before everything was tried");
        Assert.Equal(model, r.Visited);
    }

    /// <summary>Debug: GOLDBOX_AUTOMAP_COVER_TRACE = an area key writes area-KEY-trace.txt (each command's new squares).</summary>
    private static Action<string>? Traced(int area)
    {
        if (Out is null || Environment.GetEnvironmentVariable("GOLDBOX_AUTOMAP_COVER_TRACE") != area.ToString(System.Globalization.CultureInfo.InvariantCulture))
            return null;
        var path = Path.Combine(Out, $"area-{area}-trace.txt");
        File.WriteAllText(path, "");
        return line => File.AppendAllText(path, line + "\n");
    }

    [SotsbCoverTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void An_engine_save_gives_its_automap_back_on_load(bool cotab)
    {
        // s189: Curse's and SotSB's loads reset every QoL section ("no QoL sections in a SotSB save"), though the Client
        // writes them into every engine save: a Load lost the automap, notes included. Walk a small area, save, load.
        if (cotab && !CotabData.Present)
            return;
        string dir = cotab ? CotabData.Dir! : SotsbData.Dir!;
        int area = cotab ? 21001 : 51000;
        var content = cotab ? (GoldBox.Data.Games.IGameContent)new GoldBox.Data.Games.CotabGameDirectory(dir)
            : new GoldBox.Data.Games.SotsbGameDirectory(dir);
        var art = PorViewArt.Load(content);
        var program = cotab ? GoldBox.Characters.CotabProgram.Open(dir) : null;
        PorPlayer Player(ScriptedEclHost host, RecordingCombatRunner combat, QolSaveSections? qol = null) =>
            new(host, new ScriptedEncounterUi(), combat, new NoUi(), Qol: qol,
                ConfigureVm: program is null ? null : vm => GoldBox.Characters.CotabVmHooks.Attach(vm, program, faithful: true));
        PorGame Open(PorPlayer player, string save)
        {
            if (cotab)
                return PorGame.FromCotabSave(content, art, save, player, 1);
            var g = PorGame.LoadSotsbSave(content, art, save, player, 1);
            g.RunSotsbBegin();
            return g;
        }
        var qol = new QolSaveSections();
        var session = Session(qol);
        var cover = new AutomapCover((h, c, e) => Open(Player(h, c), e.Save), session, 0x4C05, 0x4C6B, 0x4C69, 0x4C07, 0x4C08);
        var walked = cover.Walk(area, cotab
            ? Entries(Path.Combine(CotabData.Fixtures!, "stitched"), "D", cotab: true)
            : Entries(SotsbFixtures!, "saves-stitch/F:1"));
        session.State.SetStitchedNote(area, session.Tracker.StitchedParty!.Value.X, session.Tracker.StitchedParty.Value.Y, "HI", "A NOTE");
        var doc = qol.Attach(cotab
            ? GoldBox.Data.Module.Cotab.CotabEngineSave.FromOriginal(cover.Game!.SaveCotab('A', 2) is var cf ? cf.Savgam : null!, cf.Read,
                PorEngineSave.Identity(content), content.LoadBlock, new SourceRef { Container = cf.SaveName })
            : GoldBox.Data.Module.Sotsb.SotsbEngineSave.FromOriginal(cover.Game!.SaveSotsb('A') is var sf ? sf.Savgam : null!, sf.Read,
                PorEngineSave.Identity(content), new SourceRef { Container = sf.SaveName }));
        var tmp = Path.Combine(Path.GetTempPath(), $"goldbox-cover-{Guid.NewGuid():N}.json");
        try
        {
            PorEngineSave.Write(tmp, doc);
            var qol2 = new QolSaveSections();
            var session2 = Session(qol2);
            var loaded = Open(Player(new ScriptedEclHost(), new RecordingCombatRunner(), qol2), tmp);
            session2.Attach(loaded); // a game a Load just gave its section keeps it
            var r = session2.State.Stitched(area);
            Assert.NotNull(r);
            int n = 0;
            for (int y = 0; y < AutomapStitchedRecord.Size; y++)
                for (int x = 0; x < AutomapStitchedRecord.Size; x++)
                    n += r!.Visited(x, y) ? 1 : 0;
            Assert.Equal(walked.Visited, n);
            Assert.Single(r!.Notes);
            // An original save has no sections: the automap starts empty.
            _ = Open(Player(new ScriptedEclHost(), new RecordingCombatRunner(), qol2),
                cotab ? Path.Combine(CotabData.Fixtures!, "stitched", "SAVGAMD.DAT") : Path.Combine(SotsbFixtures!, "saves-stitch", "SAVGAMF.DAT"));
            Assert.Null(session2.State.Stitched(area));
        }
        finally
        {
            File.Delete(tmp);
        }
    }

    /// <summary>"folder/slot:menu:keys:CELL=value,…;…" (SotSB; cells in hex) or "slot;…" (Curse).</summary>
    private static List<AutomapCover.Entry> Entries(string root, string spec, bool cotab = false) =>
        [.. spec.Split(';').Select(e =>
        {
            var p = e.Split(':');
            string save = cotab ? Path.Combine(root, $"SAVGAM{p[0]}.DAT")
                : Path.Combine(root, Path.GetDirectoryName(p[0])!, $"SAVGAM{Path.GetFileName(p[0])}.DAT");
            IReadOnlyList<ushort>? menu = p.Length > 1 && p[1].Length > 0 ? [.. p[1].Split('+').Select(ushort.Parse)] : null;
            var cells = p.Length > 3
                ? p[3].Split(',').Select(c => c.Split('=')).Select(c => (Convert.ToUInt16(c[0], 16), byte.Parse(c[1]))).ToList()
                : null;
            return new AutomapCover.Entry(save, menu, p.Length > 2 ? p[2] : "", cells);
        })];

    private void Report(AutomapCover.Result r, int model)
    {
        output.WriteLine($"area {r.Area}: stood on {r.Visited} (model {model}), seen {r.Seen}, states {r.States}, " +
                         $"commands {r.Commands}, loads {r.Reloads}, complete {r.Complete}");
        foreach (var l in r.Log.Take(60))
            output.WriteLine("  " + l);
        foreach (var c in r.FaceChanges.Take(40))
            output.WriteLine("  faces " + c);
    }

    private static void Write(AutomapSession session, QolSaveSections qol, PorGame g, AutomapCover.Result r,
        Func<PorGame, EngineSaveDocument> snapshot)
    {
        if (Out is null)
            return;
        int area = r.Area;
        var png = session.ExportStitched(g, area);
        File.Move(png, Path.Combine(Out, $"area-{area}.png"), overwrite: true);
        PorEngineSave.Write(Path.Combine(Out, $"area-{area}.json"), qol.Attach(snapshot(g)));
        var rec = session.State.Stitched(area)!;
        var lines = new List<string>
        {
            $"area {area}: stood on {r.Visited}, seen {r.Seen}, states {r.States}, commands {r.Commands}, loads {r.Reloads}, complete {r.Complete}",
            $"party {session.Tracker.StitchedParty} square {g.Memory.Position.X},{g.Memory.Position.Y},{g.Memory.Position.Facing} script {g.Vm.CurrentScript}",
        };
        for (int y = 0; y < AutomapStitchedRecord.Size; y++)
            for (int x = 0; x < AutomapStitchedRecord.Size; x++)
                if (rec.Visited(x, y))
                    lines.Add($"v {x},{y}");
        lines.AddRange(r.Log.Select(l => "log " + l));
        lines.AddRange(r.FaceChanges.Select(l => "faces " + l));
        File.WriteAllLines(Path.Combine(Out, $"area-{area}.txt"), lines);
    }
}

using GoldBox.Characters;
using GoldBox.Core.Game;
using GoldBox.Data.Module.Pod;

namespace GoldBox.Core.Tests;

/// <summary>
/// The character manager's PoD format (<see cref="PodCharacterCodec"/>, <see cref="PodCharacterFiles"/>: the member
/// files writer PoD <c>tpov_006e:0ad8</c>, the loader PoD <c>tpov_006e:10ba</c>'s save branch) and its SotSB → PoD
/// transfer (<see cref="Transfers.SotsbToPod"/>, PoD's import <c>tpov_006e:10ba</c>; docs/re/pod-characters.md).
/// </summary>
public class PodCharacterTests
{
    private static string? Dir(string v)
    {
        var d = Environment.GetEnvironmentVariable(v);
        return string.IsNullOrWhiteSpace(d) || !Directory.Exists(d) ? null : d;
    }

    public sealed class PodDataFactAttribute : FactAttribute
    {
        public PodDataFactAttribute()
        {
            if (Dir("GOLDBOX_POD_DIR") is null)
                Skip = "needs GOLDBOX_POD_DIR";
        }
    }

    public sealed class SotsbDataFactAttribute : FactAttribute
    {
        public SotsbDataFactAttribute()
        {
            if (Dir("GOLDBOX_SOTSB_DIR") is null)
                Skip = "needs GOLDBOX_SOTSB_DIR";
        }
    }

    [Fact]
    public void Pod_codec_decode_then_encode_gives_the_record_back()
    {
        var rng = new Random(176);
        var codec = new PodCharacterCodec();
        for (int n = 0; n < 200; n++)
        {
            var r = new byte[PodCharacterCodec.RecordSize];
            rng.NextBytes(r);
            r[0] = (byte)rng.Next(0, 16);
            r[0xAE] = (byte)rng.Next(0, 17);
            var items = Enumerable.Range(0, rng.Next(0, 3)).Select(_ => { var it = new byte[0x3F]; rng.NextBytes(it); return it; }).ToList();
            r[0x1A6] = (byte)items.Count;
            var effects = Enumerable.Range(0, rng.Next(0, 3)).Select(_ => { var e = new byte[9]; rng.NextBytes(e); return e; }).ToList();
            var back = codec.Encode(codec.Decode(new NativeCharacter(r, items, effects)));
            Assert.Equal(r, back.Record);
            Assert.Equal(items.Count, back.Items.Count);
            for (int i = 0; i < items.Count; i++)
                Assert.Equal(items[i], back.Items[i]);
            Assert.Equal(effects.Count, back.Effects.Count);
            for (int i = 0; i < effects.Count; i++)
                Assert.Equal(effects[i], back.Effects[i]);
        }
    }

    [Fact]
    public void Pod_codec_edits_land_on_pods_offsets()
    {
        var codec = new PodCharacterCodec();
        var doc = codec.Decode(new NativeCharacter(PodCharacterCodec.Template(), [], []));
        doc = doc with
        {
            Name = "ALIAS", Race = "human", Experience = 123456, Age = 30,
            Money = new SortedDictionary<string, int> { ["platinum"] = 200, ["gems"] = 3, ["jewelry"] = 1 },
            HitPoints = new HitPoints { Max = 40, Current = 35, Rolled = 38 },
        };
        var r = codec.Encode(doc).Record;
        Assert.Equal(5, r[0xAD]);
        Assert.Equal(123456u, BitConverter.ToUInt32(r, 0x172));
        Assert.Equal(200, BitConverter.ToUInt16(r, 0x14B));
        Assert.Equal(3, BitConverter.ToUInt16(r, 0x14D));
        Assert.Equal(1, BitConverter.ToUInt16(r, 0x14F));
        Assert.Equal(30, BitConverter.ToUInt16(r, 0xB0));
        Assert.Equal((40, 35, 38), (r[0xB2], r[0x1FC], r[0x17C]));
        Assert.Equal("ALIAS", codec.Decode(new NativeCharacter(r, [], [])).Name);
    }

    /// <summary>The shipped party: <c>SAVGAMA.PTY</c> lists CHRDATA1..6; every member's files decode and write back
    /// byte for byte through the member files writer (PoD <c>tpov_006e:0ad8</c>: no <c>.EFX</c> for a member without
    /// effects).</summary>
    [PodDataFact]
    public void Pod_shipped_party_reads_and_writes_back_byte_for_byte()
    {
        var dir = Dir("GOLDBOX_POD_DIR")!;
        var pty = PorCharacterFiles.Find(dir, "SAVGAMA.PTY")!;
        var party = CharacterImport.Read(pty);
        Assert.Equal(6, party.Count);
        Assert.Contains(party, c => c.Name == "BINKY" && c.HitPoints.Max == 89);
        Assert.All(party, c => Assert.Equal(200, c.Money["platinum"]));
        var codec = new PodCharacterCodec();
        var tmp = GoldBox.Core.Tests.Support.TestTemp.Track(Path.Combine(Path.GetTempPath(), "goldbox-tests", "pod-chars-" + Guid.NewGuid().ToString("N")[..8]));
        try
        {
            for (int n = 1; n <= 6; n++)
            {
                var stem = $"CHRDATA{n}";
                var native = PodCharacterFiles.Read(PorCharacterFiles.Find(dir, stem + ".SAV")!);
                Assert.Equal(native.Record[0x1A6], native.Items.Count);
                var back = codec.Encode(codec.Decode(native));
                PodCharacterFiles.Write(tmp, stem, back);
                foreach (var ext in (string[])[".SAV", ".THG", ".EFX"])
                {
                    var orig = PorCharacterFiles.Find(dir, stem + ext);
                    var mine = Path.Combine(tmp, stem + ext);
                    Assert.Equal(orig is not null, File.Exists(mine));
                    if (orig is not null)
                        Assert.Equal(File.ReadAllBytes(orig), File.ReadAllBytes(mine));
                }
            }
        }
        finally
        {
            if (Directory.Exists(tmp))
                Directory.Delete(tmp, true);
        }
    }

    /// <summary>SotSB's shipped party moved to PoD by the manager equals PoD's import (PoD <c>tpov_006e:10ba</c>).</summary>
    [SotsbDataFact]
    public void Pod_sotsb_shipped_characters_move_as_pods_add_takes_them()
    {
        var dir = Dir("GOLDBOX_SOTSB_DIR")!;
        for (int n = 1; n <= 6; n++)
        {
            var sav = PorCharacterFiles.Find(dir, $"CHRDATA{n}.SAV")!;
            var sotsb = CharacterImport.Read(sav).Single();
            Assert.Equal(SotsbCharacterCodec.FormatId, sotsb.Native!.Format);
            var result = Transfers.Apply(sotsb, PodCharacterCodec.FormatId);
            var after = result.Character;
            var (who, stf, sfx) = PodCharacterFiles.ReadSotsbFiles(sav);
            var want = PodSotsbImport.Import(who, stf, sfx);
            Assert.Equal(want.Record, after.Native!.Record);
            Assert.Equal(want.Effects.Count, after.Effects.Count);
            Assert.Equal(sotsb.Name, after.Name);
            Assert.Equal(sotsb.Experience, after.Experience);
            Assert.Equal(sotsb.Classes.Select(c => (c.Class, c.Level)), after.Classes.Select(c => (c.Class, c.Level)));
            Assert.Equal(sotsb.Race, after.Race);
            Assert.Equal(sotsb.Money["platinum"], after.Money["platinum"]);
        }
    }

    /// <summary>PoD's Load Saved Game > SECRET (PoD <c>tpov_006e:203e</c>, DS:AE83 = 0) on SotSB's shipped slot A: its six
    /// members imported (none is an NPC), the stems from byte 0x1414.</summary>
    [SotsbDataFact]
    public void Pod_load_tpov_006e_203e_takes_a_sotsb_save_games_party()
    {
        var dir = Dir("GOLDBOX_SOTSB_DIR")!;
        var dat = PorCharacterFiles.Find(dir, "SAVGAMA.DAT")!;
        Assert.Equal(6, File.ReadAllBytes(dat)[PodSotsbImport.SotsbSaveMemberCount]);
        var party = PodSotsbTransfer.FromSotsbSaveGame(dat);
        Assert.Equal(6, party.Count);
        for (int n = 1; n <= 6; n++)
        {
            var (who, stf, sfx) = PodCharacterFiles.ReadSotsbFiles(PorCharacterFiles.Find(dir, $"CHRDATA{n}.SAV")!);
            Assert.Equal(PodSotsbImport.Import(who, stf, sfx).Record, party[n - 1].Record);
        }
        var npc = PodSotsbImport.Import(new byte[0x1B7], null, null);
        npc.Record[0x147] = 0x80;
        Assert.True(PodSotsbImport.LoadDrops(npc));
    }

    [Fact]
    public void Pod_roster_writer_tpov_006e_0ad8_names_the_record_pc()
    {
        var tmp = GoldBox.Core.Tests.Support.TestTemp.Track(Path.Combine(Path.GetTempPath(), "goldbox-tests", "pod-roster-" + Guid.NewGuid().ToString("N")[..8]));
        try
        {
            var r = PodCharacterCodec.Template();
            "Guy de Valois"u8.ToArray().CopyTo(r, 1);
            r[0] = 13;
            var path = PodCharacterFiles.Write(tmp, "", new NativeCharacter(r, [new byte[0x3F]], []));
            Assert.Equal("GUYDEVAL.PC", Path.GetFileName(path));
            Assert.True(File.Exists(Path.Combine(tmp, "GUYDEVAL.THG")));
            Assert.False(File.Exists(Path.Combine(tmp, "GUYDEVAL.EFX")));
            Assert.Equal("Guy de Valois", CharacterImport.Read(path).Single().Name);
        }
        finally
        {
            if (Directory.Exists(tmp))
                Directory.Delete(tmp, true);
        }
    }
}

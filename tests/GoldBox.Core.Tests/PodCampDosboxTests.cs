using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's camp against DOSBox-X (s176, private fixture tests/fixtures-private/pod/dosbox-v1.10/saves/camp_rest_fix;
/// recipe in its README): slot B saved in camp on the overland (two pending spells each for DOMINIC and ABAGAIL,
/// GUY DE VALOIS at 100 of 116 HP, DOMINIC at 90 of 98), the camp Rest run (the rest-time line read 00:04:45), slot C
/// saved, FIX run, slot D saved. The Core runs the same from B and is compared with C and D: every record byte (but
/// the far pointers) and the global area (the clock).
/// <para>PoD routines checked here, one per line: PoD tpov_006b:07c0 rest for preparation; PoD tpov_006b:0000
/// preparation time; PoD tpov_00b2:0b81 rest loop; PoD tpov_00b2:07c4 memorise step; PoD tpov_006b:26f2 FIX;
/// PoD tpov_00b2:02e7 clock.</para>
/// </summary>
public class PodCampDosboxTests
{
    private static string? Dir(string rel)
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", rel);
            if (Directory.Exists(p) || File.Exists(p))
                return p;
        }
        return null;
    }

    private static readonly string? Saves = Dir(Path.Combine("fixtures-private", "pod", "dosbox-v1.10", "saves", "camp_rest_fix"));
    private static readonly string? Saves2 = Dir(Path.Combine("fixtures-private", "pod", "dosbox-v1.10", "saves", "camp_memorize_fix"));
    private static readonly string? Table = Dir(Path.Combine("fixtures-private", "pod", "program-v1.10", "camp_magic.json"));

    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (Saves is null || Saves2 is null || Table is null)
                Skip = "needs the private fixtures saves/camp_rest_fix, saves/camp_memorize_fix and camp_magic.json";
        }
    }

    private sealed class QuietUi : ICampRestUi
    {
        public bool ChooseRestTime(RestTimeMenu menu) => true;
        public bool StopAsked() => false;
        public void ShowRestTime() { }
        public void PartyHealed(bool anyone) { }
        public void Memorised(EclCharacter c, int spell) { }
        public void Scribed(EclCharacter c, int spell) { }
        public void Interrupted() { }
    }

    private static (EclMemory, EclParty) Load(char slot, string? dir = null)
    {
        var saves = dir ?? Saves!;
        var m = new EclMemory(profile: EclProfiles.Pod110);
        var pty = File.ReadAllBytes(Path.Combine(saves, $"SAVGAM{slot}.PTY"));
        pty.AsSpan(0, 1024).CopyTo(m.PodGlobals);
        var party = new EclParty();
        for (int n = 1; n <= 6; n++)
        {
            var c = new EclCharacter(File.ReadAllBytes(Path.Combine(saves, $"CHRDAT{slot}{n}.SAV")), 0x1FE);
            var thg = Path.Combine(saves, $"CHRDAT{slot}{n}.THG");
            if (File.Exists(thg))
                foreach (var it in File.ReadAllBytes(thg).Chunk(EclCharacter.ItemRecordSize))
                    c.Items.Add(it);
            var efx = Path.Combine(saves, $"CHRDAT{slot}{n}.EFX");
            if (File.Exists(efx))
                foreach (var e in File.ReadAllBytes(efx).Chunk(EclCharacter.EffectRecordSize))
                    c.Effects.Add(e);
            party.Members.Add(c);
        }
        party.CurrentIndex = 0;
        m.Party = party;
        m.GameMode = 2;
        return (m, party);
    }

    private static readonly int[] Pointers = [.. Enumerable.Range(0x143, 4), .. Enumerable.Range(0x1A7, 16),
        .. Enumerable.Range(0x1CF, 12), .. Enumerable.Range(0x1E3, 4)];

    private static List<string> Compare(EclMemory m, EclParty party, char slot, string? dir = null)
    {
        var (wm, wp) = Load(slot, dir);
        var d = new List<string>();
        for (int i = 0; i < 1024; i++)
            if (wm.PodGlobals[i] != m.PodGlobals[i])
                d.Add($"global ${i + 1:X4}: want {wm.PodGlobals[i]} got {m.PodGlobals[i]}");
        for (int n = 0; n < 6; n++)
            for (int i = 0; i < 0x1FE; i++)
                if (!Pointers.Contains(i) && wp.Members[n].Record[i] != party.Members[n].Record[i])
                    d.Add($"m{n + 1} {i:X}: want {wp.Members[n].Record[i]} got {party.Members[n].Record[i]}");
        for (int n = 0; n < 6; n++)
        {
            string Fx(EclCharacter c) => string.Join(";", c.Effects.Select(e => Convert.ToHexString(e, 0, 5)));
            if (Fx(wp.Members[n]) != Fx(party.Members[n]))
                d.Add($"m{n + 1} effects: want {Fx(wp.Members[n])} got {Fx(party.Members[n])}");
        }
        return d;
    }

    public sealed class FixtureTheoryAttribute : TheoryAttribute
    {
        public FixtureTheoryAttribute()
        {
            if (Saves is null || Table is null)
                Skip = "needs the private fixtures saves/camp_rest_fix and camp_magic.json";
        }
    }

    [FixtureTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Camp_rest_and_fix_match_DOSBox_PoD_tpov_006b_07c0_and_26f2(bool lowestDice)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Table!));
        var levels = doc.RootElement.GetProperty("levels").EnumerateArray().Select(x => x.GetInt32()).ToArray();
        var classes = doc.RootElement.GetProperty("classes").EnumerateArray().Select(x => x.GetInt32()).ToArray();
        var (m, party) = Load('B');
        var state = new CampState();
        var rest = new PodCampRest(m, state, id => levels[id])
        {
            Readable = PodScrolls.Readable,
            SpendScroll = PodScrolls.Spend,
            ChooseRestTime = _ => true, // Rest picked at once (the line showed 00:04:45)
            Heal = c =>
            {
                c.Record[0x1FC] = (byte)Math.Min(c.Record[0x1FC] + 1, c.Record[0xB2]);
                return true;
            },
        };
        var magic = new PodCampMagic(id => classes[id], id => levels[id]) { Readable = PodScrolls.Readable };
        Assert.Equal(4 * 60 + 45, party.Members.Max(magic.PrepMinutes));
        foreach (var c in party.Members)
            c.Record[PodCampMagic.PrepHours] = 0; // PrepMinutes set it; the rest sets it again
        Assert.False(magic.RestForPreparation(rest, new QuietUi()));
        var dc = Compare(m, party, 'C');
        Assert.True(dc.Count == 0, "rest: " + string.Join("; ", dc.Take(10)));

        var said = new List<string>();
        var fix = new PodCampFix(rest)
        {
            HealHp = (c, k) =>
            {
                c.Record[0x1FC] = (byte)Math.Min(c.Record[0x1FC] + k, c.Record[0xB2]);
                return true;
            },
            Dice = (count, sides) => lowestDice ? count : count * sides, // the emulator's rolls are unknown: both ends
            Said = (c, msg) => said.Add($"{party.Members.IndexOf(c) + 1} {msg}"),
            Current = () => party.Current,
        };
        Assert.False(fix.Run(new QuietUi()));
        var dd = Compare(m, party, 'D');
        Assert.True(dd.Count == 0, "fix: " + string.Join("; ", dd.Take(10)) + " | said " + string.Join(", ", said));
        // an HP-only FIX says nothing (its texts are the cures'); the 25 frames/s capture showed no message either
        Assert.Empty(said);
    }

    private sealed class MemorizeUi : IPodMagicUi
    {
        private readonly Queue<(int, int, int, bool)> _lists = new([(5, 5, 0, false), (1, 2, 1, true), (1, 2, 1, true),
            (1, 2, 0, true), (5, 5, 1, true)]);

        public (int Spell, bool More) List(int mode, int action, ref int index)
        {
            var (wantMode, wantAction, spell, more) = _lists.Dequeue();
            Assert.Equal((wantMode, wantAction), (mode, action));
            if (more)
                index = 0;
            return (spell, more);
        }

        public void ClearWindow() { }
        public void Cast(int spell) => throw new InvalidOperationException();
        public void MemberMessage(EclCharacter c, int text) => throw new InvalidOperationException($"message {text:X}");
        public void Message(int text) => throw new InvalidOperationException($"message {text:X}");
        public bool AskNo() => throw new InvalidOperationException();
        public void Redraw() { }
        public void SlotTable(IReadOnlyList<PodSlotRow> rows) => Slots.Add(string.Join(" ", rows[0].Cells));
        public void DisplayList(IReadOnlyList<PodDisplayEntry> entries) { }
        public List<string> Slots { get; } = [];
    }

    /// <summary>
    /// The second run (saves/camp_memorize_fix): slot A with DOMINIC's two Cure Light Wounds bytes cleared and at 90 HP,
    /// GUY DE VALOIS at 100 HP and blind (an effect 0x21 added to CHRDATA2.EFX); in camp with DOMINIC current: Save B,
    /// Magic > Memorize, Bless picked twice (the slot table read 2 0 0 0 0 0, then 1 ...), the list left, Keep, Save C,
    /// Fix, Save D. A 25 frames/s capture showed "DOMINIC REGAINS SIGHT" twice: the program's FIX names and cures the
    /// current character (lane G's original bug), so the Core runs FIX as the program (AsProgram).
    /// PoD tpov_006b:0920 Memorize; PoD tpov_006b:05c9 slot table; PoD tpov_006b:26f2 FIX.
    /// </summary>
    [FixtureTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Memorize_and_fix_match_DOSBox_PoD_tpov_006b_0920_and_26f2(bool lowestDice)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Table!));
        var levels = doc.RootElement.GetProperty("levels").EnumerateArray().Select(x => x.GetInt32()).ToArray();
        var classes = doc.RootElement.GetProperty("classes").EnumerateArray().Select(x => x.GetInt32()).ToArray();
        var (m, party) = Load('B', Saves2);
        party.CurrentIndex = 3;
        var magic = new PodCampMagic(id => classes[id], id => levels[id]) { Readable = PodScrolls.Readable };
        var ui = new MemorizeUi();
        new PodCampSpells(m, magic, ui) { Check = a => PodCampCheck.Allowed(m, party.Current!, a, out _) }.RunMemorize();
        Assert.Equal(["2 0 0 0 0 0      ", "1 0 0 0 0 0      ", "0 0 0 0 0 0      "], ui.Slots);
        var dc = Compare(m, party, 'C', Saves2);
        Assert.True(dc.Count == 0, "memorize: " + string.Join("; ", dc.Take(10)));

        var state = new CampState();
        var rest = new PodCampRest(m, state, id => levels[id]) { Readable = PodScrolls.Readable, SpendScroll = PodScrolls.Spend };
        var said = new List<string>();
        var fix = new PodCampFix(rest)
        {
            AsProgram = true,
            HealHp = (c, k) =>
            {
                c.Record[0x1FC] = (byte)Math.Min(c.Record[0x1FC] + k, c.Record[0xB2]);
                return true;
            },
            Dice = (count, sides) => lowestDice ? count : count * sides,
            Said = (c, msg) => said.Add($"{party.Members.IndexOf(c) + 1} {msg}"),
            Current = () => party.Current,
        };
        Assert.False(fix.Run(new QuietUi()));
        var dd = Compare(m, party, 'D', Saves2);
        Assert.True(dd.Count == 0, "fix: " + string.Join("; ", dd.Take(10)) + " | said " + string.Join(", ", said));
        Assert.Equal(["4 SightRestored", "4 SightRestored"], said);
    }
}

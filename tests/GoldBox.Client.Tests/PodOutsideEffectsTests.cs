using GoldBox.Client.Play;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Pod;
using GoldBox.Data.Pod;
using Xunit;

namespace GoldBox.Client.Tests;

/// <summary>
/// PoD's handler lines outside a fight (<see cref="PodOutsideEffects"/>): the game's own effect engine's events drawn as
/// <c>tpov_00ec:1b08</c>'s out-of-fight branch (read s188): the window cleared from row 0x11 (0x12 while resting), the
/// name on the next row, the text below in colour 10; with the pause the delay and <c>:1bef</c>'s clear from row 0x12.
/// </summary>
public class PodOutsideEffectsTests
{
    private sealed class LogPlayer : IPodPlayer
    {
        public readonly List<string> Log = [];
        public void Print(string text, bool clearFirst) => Log.Add("print " + text);
        public void PrintReturn() { }
        public void ClearText() => Log.Add("clear");
        public void ClearFrom(int row) => Log.Add($"clear {row:X2}");
        public void PrintAt(int column, int row, string text, byte colour) => Log.Add($"at {column},{row:X2} {colour}: {text}");
        public void Pause(int milliseconds) => Log.Add($"pause {milliseconds}");
        public ushort Menu(string? prompt, IReadOnlyList<string> items, bool vertical) => 0;
        public int InputNumber() => 0;
        public string InputString() => "";
        public void WaitKey() => Log.Add("key");
        public int? PickMember(string prompt) => null;
        public void Refused(string what) => throw new InvalidOperationException("refused " + what);
    }

    [Fact]
    public void An_effect_message_outside_a_fight_is_the_member_line_with_the_timed_clear()
    {
        if (!PodData.Present)
            return;
        var dir = TestImportCache.Import("pod-module", PodData.Dir!, importer: (g, o) => PodImporter.Import(g, o)).Dir;
        var module = (GameModule)GameModule.OpenContent(dir);
        var log = new LogPlayer();
        var g = new PodGame(module, log, 1);
        g.LoadOriginal(File.ReadAllBytes(Path.Combine(PodData.Dir!, "SAVGAMA.PTY")),
            n => File.Exists(Path.Combine(PodData.Dir!, n)) ? File.ReadAllBytes(Path.Combine(PodData.Dir!, n)) : null, 'A');
        g.Memory.GameMode = 1;
        var text = new CombatText(module.ModuleTexts());
        PodOutsideEffects.Attach(g, text);
        var c = g.Memory.Party!.Members[0];
        byte speed = g.Memory.PodGlobals[0x11];

        string key = PodEffectTexts.Key("tpov_007c:0162"); // handler 3's line, from the player's files
        Assert.NotEqual(key, text.Effect(key));
        g.Effects.EffectMessage(c, key); // :2601 outside a fight: :1b08(text, 10, 1)
        Assert.Equal(
        [
            "clear 11",
            $"at 1,12 {PodHostScreens.NameColour(g, c)}: {c.Name}",
            $"at 1,13 10: {text.Effect(key)}",
            $"pause {speed * 100}",
            "clear 12",
        ], log.Log);

        log.Log.Clear();
        c[0x1FC] = c[0xB2];
        Assert.True(PodOutsideEffects.Show(g, text, c, EffectEvent.Healed, g.Effects)); // :296e: "fully" at the maximum
        Assert.Equal($"at 1,13 10: {text[CombatMsg.FullyHealed]}", log.Log[2]);

        // the clock's effect timeout while exploring (tpov_00b2:02e7 → tpov_00e2:0104): effect 3's handler
        // tpov_007c:017a, removed or not, gives its effect message (flag 1): one member line per event the engine
        // raises. The handler takes effect 3 off again; the program recurses there (the handler runs before the
        // unlink) until the stack runs out, fixed s188: the removal under way is not redone, so one line
        log.Log.Clear();
        int raised = 0;
        g.Effects.Event += (_, _) => raised++;
        GoldBox.Core.Game.EffectHandlers.AddEffect(c, 3, 1, 0, true);
        g.AdvanceClock(GoldBox.Core.Game.CampTime.TenMinutes, 1); // Look's ten minutes (tpov_00b2:02e7(2, 1))
        Assert.Null(GoldBox.Core.Game.EffectHandlers.FindEffect(c, 3));
        Assert.Equal(1, raised);
        Assert.Equal(1, log.Log.Count(l => l == $"at 1,13 10: {text.Effect(key)}"));

        log.Log.Clear();
        g.Memory.GameMode = 5; // a fight's lines are its own engine's
        Assert.False(PodOutsideEffects.Show(g, text, c, EffectEvent.Healed, g.Effects));
        Assert.Empty(log.Log);
    }

    /// <summary>s189: <c>tpov_00e2:0000</c> (a status) and <c>tpov_00e2:1d19</c> (non-weapon damage) outside a fight, read
    /// from the bytes: the status line without its pause, then the delay and <c>:1bef</c>'s clear; the damage line timed;
    /// a member brought down: "goes down" (or "is killed") without the pause, then the delay and the clear.</summary>
    [Fact]
    public void A_status_or_damage_outside_a_fight_ends_with_the_delay_and_the_clear()
    {
        if (!PodData.Present)
            return;
        var dir = TestImportCache.Import("pod-module", PodData.Dir!, importer: (g, o) => PodImporter.Import(g, o)).Dir;
        var module = (GameModule)GameModule.OpenContent(dir);
        var log = new LogPlayer();
        var g = new PodGame(module, log, 1);
        g.LoadOriginal(File.ReadAllBytes(Path.Combine(PodData.Dir!, "SAVGAMA.PTY")),
            n => File.Exists(Path.Combine(PodData.Dir!, n)) ? File.ReadAllBytes(Path.Combine(PodData.Dir!, n)) : null, 'A');
        g.Memory.GameMode = 1;
        var text = new CombatText(module.ModuleTexts());
        PodOutsideEffects.Attach(g, text);
        var members = g.Memory.Party!.Members;
        int ms = g.Memory.PodGlobals[0x11] * 100;

        var c = members[0];
        c[0x1FC] = 50;
        g.Effects.PodNonWeaponDamage(c, 7, 0, false);
        Assert.Equal(43, c[0x1FC]);
        Assert.Equal(
        [
            "clear 11",
            $"at 1,12 {PodHostScreens.NameColour(g, c)}: {c.Name}",
            $"at 1,13 10: {text[CombatMsg.Takes]}7{text[CombatMsg.PointsOfDamage]}{text[CombatMsg.FromMagic]}",
            $"pause {ms}",
            "clear 12",
            "clear 12",
        ], log.Log);

        log.Log.Clear();
        var d = members[1];
        d[0x1FC] = 5;
        byte before = PodHostScreens.NameColour(g, d); // drawn before the damage
        g.Effects.PodNonWeaponDamage(d, 30, 0, false); // beyond the hit points by more than 9: dead
        Assert.Equal(
        [
            "clear 11",
            $"at 1,12 {before}: {d.Name}",
            $"at 1,13 10: {text[CombatMsg.Takes]}30{text[CombatMsg.PointsOfDamage]}{text[CombatMsg.FromMagic]}",
            $"pause {ms}",
            "clear 12",
            "clear 11",
            $"at 1,12 {PodHostScreens.NameColour(g, d)}: {d.Name}",
            $"at 1,13 10: {text[CombatMsg.SpellIsKilled]}",
            $"pause {ms}",
            "clear 12",
        ], log.Log);

        // 0x1A5 AND 8 (:1f5d): "Goes Down" alone, neither ", and is Dying" nor "is killed"
        log.Log.Clear();
        var f = members[3];
        f[0x1FC] = 5;
        f[0x1A5] |= 8;
        g.Effects.PodNonWeaponDamage(f, 30, 0, false);
        Assert.Equal($"at 1,13 10: {text[CombatMsg.SpellGoesDown]}", log.Log[7]);

        log.Log.Clear();
        var e = members[2];
        g.Effects.PodInflictStatus(e, 7, EffectEvent.Stoned, "PodFx.tpov_00bb:651d");
        Assert.Equal(7, e[0x1ED]);
        Assert.Equal(5, log.Log.Count);
        Assert.Equal([$"pause {ms}", "clear 12"], log.Log[3..]);
    }
}

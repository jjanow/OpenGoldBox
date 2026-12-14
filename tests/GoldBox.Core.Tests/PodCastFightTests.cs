using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using static GoldBox.Core.Tests.PodCombatAiProgramTests;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD <c>tpov_00bb:121c</c>(spell, ai, announce, var done) in a fight (DS:880C = 5) against the program under
/// emulation (<c>tools/scripts/pod_cast_fight_oracle.py</c>, private fixture <c>pod/program-v1.10/cast_fight.json</c>,
/// s187 lane X); the half outside a fight is <see cref="PodSpellRoutineTests"/>'. Core's port is
/// <see cref="FightSpells.CastNow"/> with <see cref="FightSpells.Pod"/> on a combat map. The pick (DS:AB3E entry 0) is
/// answered from the case in both; a player's failed pick asks whether to give up (No: picked again), as the menu's
/// <see cref="FightMenu.PickForItem"/> does, an AI's gives up at once. Compared: done, the caster's facing (combat +8,
/// set toward the aim through <c>tpov_0130:0549</c> unless the spell is 0x7C), the record (the memorised copy kept with
/// bit 7 by <c>tpov_00ec:186d</c>, unless an item casts), the effects (the invisibility <c>tpov_00e2:1568</c>), the
/// announce, the give-up line, the routine run with DS:A7D5 = spell, DS:A7D5 and DS:A7DC = 0 after.
/// </summary>
public class PodCastFightTests
{
    private const string Fixture = "cast_fight.json";
    private const int Rec = 0x1FE;

    private static readonly Lazy<JsonElement> Doc = new(() => JsonDocument.Parse(File.ReadAllText(Find(Fixture)!)).RootElement);

    private static readonly Lazy<SpellTable> Table = new(() =>
        SpellTable.FromBytes(Convert.FromHexString(Doc.Value.GetProperty("spells").GetString()!), FightSpells.PodLastId));

    private static EclCharacter Creature(JsonElement c)
    {
        var x = new EclCharacter(Convert.FromHexString(c.GetProperty("record").GetString()!), Rec, CreatureLayout.Pod);
        foreach (var e in c.GetProperty("effects").EnumerateArray())
        {
            var r = new byte[EclCharacter.EffectRecordSize];
            Convert.FromHexString(e.GetString()!).CopyTo(r, 0);
            x.Effects.Add(r);
        }
        return x;
    }

    /// <summary>Core's cast cues as the program's effect numbers (root:5a00 with DS:3E00 / DS:3DFA / DS:3DEE); an empty
    /// resident bracket (the aim on the caster's own square) still counts: the program plays the effect there too.</summary>
    private sealed class SoundLog(List<string> log) : GoldBox.Core.Sound.ISoundSink
    {
        private void Add(GoldBox.Core.Sound.SoundCue cue) => log.Add("sound " + cue switch
        {
            GoldBox.Core.Sound.SoundCue.Fireball => "11",
            GoldBox.Core.Sound.SoundCue.LightningBolt => "8",
            GoldBox.Core.Sound.SoundCue.Cast => "2",
            _ => cue.ToString(),
        });
        public void Cue(GoldBox.Core.Sound.SoundCue cue) => Add(cue);
        public void BeginResident() { }
        public void EndResident() { }
        public void EmptyResident(GoldBox.Core.Sound.SoundCue cue) => Add(cue);
    }

    [FixtureFact(Fixture)]
    public void The_cast_in_a_fight_matches_tpov_00bb_121c()
    {
        var bad = new List<string>();
        int n = 0, done = 0;
        foreach (var k in Doc.Value.GetProperty("cases").EnumerateArray())
        {
            var res = k.GetProperty("result");
            Assert.False(res.TryGetProperty("error", out var err), $"case {n}: the emulation did not finish: {err}");
            int sp = k.GetProperty("spell").GetInt32();
            bool ai = k.GetProperty("ai").GetInt32() != 0, item = k.GetProperty("item").GetInt32() != 0;
            var me = Creature(k.GetProperty("creatures")[0]);
            var tables = new CombatTables(new byte[66 * CombatTables.TerrainEntrySize], new byte[64], new byte[16], new byte[16],
                new byte[4], new byte[8], new byte[8], new byte[60]);
            var map = new CombatMap(tables);
            map.SetSlotCreature(1, me);
            map.SetSlotPosition(1, k.GetProperty("at")[0].GetInt32(), k.GetProperty("at")[1].GetInt32());
            map.SetSlotSize(1, 1);
            map.SlotCount = 2;
            map.Rebuild();
            var memory = new EclMemory(profile: EclProfiles.Pod110) { Party = new EclParty { CurrentIndex = 0 } };
            memory.Party.Members.Add(me);
            memory.PodGlobals[0x21] = (byte)k.GetProperty("area21").GetInt32();
            var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
            var fx = new EffectHandlers(rng.Next) { Cotab = true, PodRolls = true, CurrentCharacter = () => me };
            var fight = new Fight(memory, new EncounterState(), new BaseItemTable(new byte[16 * 128]), rng.Next,
                new EndActionsController(), map, fx);
            fx.Attach(fight);
            var combat = Convert.FromHexString(k.GetProperty("combat").GetString()!);
            fight.Record(me)[CombatRecord.Facing] = combat[8];
            var spells = new FightSpells(Table.Value, fx, rng.Next) { Pod = true, Cotab = true, PodMemory = memory, UsingItem = item };
            var log = new List<string>();
            fight.State.Sound = new SoundLog(log);
            if (k.GetProperty("announce").GetInt32() != 0)
                spells.Announce = (_, _) => log.Add("announce");
            spells.Event += (_, _, ev) =>
            {
                if (ev == EffectEvent.SpellAborted)
                    log.Add("line 250");
            };
            spells.RoutineHook = s => log.Add($"routine {fx.Cells.Spell}");
            var picks = k.GetProperty("picks").EnumerateArray().Select(p => p.GetInt32()).ToList();
            var yes = k.GetProperty("yes").EnumerateArray().Select(p => p.GetInt32()).ToList();
            int pi = 0, yi = 0;
            var aim = (k.GetProperty("aim")[0].GetInt32(), k.GetProperty("aim")[1].GetInt32());
            spells.Aim = (k.GetProperty("aimBefore")[0].GetInt32(), k.GetProperty("aimBefore")[1].GetInt32());
            bool Pick()
            {
                while (true)
                {
                    int a = pi < picks.Count ? picks[pi] : 0;
                    pi++;
                    log.Add($"pick {sp} {(ai ? 1 : 0)} {a}");
                    if (a != 0)
                    {
                        spells.Aim = aim;
                        return true;
                    }
                    if (ai)
                        return false;
                    int y = yi < yes.Count ? yes[yi] : 1;
                    yi++;
                    log.Add($"yesno {y}");
                    if (y != 0)
                        return false;
                }
            }
            var before = (byte[])me.Record.Clone();
            bool got = spells.CastNow(fight, me, sp, Pick);
            done += got ? 1 : 0;

            var diffs = new List<string>();
            if ((got ? 1 : 0) != res.GetProperty("done").GetInt32())
                diffs.Add($"done {got}");
            int facing = fight.Record(me)[CombatRecord.Facing];
            if (facing != res.GetProperty("facing").GetInt32())
                diffs.Add($"facing {facing} / {res.GetProperty("facing").GetInt32()}");
            var want = (byte[])before.Clone();
            foreach (var ch in res.GetProperty("changed").EnumerateArray())
                want[ch[0].GetInt32()] = (byte)ch[1].GetInt32();
            var bytes = Enumerable.Range(0, Rec).Where(j => j is < 0x143 or >= 0x147 && j is < 0x1E3 or >= 0x1EB && me.Record[j] != want[j]).ToList();
            if (bytes.Count > 0)
                diffs.Add("bytes " + string.Join(" ", bytes.Take(6).Select(j => $"{j:X}:{me.Record[j]:X2}/{want[j]:X2}")));
            string effects = string.Join(" ", me.Effects.Select(e => Convert.ToHexString(e, 0, 5).ToLowerInvariant()));
            string wantEffects = string.Join(" ", res.GetProperty("effects").EnumerateArray().Select(e => e.GetString()));
            if (effects != wantEffects)
                diffs.Add($"effects {effects} / {wantEffects}");
            // the program's log without the display calls (icon cell, icon facing and set, flight, burst, the redraw test,
            // the window clears: not compared, the Client draws none of them yet); the sound root:5a00 with its effect
            // word (DS:3E00 = 11, DS:3DFA = 8, DS:3DEE = 2) against Core's cue
            string[] shown = ["announce", "pick", "yesno", "line", "routine", "sound"];
            var wantLog = res.GetProperty("log").EnumerateArray().Select(e => e.GetString()!)
                .Where(l => shown.Contains(l.Split(' ')[0])).Select(l => l.StartsWith("announce") ? "announce" : l).ToList();
            if (!wantLog.SequenceEqual(log))
                diffs.Add($"log [{string.Join("; ", log)}] / [{string.Join("; ", wantLog)}]");
            if (fx.Cells.Spell != res.GetProperty("a7d5").GetInt32() || fx.Cells.MultiTarget != res.GetProperty("a7dc").GetInt32())
                diffs.Add($"DS:A7D5 {fx.Cells.Spell} DS:A7DC {fx.Cells.MultiTarget}");
            if (diffs.Count > 0)
                bad.Add($"case {n} spell {sp} ai {ai} item {item}: " + string.Join("; ", diffs));
            n++;
        }
        Assert.True(bad.Count == 0, $"{bad.Count} of {n} differ:\n" + string.Join("\n", bad.Take(30)));
        Assert.True(n >= 500 && done > 150, $"{n} cases, {done} cast");
    }
}

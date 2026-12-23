using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;

namespace GoldBox.Data.Pod;

/// <summary>
/// The cast outside a fight on the host: PoD <c>tpov_00bb:121c</c>(spell, ai, announce, var done) with DS:880C ≠ 5
/// (<see cref="CampCast.RunFor"/> on PoD's spells, docs/re/pod-spells.md "The cast :121c"): the camp Magic menu's Cast
/// (<c>tpov_006b:04f2</c>, announce 1), the loot menu's Detect (<see cref="LootCast"/>, announce 0). Its texts are the
/// program's (DS:1404 / DS:13DB a spell's combat-only lines and question, DS:142D / DS:1456 / DS:147F an item's, DS:14A8
/// the announce's words, CS:10D3 of <c>tpov_00bb</c> the target pick's prompt; read s185 lane J).
/// </summary>
public static partial class PodHostScreens
{
    /// <summary>GAME.OVR offset of <c>tpov_00bb</c> (the cast and the spell routines).</summary>
    public const int Unit00bb = 0x29D34;

    /// <summary>The DS texts of <c>tpov_00bb:121c</c> and CS:10D3 of <c>:10e6</c>.</summary>
    public const int DsCannotCastHere = 0x1404, DsLoseIt = 0x13DB, DsThatItem = 0x142D, DsCombatOnlyItem = 0x1456,
        DsUseIt = 0x147F, DsCasts = 0x14A8, CsCastOnWhom = 0x10D3;

    /// <summary>The program <see cref="AttachItems"/> saw (the spell names and the cast's texts); null: the fallbacks.</summary>
    public static PodProgram? CastProgram { get; set; }

    /// <summary>The spell names, ids 1.. (DS:53CD + 0x23·id), from <see cref="CastProgram"/>.</summary>
    public static IReadOnlyList<string>? SpellNames { get; set; }

    /// <summary>Spell <paramref name="id"/>'s name (DS:53CD + 0x23·id); "SPELL n" without the program.</summary>
    public static string SpellName(int id) =>
        SpellNames is { } n && id >= 1 && id - 1 < n.Count && n[id - 1].Length > 0 ? n[id - 1] : $"SPELL {id}";

    private static string Ds(int at, string fallback) =>
        CastProgram?.Program.PascalString(at) is { Length: > 0 } s ? s : fallback;

    /// <summary>
    /// The camp's Cast (PoD <c>tpov_006b:04f2</c> → <c>tpov_00bb:121c</c>(spell, 0, 1, var)): the current member casts
    /// <paramref name="spell"/> with the announce on (<see cref="CampHooks"/>). A spell Core has no routine for is
    /// refused by name (nothing spent).
    /// </summary>
    public static CampCast.Outcome? CampCastSpell(PodGame g, int spell)
    {
        var outcome = CastOutside(g, spell, announce: true, item: false, CampHooks(g));
        if (outcome == CampCast.Outcome.NotModelled)
            g.Player.Refused("CAST " + SpellName(spell));
        return outcome;
    }

    /// <summary>
    /// <c>tpov_00bb:121c</c>'s display outside a fight on the player. Combat only (+7 = 0): the text window cleared, the
    /// spell's name (an item: DS:142D "That item") and DS:1404 (DS:1456) in colour 10 at (1, 19) / (1, 20), the yes / no
    /// <c>tpov_0108:2254</c> with DS:13DB "Lose it? " (DS:147F "Use it? "); yes = the first word. The announce
    /// <c>tpov_00bb:6cf9</c> outside a fight: the name, DS:14A8 "casts" after it, the spell's name below (colour 10), the
    /// pause of global byte 0x11 × 100 ms (no key), then the clear <c>tpov_00ec:1bef</c>. The target pick (mode 2,
    /// <c>tpov_00bb:10e6</c>): the redraw <c>tpov_00ec:2ed1</c> and the member pick <c>tpov_00ec:3497</c> with CS:10D3
    /// "Cast Spell on whom" (the player's <see cref="IPodPlayer.PickMember"/>).
    /// </summary>
    public static CampCast.Hooks CampHooks(PodGame g)
    {
        var p = g.Player;
        return new CampCast.Hooks
        {
            CombatOnly = (spell, fromItem) =>
            {
                p.ClearText();
                p.PrintAt(1, 19, fromItem ? Ds(DsThatItem, "That item") : SpellName(spell), 10);
                p.PrintAt(1, 20, fromItem ? Ds(DsCombatOnlyItem, "Is a combat-only item...") : Ds(DsCannotCastHere, "Can't be cast here..."), 10);
                // tpov_00bb:129b / :12ec: tpov_0108:2254(text, DS:5362), Yes lit
                return YesNo(p, fromItem ? Ds(DsUseIt, "Use it? ") : Ds(DsLoseIt, "Lose it? "), 0, YesNoWords(g));
            },
            Announce = (caster, spell) =>
            {
                p.ClearText(); // root:1637(1, 18, 38, 22)
                p.PrintAt(1, 19, caster.Name, NameColour(g, caster)); // tpov_00ec:1c22
                p.PrintAt(caster.Name.Length + 2, 19, Ds(DsCasts, "casts"), 10);
                p.PrintAt(1, 20, SpellName(spell), 10);
                p.Pause(100 * g.Memory.PodGlobals[0x11]);
                p.ClearText();
            },
            PickMember = from =>
            {
                string prompt = CastProgram is { } prog && Cs(prog, Unit00bb, CsCastOnWhom) is { Length: > 0 } s ? s : "Cast Spell on whom";
                return PickMember(g, prompt, from, PodPickArgs.Target); // tpov_00bb:1156: (prompt, 1, 1, var DS:AD3B)
            },
            End = p.ClearText,
        };
    }

    /// <summary>PoD <c>tpov_00ec:1c22</c>'s colour for a name: 12 not in play (+0x1EE = 0), 14 a computer-controlled one
    /// (+0x1EF = 1) in a fight, 11 a party member (+0x1EC = 0), else 13.</summary>
    public static byte NameColour(PodGame g, EclCharacter c) =>
        c.Pools[0x1EE] == 0 ? (byte)12 : c.Pools[0x1EF] == 1 && g.Memory.GameMode == 5 ? (byte)14 : c.Pools[0x1EC] == 0 ? (byte)11 : (byte)13;

    /// <summary>
    /// <c>tpov_00bb:121c</c> outside a fight for the current member: <see cref="CampCast.RunFor"/> on PoD's spells
    /// (<see cref="FightSpells.Pod"/>), the routines' lines through <see cref="TempleLine"/>; DS:AE61 (an item casts) from
    /// <paramref name="item"/>. The effect engine's camp settings are put back afterwards. Null without the spell table
    /// or a current member.
    /// </summary>
    public static CampCast.Outcome? CastOutside(PodGame g, int spell, bool announce, bool item, CampCast.Hooks hooks)
    {
        bool done = false;
        return CastOutside(g, spell, announce, item, hooks, ref done);
    }

    /// <summary><see cref="CastOutside(PodGame, int, bool, bool, CampCast.Hooks)"/> with the routine's var done.</summary>
    public static CampCast.Outcome? CastOutside(PodGame g, int spell, bool announce, bool item, CampCast.Hooks hooks, ref bool done)
    {
        if (g.Kit is not { } kit || g.Memory.Party is not { } party || party.Current is null)
            return null;
        var fx = g.Effects;
        var (inCombat, campSpells, list, current) = (fx.InCombat, fx.CampSpells, fx.List, fx.CurrentCharacter);
        try
        {
            var spells = new FightSpells(kit.Spells, fx, r => r == 0 ? (ushort)0 : g.Rng.Next(r))
            {
                Pod = true,
                Dqk = g.IsDqk,
                Cotab = true,
                PodMemory = g.Memory,
            };
            if (g.Recalc is { } recalc)
                spells.PodWire(recalc); // Restoration (102) too: it was left out here, so in camp the spell was spent for nothing
            spells.Event += (c, _, ev) => TempleLine(g, c, ev, spells.PodLineText);
            var cast = new CampCast(spells, party);
            spells.UsingItem = item;
            return cast.Run(spell, announce, hooks, ref done);
        }
        finally
        {
            (fx.InCombat, fx.CampSpells, fx.List, fx.CurrentCharacter) = (inCombat, campSpells, list, current);
        }
    }
}

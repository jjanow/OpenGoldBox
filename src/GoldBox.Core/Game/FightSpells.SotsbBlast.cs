using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// SotSB's Delayed Blast Fireball (id 115, tpov_0113:5d90) and its third cloud list DS:8D8D (docs/re/sotsb-spells.md section 10,
// sotsb-party.md section 4b), confirmed by sotsb_cast_oracle.py's fight cases (SotsbSpellProgramTests).
public sealed partial class FightSpells
{
    /// <summary>[Test seam] The delay numbers the cast asks (<c>tpov_013c:02cc</c>), in order; the oracle answers them
    /// from its case.</summary>
    public Queue<int>? SotsbNumbers { get; set; }

    /// <summary>The front end's number entry for Delayed Blast Fireball's delay, 0..50 tenths of a round
    /// (<c>tpov_013c:02cc(10, prompt, 50)</c>); null (a host without a front end, rule (b); the
    /// Client sets it): 0, the fireball goes off at once.</summary>
    public Func<EclCharacter, int>? SotsbAskDelay { get; set; }

    /// <summary>[Test seam] The bead as the program makes it (<see cref="SotsbDelayedBlast"/>'s original bugs): its
    /// effect param level + 16 × number even for a level of 16 or more, and the kept terrain the last earlier node's.</summary>
    internal bool SotsbBlastAsProgram { get; set; }

    private int SotsbDelay(EclCharacter caster)
    {
        if (SotsbNumbers is { Count: > 0 } q)
            return q.Dequeue();
        // Decided (user, s156): the program asks every caster's delay, monsters' too, so the player set a monster's
        // bead; an AI-run caster (the auto-combat byte: monsters, Quick) takes 0, at once, with no question
        // (docs/re/original-bugs.md "SotSB: the player sets a monster's Delayed Blast Fireball delay").
        if (caster[CombatRules.AutoCombat] != 0 && !SotsbBlastAsProgram)
            return 0;
        if (SotsbAskDelay is { } ask)
            return Math.Clamp(ask(caster), 0, 50);
        Diag("(b) a host without that part (play wires it): Delayed Blast Fireball: no delay entry wired; 0 taken");
        return 0;
    }

    /// <summary>
    /// <c>tpov_0113:5d90</c> (115 Delayed Blast Fireball): DS:87DD = 1; level = the casting level of 0x73; the delay n
    /// (tenths of a round, 0..50) gives (n + 5) ÷ 10 rounds. 0 rounds: the resolution of 0x73 at once with damage level
    /// + level d6 (<c>tpov_0145:1211</c>, a byte) of element 9. Else a node on the third list DS:8D8D (caster DS:7D38,
    /// number = the caster's nodes before it, the last one not counted, as the cloud spells; the aimed square), effect
    /// 0x64 on the caster for those rounds with param level + 16 × number, removal on (<c>tpov_0145:1235</c>); the
    /// square (<c>tpov_018b:0483</c>): used when its terrain is not 0 and its cost not 0xFF; the kept terrain is the
    /// square's, or that of an earlier used node of the list on the same square whose kept terrain is no cloud type
    /// (0x1D, 0x1B, 0x1A); used → the square becomes 0x1A; the message and the redraw.
    /// <b>Original bug, fixed:</b> the program's search writes every earlier node's kept terrain into its result, so
    /// with no match the bead keeps the last earlier bead's terrain (another square's); the engine keeps the square's
    /// (docs/re/original-bugs.md "SotSB: Delayed Blast Fireball keeps another bead's terrain").
    /// </summary>
    private void SotsbDelayedBlast(EclCharacter caster)
    {
        const int id = 0x73;
        Effects.Cells.MultiTarget = 1;
        byte lvl = CasterLevel(id);
        var cur = Current ?? caster;
        int rounds = (ushort)(SotsbDelay(cur) + 5) / 10;
        if (rounds == 0)
        {
            byte d = (byte)(lvl + SotsbDamageDice(lvl, 6)); // tpov_0145:1211 sets DS:87D9
            Resolve(id, 0, false, d, 9, caster);
            return;
        }
        var list = Effects.SotsbClouds3;
        int number = list.Take(Math.Max(0, list.Count - 1)).Count(k => ReferenceEquals(k.Caster, cur));
        var bead = new CotabCloud { Caster = cur, Index = number, X = (sbyte)(byte)Aim.X, Y = (sbyte)(byte)Aim.Y };
        list.Add(bead);
        // Original bug, fixed: a level of 16 or more spills into the number's nibble, so the handler (param ÷ 16) never
        // finds its bead (docs/re/original-bugs.md "SotSB: Delayed Blast Fireball at level 16 never goes off").
        byte low = SotsbBlastAsProgram ? lvl : (byte)(lvl & 0x0F);
        EffectHandlers.AddEffect(cur, 0x64, (ushort)rounds, (byte)(low + number * 16), true);
        if (_fight?.Geometry is not CombatMap map)
        {
            Diag("(b) a host without that part (play wires it): Delayed Blast Fireball needs the combat map; skipped");
            return;
        }
        var (x, y) = bead.Cell(EffectHandlers.SotsbCloud3Cells, 1);
        var (_, terrain) = map.Contents(x, y);
        bead.Used[1] = terrain != 0 && map.Tables.Cost(terrain) != 0xFF;
        byte kept = (byte)terrain;
        foreach (var other in list)
        {
            if (ReferenceEquals(other, bead))
                continue;
            if (SotsbBlastAsProgram)
                kept = other.Under[1]; // the program's way: every earlier node's +8, the bug fixed below
            if (other.Used[1] && other.X == bead.X && other.Y == bead.Y &&
                other.Under[1] is not (CombatMap.SotsbStinkingCloud or CombatMap.SotsbCloudkill or EffectHandlers.SotsbCloud3Type))
            {
                kept = other.Under[1];
                break;
            }
        }
        bead.Under[1] = kept;
        if (bead.Used[1] && CombatArena.InArena(x, y))
            map.Arena[x, y] = EffectHandlers.SotsbCloud3Type;
        Effects.SotsbCalls.Line(cur, SotsbEffectTexts.BlastSet, 10, false); // tpov_0151:173f(0, 10, CS:5d71, caster)
    }
}

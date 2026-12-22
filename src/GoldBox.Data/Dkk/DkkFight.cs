using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Dkk;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Por;

namespace GoldBox.Data.Dkk;

/// <summary>
/// Death Knights of Krynn v1.10's <see cref="FightKit"/> (docs/re/dkk-program-tables.md section 3), as
/// <see cref="Cok.CokFight"/>: Champions' kit (Curse's routines, <see cref="FightKit.Cok"/>) with
/// <see cref="FightKit.Dkk"/> set and DKoK's tables, from a game folder's program or a module's rules files under
/// <c>dkk-1.10</c>. The turning table and the experience rows have strides of their own
/// (<see cref="FightKit.DkkTurnUndead"/>, <see cref="FightKit.DkkExperienceRows"/>); CoK's two stay null.
/// </summary>
public static class DkkFight
{
    private const int DsSize = 0x10000;

    /// <summary>The kit of the game folder <paramref name="dir"/>, or null without v1.10's program or ITEMS.</summary>
    public static FightKit? Kit(DaxGameDirectory dir) =>
        DkkProgram.Open(dir) is { Offsets: not null } program && dir.Find("ITEMS") is { } items
            ? Kit(DkkProgramImport.Decode(program), BaseItemTable.FromItemsFile(File.ReadAllBytes(items)), program.Program.Ds.ToArray())
            : null;

    /// <summary>The kit of an imported module, or null without its rules files or item types.</summary>
    /// <exception cref="RulesTablesException">Two files give a byte different values, or a file does not encode.</exception>
    public static FightKit? Kit(GameModule module) =>
        module.ItemTypes() is { } items ? Kit(PorRulesTables.Read(module.Modules), items, DkkRecalcRules.SegmentOf(module)) : null;

    /// <summary>The kit from the rules files alone, or null when one is missing or names another profile.</summary>
    /// <param name="segment">The program's data segment (<see cref="DkkRecalcRules.SegmentOf(IGameContent)"/>), or null.</param>
    public static FightKit? Kit(PorRulesSet rules, BaseItemTable items, byte[]? segment)
    {
        var profile = PorRulesProfiles.Dkk110;
        if (rules is not { Spells: { } spells, AiSteps: { } ai, TurnUndead: { } turn, CombatMap: { } map, Experience: { } xp,
                LevelStats: { } levels })
            return null;
        IRulesDocument[] docs = [spells, ai, turn, map, xp, levels];
        if (docs.Any(d => d.Profile != profile.Name))
            return null;
        var ds = segment ?? DataSegment(rules);
        if (PorDsTables.Spells(ds, spells.DsOffset, profile.SpellCount) is not { } table)
            return null;
        var recalc = segment is null ? null : CokRecalc.Segment(segment, items, KrynnTables.Dkk);
        return new FightKit
        {
            Tables = PorCombatTables.Load(ds, null, profile.CombatMap, checkDirections: false),
            Spells = table,
            Items = ReferenceEquals(items.ScrollTypes, BaseItemTable.CokScrollTypes) ? items : items.WithCokTypes(),
            AiSteps = PorDsTables.Bytes(ds, ai.DsOffset, 40),
            Program = FightProgram.Cotab,
            Cok = true,
            Dkk = true,
            CotabClassLevels = levels.ClassLevels is { } cl ? [.. cl.Levels.Select(v => (byte)v)] : null,
            // The stat pass tpov_00cf:0e46 on DKoK's segment, as CoK's kit: a monster's armour class, THAC0, attacks and
            // damage come from its base bytes only here. From the rules files alone the records keep their stored values.
            CokRecalc = recalc,
            CokTraining = segment is null || recalc is null ? null : new CokTraining(segment, recalc),
            Recalculate = recalc is null ? Cok.CokFight.NoRecalculation : c =>
            {
                if (KrynnRecord.IsKrynn(c))
                    recalc.Stat(c);
            },
            DkkTurnUndead = ds.AsSpan(turn.DsOffset, DkkFightTables.TurnUndeadLength).ToArray(),
            DkkAreaShape = ds.AsSpan(PodAim.DkkAreaShapeDs, PodAim.AreaShapeLength).ToArray(),
            DkkProgramByte = segment is null ? null : off => segment[off & 0xFFFF],
            DkkExperienceRows = ds.AsSpan(xp.DsOffset, ExperienceLength).ToArray(),
        };
    }

    /// <summary>Eleven rows, and the last one's slot gains for level 18, which run past its 0xCC bytes.</summary>
    public const int ExperienceLength = 0xCC * 10 + 0x3B + 8 * 18 + 8 + 1;

    /// <summary>The data segment as the decoded files give it: each file under <c>dkk-1.10</c> encoded at its own offsets into
    /// an empty segment.</summary>
    /// <exception cref="RulesTablesException">Two files give a byte different values, or a file does not encode.</exception>
    public static byte[] DataSegment(PorRulesSet rules)
    {
        var ds = new byte[DsSize];
        var owner = new Dictionary<int, string>();
        foreach (var (path, doc) in rules.Present())
        {
            if (doc.Profile != PorRulesProfiles.Dkk110.Name)
                continue;
            foreach (var (off, b) in PorRulesTables.Encode(doc))
            {
                if (off >= ds.Length)
                    throw new RulesTablesException($"{path}: DS:{off:X4} is past the data segment");
                if (!owner.TryAdd(off, path) && ds[off] != b)
                    throw new RulesTablesException($"{path}: DS:{off:X4} is also owned by {owner[off]} with another value");
                ds[off] = b;
            }
        }
        return ds;
    }
}

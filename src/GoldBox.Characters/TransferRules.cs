using System.Globalization;
using GoldBox.Data.Module;

namespace GoldBox.Characters;

/// <summary>What a transfer may need besides the character: the target game's program (its rules tables).</summary>
public sealed record TransferContext
{
    public CotabProgram? Cotab { get; init; }

    /// <summary>The player's SotSB program's data segment (START.EXE; the Curse import's Strength limits), or null.</summary>
    public byte[]? SotsbDs { get; init; }

    /// <summary>SotSB's LoadChar recalculations on its program (<see cref="GoldBox.Core.Game.SotsbRecalc"/>), or null: the
    /// record keeps the import's bytes.</summary>
    public GoldBox.Core.Game.SotsbRecalc? SotsbRecalc { get; init; }

    /// <summary>PoD's import recalculations (<see cref="GoldBox.Core.Game.PodSotsbRecalcs"/>), or null: the record keeps
    /// the import's bytes.</summary>
    public GoldBox.Core.Game.PodSotsbRecalcs? PodRecalcs { get; init; }

    /// <summary>Death Knights' three recalculations after its Champions import (<see cref="GoldBox.Core.Game.DkkCokImport.Recalculations"/>),
    /// or null: the record keeps the import's bytes.</summary>
    public Action<GoldBox.Core.Ecl.EclCharacter>? DkkRecalc { get; init; }

    /// <summary>Dark Queen's two recalculations after its Death Knights import (<see cref="GoldBox.Core.Game.DqkDkkImport.Recalculations"/>),
    /// or null: the record keeps the import's bytes.</summary>
    public Action<GoldBox.Core.Ecl.EclCharacter>? DqkRecalc { get; init; }

    /// <summary>The icon pair bytes of the player's PoR Amiga program (<see cref="PorAmigaCharacterFiles.IconPairs"/>):
    /// what a move between the DOS and Amiga records needs for the icon colours.</summary>
    public byte[]? AmigaIconPairs { get; init; }

    /// <summary>The codec of a format, given what this context holds (the PoR codecs get the Amiga pair bytes).</summary>
    public ICharacterCodec Codec(string format) => format switch
    {
        PorCharacterCodec.FormatId => new PorCharacterCodec(AmigaIconPairs),
        PorAmigaCharacterCodec.FormatId => new PorAmigaCharacterCodec(AmigaIconPairs),
        _ => CharacterFormats.Get(format),
    };
}

/// <summary>The steps of a <see cref="TransferDocument"/> applied to a canonical character (docs/character-format.md
/// "Transfer").</summary>
public static class TransferRules
{
    public static TransferResult Apply(this TransferDocument doc, CharacterDocument c, TransferContext? context = null)
    {
        var from = c.Native?.Format ?? "built";
        var entry = doc.Accepts.FirstOrDefault(e => e.From == from || e.From == "*")
            ?? throw new ArgumentException($"{doc.Target} takes no characters from {from} (it takes {string.Join(", ", doc.Accepts.Select(e => e.From))})");
        var changes = new List<string>();
        foreach (var step in entry.Steps)
            c = step.Apply(c, changes, context ?? new TransferContext());
        return new TransferResult(c, changes);
    }

    public static CharacterDocument Apply(this TransferStep step, CharacterDocument c, List<string> changes,
        TransferContext context)
    {
        string why = step.Note is null ? "" : $" ({step.Note})";
        switch (step.Op)
        {
            case "capLevel":
            {
                int max = step.Max ?? throw new FormatException("capLevel needs max");
                var classes = c.Classes.Select(cl =>
                {
                    if ((step.Class is null || step.Class == cl.Class) && cl.Level > max)
                    {
                        changes.Add($"{cl.Class} level {cl.Level} → {max}{why}");
                        return cl with { Level = max };
                    }
                    return cl;
                }).ToList();
                return c with { Classes = classes };
            }
            case "setMoney":
            case "capMoney":
            {
                var money = new SortedDictionary<string, int>(c.Money);
                foreach (var (k, v) in c.Money)
                {
                    if (step.Kinds.Count > 0 && !step.Kinds.Contains(k))
                        continue;
                    int nv = step.Op == "setMoney" ? step.Value ?? 0 : Math.Min(v, step.Max ?? int.MaxValue);
                    if (nv != v)
                    {
                        changes.Add($"{k} {v} → {nv}{why}");
                        money[k] = nv;
                    }
                }
                return c with { Money = money };
            }
            case "dropItems":
            {
                var keep = c.Items.Where(i => step.Types.Count > 0 && !step.Types.Contains(i.Type)).ToList();
                if (keep.Count != c.Items.Count)
                    changes.Add($"{c.Items.Count - keep.Count} items dropped{why}");
                return c with { Items = keep };
            }
            case "clearEffects":
                if (c.Effects.Count > 0)
                    changes.Add($"{c.Effects.Count} effects cleared{why}");
                return c with { Effects = [] };
            case "setStatus":
            {
                var s = step.Status ?? throw new FormatException("setStatus needs status");
                if (s != c.Status)
                    changes.Add($"status {c.Status} → {s}{why}");
                return c with { Status = s };
            }
            case "healFull":
                if (c.HitPoints.Current != c.HitPoints.Max)
                    changes.Add($"HP {c.HitPoints.Current} → {c.HitPoints.Max}{why}");
                return c with { HitPoints = c.HitPoints with { Current = c.HitPoints.Max } };
            case "mapSpells":
            {
                if (c.Spells is not { } sp)
                    return c;
                var map = step.Map ?? throw new FormatException("mapSpells needs map");
                var table = step.Table ?? throw new FormatException("mapSpells needs table");
                List<int> Through(List<int> ids, string what)
                {
                    var o = new List<int>();
                    foreach (var id in ids)
                        if (map.TryGetValue(id.ToString(System.Globalization.CultureInfo.InvariantCulture), out int to))
                            o.Add(to);
                        else
                            changes.Add($"{what} spell {id} dropped (no {table} spell){why}");
                    return o;
                }
                return c with
                {
                    Spells = sp with
                    {
                        Table = table, Known = Through(sp.Known, "known"), Memorized = Through(sp.Memorized, "memorised"),
                        Pending = Through(sp.Pending, "pending"),
                    },
                };
            }
            case "encode":
            {
                var codec = context.Codec(step.Codec ?? throw new FormatException("encode needs codec"));
                var back = KeepWideHp(c, codec.Decode(codec.Encode(c), c.Id) with { History = c.History, Edited = c.Edited });
                if (c.Native?.Format != codec.Format)
                    changes.AddRange(Differences(c, back).Select(d => d + why));
                else
                    changes.Add($"record written as {codec.Format}{why}");
                return back;
            }
            case "cotabPorImport":
            {
                if (c.Native?.Format != PorCharacterCodec.FormatId)
                    throw new ArgumentException($"{c.Name}: Curse imports PoR characters only");
                var prog = context.Cotab ?? throw new ArgumentException(
                    "the PoR → Curse transfer needs the player's Curse of the Azure Bonds program (START.EXE): give its folder");
                var por = new PorCharacterCodec().Encode(c);
                var native = CotabPorImport.Convert(por, prog, new CotabPorImport.Options
                {
                    FixStrength = step.Fixes.Contains(CotabPorImport.StrengthFix),
                    ThiefResidue = step.Fixes.Contains(CotabPorImport.ThiefResidueFix) ? 0 : 7,
                });
                var after = KeepWideHp(c, new CotabCharacterCodec().Decode(native, c.Id) with { History = c.History, Edited = c.Edited });
                changes.AddRange(Differences(c, after).Select(d => d + why));
                if (after.Abilities.StrExc < c.Abilities.StrExc)
                    changes.Add($"exceptional Str capped at Curse's {c.Race} limit {after.Abilities.StrExc}{why}");
                return after;
            }
            case "sotsbCurseImport":
            {
                if (c.Native?.Format != CotabCharacterCodec.FormatId)
                    throw new ArgumentException($"{c.Name}: SotSB imports Curse characters only");
                var ds = context.SotsbDs ?? throw new ArgumentException(
                    "the Curse → SotSB transfer needs the player's Secret of the Silver Blades program (START.EXE): give its folder");
                var curse = new CotabCharacterCodec().Encode(c);
                var native = SotsbCurseTransfer.Convert(curse.Record, ds, context.SotsbRecalc);
                var after = KeepWideHp(c, new SotsbCharacterCodec().Decode(native, c.Id) with { History = c.History, Edited = c.Edited });
                changes.AddRange(Differences(c, after).Select(d => d + why));
                if (c.Items.Count > 0)
                    changes.Add($"{c.Items.Count} items left behind (SotSB reads no Curse items){why}");
                return after;
            }
            case "podSotsbImport":
            {
                if (c.Native?.Format != SotsbCharacterCodec.FormatId)
                    throw new ArgumentException($"{c.Name}: PoD imports SotSB characters only");
                var sotsb = new SotsbCharacterCodec().Encode(c);
                var hp = c.HitPoints;
                var native = PodSotsbTransfer.Convert(sotsb, context.PodRecalcs, ref hp);
                var after = KeepWideHp(c with { HitPoints = hp }, new PodCharacterCodec().Decode(native, c.Id) with { History = c.History, Edited = c.Edited });
                changes.AddRange(Differences(c, after).Select(d => d + why));
                int bundles = c.Items.Count(i => i.Raw is { Length: > 0x2E } raw && raw[0x2E] == 0x49);
                if (bundles > 0)
                    changes.Add($"{bundles} {(bundles == 1 ? "bundle" : "bundles")} of scrolls unpacked: Pools of Darkness has no bundles{why}");
                return after;
            }
            case "dkkCokImport":
            {
                if (c.Native?.Format != CokCharacterCodec.FormatId)
                    throw new ArgumentException($"{c.Name}: Death Knights imports Champions characters only");
                if (c.Npc is not null)
                    throw new ArgumentException($"{c.Name} is an NPC: Death Knights' Add lists no NPCs");
                var native = DkkCharacterFiles.FromCok(new CokCharacterCodec().Encode(c), context.DkkRecalc);
                var after = KeepWideHp(c, new DkkCharacterCodec().Decode(native, c.Id) with { History = c.History, Edited = c.Edited });
                changes.AddRange(Differences(c, after).Select(d => d + why));
                return after;
            }
            case "dqkDkkImport":
            {
                if (c.Native?.Format != DkkCharacterCodec.FormatId)
                    throw new ArgumentException($"{c.Name}: The Dark Queen imports Death Knights characters only");
                if (c.Npc is not null)
                    throw new ArgumentException($"{c.Name} is an NPC: only player characters are transferred");
                var native = DqkCharacterFiles.FromDkk(new DkkCharacterCodec().Encode(c), context.DqkRecalc);
                var after = KeepWideHp(c, new DqkCharacterCodec().Decode(native, c.Id) with { History = c.History, Edited = c.Edited });
                changes.AddRange(Differences(c, after).Select(d => d + why));
                return after;
            }
            default:
                throw new FormatException($"unknown transfer step '{step.Op}'");
        }
    }

    /// <summary>
    /// HP above 255 through a one-byte record (wide HP, docs/re/wide-hp.md section 6): each field the record could only
    /// hold as 255 and that came out of the step as 255 keeps its whole value, so a transfer never cuts it; a field
    /// the step changed (a conversion's own rule) stays as the step made it.
    /// </summary>
    public static CharacterDocument KeepWideHp(CharacterDocument before, CharacterDocument after)
    {
        var (b, a) = (before.HitPoints, after.HitPoints);
        static int Keep(int was, int now) => was > 255 && now == 255 ? was : now;
        var hp = a with { Current = Keep(b.Current, a.Current), Max = Keep(b.Max, a.Max), Rolled = Keep(b.Rolled, a.Rolled),
            BeforeDrain = a.BeforeDrain ?? b.BeforeDrain };
        if (before.Drain is { } lost && after.Drain is { } left && Keep(lost.HitPoints, left.HitPoints) is var drained && drained != left.HitPoints)
            after = after with { Drain = left with { HitPoints = drained } };
        return hp == a ? after : after with { HitPoints = hp };
    }

    /// <summary>
    /// <see cref="KeepWideHp"/> after a Hillsfar merge (<see cref="CotabHillsfarImport.MergeRecord"/>): the merge sets the
    /// rolled HP to the maximum less the Constitution bonus, so a maximum kept whole gives the rolled HP whole too.
    /// </summary>
    public static CharacterDocument KeepWideHillsfarHp(CharacterDocument before, CharacterDocument after)
    {
        if (before.HitPoints.Max <= 255 || after.HitPoints.Max != 255)
            return KeepWideHp(before, after);
        int bonus = 255 - after.HitPoints.Rolled;
        var kept = KeepWideHp(before, after);
        return kept with { HitPoints = kept.HitPoints with { Rolled = kept.HitPoints.Max - bonus } };
    }

    /// <summary>The changes between two versions of a character, in words (the transfer preview).</summary>
    public static List<string> Differences(CharacterDocument a, CharacterDocument b)
    {
        var d = new List<string>();
        void Cmp<T>(string what, T x, T y)
        {
            if (!EqualityComparer<T>.Default.Equals(x, y))
                d.Add($"{what} {x} → {y}");
        }
        Cmp("name", a.Name, b.Name);
        Cmp("race", a.Race, b.Race);
        Cmp("alignment", a.Alignment, b.Alignment);
        Cmp("age", a.Age, b.Age);
        string[] ab = ["Str", "Int", "Wis", "Dex", "Con", "Cha"];
        int[] Ab(Abilities x) => [x.Str, x.Int, x.Wis, x.Dex, x.Con, x.Cha];
        for (int i = 0; i < 6; i++)
            Cmp(ab[i], Ab(a.Abilities)[i], Ab(b.Abilities)[i]);
        Cmp("exceptional Str", a.Abilities.StrExc, b.Abilities.StrExc);
        if (b.Abilities.Original is { } o && !Ab(o).SequenceEqual(Ab(b.Abilities)))
            d.Add($"permanent abilities {string.Join(" ", Ab(o))} (current {string.Join(" ", Ab(b.Abilities))})");
        foreach (var cl in a.Classes)
            if (b.Classes.FirstOrDefault(x => x.Class == cl.Class) is not { } nb)
                d.Add($"class {cl.Class} dropped");
            else
                Cmp($"{cl.Class} level", cl.Level, nb.Level);
        Cmp("experience", a.Experience, b.Experience);
        Cmp("max HP", a.HitPoints.Max, b.HitPoints.Max);
        Cmp("HP", a.HitPoints.Current, b.HitPoints.Current);
        foreach (var k in a.Money.Keys.Union(b.Money.Keys).Order())
            Cmp(k, a.Money.GetValueOrDefault(k), b.Money.GetValueOrDefault(k));
        if (a.Items.Count != b.Items.Count)
            d.Add($"items {a.Items.Count} → {b.Items.Count}");
        var ae = a.Effects.Select(e => e.Id).ToList();
        var be = b.Effects.Select(e => e.Id).ToList();
        if (!ae.SequenceEqual(be))
            d.Add($"effects [{string.Join(" ", ae)}] → [{string.Join(" ", be)}]");
        var ak = a.Spells?.Known ?? [];
        var bk = b.Spells?.Known ?? [];
        if (ak.Except(bk).Any())
            d.Add($"spells forgotten: {string.Join(" ", ak.Except(bk))}");
        if (bk.Except(ak).Any())
            d.Add($"spells learned: {string.Join(" ", bk.Except(ak))}");
        int am = (a.Spells?.Memorized.Count ?? 0) + (a.Spells?.Pending.Count ?? 0);
        int bm = (b.Spells?.Memorized.Count ?? 0) + (b.Spells?.Pending.Count ?? 0);
        Cmp("memorised spells", am, bm);
        Cmp("THAC0", a.Thac0Base, b.Thac0Base);
        if (!a.Saves.SequenceEqual(b.Saves))
            d.Add($"saves {string.Join(" ", a.Saves)} → {string.Join(" ", b.Saves)}");
        if (!a.ThiefSkills.SequenceEqual(b.ThiefSkills))
            d.Add($"thief skills {string.Join(" ", a.ThiefSkills)} → {string.Join(" ", b.ThiefSkills)}");
        Cmp("status", a.Status, b.Status);
        var ac = a.Appearance?.IconColors ?? [];
        var bc = b.Appearance?.IconColors ?? [];
        if (!ac.SequenceEqual(bc))
            d.Add($"icon colours {string.Join(" ", ac.Select(x => x.ToString("X2", CultureInfo.InvariantCulture)))} → {string.Join(" ", bc.Select(x => x.ToString("X2", CultureInfo.InvariantCulture)))}");
        if (a.Native?.Format != b.Native?.Format)
            d.Add($"record {a.Native?.Format ?? "none"} → {b.Native?.Format ?? "none"}");
        return d;
    }
}

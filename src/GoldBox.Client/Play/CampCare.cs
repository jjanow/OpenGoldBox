using System.Text.Json.Nodes;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;

namespace GoldBox.Client.Play;

/// <summary>
/// The camp-care options (docs/qol-plan.md lane A), read live from the Client settings. FIX is the shell's on every
/// game (<see cref="GoldBox.Core.Shell.ShellFix"/>, s193; no option). <see cref="SpellSets"/>: the Gold Box Companion's store / restore of memorised spells (no original has it).
/// A rest memorises again the spells cast since the last one on every game (the 1992 shell's standard, s193; backlog
/// step 18b, merge step 2): <see cref="ShellStandards"/> keeps a cast spell pending, <see cref="CampCare.ResetParty"/>
/// keeps the pending spells over the camp's entry and exit.
/// </summary>
public sealed class CampCareOptions
{
    public Func<bool> SpellSets { get; init; } = () => false;

    /// <summary>The chosen difficulty level; null = none chosen, play and Alter > LEVEL read the module's
    /// <c>difficulty.default</c> (<see cref="CampCare.LevelRule"/>; s207).</summary>
    public Func<DifficultyLevel?> Level { get; init; } = () => null;

    /// <summary>Alter > Level's pick: the new level becomes the setting (saved; it travels with the next Save).</summary>
    public Action<DifficultyLevel> SetLevel { get; init; } = _ => { };

    /// <summary>The stored spell sets (the engine save's qol section <c>spellSets</c>).</summary>
    public SpellSetStore Sets { get; init; } = new();
}

/// <summary>
/// The stored spell sets, one per character name: the spells memorised (and pending) when the set was stored, in slot
/// order. Kept in the engine save's qol section <c>spellSets</c>:
/// <c>{"members": [{"name": "BROTHER SEAN", "spells": [1, 3, 3]}, …]}</c> (spell ids of the module's spell table).
/// GBC only (no original has it).
/// </summary>
public sealed class SpellSetStore
{
    public const string SectionKey = "spellSets";

    private readonly Dictionary<string, List<int>> _sets = new(StringComparer.Ordinal);

    public IReadOnlyDictionary<string, List<int>> Sets => _sets;

    public void Clear() => _sets.Clear();

    public void Set(string name, IEnumerable<int> spells) => _sets[name] = [.. spells];

    public List<int>? For(string name) => _sets.TryGetValue(name, out var s) ? s : null;

    /// <summary>The section's JSON (null when no set is stored: the save then carries no section).</summary>
    public JsonNode? Write()
    {
        if (_sets.Count == 0)
            return null;
        var members = new JsonArray();
        foreach (var (name, spells) in _sets.OrderBy(p => p.Key, StringComparer.Ordinal))
            members.Add(new JsonObject
            {
                ["name"] = name,
                ["spells"] = new JsonArray([.. spells.Select(s => (JsonNode)JsonValue.Create(s))]),
            });
        return new JsonObject { ["members"] = members };
    }

    /// <summary>Takes a save's section back (null: an older save, or one from an original file: no sets).</summary>
    public void Read(JsonNode? node)
    {
        _sets.Clear();
        if (node?["members"] is not JsonArray members)
            return;
        foreach (var m in members)
        {
            if (m?["name"]?.GetValue<string>() is not { } name || m["spells"] is not JsonArray spells)
                continue;
            _sets[name] = [.. spells.Select(v => v?.GetValue<int>() ?? 0).Where(v => v is > 0 and < 0x80)];
        }
    }

    /// <summary>Registers the section with the session's QoL save sections.</summary>
    public void Register(GoldBox.Data.Module.QolSaveSections qol) => qol.Register(SectionKey, Write, Read, renamed: Renamed);

    private void Renamed(string old, string now)
    {
        if (_sets.Remove(old, out var s))
            _sets[now] = s;
    }
}

/// <summary>The camp menu's additions for the camp-care options (FIX, spell sets) and their screens.</summary>
public static class CampCare
{
    /// <summary>The options read live from <paramref name="settings"/>, the spell sets' save section registered with
    /// <paramref name="qol"/>.</summary>
    public static CampCareOptions Options(ClientSettings settings, GoldBox.Data.Module.QolSaveSections qol)
    {
        var o = new CampCareOptions
        {
            SpellSets = () => settings.CampSpellSets,
            Level = () => settings.DifficultyChoice,
            SetLevel = l =>
            {
                if (settings.DifficultyChoice == l)
                    return;
                settings.DifficultyChoice = l;
                settings.Save();
            },
        };
        o.Sets.Register(qol);
        return o;
    }

    /// <summary>
    /// The camp's entry and exit reset: Pools of Darkness's (tpov_006b:0221) on every game, the scroll flags only, so the
    /// spells cast since the last rest stay pending for the next rest (PoR's 0x17A45 dropped every pending memorised
    /// spell too; the shell's rest re-memorises, s193).
    /// </summary>
    public static void ResetParty(CampContext c)
    {
        foreach (var m in c.Party.Members)
            c.Spells.ResetScribe(m);
    }

    /// <summary>
    /// Whether the camp has FIX: on every game (the 1992 shell's FIX, standard, s193): Curse's rule on PoR and Curse
    /// (<see cref="CampContext.Fix"/>), SotSB's own.
    /// </summary>
    public static bool FixOffered(CampContext c) => c.Fix is not null || c.Sotsb || c.DkkRandom is not null;

    /// <summary>
    /// Alter > LEVEL's rule on this camp (the 1992 shell's LEVEL, standard on every game, s193): SotSB's level word $4CF4
    /// (<see cref="ClientPlayer"/>'s SotSB care) and CoK's (1–5, its CoK care), else the DIFFICULTY setting, read as the module's
    /// <c>difficulty.default</c> while none is chosen (s207); a pick sets it.
    /// </summary>
    public static DifficultyRule LevelRule(CampContext c) =>
        new(() => c.Care.Level() ?? c.Features.DefaultLevel, l => c.Care.SetLevel(l));

    /// <summary>
    /// The camp's FIX: the shell's (<see cref="ShellFix"/>) with this game's rule (<see cref="FixRulesOf"/>). Its quiet
    /// rests run as the camp's Rest does (handler messages on rows 18–22, the position line held) but without the
    /// rest-time menu, the stop question or the rest time shown. True when a rest was interrupted.
    /// </summary>
    public static bool Fix(CampContext c)
    {
        if (FixRulesOf(c) is not { } rules || ShellFix.Check(rules) != ShellFix.Outcome.Done)
            return false; // every program's FIX: nothing at all while nobody is hurt, the text box untouched
        var shown = c.OutsideMessages(resting: true);
        void OnEffect(EclCharacter t, EffectEvent e) => shown.Show(t, e, c.Effects);
        if (c.Effects is { } fx)
            fx.Event += OnEffect;
        c.Trade.HoldPositionLine(true);
        try
        {
            return ShellFix.Run(c.Dialog, rules);
        }
        finally
        {
            c.Trade.HoldPositionLine(false);
            if (c.Effects is { } fx2)
                fx2.Event -= OnEffect;
        }
    }

    /// <summary>
    /// This game's FIX rule: Secret of the Silver Blades' own (<see cref="SotsbCampFix"/>, <c>tpov_00e1:2f86</c>, with
    /// its cure texts), Death Knights' (<see cref="DkkCampFix"/>, <c>tpov_0057:2fd4</c>), Gateway's (<see cref="GtsfCampFix"/>), else Curse's (<see cref="CampFix"/>, <c>tpov_009d:2338</c>; Pool of Radiance's records give it
    /// Cure Light Wounds only). Null: the camp has none (a test's context).
    /// </summary>
    public static FixRules? FixRulesOf(CampContext c)
    {
        if (c.Sotsb)
            return VenueScreens.SotsbFixRules(c);
        if (c.DkkRandom is not null)
            return VenueScreens.DkkFixRules(c);
        if (c.Fix is not { } fix)
            return null;
        if (c.GtsfFix is { } gtsf)
            return new FixRules
            {
                Missing = () => gtsf.Needed() ? 1 : 0, // it also cures diseases and finishes spells
                Run = _ => gtsf.Run(new CampScreens.RestUi(c), () => c.Trade.RosterDrawn()),
            };
        return new FixRules
        {
            Missing = () => fix.Missing(),
            Run = _ => fix.Run(new CampScreens.RestUi(c), () => c.Trade.RosterDrawn()),
        };
    }

    /// <summary>MEMORIZE's line with SPELL SETS on (ours): the spells to memorise, then the sets' Store and Restore.</summary>
    public static readonly IReadOnlyList<string> SetsWords = ["MEMORIZE", "STORE", "RESTORE", "EXIT"];

    /// <summary>
    /// The shell's MEMORIZE with SPELL SETS on (the Gold Box Companion's store / restore; the camp's 40-column line has
    /// no room for a word of its own): MEMORIZE (the game's Memorize), STORE, RESTORE, EXIT, each with its message.
    /// </summary>
    public static void MemorizeWithSets(CampContext c)
    {
        IShellUi ui = c.Dialog;
        while (true)
        {
            switch (ui.MenuLine(null, SetsWords, new ShellMenuKeys { Hotkeys = "MSRE" }))
            {
                case 0:
                    CampScreens.Memorise(c);
                    return;
                case 1:
                    Say(c, Store(c.Care.Sets, c.Party.Members, c.Spells) > 0 ? "SPELLS STORED." : "NO SPELLS TO STORE.");
                    break;
                case 2:
                    int n = Restore(c.Care.Sets, c.Party.Members, c.Spells);
                    Say(c, n > 0 ? "SPELLS RESTORED: REST TO MEMORIZE." : "NO SPELLS TO RESTORE.");
                    break;
                default:
                    return;
            }
        }
    }

    private static void Say(CampContext c, string text)
    {
        for (int r = 18; r <= 22; r++)
            c.Dialog.Text.ClearRow(r);
        c.Dialog.Text.Put(19, 1, text, 10);
        c.Dialog.WaitKey();
        for (int r = 18; r <= 22; r++)
            c.Dialog.Text.ClearRow(r);
    }

    /// <summary>
    /// Store (GBC): every member with spell slots gets its set replaced by its memorised and pending spells in slot
    /// order (bit 7 dropped); a member with none memorised keeps no set. Returns the members stored.
    /// </summary>
    public static int Store(SpellSetStore store, IEnumerable<EclCharacter> party, CampSpells spells)
    {
        int n = 0;
        foreach (var c in party)
        {
            if (!CampSpells.HasSlots(c))
                continue;
            var set = new List<int>();
            for (int i = 0; i < CampSpells.SlotCount(c); i++)
                if (c[CampSpells.Memorised + i] is var b and not 0)
                    set.Add(b & 0x7F);
            if (set.Count == 0)
                continue;
            store.Set(c.Name, set);
            n++;
        }
        return n;
    }

    /// <summary>
    /// Restore (GBC; ours as pending memorising): for each member with a stored set, its pending spells are dropped
    /// (0x1798A) and every spell of the set not already memorised goes pending through Memorize's own rule (0x1813B:
    /// known, a slot of its class and level left), so the next rest memorises them in the usual time. Returns the
    /// spells made pending.
    /// </summary>
    public static int Restore(SpellSetStore store, IEnumerable<EclCharacter> party, CampSpells spells)
    {
        int n = 0;
        foreach (var c in party)
        {
            if (store.For(c.Name) is not { } set)
                continue;
            CampSpells.ResetMemorise(c);
            var have = new List<int>();
            for (int i = 0; i < CampSpells.SlotCount(c); i++)
                if (c[CampSpells.Memorised + i] is var b and not 0)
                    have.Add(b);
            foreach (int s in set)
            {
                if (have.Remove(s))
                    continue;
                if (s is <= 0 || s > spells.Table.Size || c.OffsetOf(CampSpells.Known) + s >= c.Record.Length || c[c.OffsetOf(CampSpells.Known) + s] == 0)
                    continue;
                if (spells.MarkMemorise(c, s))
                    n++;
            }
        }
        return n;
    }
}

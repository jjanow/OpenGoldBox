using System.Text.Json.Nodes;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Client.Play;

/// <summary>
/// The camp-care options (docs/qol-plan.md lane A), read live from the Client settings; all off = Pool of Radiance's
/// camp. <see cref="Fix"/>: the camp menu's FIX, ported from Curse of the Azure Bonds (docs/re/cotab-fix.md).
/// <see cref="SpellSets"/>: the Gold Box Companion's store / restore of memorised spells (no original has it).
/// <see cref="RestRememorise"/>: a rest memorises again the spells cast since (from the first later program that does).
/// </summary>
public sealed class CampCareOptions
{
    public Func<bool> Fix { get; init; } = () => false;
    public Func<bool> FixPools { get; init; } = () => false;
    public Func<bool> SpellSets { get; init; } = () => false;
    public Func<bool> RestRememorise { get; init; } = () => false;

    /// <summary>The DIFFICULTY option's level (docs/qol-plan.md lane G; null = ORIGINAL: Alter is PoR's).</summary>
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
    public void Register(GoldBox.Data.Module.QolSaveSections qol) => qol.Register(SectionKey, Write, Read);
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
            Fix = () => settings.CampFix,
            FixPools = () => settings.CampFixPools,
            SpellSets = () => settings.CampSpellSets,
            RestRememorise = () => settings.CampRestRememorise,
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
        // The cast's slot removal (START 0x202B) lives in Core, used by fights and the camp alike.
        FightSpells.KeepCastSpells = () => settings.CampRestRememorise;
        return o;
    }

    /// <summary>
    /// The camp's entry and exit reset (0x17A45): PoR drops every pending memorised spell and scroll flag of the
    /// party. With rest re-memorising on, Pools of Darkness's (tpov_006b:0221): the scroll flags only, so the spells
    /// cast since the last rest stay pending for the next rest.
    /// </summary>
    public static void ResetParty(CampContext c)
    {
        if (!c.Care.RestRememorise())
        {
            c.Spells.ResetParty(c.Party.Members);
            return;
        }
        foreach (var m in c.Party.Members)
            c.Spells.ResetScribe(m);
    }

    /// <summary>The sub-menu of the spell sets (ours): Store, Restore, Exit.</summary>
    public const string SetsMenu = "Store Restore Exit";

    /// <summary>
    /// Whether the camp menu has Fix: always on Curse (its own menu line, root:b00e, has it: DOSBox-X s121, the shipped
    /// save, "CAMP:SAVE VIEW MAGIC REST ALTER FIX EXIT"), on PoR with the option CAMP FIX.
    /// </summary>
    public static bool FixOffered(CampContext c) => c.Fix is not null && (c.CotabCast || c.Care.Fix());

    /// <summary>
    /// The camp menu line with the options on: Curse's line puts Fix before Exit ("Save View Magic Rest Alter Fix
    /// Exit", Curse root:b00e), the spell sets add "seTs" (hotkey T) after it. Curse's prompt has no trailing space,
    /// so its line starts one column earlier (items from column 5, the line 40 columns); with both additions the line
    /// alone fills row 24 and the prompt is left out. Off (PoR): the program's line and prompt as they are.
    /// </summary>
    public static (string Line, string? Prompt, IReadOnlyList<int>? Columns) MenuLine(CampContext c, string line, string? prompt)
    {
        bool fix = FixOffered(c), sets = c.Care.SpellSets();
        if (!fix && !sets)
            return (line, prompt, null);
        var words = line.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
        int exit = words.FindLastIndex(w => w.Length > 0 && char.ToUpperInvariant(w[0]) == 'E');
        if (exit < 0)
            exit = words.Count;
        var add = new List<string>();
        if (fix)
            add.Add("Fix");
        if (sets)
            add.Add("seTs");
        words.InsertRange(exit, add);
        string joined = string.Join(' ', words);
        string? p = prompt?.TrimEnd();
        int len = joined.Length;
        if (p is { Length: > 0 } && p.Length + 1 + len <= 40)
            return (joined, p, null);
        if (p is { Length: > 0 } && p.Length + len <= 40)
        {
            // Curse's layout: the items right after the prompt's colon (no gap); columns relative to the menu start.
            var (items, _) = CampScreens.ParseMenu(joined);
            var cols = new List<int>();
            int at = -1;
            foreach (var it in items)
            {
                cols.Add(at);
                at += it.Length + 1;
            }
            return (joined, p, cols);
        }
        return (joined, null, null);
    }

    /// <summary>
    /// SotSB's camp line (DS:03D7, Fix its own) with SPELL SETS on: "seTs" before Exit, 40 columns with SotSB's empty
    /// prompt, so the line fills row 24. Off: the program's line.
    /// </summary>
    public static string SotsbMenuLine(CampContext c, string line)
    {
        if (!c.Care.SpellSets())
            return line;
        var words = line.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
        int exit = words.FindLastIndex(w => w.Length > 0 && char.ToUpperInvariant(w[0]) == 'E');
        words.Insert(exit < 0 ? words.Count : exit, "seTs");
        return string.Join(' ', words);
    }

    /// <summary>SotSB's Alter > Level words (DS:0452), in its order: the level's value is the index.</summary>
    public const string LevelMenu = "Novice Squire Veteran Adept Champion";

    /// <summary>SotSB's Alter word for the level menu (DS:0429), hotkey L.</summary>
    public const string LevelWord = "Level";

    /// <summary>
    /// The Alter line with DIFFICULTY on (not ORIGINAL): SotSB's Alter (tpov_00e1:2054, "Order Drop Speed Icon Level
    /// Exit") has Level as the last word before Exit, so PoR's line gets it before its Exit. The line is then 37
    /// columns, too long for PoR's prompt as well on row 24's 40, so the prompt is left out (SotSB's Alter has none:
    /// an empty prompt, CS:2035). Off: PoR's line and prompt as they are.
    /// </summary>
    public static (string Line, string? Prompt, IReadOnlyList<int>? Columns) AlterLine(CampContext c, string line, string? prompt)
    {
        if (c.Care.Level() is null)
            return (line, prompt, null);
        var words = line.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
        int exit = words.FindLastIndex(w => w.Length > 0 && char.ToUpperInvariant(w[0]) == 'E');
        words.Insert(exit < 0 ? words.Count : exit, LevelWord);
        string joined = string.Join(' ', words);
        string? p = prompt?.TrimEnd();
        return p is { Length: > 0 } && p.Length + 1 + joined.Length <= 40 ? (joined, p, null) : (joined, null, null);
    }

    /// <summary>
    /// Alter > Level (SotSB tpov_00e1:1db0): the five words on row 24 with no prompt, the current level lit (DS:8A61 =
    /// level + 1); a pick (Enter, a click, the pad's A, or the word's first letter) sets the level, Cancel keeps it;
    /// Home / End (any extended key) pick a member and keep it. Then back to Alter, nothing else shown (SotSB draws no
    /// message).
    /// </summary>
    public static void Level(CampContext c)
    {
        if (c.Care.Level() is not { } now)
            return;
        var (items, keys) = CampScreens.ParseMenu(LevelMenu);
        int i = c.Dialog.Ask(new ChoiceRequest(null, items, false, items.Count)
        {
            Hotkeys = keys,
            Selected = (int)now,
            SelectedAlways = true, // NOVICE (0) too
            Animates = true, // tpov_00e1:1de8: the menu routine's first flag 1 (the picture animates), as Alter's
            PartySelect = true, // an extended key: the party selection, the level kept (tpov_00e1:1db0 → tpov_0100:39ae)
            ExtendedKeysPickFirst = true,
        }.SotsbMembers(c.Sotsb)) is int a ? a : items.Count;
        if (i is ChoiceRequest.PreviousMember or ChoiceRequest.NextMember or ChoiceRequest.FirstMember || i <= TradeContext.MemberPick)
        {
            c.Trade.SelectMember(i);
            return;
        }
        if (i >= 0 && i < items.Count)
            c.Care.SetLevel((DifficultyLevel)i);
    }

    /// <summary>The camp menu's keys of the options (F: FIX, T: spell sets); true when a FIX rest was interrupted.</summary>
    public static bool Command(CampContext c, char key)
    {
        switch (key)
        {
            case 'F' when FixOffered(c):
                return Fix(c);
            case 'T' when c.Care.SpellSets():
                Sets(c);
                return false;
        }
        return false;
    }

    /// <summary>
    /// FIX (Curse tpov_009d:2338, <see cref="CampFix"/>): the rest runs as the camp's Rest does (handler messages on
    /// rows 18–22, the position line held) but without the rest-time menu, the stop question or the rest time shown.
    /// </summary>
    public static bool Fix(CampContext c)
    {
        if (c.Fix!.Missing() == 0)
            return false; // tpov_009d:2338 / PoD tpov_006b:26f2: nothing at all, the text box untouched
        if (c.Fix.Pools() && c.Memory.Read(CampSpells.NoMagicCell(c.Memory)) != 0)
            return false; // PoD's gate (no magic here): nothing at all either
        var shown = c.OutsideMessages(resting: true);
        void OnEffect(EclCharacter t, EffectEvent e) => shown.Show(t, e, c.Effects);
        if (c.Effects is { } fx)
            fx.Event += OnEffect;
        // PoD's FIX names each cured member with its text and a pause; ours shows PoR's spell text for the same cure.
        c.Fix!.Said = (t, e) =>
        {
            if (CombatText.SpellMessage(e) is { } m)
            {
                string text = c.Resources.CombatTexts[m.Text];
                shown.Message(t, text.Length > 40 ? text[..40] : text, true);
            }
        };
        c.Trade.HoldPositionLine(true);
        try
        {
            bool interrupted = c.Fix!.Run(new CampScreens.RestUi(c), () => c.Trade.RosterDrawn());
            c.Dialog.Text.Clear(); // tpov_00b6:0cef ends with the text box cleared
            return interrupted;
        }
        finally
        {
            c.Fix!.Said = null;
            c.Trade.HoldPositionLine(false);
            if (c.Effects is { } fx2)
                fx2.Event -= OnEffect;
        }
    }

    /// <summary>The spell sets' sub-menu: Store, Restore, Exit (ours; the GBC's two commands).</summary>
    public static void Sets(CampContext c)
    {
        while (true)
        {
            char k = CampScreens.Menu(c, SetsMenu, "SPELLS:", partySelect: false);
            switch (k)
            {
                case 'S':
                    Say(c, Store(c.Care.Sets, c.Party.Members, c.Spells) > 0 ? "SPELLS STORED." : "NO SPELLS TO STORE.");
                    break;
                case 'R':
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

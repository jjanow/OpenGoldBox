using System.Globalization;
using GoldBox.Characters;

namespace GoldBox.Client.Screens;

/// <summary>
/// The character manager's editor (docs/character-format.md section 10, <see cref="CharacterEditor"/>): abilities, levels, hit
/// points, experience, age, status, known spells, items and effects of a library character, each inside what its record
/// holds. Left / right (keys, d-pad, stick) or a click on the − / + marks step a value; Confirm or a click toggles or
/// opens. Nothing is stored until SAVE, which marks the character edited and writes an "edit" history entry with every
/// change; CANCEL (or backing out) drops the draft. Not a screen of any original program (GBC has one).
/// </summary>
public sealed partial class CharactersScreen
{
    /// <summary>Spell names by id (the program's names, PoR's table), for the editor's spell list; null = numbers only.</summary>
    public Func<int, string?>? SpellName { get; init; }

    /// <summary>Item names from a record (the engine's naming), for the editor's item list; null = type numbers.</summary>
    public Func<byte[], string>? ItemName { get; init; }

    /// <summary>The names above are Champions of Krynn's (the running game): its spell and item word numbers are its own,
    /// so they name its characters' only, and the other games' names never do.</summary>
    public bool CokNames { get; init; }

    /// <summary>The names of <see cref="SpellName"/> and <see cref="ItemName"/> are Death Knights' own.</summary>
    public bool DkkNames { get; init; }

    /// <summary>The native format whose spells <see cref="SpellName"/> names past PoR's 56 (the running game's own), when it
    /// is Curse, Silver Blades or Pools; null: numbers only there.</summary>
    public string? NamesFormat { get; init; }

    private static bool IsDkk(CharacterDocument c) => c.Native?.Format == DkkCharacterCodec.FormatId;

    private static bool IsCok(CharacterDocument c) => c.Native?.Format == CokCharacterCodec.FormatId;

    private CharacterDocument? _draft;
    private readonly List<CharacterEditor.Change> _draftChanges = [];

    private static readonly string[] AbilityFields = ["str", "strExc", "int", "wis", "dex", "con", "cha"];

    private Page EditPage(CharacterDocument c)
    {
        _draft = c;
        _draftChanges.Clear();
        return EditMain();
    }

    /// <summary>One edit on the draft (an <see cref="CharacterEditor"/> FIELD=VALUE); a refusal shows as the note.</summary>
    private void Edit(string edit)
    {
        if (_draft is null)
            return;
        try
        {
            var (c, changes) = CharacterEditor.Apply(_draft, [edit]);
            _draft = c;
            _draftChanges.AddRange(changes);
        }
        catch (ArgumentException e)
        {
            _note = Fit(e.Message.ToUpperInvariant(), 37);
        }
    }

    /// <summary>A step row's step, then the page made again (same selection).</summary>
    private void Step(Action<bool> step, bool forward)
    {
        _note = "";
        step(forward);
        RebuildCurrent();
    }

    private void RebuildCurrent()
    {
        if (Current.Rebuild is not { } make)
            return;
        int sel = _selected, top = _top;
        _pages.Pop();
        _pages.Push(make());
        _selected = Math.Clamp(sel, 0, Current.Rows.Count - 1);
        _top = Math.Clamp(top, 0, Math.Max(0, Current.Rows.Count - 1));
    }

    /// <summary>Runs a row's action, then the page made again (a toggle row).</summary>
    private Action Then(Action a) => () =>
    {
        a();
        RebuildCurrent();
    };

    private static string N(long v) => v.ToString(CultureInfo.InvariantCulture);

    private Page EditMain()
    {
        var c = _draft!;
        var rows = new List<(string, Action)>();
        var steps = new Dictionary<int, Action<bool>>();
        void StepRow(string label, Action<bool> step)
        {
            steps[rows.Count] = step;
            rows.Add((Fit(label, 30), () => Step(step, true)));
        }
        var a = c.Abilities;
        int Ability(string f) => f switch
        {
            "str" => a.Str, "strExc" => a.StrExc, "int" => a.Int, "wis" => a.Wis, "dex" => a.Dex, "con" => a.Con, _ => a.Cha,
        };
        foreach (var f in AbilityFields)
        {
            string name = f == "strExc" ? "STR EXC" : f.ToUpperInvariant();
            int v = Ability(f);
            StepRow($"{name,-8}{N(v)}", up => Edit($"{f}={N(v + (up ? 1 : -1))}"));
        }
        foreach (var cl in c.Classes)
        {
            var cls = cl.Class;
            int v = cl.Level;
            StepRow($"LEVEL {cls.ToUpperInvariant()} {N(v)}", up => Edit($"level.{cls}={N(v + (up ? 1 : -1))}"));
        }
        var hp = c.HitPoints;
        StepRow($"HP      {N(hp.Current)}", up => Edit($"hp={N(hp.Current + (up ? 1 : -1))}"));
        StepRow($"MAX HP  {N(hp.Max)}", up => Edit($"hpMax={N(hp.Max + (up ? 1 : -1))}"));
        StepRow($"XP      {N(c.Experience)} (1000S)", up => Edit($"xp={N(Math.Max(0, c.Experience + (up ? 1000 : -1000)))}"));
        StepRow($"AGE     {N(c.Age)}", up => Edit($"age={N(c.Age + (up ? 1 : -1))}"));
        var statuses = CharacterTerms.Statuses;
        int si = Math.Max(0, statuses.ToList().IndexOf(c.Status));
        StepRow($"STATUS  {c.Status.ToUpperInvariant()}",
            up => Edit($"status={statuses[(si + (up ? 1 : statuses.Count - 1)) % statuses.Count]}"));
        if (IsCok(c) || IsDkk(c))
        {
            void KrynnRow(string field, string cls, string? value, IReadOnlyList<string> terms)
            {
                if (value is null && c.Classes.All(x => x.Class != cls))
                    return;
                string[] all = ["none", .. terms];
                int at = Math.Max(0, Array.IndexOf(all, value));
                StepRow($"{field.ToUpperInvariant(),-8}{(value ?? "none").ToUpperInvariant()}",
                    up => Edit($"{field}={all[(at + (up ? 1 : all.Length - 1)) % all.Length]}"));
            }
            KrynnRow("order", "knight", c.Krynn?.Order, CharacterTerms.KnightOrders);
            KrynnRow("deity", "cleric", c.Krynn?.Deity, CharacterTerms.Deities);
            KrynnRow("robe", "magic-user", c.Krynn?.Robe, CharacterTerms.Robes);
        }
        if (c.Spells is { } sp)
            rows.Add(($"SPELLS: {N(sp.Known.Count)} KNOWN", () => Open(SpellsPage(0))));
        rows.Add(($"ITEMS: {N(c.Items.Count)}", () => Open(ItemsPage())));
        rows.Add(($"EFFECTS: {N(c.Effects.Count)}", () => Open(EffectsPage())));
        if (c.Drain is not null)
            rows.Add(("CLEAR THE DRAIN", Then(() => Edit("drain=none"))));
        rows.Add(($"SAVE ({N(_draftChanges.Count)} CHANGES)", SaveDraft));
        rows.Add(("CANCEL", CancelDraft));
        return new Page("EDIT " + c.Name.ToUpperInvariant(), [], rows) { Steps = steps, Rebuild = EditMain };
    }

    private void SaveDraft()
    {
        if (_draft is not { } c)
            return;
        string name = c.Name.ToUpperInvariant();
        if (_draftChanges.Count == 0)
        {
            CancelDraft();
            _note = "NOTHING CHANGED.";
            return;
        }
        _lib.Put(c, "edit", c.Native?.Format, string.Join("; ", _draftChanges));
        int n = _draftChanges.Count;
        _draft = null;
        _draftChanges.Clear();
        Back();
        Refresh(c.Id);
        _note = $"{name}: {N(n)} CHANGES SAVED (EDITED).";
    }

    private void CancelDraft()
    {
        _draft = null;
        _draftChanges.Clear();
        Back();
    }

    private Page SpellsPage(int _)
    {
        var c = _draft!;
        var sp = c.Spells!;
        int count = CharacterEditor.LimitsOf(c).SpellCount;
        var rows = new List<(string, Action)>
        {
            ("LEARN EVERY SPELL", Then(() => Edit("spells=all"))),
            ("FORGET EVERY SPELL", Then(() => Edit("spells=none"))),
            ($"CLEAR MEMORISED ({N(sp.Memorized.Count + sp.Pending.Count)})", Then(() => Edit("memorized=none"))),
        };
        for (int id = 1; id <= count; id++)
        {
            int s = id;
            bool known = sp.Known.Contains(s);
            // ids 1..56 are PoR's spells in every table but the Krynn games'; past them each game's are its own, named when that game runs
            string name = IsCok(c) == CokNames && IsDkk(c) == DkkNames && (CokNames || DkkNames || s <= PorCharacterCodec.SpellCount || (NamesFormat is { } own && own == c.Native?.Format)) && SpellName?.Invoke(s) is { Length: > 0 } nm
                ? nm.Trim().ToUpperInvariant() : "SPELL";
            rows.Add(($"{N(s),3} {Fit(name, 22),-22} {(known ? "KNOWN" : "-")}", Then(() => Edit(known ? $"spell-={N(s)}" : $"spell+={N(s)}"))));
        }
        rows.Add(("BACK", Back));
        return new Page("SPELLS: " + c.Name.ToUpperInvariant(), [], rows) { Rebuild = () => SpellsPage(0) };
    }

    private string ItemLabel(CharacterItem it)
    {
        // an Amiga item (65 bytes) is named through its DOS view: same fields, same word ids
        var raw = it.Raw is { Length: PorAmigaLayout.ItemSize } a ? PorAmigaLayout.ItemDosView(a) : it.Raw;
        string name = ItemName is { } f && (it.Table == CokCharacterCodec.TableId) == CokNames
            && (it.Table == DkkCharacterCodec.TableId) == DkkNames && raw is { Length: PorCharacterCodec.ItemSize } ? f(raw).Trim() : $"TYPE {N(it.Type)}";
        return $"{(it.Readied ? "*" : " ")}{Fit(name.ToUpperInvariant(), 24),-24} {(it.Plus >= 0 ? "+" : "")}{N(it.Plus)}";
    }

    private Page ItemsPage()
    {
        var c = _draft!;
        var rows = new List<(string, Action)>();
        for (int i = 0; i < c.Items.Count; i++)
        {
            int k = i;
            rows.Add((ItemLabel(c.Items[i]), () => Open(ItemPage(k))));
        }
        rows.Add(("BACK", Back));
        return new Page("ITEMS: " + c.Name.ToUpperInvariant(), ["* = READIED"], rows) { Rebuild = ItemsPage };
    }

    private Page ItemPage(int index)
    {
        var c = _draft!;
        if (index >= c.Items.Count)
            return ItemsPage();
        var it = c.Items[index];
        string at = N(index + 1);
        var rows = new List<(string, Action)>();
        var steps = new Dictionary<int, Action<bool>>();
        void StepRow(string label, Action<bool> step)
        {
            steps[rows.Count] = step;
            rows.Add((Fit(label, 30), () => Step(step, true)));
        }
        StepRow($"PLUS       {N(it.Plus)}", up => Edit($"item.{at}.plus={N(it.Plus + (up ? 1 : -1))}"));
        StepRow($"SAVE BONUS {N(it.SaveBonus)}", up => Edit($"item.{at}.saveBonus={N(it.SaveBonus + (up ? 1 : -1))}"));
        StepRow($"COUNT      {N(it.Count)}", up => Edit($"item.{at}.count={N(it.Count + (up ? 1 : -1))}"));
        StepRow($"VALUE      {N(it.Value)}", up => Edit($"item.{at}.value={N(it.Value + (up ? 10 : -10))}"));
        rows.Add(($"READIED    {(it.Readied ? "YES" : "NO")}", Then(() => Edit($"item.{at}.readied={(it.Readied ? "no" : "yes")}"))));
        bool identified = ItemIdentification.Identified(it);
        rows.Add(($"IDENTIFIED {(identified ? "YES" : "NO")}", Then(() => Edit($"item.{at}.identified={(identified ? "no" : "yes")}"))));
        rows.Add(($"CURSED     {(it.Cursed ? "YES" : "NO")}", Then(() => Edit($"item.{at}.cursed={(it.Cursed ? "no" : "yes")}"))));
        rows.Add(("REMOVE THE ITEM", () =>
        {
            Edit($"item-={at}");
            Back();
        }));
        rows.Add(("BACK", Back));
        return new Page(Fit(ItemLabel(it).Trim(), 36), [$"TYPE {N(it.Type)}  WEIGHT {N(it.Weight)}  WORDS {string.Join(" ", it.NameWords)}"], rows)
        {
            Steps = steps,
            Rebuild = () => ItemPage(index),
        };
    }

    private Page EffectsPage()
    {
        var c = _draft!;
        var rows = new List<(string, Action)>();
        for (int i = 0; i < c.Effects.Count; i++)
        {
            int k = i;
            var e = c.Effects[i];
            rows.Add(($"ID {N(e.Id),3}  MINUTES {N(e.Minutes),5}  PARAM {N(e.Param)}", () => Open(EffectPage(k))));
        }
        if (c.Effects.Count > 0)
            rows.Add(("REMOVE EVERY EFFECT", Then(() => Edit("effects=none"))));
        rows.Add(("BACK", Back));
        return new Page("EFFECTS: " + c.Name.ToUpperInvariant(), ["MINUTES 0 = PERMANENT"], rows) { Rebuild = EffectsPage };
    }

    private Page EffectPage(int index)
    {
        var c = _draft!;
        if (index >= c.Effects.Count)
            return EffectsPage();
        var e = c.Effects[index];
        string at = N(index + 1);
        var rows = new List<(string, Action)>();
        var steps = new Dictionary<int, Action<bool>>();
        void StepRow(string label, Action<bool> step)
        {
            steps[rows.Count] = step;
            rows.Add((Fit(label, 30), () => Step(step, true)));
        }
        StepRow($"MINUTES {N(e.Minutes)} (10S)", up => Edit($"effect.{at}.minutes={N(Math.Max(0, e.Minutes + (up ? 10 : -10)))}"));
        StepRow($"PARAM   {N(e.Param)}", up => Edit($"effect.{at}.param={N(e.Param + (up ? 1 : -1))}"));
        rows.Add(("REMOVE THE EFFECT", () =>
        {
            Edit($"effect-={at}");
            Back();
        }));
        rows.Add(("BACK", Back));
        return new Page($"EFFECT {N(e.Id)}", ["EFFECTS ARE THE GAME'S OWN NUMBERS;", "A WRONG CHANGE MAY BREAK PLAY."], rows)
        {
            Steps = steps,
            Rebuild = () => EffectPage(index),
        };
    }
}

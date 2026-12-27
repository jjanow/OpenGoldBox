using System.Text.Json;
using System.Text.Json.Nodes;
using GoldBox.Core.Ecl;

namespace GoldBox.Data.Module.Por;

/// <summary>
/// Pool of Radiance's vault, ours (docs/community-issues.md POR-Q2): the original has none. New Phlan's temples keep it
/// (the temple's line has VAULT there); the party leaves and takes back money and items on the shell's vault
/// (<see cref="GoldBox.Core.Shell.ShellVault"/>). It belongs to the running game: the save section <c>qol.vault</c>
/// (<see cref="QolSaveSections"/>), so a load brings its own, a save without the section has an empty one, and a new game
/// starts with none. The DOS game's files have no place for it: an export names what stays behind
/// (<see cref="ExportNotes"/>).
/// </summary>
public sealed class PorVault
{
    /// <summary>The engine save's section key.</summary>
    public const string SectionKey = "vault";

    /// <summary>Copper, silver, electrum, gold, platinum, gems, jewelry, as the pool DS:67F4.</summary>
    public const int Kinds = 7;

    /// <summary>The script of New Phlan, whose temples have the vault.</summary>
    public const int NewPhlan = 0;

    private uint[] _money = new uint[Kinds];
    private List<byte[]> _items = [];

    /// <summary>The pool and the treasure list while the vault's screen works on them (<see cref="Open"/>).</summary>
    private (uint[] Pool, List<byte[]> Treasure)? _open;

    /// <summary>What the vault holds now, its open screen's changes included.</summary>
    public IReadOnlyList<uint> Money => _open?.Pool ?? _money;
    public IReadOnlyList<byte[]> Items => _open?.Treasure ?? _items;

    public bool Empty => Money.All(m => m == 0) && Items.Count == 0;

    public void Register(QolSaveSections qol) => qol.Register(SectionKey, Write, Read);

    /// <summary>
    /// Runs the vault's screen on the venue's own pool and treasure list: both hold the vault while <paramref name="screen"/>
    /// runs, then what is left is kept and the venue has its own back. On every way out, an interrupted one too: what was
    /// moved is then in the party or in the vault, never in both.
    /// </summary>
    public void Open(uint[] pool, List<byte[]> treasure, Action screen)
    {
        if (pool.Length != Kinds)
            throw new ArgumentException($"a pool of {Kinds} kinds expected", nameof(pool));
        var ownPool = (uint[])pool.Clone();
        var ownTreasure = treasure.ToList();
        _money.CopyTo(pool, 0);
        treasure.Clear();
        treasure.AddRange(_items);
        _open = (pool, treasure);
        try
        {
            screen();
        }
        finally
        {
            _money = (uint[])pool.Clone();
            _items = [.. treasure];
            _open = null;
            ownPool.CopyTo(pool, 0);
            treasure.Clear();
            treasure.AddRange(ownTreasure);
        }
    }

    private JsonNode? Write() => Empty ? null : JsonSerializer.SerializeToNode(new SotsbVaultDocument
    {
        Money = [.. Money],
        Items = [.. Items.Select(r => new RecordDocument { Fields = PorRecordFields.Item.Decode(r), Raw = [.. r] })],
    }, ModuleJson.Options);

    /// <summary>Takes a save's section. One that is there and can't be read fails the load: an emptied vault would be written
    /// over the real one by the next save.</summary>
    private void Read(JsonNode? node)
    {
        var (money, items) = Parse(node);
        _money = money;
        _items = items;
    }

    private static (uint[] Money, List<byte[]> Items) Parse(JsonNode? node)
    {
        if (node is null)
            return (new uint[Kinds], []);
        var doc = node.Deserialize<SotsbVaultDocument>(ModuleJson.Options) ?? throw new FormatException("engine save: the vault can't be read");
        if (doc.Money.Count != Kinds || doc.Items.Any(i => i.Raw.Length != EclCharacter.ItemRecordSize))
            throw new FormatException("engine save: the vault's money or items don't have Pool of Radiance's layout");
        return ([.. doc.Money], [.. doc.Items.Select(i => (byte[])[.. i.Raw])]);
    }

    /// <summary>What an export to the DOS game's files leaves behind: one line when the save's vault holds anything.</summary>
    public static IEnumerable<string> ExportNotes(EngineSaveDocument save)
    {
        if (save.Por is null || save.Qol is null || !save.Qol.TryGetValue(SectionKey, out var node) || node is null)
            yield break;
        var (money, items) = Parse(node);
        long coins = money.Take(5).Sum(m => (long)m), stones = money.Skip(5).Sum(m => (long)m);
        var held = new List<string>();
        if (items.Count > 0)
            held.Add($"{items.Count} item{(items.Count == 1 ? "" : "s")}");
        if (coins > 0)
            held.Add($"{coins} coin{(coins == 1 ? "" : "s")}");
        if (stones > 0)
            held.Add($"{stones} gem{(stones == 1 ? "" : "s")} or jewelry");
        if (held.Count > 0)
            yield return $"not exported, the DOS game has no vault: {string.Join(", ", held)}. Take them out and save again to bring them along";
    }
}

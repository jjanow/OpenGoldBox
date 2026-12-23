using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests.Support;

/// <summary>A private fixture of <c>tools/scripts/dkk_party_oracle.py</c> (<c>dkk/program-v1.10/NAME.json</c>): the program's
/// tables and cases.</summary>
public sealed class DkkProgramFixture : IDisposable
{
    public static string? Find(string name)
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "dkk", "program-v1.10", name);
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    private readonly JsonDocument _doc;

    /// <summary>The program's data segment: the dumped ranges, else 0.</summary>
    public byte[] Ds { get; } = new byte[0x10000];

    public JsonElement Root => _doc.RootElement;

    public IEnumerable<JsonElement> Cases => Root.GetProperty("cases").EnumerateArray();

    public DkkProgramFixture(string name)
    {
        _doc = JsonDocument.Parse(File.ReadAllBytes(Find(name)!));
        foreach (var p in Root.GetProperty("ds").EnumerateObject())
            Convert.FromHexString(p.Value.GetString()!).CopyTo(Ds, Convert.ToInt32(p.Name, 16));
        if (Root.TryGetProperty("itemTable", out var items))
            Convert.FromHexString(items.GetString()!).CopyTo(Ds, KrynnTables.Dkk.ItemTable);
    }

    /// <summary>The recalculation as the program has it (its original bugs kept).</summary>
    public static CokRecalc Recalc(byte[] ds) =>
        new(ds, KrynnTables.Dkk) { FaithfulThiefRaceRows = true, FaithfulThiefWrap = true, ThiefDexAsProgram = true };

    public static EclCharacter Character(JsonElement k, string key = "record")
    {
        var c = new EclCharacter(Convert.FromHexString(k.GetProperty(key).GetString()!), DkkRecord.Size, CreatureLayout.Dkk);
        if (k.TryGetProperty("effects", out var effects))
            foreach (var e in effects.EnumerateArray())
            {
                var node = new byte[EclCharacter.EffectRecordSize];
                Convert.FromHexString(e.GetString()!).CopyTo(node, 0);
                c.Effects.Add(node);
            }
        if (k.TryGetProperty("items", out var items))
            foreach (var it in items.EnumerateArray())
                c.Items.Add(Convert.FromHexString(it.GetString()!));
        return c;
    }

    /// <summary>The first differences to the case's record with <c>changed</c> applied (list pointers aside), or "".</summary>
    public static string Diff(JsonElement k, byte[] got)
    {
        var want = Convert.FromHexString(k.GetProperty("record").GetString()!);
        foreach (var p in k.GetProperty("changed").EnumerateObject())
            want[Convert.ToInt32(p.Name, 16)] = (byte)p.Value.GetInt32();
        return Diff(want, got);
    }

    public static string Diff(byte[] want, byte[] got) => string.Join(", ", Enumerable.Range(0, want.Length)
        .Where(i => i is not ((>= 0x3A and < 0x3E) or (>= 0x7D and < 0xB5) or (>= 0xC2 and < 0xC6)) && want[i] != got[i])
        .Select(i => $"{i:X}: {got[i]} want {want[i]}").Take(8));

    public void Dispose() => _doc.Dispose();
}

/// <summary>A fact that needs a file of <see cref="DkkProgramFixture"/>; skipped without it.</summary>
public sealed class DkkProgramFactAttribute : FactAttribute
{
    public DkkProgramFactAttribute(string name)
    {
        if (DkkProgramFixture.Find(name) is null)
            Skip = "needs the private fixture dkk/program-v1.10/" + name;
    }
}

/// <summary>A theory that needs a file of <see cref="DkkProgramFixture"/>; skipped without it.</summary>
public sealed class DkkProgramTheoryAttribute : TheoryAttribute
{
    public DkkProgramTheoryAttribute(string name)
    {
        if (DkkProgramFixture.Find(name) is null)
            Skip = "needs the private fixture dkk/program-v1.10/" + name;
    }
}

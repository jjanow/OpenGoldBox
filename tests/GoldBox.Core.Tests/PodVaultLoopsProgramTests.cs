using System.IO.Compression;
using System.Text;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using Xunit;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's vault menu (<see cref="PodVaultLoops"/>) against the program: the private fixture
/// <c>pod/program-v1.10/pod_vault.json.gz</c> (<c>tools/scripts/pod_vault_oracle.py GAMEDIR 400</c>). Every call out is
/// compared in order (the clears, the party list, the folder test, the frees, the vault read, the word table, the words
/// added, the menu with its lit word, the member's line and key, the entries, the box, the write and the reset), then
/// the member's coin words and items, the pool, the treasure list, DS:AAE5 and DS:880C after. The routines behind the
/// entries are the oracle's traps (each confirmed elsewhere).
/// </summary>
public class PodVaultLoopsProgramTests
{
    private const int Rec = 0x1FE;
    private static readonly int[] Coins = [0x14B, 0x14D, 0x14F];

    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "pod_vault.json.gz");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class LoopFactAttribute : FactAttribute
    {
        public LoopFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture pod/program-v1.10/pod_vault.json.gz";
        }
    }

    private static JsonElement Root()
    {
        using var gz = new GZipStream(File.OpenRead(File_!), CompressionMode.Decompress);
        using var doc = JsonDocument.Parse(gz);
        return doc.RootElement.Clone();
    }

    /// <summary>The fake host: answers from the case's script, logs in the oracle's words.</summary>
    private sealed class Calls(EclCharacter current, List<byte[]> all, List<byte[]> treasure, List<byte[]> vault,
        uint[] pool, uint[] vpool, string path, string words, JsonElement script, byte lit, byte extended) : IPodVaultCalls
    {
        public readonly List<string> Log = [];
        private readonly Dictionary<string, Queue<JsonElement>> q = script.EnumerateObject()
            .ToDictionary(p => p.Name, p => new Queue<JsonElement>(p.Value.EnumerateArray()));

        private JsonElement? Next(string k) => q.TryGetValue(k, out var s) && s.Count > 0 ? s.Dequeue() : null;
        private int Take_(string k, int fallback) => Next(k) is { } v ? v.GetInt32() : fallback;
        private string It(byte[] item) => all.FindIndex(x => ReferenceEquals(x, item)) is var i and >= 0 ? i.ToString() : "x";

        private byte c578 = 7;
        public byte GameMode { get; set; }
        public byte C578 { set => c578 = value; }
        public byte Ae62 { set { } }
        public byte Lit { get; set; } = lit;
        public byte Extended { get; set; } = extended;
        public EclCharacter Current => current;
        public bool TreasureHasItems => treasure.Count > 0;
        public bool PoolHasMoney => pool.Any(p => p != 0);
        public string SavePath => path;

        public void Clear() => Log.Add($"clear,{c578}");
        public void Party() => Log.Add("party,0");

        public bool FolderOk()
        {
            Log.Add("folder");
            return Take_("folder", 1) != 0;
        }

        public void Reset() => Log.Add("reset");

        public void FreeFirst()
        {
            Log.Add($"free,{It(treasure[0])}");
            treasure.RemoveAt(0);
        }

        public void ClearTreasure() => treasure.Clear();

        public void ReadVault()
        {
            Log.Add("vaultread");
            treasure.Clear();
            treasure.AddRange(vault);
            vpool.CopyTo(pool, 0);
        }

        public void ClearWords() => Log.Add("fill,ab0e,40");
        public void Add(byte code) => Log.Add($"add,{code}");

        public byte Menu()
        {
            Log.Add($"menu,,{words},1,0,{Lit}");
            if (Next("menu") is not { } a)
            {
                Extended = 0;
                return 5;
            }
            var v = a.EnumerateArray().Select(x => x.GetInt32()).ToArray();
            Lit = (byte)v[1];
            Extended = (byte)v[2];
            return (byte)v[0];
        }

        public void MemberLine(bool on) => Log.Add($"hpline,0,{(on ? 1 : 0)}");
        public void MemberKey(byte key) => Log.Add($"memberkey,{key}");

        public void View()
        {
            Log.Add("view");
            Take_("viewdone", 0);
        }

        public void Take()
        {
            Log.Add("take");
            if (Take_("takeall", 0) != 0)
            {
                treasure.Clear();
                Array.Clear(pool);
            }
        }

        public void Pool()
        {
            Log.Add("pool");
            if (Next("poolpool") is { } p)
                pool[0] = unchecked((uint)p.GetInt32());
        }

        public void DropMoney()
        {
            Log.Add("dropmoney,0");
            if (Take_("dropall", 0) != 0)
                foreach (int off in Coins)
                    current.Record[off] = current.Record[off + 1] = 0;
        }

        public void ClearBox() => Log.Add("clearbox2,1,17,38,22");

        public void Items()
        {
            Log.Add("items");
            Take_("itemsdone", 0);
            if (Take_("itemsall", 0) != 0)
                current.Items.Clear();
        }

        public void Write(string name) => Log.Add($"write,{name}");
    }

    [LoopFact]
    public void Vault_menu_matches_PoD_tpov_0046_000e()
    {
        var root = Root();
        var t = root.GetProperty("texts");
        string words = t.GetProperty("words").GetString()!;
        Assert.Equal(PodVaultLoops.TempFile, t.GetProperty("file").GetString());
        var fails = new List<string>();
        var seen = new Dictionary<string, int>();
        int n = 0;
        foreach (var k in root.GetProperty("cases").EnumerateArray())
        {
            n++;
            var rec = Convert.FromHexString(k.GetProperty("party")[0].GetString()!);
            var m0 = new EclCharacter(rec, Rec, CreatureLayout.Pod) { Name = Encoding.Latin1.GetString(rec, 1, Math.Min((int)rec[0], 15)) };
            var all = k.GetProperty("items").EnumerateArray().Select(p => Convert.FromHexString(p.GetString()!)).ToList();
            int old = k.GetProperty("old").GetInt32(), nv = k.GetProperty("vault").GetInt32();
            var treasure = all.Take(old).ToList();
            var vault = all.Skip(old).Take(nv).ToList();
            m0.Items.AddRange(all.Skip(old + nv));
            static uint[] U(JsonElement a) => a.EnumerateArray().Select(p => unchecked((uint)p.GetInt64())).ToArray();
            var pool = U(k.GetProperty("pool"));
            var calls = new Calls(m0, all, treasure, vault, pool, U(k.GetProperty("vpool")), k.GetProperty("path").GetString()!,
                words, k.GetProperty("script"), (byte)k.GetProperty("lit").GetInt32(), (byte)k.GetProperty("aae6").GetInt32());
            PodVaultLoops.Menu(calls);
            var want = k.GetProperty("calls").EnumerateArray().Select(c => c.GetString()!).ToList();
            if (!want.SequenceEqual(calls.Log))
            {
                int at = 0;
                while (at < want.Count && at < calls.Log.Count && want[at] == calls.Log[at])
                    at++;
                fails.Add($"case {n}: first difference at call {at}: program [{string.Join(" | ", want.Skip(at).Take(6))}], engine [{string.Join(" | ", calls.Log.Skip(at).Take(6))}]");
            }
            var after = Convert.FromHexString(k.GetProperty("party_after")[0].GetString()!);
            foreach (int off in Coins)
                if (BitConverter.ToUInt16(after, off) != m0.Word(off))
                    fails.Add($"case {n}: coin word {off:X} program {BitConverter.ToUInt16(after, off)}, engine {m0.Word(off)}");
            var itemsAfter = k.GetProperty("items_after").EnumerateArray().Select(x => x.ToString()).ToList();
            var ours = m0.Items.Select(x => all.FindIndex(y => ReferenceEquals(x, y)).ToString()).ToList();
            if (!itemsAfter.SequenceEqual(ours))
                fails.Add($"case {n}: items program [{string.Join(",", itemsAfter)}], engine [{string.Join(",", ours)}]");
            var poolAfter = U(k.GetProperty("pool_after"));
            if (!poolAfter.SequenceEqual(pool))
                fails.Add($"case {n}: pool program [{string.Join(",", poolAfter)}], engine [{string.Join(",", pool)}]");
            static string NoLink(byte[] it) => Convert.ToHexString(it[..0x2A]) + Convert.ToHexString(it[0x2E..0x3F]);
            var listAfter = k.GetProperty("vault_after").EnumerateArray().Select(p => NoLink(Convert.FromHexString(p.GetString()!))).ToList();
            if (!listAfter.SequenceEqual(treasure.Select(NoLink)))
                fails.Add($"case {n}: treasure list differs");
            if (k.GetProperty("lit_after").GetInt32() != calls.Lit)
                fails.Add($"case {n}: DS:AAE5 program {k.GetProperty("lit_after")}, engine {calls.Lit}");
            // a refused save folder leaves before the lit word is first set; DS:880C is 10 either way
            if (k.GetProperty("mode_after").GetInt32() != calls.GameMode)
                fails.Add($"case {n}: DS:880C program {k.GetProperty("mode_after")}, engine {calls.GameMode}");
            foreach (var l in calls.Log)
            {
                string h = l.Split(',')[0];
                seen[h] = seen.GetValueOrDefault(h) + 1;
            }
        }
        Assert.True(fails.Count == 0, $"{fails.Count} differ of {n}:\n" + string.Join("\n", fails.Take(20)));
        Assert.True(n >= 400, $"coverage: {n}");
        foreach (string h in new[] { "view", "take", "pool", "dropmoney", "clearbox2", "items", "memberkey", "hpline",
                     "free", "write", "reset" })
            Assert.True(seen.GetValueOrDefault(h) > 0, $"coverage: no '{h}' call");
    }
}

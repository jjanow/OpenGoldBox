using System.IO.Compression;
using System.Text;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;
using GoldBox.Core.Tests.Support;
using Xunit;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's vault menu (PoD <c>tpov_0046:000e</c>) as the shell's vault (<see cref="ShellVault"/>, backlog step 18b merge
/// step 8) on PoD's rules, against the program: the private fixture <c>pod/program-v1.10/pod_vault.json.gz</c>
/// (<c>tools/scripts/pod_vault_oracle.py GAMEDIR 400</c>), the shell driven by the program's answers. Compared in order:
/// the folder test, the vault read, the entries offered each round (Take with money or items, Money with coins, Items
/// with items), the entries run, the member keys, the write and the reset; then the member's coin words and items, the
/// pool and the treasure list. The program's presentation calls (the clears, the party list, the frees, the word table,
/// the member's line, the box, the lit word) are not compared; the routines behind the entries are the oracle's traps.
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

    private static readonly string[] Compared = ["folder", "vaultread", "add", "view", "take", "pool", "dropmoney", "items", "memberkey", "write", "reset"];

    [LoopFact]
    public void Vault_menu_on_the_shell_matches_PoD_tpov_0046_000e()
    {
        var root = Root();
        var t = root.GetProperty("texts");
        Assert.Equal("tmpvault.dat", t.GetProperty("file").GetString());
        var fails = new List<string>();
        var seen = new Dictionary<string, int>();
        int n = 0, offLine = 0;
        foreach (var k in root.GetProperty("cases").EnumerateArray())
        {
            var rec = Convert.FromHexString(k.GetProperty("party")[0].GetString()!);
            var m0 = new EclCharacter(rec, Rec, CreatureLayout.Pod) { Name = Encoding.Latin1.GetString(rec, 1, Math.Min((int)rec[0], 15)) };
            var all = k.GetProperty("items").EnumerateArray().Select(p => Convert.FromHexString(p.GetString()!)).ToList();
            int old = k.GetProperty("old").GetInt32(), nv = k.GetProperty("vault").GetInt32();
            var treasure = all.Take(old).ToList();
            var vault = all.Skip(old).Take(nv).ToList();
            m0.Items.AddRange(all.Skip(old + nv));
            static uint[] U(JsonElement a) => a.EnumerateArray().Select(p => unchecked((uint)p.GetInt64())).ToArray();
            var pool = U(k.GetProperty("pool"));
            var vpool = U(k.GetProperty("vpool"));
            var q = k.GetProperty("script").EnumerateObject().ToDictionary(p => p.Name, p => new Queue<JsonElement>(p.Value.EnumerateArray()));
            JsonElement? Next(string key) => q.TryGetValue(key, out var x) && x.Count > 0 ? x.Dequeue() : null;
            int Take(string key, int fallback) => Next(key) is { } v ? v.GetInt32() : fallback;
            var log = new List<string>();
            bool offLineHere = false;
            var shell = new ScriptShell
            {
                OnMenuLine = (_, words, _) =>
                {
                    var codes = words.Select(w => ShellVault.Words.ToList().IndexOf(w)).ToList();
                    foreach (var c in codes)
                        log.Add($"add,{c}");
                    if (Next("menu") is not { } a)
                        return codes.Count - 1;
                    var v = a.EnumerateArray().Select(x => x.GetInt32()).ToArray();
                    if (v[2] != 0)
                        return v[0] is 0x48 or 0x50 ? ShellMenuKeys.Member(v[0]) : v[0] == 0x1B ? null : 99;
                    if (v[0] is >= 0 and <= 5 && !codes.Contains(v[0]))
                        offLineHere = true;
                    return codes.IndexOf(v[0]) is var at and >= 0 ? at : 99;
                },
                OnListPage = (_, _, _) => null,
            };
            bool trapped = false;
            ShellVault.Run(shell, new VaultVenue
            {
                Enter = () =>
                {
                    log.Add("folder");
                    if (Take("folder", 1) == 0)
                    {
                        log.Add("reset");
                        return false;
                    }
                    treasure.Clear();
                    log.Add("vaultread");
                    treasure.AddRange(vault);
                    vpool.CopyTo(pool, 0);
                    return true;
                },
                Leave = () =>
                {
                    log.Add("write,tmpvault.dat");
                    log.Add("reset");
                },
                HasTreasure = () => pool.Any(p => p != 0) || treasure.Count > 0,
                View = () =>
                {
                    log.Add("view");
                    Take("viewdone", 0);
                },
                // the program's Take is the oracle's trap: the shell's Take asks the pool's money first, which runs it here
                Take = new TreasureRules
                {
                    Money = () =>
                    {
                        if (!trapped)
                        {
                            trapped = true;
                            log.Add("take");
                            if (Take("takeall", 0) != 0)
                            {
                                treasure.Clear();
                                Array.Clear(pool);
                            }
                        }
                        return false;
                    },
                    ItemCount = () => treasure.Count,
                    ItemNames = () => [.. treasure.Select(_ => "ITEM")],
                    TakeItem = _ => "",
                    Redraw = () => trapped = false,
                },
                Pool = () =>
                {
                    log.Add("pool");
                    if (Next("poolpool") is { } p)
                        pool[0] = unchecked((uint)p.GetInt32());
                },
                Money = () =>
                {
                    log.Add("dropmoney,0");
                    if (Take("dropall", 0) != 0)
                        foreach (int off in Coins)
                            m0.Record[off] = m0.Record[off + 1] = 0;
                },
                MemberMoney = () => Coins.Any(off => m0.Word(off) > 0),
                Items = () =>
                {
                    log.Add("items");
                    Take("itemsdone", 0);
                    if (Take("itemsall", 0) != 0)
                        m0.Items.Clear();
                },
                MemberItems = () => m0.Items.Count > 0,
                MemberKey = c => log.Add($"memberkey,{c}"),
            });
            if (offLineHere)
            {
                offLine++;
                continue;
            }
            n++;
            var want = k.GetProperty("calls").EnumerateArray().Select(c => c.GetString()!)
                .Where(c => Compared.Contains(c.Split(',')[0]))
                // the temp file's folder (the save folder or the game's) is the host's: its name compared
                .Select(c => c.StartsWith("write,", StringComparison.Ordinal) ? "write," + c[(c.LastIndexOf('\\') is var b and >= 0 ? b + 1 : 6)..] : c).ToList();
            if (!want.SequenceEqual(log))
            {
                int at = 0;
                while (at < want.Count && at < log.Count && want[at] == log[at])
                    at++;
                fails.Add($"case {n}: first difference at call {at}: program [{string.Join(" | ", want.Skip(at).Take(6))}], shell [{string.Join(" | ", log.Skip(at).Take(6))}]");
            }
            var after = Convert.FromHexString(k.GetProperty("party_after")[0].GetString()!);
            foreach (int off in Coins)
                if (BitConverter.ToUInt16(after, off) != m0.Word(off))
                    fails.Add($"case {n}: coin word {off:X} program {BitConverter.ToUInt16(after, off)}, shell {m0.Word(off)}");
            var itemsAfter = k.GetProperty("items_after").EnumerateArray().Select(x => x.ToString()).ToList();
            var ours = m0.Items.Select(x => all.FindIndex(y => ReferenceEquals(x, y)).ToString()).ToList();
            if (!itemsAfter.SequenceEqual(ours))
                fails.Add($"case {n}: items program [{string.Join(",", itemsAfter)}], shell [{string.Join(",", ours)}]");
            var poolAfter = U(k.GetProperty("pool_after"));
            if (!poolAfter.SequenceEqual(pool))
                fails.Add($"case {n}: pool program [{string.Join(",", poolAfter)}], shell [{string.Join(",", pool)}]");
            static string NoLink(byte[] it) => Convert.ToHexString(it[..0x2A]) + Convert.ToHexString(it[0x2E..0x3F]);
            var listAfter = k.GetProperty("vault_after").EnumerateArray().Select(p => NoLink(Convert.FromHexString(p.GetString()!))).ToList();
            if (!listAfter.SequenceEqual(treasure.Select(NoLink)))
                fails.Add($"case {n}: treasure list differs");
            foreach (var l in log)
            {
                string h = l.Split(',')[0];
                seen[h] = seen.GetValueOrDefault(h) + 1;
            }
        }
        Assert.True(fails.Count == 0, $"{fails.Count} differ of {n}:\n" + string.Join("\n", fails.Take(20)));
        Assert.True(n >= 350, $"coverage: {n} ({offLine} off the line)");
        foreach (string h in new[] { "view", "take", "pool", "dropmoney", "items", "memberkey", "write", "reset" })
            Assert.True(seen.GetValueOrDefault(h) > 0, $"coverage: no '{h}' call");
    }
}

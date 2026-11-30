using System.Globalization;
using System.Text.Json;
using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Por;
using GoldBox.Data.Por.Dosbox;

namespace GoldBox.Client.Tests;

/// <summary>
/// The coin take (GAME.OVR 0x25974) against the program itself (shop-format.md): the private fixture
/// <c>program-v1.3/coin_take.json</c> (<c>tools/scripts/por_cointake_oracle.py</c>) holds the list pages (rows, position
/// word, prompt), the amount questions (prompt, maximum), the row-24 messages and the record and pool after, for the
/// player's choices the oracle scripted; <see cref="MoneyScreens.Take"/> gets the same answers.
/// </summary>
public class CoinTakeProgramTests
{
    private static readonly string? File_ = PorGoldenCaptures.FindFixtures(AppContext.BaseDirectory) is { } d
        ? Path.Combine(d, "..", "program-v1.3", "coin_take.json") : null;

    private static string? GameDir => Environment.GetEnvironmentVariable("GOLDBOX_POR_DIR") is { Length: > 0 } s && Directory.Exists(s) ? s : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_))
                Skip = "needs the private fixture program-v1.3/coin_take.json";
            else if (GameDir is null)
                Skip = "needs GOLDBOX_POR_DIR (the program's texts)";
        }
    }

    [OracleFact]
    public void The_coin_take_matches_0x25974()
    {
        var program = new PorGameDirectory(GameDir!).Program()!;
        var text = new GameText(program);
        var root = JsonDocument.Parse(File.ReadAllText(File_!)).RootElement;
        var fails = new List<string>();
        int n = 0, fixedCap = 0, compared = 0;
        foreach (var k in root.GetProperty("take").EnumerateArray())
        {
            string what = $"take {n++}";
            var c = new EclCharacter(Convert.FromHexString(k.GetProperty("record").GetString()!));
            var pool = k.GetProperty("pool").EnumerateArray().Select(v => v.GetUInt32()).ToArray();
            var party = new EclParty { CurrentIndex = 0 };
            party.Members.Add(c);
            var log = k.GetProperty("log").EnumerateArray().Where(e => e[0].GetString() != "window").ToList();
            int at = 0, messages = 0;
            bool skip = false;
            var caseFails = new List<string>();
            object? Ask(PlayerRequest r)
            {
                switch (r)
                {
                    case DelayRequest:
                        messages++;
                        return null;
                    case ListRequest l:
                    {
                        if (skip)
                            return new ListAnswer(-1, 0);
                        if (at >= log.Count || log[at][0].GetString() != "list")
                        {
                            caseFails.Add($"{what}: a list page the program did not show");
                            return new ListAnswer(-1, 0);
                        }
                        var e = log[at++];
                        var rows = e[1].EnumerateArray().Select(v => v.GetString()!.ToUpperInvariant()).ToList();
                        if (!l.Rows.SequenceEqual(rows) || l.Selected != e[2].GetInt32()
                            || l.Spell?.Prompt?.TrimEnd() != e[3].GetString()!.ToUpperInvariant().TrimEnd())
                            caseFails.Add($"{what} page {at}: [{string.Join("|", l.Rows)}] at {l.Selected} '{l.Spell?.Prompt}' vs [{string.Join("|", rows)}] at {e[2]} '{e[3].GetString()!.ToUpperInvariant()}'");
                        return e[4].GetInt32() == 13 ? new ListAnswer(ListRequest.RowPicked, e[5].GetInt32()) : new ListAnswer(-1, 0);
                    }
                    case TextRequest q:
                    {
                        if (skip)
                            return "";
                        if (at >= log.Count || log[at][0].GetString() != "amount")
                        {
                            caseFails.Add($"{what}: an amount question the program did not ask");
                            return "";
                        }
                        var e = log[at++];
                        if (q.Prompt.TrimEnd() != e[1].GetString()!.ToUpperInvariant().TrimEnd())
                            caseFails.Add($"{what}: prompt '{q.Prompt}' vs '{e[1].GetString()!.ToUpperInvariant()}'");
                        int amount = e[3].GetInt32();
                        // The program caps at the pool's low word; the Client at MoneyScreens.TakeMaximum (the s48 / s50
                        // fixes, user decisions): an amount past the Client's cap ends the comparison of this case.
                        if (q.Maximum is { } mx && amount > mx)
                            skip = true;
                        else if (q.Maximum != e[2].GetInt32())
                            fixedCap++;
                        return amount.ToString(CultureInfo.InvariantCulture);
                    }
                    default:
                        return null;
                }
            }
            var t = new TradeContext
            {
                Dialog = new Dialog(Ask, new TextWindow()),
                Text = text,
                Party = party,
                Pool = pool,
                Treasure = [],
                Random = x => x - 1,
                Word = _ => null,
                ShowWindow = _ => { },
                RosterDrawn = () => { },
                Memory = new EclMemory { GameSpeed = 1 },
            };
            MoneyScreens.Take(t);
            if (skip)
                continue;
            fails.AddRange(caseFails);
            compared++;
            if (at != log.Count)
                fails.Add($"{what}: {log.Count - at} program pages / questions not reached here");
            if (messages != k.GetProperty("messages").GetInt32())
                fails.Add($"{what}: {messages} row-24 messages vs {k.GetProperty("messages")}");
            var after = Convert.FromHexString(k.GetProperty("after").GetString()!);
            for (int b = 0; b < EclCharacter.RecordSize; b++)
                if (after[b] != c[b])
                    fails.Add($"{what} +{b:X2}: {c[b]:X2} vs {after[b]:X2}");
            var pa = k.GetProperty("poolAfter").EnumerateArray().Select(v => v.GetUInt32()).ToArray();
            if (!pa.SequenceEqual(pool))
                fails.Add($"{what}: pool {string.Join(",", pool)} vs {string.Join(",", pa)}");
        }
        Assert.True(compared >= 300, $"{compared} of {n} compared ({fixedCap} amount questions with the fixed maximum)");
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(30)));
    }
}

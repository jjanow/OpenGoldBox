using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Data.Dkk;
using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Dkk;
using GoldBox.Data.Por;

namespace GoldBox.Client.Tests;

/// <summary>
/// Every shop, temple, vault, training hall and camp entry in Death Knights' scripts (found in the converted module's blocks, not
/// a list by hand), run by the game's own VM on the Client's player: SHOP, COMBAT after $7EE2 or $4D00 = 1, PROGRAM 0 and 9.
/// Each must open its venue on Death Knights' rules, and leave it. Bounded: one instruction pair and at most 40 answers an entry.
/// </summary>
public sealed class DkkVenueEntriesTests
{
    private const byte ShopOp = 0x3C;
    private const ushort TempleFlag = 0x7EE2, VaultFlag = 0x4D00, HallCell = 0x7EA8, PriceClass = 0x7F6D;

    private static readonly Lazy<string> ModuleDir =
        new(() => TestImportCache.Import("dkk-module", DkkData.Dir!, importer: (g, o) => DkkImporter.Import(g, o)).Dir);

    private sealed record Entry(int Script, EclInstruction At, string Venue)
    {
        public override string ToString() => $"script {Script} ${EclProfiles.Dkk110.OffsetToAddress(At.Offset):X4} {Venue}";
    }

    private static IReadOnlyDictionary<int, EclInstruction> Code(GameModule module, int script) =>
        new EclAnalysis(module.LoadBlock(module.ScriptDisk(script)!.Value, script)!, EclProfiles.Dkk110).Instructions;

    private static List<Entry> Entries(GameModule module)
    {
        var found = new List<Entry>();
        foreach (var file in Directory.GetFiles(Path.Combine(ModuleDir.Value, "scripts", "0"), "*.ecl"))
        {
            int script = int.Parse(Path.GetFileNameWithoutExtension(file), System.Globalization.CultureInfo.InvariantCulture);
            foreach (var i in Code(module, script).Values)
            {
                string? venue = i.Op switch
                {
                    ShopOp => "shop",
                    EclOpcodes.Program => i.Operands[0].Lo switch { 0 => "hall", 9 => "camp", _ => null },
                    EclOpcodes.Save when i.Operands[0] is { Type: 0, Lo: 1 } => i.Operands[1].Word switch
                    {
                        TempleFlag => "temple",
                        VaultFlag => "vault",
                        _ => null,
                    },
                    _ => null,
                };
                if (venue is not null)
                    found.Add(new(script, i, venue));
            }
        }
        return [.. found.OrderBy(e => e.Script).ThenBy(e => e.At.Offset)];
    }

    private sealed class Rig : IDisposable
    {
        public readonly ScriptRunner Runner = new();
        public readonly ClientPlayer Player;
        public readonly PorGame Game;
        public int Halls, OtherHalls, VaultsKept;
        private readonly DirectoryInfo _temp = Directory.CreateTempSubdirectory("goldbox-dkk-venues-");

        public Rig(IGameContent content)
        {
            PorGame? game = null;
            Player = new ClientPlayer(Runner, () => game!.Memory)
            {
                Resources = ClientResources.Load(content),
                Game = () => game,
                CokHall = () => Halls++, // CokModule.Attach: PartyMenuFlow on the running game (DkkHallFlowTests)
                CotabHall = () => OtherHalls++,
                DkkVaultRead = () => ([1234, 0, 0], []),
                DkkVaultStore = (_, _) => VaultsKept++,
            };
            Player.SaveFolder = _temp.FullName;
            game = Game = PorGame.LoadDkkSave(content, PorViewArt.Load(content), Path.Combine(ModuleDir.Value, "saves", "a.json"),
                new PorPlayer(Player, Player, Player, Player, QuickFight: true, Qol: Player.Qol), 1);
        }

        /// <summary>Runs <paramref name="steps"/> instructions, answering with <paramref name="answer"/>; the requests asked.</summary>
        public List<PlayerRequest> Run(ushort pc, int steps, Func<PlayerRequest, object?> answer)
        {
            var asked = new List<PlayerRequest>();
            Runner.Start(() => Game.Vm.RunFrom(pc, steps));
            while (Runner.Pending is { } r)
            {
                asked.Add(r);
                if (asked.Count > 40)
                    throw new InvalidOperationException("does not leave: " + string.Join("; ", asked.TakeLast(3)));
                Runner.Answer(answer(r));
            }
            if (Runner.Fault is { } fault)
                throw new InvalidOperationException("fault", fault);
            return asked;
        }

        public void Dispose()
        {
            Runner.Dispose();
            _temp.Delete(true);
        }
    }

    private static object? Leave(PlayerRequest r) => r switch
    {
        ChoiceRequest c => c.Items.ToList().IndexOf("EXIT"),
        ListRequest => new ListAnswer(-1, 0),
        _ => null,
    };

    [DkkFact]
    public void Every_venue_entry_of_the_scripts_opens_its_venue()
    {
        var content = GameModule.OpenContent(ModuleDir.Value);
        var entries = Entries((GameModule)content);
        Assert.Equal([("camp", 3), ("hall", 4), ("shop", 8), ("temple", 4), ("vault", 1)],
            entries.GroupBy(e => e.Venue).Select(g => (g.Key, g.Count())).OrderBy(g => g.Key));
        var fails = new List<string>();
        foreach (var e in entries)
        {
            using var rig = new Rig(content);
            try
            {
                fails.AddRange(Check(rig, content, e).Select(x => $"{e}: {x}"));
            }
            catch (InvalidOperationException x)
            {
                fails.Add($"{e}: {x.Message} {x.InnerException}");
            }
        }
        Assert.True(fails.Count == 0, string.Join("\n", fails));
    }

    private static IEnumerable<string> Check(Rig rig, IGameContent content, Entry e)
    {
        var m = rig.Game.Memory;
        rig.Game.Vm.LoadScript(e.Script, ((GameModule)content).ScriptDisk(e.Script));
        ushort pc = (ushort)EclProfiles.Dkk110.OffsetToAddress(e.At.Offset);
        if (e.Venue == "shop")
        {
            // a list number from a cell: 17 rolls 2 to 5, 34 sets 2 or 4; each of the eight lists and both ends of the price classes
            var operand = e.At.Operands[0];
            int[] lists = operand.Type == 0 ? [operand.Lo] : [.. Enumerable.Range(1, 8)];
            foreach (int list in lists)
                foreach (byte cls in new byte[] { 8, 16, 32 }) // the scripts' own
                {
                    if (operand.Type != 0)
                        m.WriteByteAt(operand.Word!.Value, (byte)list);
                    m.WriteByteAt(PriceClass, cls);
                    bool bought = false;
                    List<byte[]> stock = [];
                    var asked = rig.Run(pc, 1, r =>
                    {
                        if (r is ListRequest)
                            stock = [.. rig.Game.Encounter.State.TreasureItems];
                        return r is ChoiceRequest c && !bought && (bought = true) ? c.Items.ToList().IndexOf("BUY") : Leave(r);
                    });
                    var want = DkkShopStock.Of(content, list);
                    var rows = asked.OfType<ListRequest>().FirstOrDefault()?.Rows ?? [];
                    if (want.Length == 0 || rows.Count != want.Length || stock.Count != want.Length)
                        yield return $"list {list}: {rows.Count} rows of {stock.Count} items, the stock has {want.Length}";
                    else if (rows.Where((row, k) => !row.EndsWith(" " + DkkShop.Price(stock[k], cls), StringComparison.Ordinal)).FirstOrDefault() is { } bad)
                        yield return $"list {list} class {cls}: price of [{bad}]";
                    if (asked.OfType<ChoiceRequest>().FirstOrDefault()?.Items is not { } line || !line.Contains("BUY") || line.Contains("HEAL"))
                        yield return $"no shop line: asked [{string.Join("; ", asked)}]";
                }
        }
        else if (e.Venue is "temple" or "vault")
        {
            var asked = rig.Run(pc, 4, Leave); // the flag, at most CLRMON, COMBAT, and one instruction after it
            var line = asked.OfType<ChoiceRequest>().FirstOrDefault(c => c.Items.Contains("EXIT"))?.Items ?? [];
            if (e.Venue == "temple" ? !line.Contains("HEAL") : !(line.Contains("ITEMS") || line.Contains("TAKE")) || line.Contains("HEAL"))
                yield return $"line [{string.Join(' ', line)}]";
            if (m.ReadByteAt(TempleFlag) != 0 || m.ReadByteAt(VaultFlag) != 0)
                yield return "the flag stays";
            if (rig.VaultsKept != (e.Venue == "vault" ? 1 : 0))
                yield return $"vault kept {rig.VaultsKept} times";
        }
        else if (e.Venue == "hall")
        {
            rig.Run(pc, 1, Leave);
            if ((rig.Halls, rig.OtherHalls) != (1, 0))
                yield return $"halls {rig.Halls}, another game's {rig.OtherHalls}";
        }
        else
        {
            var asked = rig.Run(pc, 1, Leave);
            if (asked.OfType<ChoiceRequest>().FirstOrDefault()?.Items is not { } line || !line.Contains("REST"))
                yield return "no camp line";
        }
        if (rig.Halls > 0 && e.Venue != "hall")
            yield return "a hall opened";
        if (rig.Player.Interface is not null)
            yield return $"still in {rig.Player.Interface}";
    }

    /// <summary>The scripts set $7EA8 to 127 (every class trains) right before each PROGRAM 0.</summary>
    [DkkFact]
    public void Every_hall_entry_opens_for_all_classes()
    {
        var module = (GameModule)GameModule.OpenContent(ModuleDir.Value);
        var halls = Entries(module).Where(e => e.Venue == "hall").ToList();
        Assert.Equal(4, halls.Count);
        foreach (var e in halls)
        {
            var before = Code(module, e.Script).Values.Single(i => i.Offset + i.Size == e.At.Offset);
            Assert.Equal((EclOpcodes.Save, (byte)127, (ushort?)HallCell), (before.Op, before.Operands[0].Lo, before.Operands[1].Word));
        }
    }
}

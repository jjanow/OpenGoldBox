using GoldBox.Client.Play;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Data.Cotab;
using GoldBox.Data.Dax;
using GoldBox.Data.Games;
using GoldBox.Data.Por;

namespace GoldBox.Client.Tests;

/// <summary>
/// The character pages' name tables on a game without PoR's program (Curse): <see cref="ClientResources"/> reads them
/// from the module's text keys (<see cref="CotabTextCatalog"/>, docs/re/cotab-program-tables.md §4a), so the View page
/// shows the program's words instead of "RACE 7".
/// </summary>
public class CotabNameTablesTests
{
    private sealed class TextsOnly(IReadOnlyDictionary<string, string> texts) : IGameContent
    {
        public IReadOnlyDictionary<string, string>? ModuleTexts() => texts;
        public string Origin => "texts";
        public int? ScriptDisk(int script) => null;
        public int? MapDisk(int id) => null;
        public MonsterData? Monster(int disk, int id) => null;
        public IReadOnlyList<byte[]>? TreasureList(int disk, int id) => null;
        public BaseItemTable? ItemTypes() => null;
        public PorProgramData? Program() => null;
        public byte[]? ArtData(string file, int id) => null;
        public bool NoWrapOffMap(int script) => false;
        public string? SaveFolder => null;
        public byte[]? LoadBlock(int disk, int script) => null;
        public AreaMap? LoadMap(int disk, int id) => null;
        public IReadOnlyList<DaxPicture>? Picture(string file, int id) => null;
    }

    [Fact]
    public void Names_come_from_the_module_keys()
    {
        var r = ClientResources.Load(new TextsOnly(new Dictionary<string, string>
        {
            [CotabTextCatalog.RaceKey + 7] = "R7", [CotabTextCatalog.ClassKey + 3] = "C3", [CotabTextCatalog.GenderKey + 1] = "G1",
            [CotabTextCatalog.AlignmentKey + 0] = "A0", [CotabTextCatalog.StatusKey + 4] = "S4",
        }));
        Assert.Equal("R7", r.Race(7));
        Assert.Equal("C3", r.ClassName(3));
        Assert.Equal("G1", r.Gender(1));
        Assert.Equal("A0", r.Alignment(0));
        Assert.Equal("S4", r.StatusName(4));
        Assert.Null(r.Race(8)); // past the table: our words
    }

    [Fact]
    public void Item_words_and_the_member_pick_come_from_the_module_keys()
    {
        // The item records' three name bytes index the words (DS:1042 + 21·w in the program): a module carries them
        // as Item.Word<w>, an empty word has no key and reads as no word.
        var r = ClientResources.Load(new TextsOnly(new Dictionary<string, string>
        {
            [CotabTextCatalog.ItemWordKey + 7] = "W7", [CotabTextCatalog.ItemWordKey + 200] = "W200",
            ["Pick.Select"] = "Sel", ["Pick.Exit"] = " Ex",
        }));
        Assert.Equal("W7", r.ItemWord(7));
        Assert.Equal("W200", r.ItemWord(200));
        Assert.Equal("", r.ItemWord(8)); // an empty word of the table
        Assert.Null(r.ItemWord(0));
        Assert.Null(ClientResources.Load(new TextsOnly(new Dictionary<string, string>())).ItemWord(7)); // an older module
        var item = new byte[0x3F];
        item[0x2F] = 7;
        Assert.Contains("W7", ItemNames.Compose(item, r.ItemWord));
        Assert.Equal("Sel Ex", r.TargetMenu);
        Assert.Equal("Sel", r.SelectMenu);
    }

    [Fact]
    public void Coin_names_come_from_the_module_keys_and_the_sheet_upper_cases_them()
    {
        // tpov_00af:0596's money lines read DS:0F95 + 11·kind ("Platinum"); PoR's DS:0FFA has "PP".
        var r = ClientResources.Load(new TextsOnly(new Dictionary<string, string> { [CotabTextCatalog.CoinKey + 4] = "Platinum" }));
        Assert.Equal("Platinum", r.SheetCoin(4));
        Assert.Equal("PLATINUM", CombatSheet.CoinName(r, 4));
        Assert.Equal("GP", CombatSheet.CoinName(r, 3)); // a key the module lacks: our word
    }

    private static string? Dir()
    {
        var d = Environment.GetEnvironmentVariable("GOLDBOX_COTAB_DIR");
        return string.IsNullOrWhiteSpace(d) || !Directory.Exists(d) ? null : d;
    }

    public sealed class CotabDataFactAttribute : FactAttribute
    {
        public CotabDataFactAttribute()
        {
            if (Dir() is null)
                Skip = "needs GOLDBOX_COTAB_DIR";
        }
    }

    [CotabDataFact]
    public void Curse_program_names_reach_the_page()
    {
        var dir = Dir()!;
        var texts = CotabProgram.Open(new CotabGameDirectory(dir))!.Texts();
        var r = ClientResources.Load(new TextsOnly(texts));
        Assert.All(Enumerable.Range(0, 8), k => Assert.False(string.IsNullOrEmpty(r.Race(k))));
        Assert.All(Enumerable.Range(0, 18), k => Assert.False(string.IsNullOrEmpty(r.ClassName(k))));
        Assert.All(Enumerable.Range(0, 9), k => Assert.False(string.IsNullOrEmpty(r.Alignment(k))));
        Assert.All(Enumerable.Range(0, 10), k => Assert.False(string.IsNullOrEmpty(r.StatusName(k))));
        Assert.Equal(texts[CotabTextCatalog.RaceKey + 7], r.Race(7));
        string[] coins = ["Copper", "Silver", "Electrum", "Gold", "Platinum", "Gems", "Jewelry"];
        Assert.Equal(coins, Enumerable.Range(0, 7).Select(k => r.SheetCoin(k)));
        Assert.Equal("Heal", texts["CombatMsg.ViewHeal"].Trim());
        Assert.Equal("Cure", texts["CombatMsg.ViewCure"].Trim());
    }

    [CotabDataFact]
    public void Curse_camp_display_labels_reach_the_page()
    {
        // tpov_009d:103a: 19 labelled effect ids, each with Curse's own text (s151).
        var r = ClientResources.Load(new TextsOnly(CotabProgram.Open(new CotabGameDirectory(Dir()!))!.Texts()));
        string[] want = ["Dispel Evil", "Faerie Fire", "Fumbling", "Helpless", "Confused", "Cause Disease", "Hot Fire Shield",
            "Cold Fire Shield", "Poisoned", "Regenerating", "Fire Resistance", "Minor Globe of Invulnerability", "enfeebled",
            "invisible to animals", "Invisible", "Camouflaged", "protected from dragon breath", "berserk", "Displaced"];
        byte[] ids = [4, 7, 27, 31, 35, 44, 50, 54, 55, 59, 61, 63, 68, 69, 71, 72, 73, 77, 89];
        Assert.Equal(want.Select(w => w.ToUpperInvariant()), ids.Select(id => r.Texts.EffectLabel(id)));
    }

    [CotabDataFact]
    public void Curse_own_wording_of_the_sell_deal_the_camp_cast_and_the_blocked_step()
    {
        // Keys PoR's bytes could not pair (docs/re/cotab-program-tables.md §1, s151): Curse's strings by position.
        var texts = CotabProgram.Open(new CotabGameDirectory(Dir()!))!.Texts();
        Assert.Equal("Is It a Deal? ", texts["Msg.IsItADeal"]);
        Assert.Equal("can't be cast here...", texts["Msg.CombatOnly"]);
        Assert.Equal("can't go there", texts["CombatMsg.Blocked"]);
    }
}

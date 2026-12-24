using GoldBox.Data.Cotab;
using GoldBox.Data.Por;

namespace GoldBox.Data.Gtsf;

/// <summary>
/// Gateway to the Savage Frontier DOS v1.2's text catalogue: Curse's keys (<see cref="CotabTextCatalog"/>) where the partner
/// routine has the string, and Gateway's own strings by place, <c>Gtsf.&lt;unit&gt;.&lt;code offset&gt;</c>. Its menus are
/// built from single words, so Curse's whole menu lines (<c>Menu.Shop</c> and the like) have no key here. Only offsets, no
/// text. docs/re/gtsf-tables.md section 6.
/// </summary>
public static partial class GtsfTextCatalog
{
    /// <summary>Size of the v1.2 GAME.OVR the offsets belong to.</summary>
    public const int V12OverlaySize = 347622;
    /// <summary>DS:xxxx = this + xxxx in the unpacked GAME.EXE image.</summary>
    public const int DataSegmentImage = 0x4C70;
    /// <summary>The text window's page prompt (GAME.OVR; read by <c>tpov_0157:05be</c>).</summary>
    public const int PagePrompt = 0x51D52;

    /// <summary>The state words DS:1297 + 15·k, k = 1..31 (<c>tpov_00fe:0d7b</c>), keys <c>Gtsf.State1</c> … <c>31</c>. The
    /// effect id of each is the byte DS:1477 + k.</summary>
    public const string StateKey = "Gtsf.State";
    /// <summary>Start menu entries Curse does not have: the icon editor and the joystick / mouse set-up.</summary>
    public const string MenuIconKey = "Gtsf.MenuEntryIcon", MenuDeviceKey = "Gtsf.MenuEntryDevice";
    /// <summary>Whole menu lines in the data segment, by DS offset.</summary>
    public const string LineKey = "Gtsf.DS.";

    /// <summary>The start menu entry (DS:0D18 + 42·i, 14 of them) of each of Curse's twelve <c>PartyMsg.MenuEntry</c> keys.</summary>
    public static readonly IReadOnlyList<int> MenuEntryOfCurse = [0, 1, 2, 4, 5, 6, 7, 8, 9, 10, 11, 13];

    /// <summary>GAME.EXE strings (image offsets): Curse's name tables at Gateway's places, its menu lines and state words.</summary>
    public static readonly IReadOnlyDictionary<string, int> Image = BuildImage();

    private static Dictionary<string, int> BuildImage()
    {
        var image = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            [CotabTextCatalog.TitlePromptKey] = 0x0,
            [CotabTextCatalog.TitleWordsKey] = 0xE,
        };
        void Ds(string key, int ds) => image[key] = DataSegmentImage + ds;
        void Table(string key, int first, int count, int ds, int stride)
        {
            for (int k = first; k < first + count; k++)
                Ds($"{key}{k}", ds + stride * k);
        }
        Ds(CotabTextCatalog.DebugWordKey, 0x2FFD);
        for (int i = 0; i < MenuEntryOfCurse.Count; i++)
            Ds($"PartyMsg.MenuEntry{i}", 0xD18 + 42 * MenuEntryOfCurse[i]);
        Ds(MenuIconKey, 0xD18 + 42 * 3);
        Ds(MenuDeviceKey, 0xD18 + 42 * 12);
        Table(CotabTextCatalog.RaceKey, 0, 8, 0x19AA, 10);
        Table(CotabTextCatalog.ClassKey, 0, 18, GtsfProgram.ClassNames, 27);
        Table(CotabTextCatalog.GenderKey, 0, 2, 0x1A94, 7);
        Table(CotabTextCatalog.AlignmentKey, 0, 9, 0x19FA, 17);
        Table(CotabTextCatalog.StatusKey, 0, 9, 0x1AF0, 13); // entry 9 is empty (a stray word in Curse)
        Table(CotabTextCatalog.CoinKey, 0, 7, 0x1AA2, 11);
        Table(CotabTextCatalog.TempleKey, 0, 10, 0x18D + 41, 41);
        Table(CotabTextCatalog.SpellLevelKey, 1, 9, 0x109F, 41);
        Table(CotabTextCatalog.IconMenuKey, 1, 5, 0xF3B, 41);
        Table(StateKey, 1, 31, 0x1297, 15);
        foreach (int ds in new[] { 0x0BEE, 0x0C17, 0x0C40, 0x0C6A, 0x0C93, 0x0CBC, 0x14A8 })
            Ds($"{LineKey}{ds:x4}", ds);
        return image;
    }

    private static ProgramTextCatalog? _gtsf12;

    /// <summary>This catalogue as a <see cref="ProgramTextCatalog"/> (Gateway DOS v1.2).</summary>
    public static ProgramTextCatalog Gtsf12 => _gtsf12 ??= new ProgramTextCatalog("gtsf-1.2", V12OverlaySize, Overlay, Image);
}

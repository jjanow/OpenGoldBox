using GoldBox.Data.Module;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Data.Dax;
using GoldBox.Data.Por;

namespace GoldBox.Data.Games;

/// <summary>
/// A Gold Box game's content as the engine and the Client read it (docs/multi-game.md "The plan" 2): scripts, maps,
/// monsters, placed treasure, the item types, the program's tables and texts, the art and the shipped saves. Two kinds
/// of source implement it: the player's DOS folder (<see cref="DaxGameDirectory"/>: <see cref="PorGameDirectory"/>,
/// <see cref="CotabGameDirectory"/>; the DAX files and the program) and an imported module
/// (<see cref="Module.Por.GameModule"/>), which needs no game folder. Lookups take the disk number (the profile's disk
/// cell: PoR DS:5376, VM $6E12) as the program does; every source answers null where the program's file for that disk
/// has no such block. Members named after PoR's data (<see cref="PorProgramData"/>, the Amiga overlay) answer null for a
/// game whose program tables are not located yet.
/// </summary>
public interface IGameContent : IEclScriptSource, IAreaMapSource
{
    /// <summary>The game the content is (<see cref="GameProfiles"/>).</summary>
    GameProfile Game => GameProfiles.Por;

    /// <summary>For messages: the folder or module the content comes from.</summary>
    string Origin { get; }

    /// <summary>The disk whose ECL file holds <paramref name="script"/> (ids are unique over the disks), or null.</summary>
    int? ScriptDisk(int script);

    /// <summary>The disk whose GEO file holds map <paramref name="id"/> (ids are unique over the disks), or null.</summary>
    int? MapDisk(int id);

    /// <summary><c>MON&lt;disk&gt;CHA/ITM/SPC</c> block <paramref name="id"/>, or null when the disk has no such monster.</summary>
    MonsterData? Monster(int disk, int id);

    /// <summary><c>ITEM&lt;disk&gt;</c> block <paramref name="id"/> (placed treasure) as 63-byte records, or null.</summary>
    IReadOnlyList<byte[]>? TreasureList(int disk, int id);

    /// <summary>The base item table (<c>ITEMS</c>), or null when absent.</summary>
    BaseItemTable? ItemTypes();

    /// <summary>The program's tables and texts (START.EXE / GAME.OVR, or the module's rules and text), or null.</summary>
    PorProgramData? Program();

    /// <summary>
    /// The decoded rules tables of a game read without <see cref="Program"/> (Curse: a module's <c>rules/*.json</c>, or
    /// the same tables decoded from the folder's program), or null; <see cref="PorFight.Kit(IGameContent)"/> builds
    /// Curse's fight kit from them.
    /// </summary>
    Module.Por.PorRulesSet? RulesTables() => null;

    /// <summary>The program's texts by catalogue key (a module's <c>text/en.json</c>), also when the module has no
    /// <c>rules/program.json</c> (Curse); null when there are none.</summary>
    IReadOnlyDictionary<string, string>? ModuleTexts() => Program()?.Texts;

    /// <summary>The spell names by id (index 0 = spell 1; a module's <c>text/en.json</c>), also without
    /// <c>rules/program.json</c> (Curse); null when there are none.</summary>
    IReadOnlyList<string>? ModuleSpellNames() => Program()?.SpellNames;

    /// <summary>The text window's page prompt, as <see cref="ModuleTexts"/> (a game without PoR's program: its own).</summary>
    string? ModulePagePrompt() => Program()?.PagePrompt;

    /// <summary>
    /// Curse: the usability bit of class 0..7 (the program's DS:3EA2, <c>records/itemTypes.json</c>'s <c>classBits</c>),
    /// which the record recalculations sum into the record's byte 0x12B; null when not read or for another game.
    /// </summary>
    IReadOnlyList<int>? ItemClassBits() => null;

    /// <summary>
    /// The 3D view's program tables (the wall-piece layout DS:0C8C, the sky colour list, the command line): the
    /// program's (<see cref="Program"/>), or a game's own where its other tables are not located yet (Curse: START.EXE
    /// read by structure, <see cref="PorStartExe"/>; a module's <c>rules/view.json</c>). Null when absent.
    /// </summary>
    PorViewTables? ViewTables() => Program()?.View;

    /// <summary>
    /// Curse's overland marker places on BIGPIC 121 (<see cref="Module.OverlandPictureDocument"/>: a module's
    /// <c>rules/overlandPicture.json</c>, a game folder's START.EXE), or null when absent (no marker is drawn).
    /// </summary>
    Module.OverlandPictureDocument? OverlandPicture() => null;

    /// <summary>
    /// Curse's stone window frame tables (<see cref="Module.WindowFrameDocument"/>: a module's <c>rules/windowFrame.json</c>,
    /// a game folder's START.EXE), or null (the frame is PoR's braid).
    /// </summary>
    Module.WindowFrameDocument? WindowFrame() => null;

    /// <summary>
    /// SotSB's window frame symbols (<see cref="Module.LineFrameDocument"/>: a module's <c>rules/lineFrame.json</c>, a
    /// game folder's START.EXE), or null.
    /// </summary>
    Module.LineFrameDocument? LineFrame() => null;

    /// <summary>
    /// Art block <paramref name="id"/> of DAX file <paramref name="file"/> (name without <c>.DAX</c>, e.g. <c>CPIC3</c>,
    /// <c>8X8D1</c>, <c>DUNGCOM</c>) as a picture's frames (one frame unless the block is an animation), or null when
    /// absent or not a picture.
    /// </summary>
    IReadOnlyList<DaxPicture>? Picture(string file, int id);

    /// <summary>
    /// Art block <paramref name="id"/> of <paramref name="file"/> in the variant <paramref name="choice"/> asks for, with
    /// its palette; DOS art (EGA palette) when the variant has no such asset or the source has DOS art only (a game
    /// folder). <see cref="Picture"/> is always the DOS art, which parity screens draw.
    /// </summary>
    PorArtImage? Art(string file, int id, PorArtChoice choice) =>
        Picture(file, id) is { } f ? new PorArtImage("dos", f, Module.IndexedPng.EgaPalette) : null;

    /// <summary>A data block that is not a picture (the 8X8D1 font, WALLDEF records) as its bytes, or null.</summary>
    byte[]? ArtData(string file, int id);

    /// <summary>
    /// The Amiga party icons' colour pairs (the six index-pair bytes the Amiga program's recolouring reads, taken from
    /// the player's <c>program</c> at import; <see cref="Module.AmigaIconColoursDocument"/>), or null without the Amiga
    /// overlay: then the party icons stay DOS under every art setting.
    /// </summary>
    byte[]? AmigaIconPairs() => null;

    /// <summary>
    /// Curse's Amiga game and fight palettes in EGA order (48 bytes each; <see cref="Module.CotabAmigaPalettesDocument"/>),
    /// or null without Curse's Amiga art.
    /// </summary>
    (byte[] Game, byte[] Fight)? CotabAmigaPalettes() => null;

    /// <summary>
    /// The Amiga program's land's-recovery tables (its own colour map and generator; taken from the player's
    /// <c>program</c> at import, <see cref="Module.AmigaOverlandRecoveryDocument"/>), or null without the Amiga overlay:
    /// then Amiga tile sheets are not recoloured.
    /// </summary>
    GoldBox.Core.Explore.AmigaOverlandRecoveryTables? AmigaOverlandRecovery() => null;

    /// <summary>
    /// The pens the Amiga program draws each DOS text colour 0–15 in with its text font (pass 2 takes the next pen;
    /// <see cref="Module.AmigaTextPensDocument"/>), or null without the Amiga text font.
    /// </summary>
    int[]? AmigaTextPens() => null;

    /// <summary>
    /// SotSB Amiga's own text font (<c>SECRET.FON</c>, 96 glyphs × 8 rows for 0x20–0x7F;
    /// <see cref="Module.SotsbAmigaFontDocument"/>), or null without it.
    /// </summary>
    byte[]? SotsbAmigaFont() => null;

    /// <summary>The Amiga highlight's pens (bar 16–31, then the text's two pens 0–15), or null.</summary>
    int[]? AmigaTextHighlight() => null;

    /// <summary>The Amiga's row-24 colours (register, 12-bit colour pairs; its copper list from line 192), or null.</summary>
    int[]? AmigaRow24() => null;

    /// <summary>Pens single Amiga callers pass (<see cref="Module.Por.PorAmigaText.Calls"/>: page prompt, DAMAGE's
    /// press-enter, the portrait menu), or null without them.</summary>
    IReadOnlyDictionary<string, int>? AmigaCallPens() => null;

    /// <summary>Texts the Amiga program words otherwise than DOS (<see cref="Module.Por.PorAmigaText.Calls"/>), or null.</summary>
    IReadOnlyDictionary<string, string>? AmigaStrings() => null;

    /// <summary>
    /// Whether off-map squares read 0 instead of wrapping while area script <paramref name="script"/> runs: the
    /// program's rule for the folder (GAME.OVR 0x2EC5D: scripts 0 and 10), the area's <c>noWrapOffMap</c> in a module.
    /// </summary>
    bool NoWrapOffMap(int script);

    /// <summary>
    /// The overland tile map and special locations (docs/module-format.md section 6): the program's DS:3648 / DS:0C36 for the
    /// folder, <c>rules/overland.json</c> in a module; null when absent.
    /// </summary>
    OverlandMap? Overland() => Program()?.Overland;

    /// <summary>
    /// The overland column where wilderness script <paramref name="script"/>'s x = 0 sits: the program's DS:3C76 by the
    /// script's view mode for the folder, the area's <c>overland.column</c> in a module; null for other scripts.
    /// </summary>
    int? OverlandColumn(int script) =>
        Program() is { OverlandOffsets: { } at } p ? PorOverland.Column(p.Ds, at, script) : null;

    /// <summary>
    /// The program's sound driver and cue table (docs/re/sound.md): START.EXE for the folder, <c>audio/dos/pcsound.json</c>
    /// plus the program's data segment in a module; null when absent.
    /// </summary>
    PorSound? Sound() => null;

    /// <summary>
    /// The Amiga version's music and effect players' data (docs/re/sound.md section 5): <c>audio/amiga/sound.json</c> of a
    /// module with the Amiga overlay; null otherwise.
    /// </summary>
    GoldBox.Core.Sound.AmigaSoundImage? AmigaSound() => null;

    /// <summary>Curse's Amiga v1.0 sound data (docs/re/sound.md section 8): <c>audio/amiga/cotab-sound.json</c> of a module
    /// imported with <c>--amiga</c>; null otherwise.</summary>
    GoldBox.Core.Sound.CotabAmigaSoundImage? CotabAmigaSound() => null;

    /// <summary>SotSB's Amiga v1.0 sound data (docs/re/sound.md section 10): <c>audio/amiga/sotsb-sound.json</c> of a module
    /// imported with <c>--amiga</c>; null otherwise.</summary>
    (GoldBox.Core.Sound.CotabAmigaSoundImage Samples, GoldBox.Core.Sound.SotsbMxImage Music)? SotsbAmigaSound() => null;

    /// <summary>The folder holding the shipped saves, or null: a game folder's originals (<c>SAVGAM?.DAT</c>, <c>CHRDAT*</c>), a module's engine saves (<c>x.json</c>; <see cref="PorShippedSave"/> reads either).</summary>
    string? SaveFolder { get; }

    /// <summary>
    /// The VM profile the scripts run under (docs/module-format.md section 5.1): the module's <c>vm</c> (its own or a
    /// dependency's, section 4); a DOS folder is
    /// v1.3 (<see cref="EclProfiles.Default"/>).
    /// </summary>
    EclProfile VmProfile => EclProfiles.Default;
}

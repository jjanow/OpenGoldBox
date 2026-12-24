using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Data.Games;

namespace GoldBox.Data.Por;

/// <summary>
/// Pool of Radiance's fight: the <see cref="FightKit"/> read from the player's game (START.EXE / GAME.OVR tables, the
/// <c>ITEMS</c> file) and the fight built from it for an encounter (<see cref="FightKit.Create"/>).
/// </summary>
public static class PorFight
{
    /// <summary>Curse: VM $4CA1 (area offset 0x342), the area kind its wilderness arena reads (set by scripts 80 / 81).</summary>
    public const ushort CotabWildKindCell = 0x4CA1;

    /// <summary>
    /// The kit from the program's tables and the item types of <paramref name="content"/> (the folder's START.EXE,
    /// GAME.OVR and <c>ITEMS</c>, or a module's <c>rules/program.json</c> and <c>records/itemTypes.json</c>); null when
    /// a table is not found.
    /// </summary>
    /// <remarks>Curse: <see cref="Cotab.CotabFight.Kit"/> from <see cref="IGameContent.RulesTables"/>.</remarks>
    public static FightKit? Kit(IGameContent content)
    {
        if (content.ItemTypes() is not { } items)
            return null;
        if (content.Game == GameProfiles.Gtsf) // Curse's kit with Gateway's tables and flag
            return content.RulesTables() is { } gtsfRules ? Cotab.CotabFight.Kit(gtsfRules, items, gtsf: true) : null;
        if (content.Game == GameProfiles.Cotab)
        {
            if (content.RulesTables() is not { } rules || Cotab.CotabFight.Kit(rules, items) is not { } kit)
                return null;
            // The item handler's magic-user slot rows (DS:44AB) from the folder's program (a module: CotabFight.Kit,
            // from rules/levelStats.json).
            if (content is CotabGameDirectory dir && Cotab.CotabProgram.Open(dir) is { } p
                && p.Program.Ds.Length >= GoldBox.Core.Game.CotabItemHandler.MageSlotRowsDs + GoldBox.Core.Game.CotabItemHandler.MageSlotRowsLength)
            {
                kit.CotabMageSlotRows = p.Program.Ds.Slice(GoldBox.Core.Game.CotabItemHandler.MageSlotRowsDs,
                    GoldBox.Core.Game.CotabItemHandler.MageSlotRowsLength).ToArray();
                // The ability recalculation's class table DS:3EBB (Constitution's hit points per level).
                kit.CotabClassLevels = GoldBox.Core.Game.CotabAbilities.ClassLevels(p.Program.Ds);
                // The experience table DS:4293 (Restoration, tpov_00c2:3d68).
                if (p.Offsets.Experience is { } xb && p.Offsets.ExperienceStride == GoldBox.Core.Game.FightSpells.CotabExperienceStride
                    && p.Program.Ds.Length >= xb + 8 * GoldBox.Core.Game.FightSpells.CotabExperienceStride)
                    kit.CotabExperienceRows = p.Program.Ds.Slice(xb, 8 * GoldBox.Core.Game.FightSpells.CotabExperienceStride).ToArray();
            }
            return kit;
        }
        // SotSB: Curse's kit shape from the rules files (Sotsb.SotsbFight.Kit). The host hands it SotSB's stat
        // recalculation tpov_0151:2141 (PorGame: the VM's SotsbStatRecalc), which the fight start's records call
        // (tpov_0097:09bf; docs/re/sotsb-party.md section 4c).
        if (content.Game == GameProfiles.Sotsb)
            return content.RulesTables() is { } sotsbRules ? Sotsb.SotsbFight.Kit(sotsbRules, items) : null;
        // CoK (s220 lane W): Curse's routines with CoK's variants (Cok.CokFight.Kit, FightKit.Cok): a game folder's
        // program (its data segment: CoK's recalculation, CokRecalc) or a module's rules files under cok-1.2.
        if (content.Game == GameProfiles.Cok)
            return content switch
            {
                DaxGameDirectory dir => Cok.CokFight.Kit(dir),
                Module.GameModule module => Cok.CokFight.Kit(module),
                _ => null,
            };
        // DKoK (step 5): CoK's kit with Dkk set and its own tables, the same two sources.
        if (content.Game == GameProfiles.Dkk)
            return content switch
            {
                DaxGameDirectory dir => Dkk.DkkFight.Kit(dir),
                Module.GameModule module => Dkk.DkkFight.Kit(module),
                _ => null,
            };
        return content.Program()?.FightKit(items);
    }

    /// <summary>The kit from the program and the base item table; null when a table is not found.</summary>
    public static FightKit? Kit(PorProgram program, BaseItemTable items) =>
        PorProgramData.FromProgram(program, null).FightKit(items);

    /// <summary>
    /// The fight start's inputs from VM memory: the view mode (DS:49FA), the party's square and facing, the current ECL
    /// block, and for a 3D area the map (a copy of <paramref name="planes"/>, with doors as they are now); in the
    /// wilderness the party's square on the wilderness map ($49C3 / $49C4) and $4AB3.
    /// </summary>
    /// <remarks>Curse (<c>tpov_005d:1030</c>): the 3D arena (view mode 1) while the view flag $4BE6 is set, else its
    /// wilderness (0), with the area kind $4CA1 (<see cref="FightStartArea.WildKind"/>); the map is passed outdoors too
    /// (Curse's placement reads its walls).</remarks>
    /// <summary>
    /// Whether the fight start builds the 3D arena and loads its ground tiles from DUNGCOM (else the wilderness and
    /// WILDCOM). PoR (0xD815 / 0xD81B): DS:49FA = 1. Curse (<c>tpov_005d:1030</c>): the area word 0x1CC (VM $4BE6,
    /// the view flag) not 0, for both the tile file (DUNGCOM 0x19 tiles, else WILDCOM 0x21) and the builder.
    /// </summary>
    /// <remarks>SotSB (<c>tpov_0097:094b</c>): the same test on the area word 0x1CC; its outdoor builder
    /// <c>tpov_0097:0939</c> is empty (docs/re/sotsb-party.md section 4b), so an outdoor SotSB fight would build no arena: (b) unreachable, SotSB has no outdoor fight (sotsb-party.md section 4c).</remarks>
    public static bool DungeonArena(EclMemory memory) =>
        GoldBox.Core.Ecl.Profiles.EclProfiles.IsCurse(memory.Profile) || memory.Profile.Name is GoldBox.Core.Ecl.Profiles.EclProfiles.Sotsb13Name
            or GoldBox.Core.Ecl.Profiles.EclProfiles.Cok12Name // CoK tpov_005e:1029: the area word 0x1CC ($4BE6) as Curse
            or GoldBox.Core.Ecl.Profiles.EclProfiles.Dkk110Name // DKoK tpov_0051: the same cell, a byte (area byte 0xE6)
            ? memory.Read(memory.Profile.Cells.ViewFlag) != 0
            : memory.ViewMode == 1;

    public static FightStartArea Area(EclMemory memory, byte[]? planes, int eclBlock, bool duel = false, Func<int, bool>? noWrapOffMap = null,
        int sides = 0)
    {
        var p = memory.Position;
        bool cotab = GoldBox.Core.Ecl.Profiles.EclProfiles.IsCurse(memory.Profile);
        bool flagArena = cotab || memory.Profile.Name is GoldBox.Core.Ecl.Profiles.EclProfiles.Sotsb13Name
            or GoldBox.Core.Ecl.Profiles.EclProfiles.Cok12Name or GoldBox.Core.Ecl.Profiles.EclProfiles.Dkk110Name;
        return new FightStartArea
        {
            ViewMode = flagArena ? (DungeonArena(memory) ? 1 : 0) : memory.ViewMode,
            WildKind = cotab ? memory.Read(CotabWildKindCell) & 0xFF : 0,
            PartyX = p.X,
            PartyY = p.Y,
            PartyFacing = p.Facing,
            Centre = GoldBox.Core.Ecl.Profiles.EclProfiles.IsGtsf(memory.Profile) && memory.Read(Fight.GtsfSpecialCell) == 1
                ? (memory.Read(Fight.GtsfCentreXCell) & 0xFF, memory.Read(Fight.GtsfCentreYCell) & 0xFF) : null,
            Map = planes is { Length: >= AreaMap.PlanesLength }
                ? new AreaMap(planes.AsSpan(0, AreaMap.PlanesLength)) {
                    Bounded = (noWrapOffMap ?? (s => s is 0 or 10))(eclBlock),
                    TileFaces = GoldBox.Core.Explore.CotabPictures.TileMap(memory) ? () => true : null,
                } : null,
            EclBlock = eclBlock,
            Duel = duel,
            PodSides = sides,
            WildX = cotab ? 0 : memory.Read(FightPlacement.WildXCell) & 0xFF,
            WildY = cotab ? 0 : memory.Read(FightPlacement.WildYCell) & 0xFF,
            YarashDone = !cotab && (memory.Read(FightPlacement.YarashCell) & 0xFF) == 0xFF,
        };
    }
}

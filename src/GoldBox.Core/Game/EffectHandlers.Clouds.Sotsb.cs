using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// The square types the cloud spells write and read (docs/re/sotsb-party.md section 4b "The cloud spells"): Curse's stinking
/// cloud 0x1E, cloudkill 0x1C and body 0x1F; SotSB's 0x1D, 0x1B and two body types 0x1C / 0x1E (its spells
/// <c>tpov_0113:29c5</c> / <c>:4f39</c> test both where Curse's test 0x1F).
/// </summary>
public sealed record CloudTerrains(byte Stinking, byte Cloudkill, byte BodyA, byte BodyB)
{
    public static CloudTerrains Cotab { get; } = new(0x1E, 0x1C, 0x1F, 0x1F);
    public static CloudTerrains Sotsb { get; } = new(CombatMap.SotsbStinkingCloud, CombatMap.SotsbCloudkill, 0x1C, 0x1E);

    public bool IsBody(int t) => t == BodyA || t == BodyB;
}

public sealed partial class EffectHandlers
{
    /// <summary>
    /// The cells of a new cloud (Curse's <c>tpov_00c2:27eb</c> / <c>:4f95</c>, SotSB's <c>tpov_0113:29c5</c> /
    /// <c>:4f39</c>: the same loop with <paramref name="types"/>): for cell i = 1..count (<paramref name="cells"/>) the
    /// slot there is kept; a cell whose terrain is not 0 and whose move cost is not 0xFF is clouded. The terrain kept
    /// under it is its own, except:
    /// <list type="bullet">
    /// <item>Stinking Cloud (<paramref name="kill"/> false): under a stinking cloud, the kept terrain of the last cell
    /// of any other node of <paramref name="own"/> on the square that is clouded and is not itself a stinking cloud;</item>
    /// <item>Cloud Kill: under a stinking cloud, from the first node of <paramref name="first"/> (in list order) with
    /// such a cell whose kept terrain is neither cloud, the last such cell; under a cloudkill the same over
    /// <paramref name="own"/> (the new node skipped);</item>
    /// <item>under a body (with bodies on the map): the terrain of the last body entry on the cell; the entry's creature
    /// pointer is not tested, so an entry the placement <c>tpov_018b:10fa</c> emptied (zero-filled) counts as square (0,
    /// 0) with terrain 0 (read s173).</item>
    /// </list>
    /// Clouded cells on the arena get the cloud's type (stinking or cloudkill). Returns the slots (index 1..count).
    /// </summary>
    public static int[] LayCloud(CombatMap map, CotabCloud cloud, int[] cells, IReadOnlyList<CotabCloud> own,
        IReadOnlyList<CotabCloud> first, CloudTerrains types, bool kill)
    {
        int count = cells.Length - 1;
        var slots = new int[count + 1];
        for (int i = 1; i <= count; i++)
        {
            var (x, y) = cloud.Cell(cells, i);
            var (slot, terrain) = map.Contents(x, y);
            slots[i] = slot;
            cloud.Used[i] = terrain != 0 && map.Tables.Cost(terrain) != 0xFF;
            if (!kill && terrain == types.Stinking)
            {
                foreach (var other in own)
                {
                    if (ReferenceEquals(other, cloud))
                        continue;
                    for (int j = 1; j <= count; j++)
                        if (other.Used[j] && other.Cell(cells, j) == (x, y) && other.Under[j] != types.Stinking)
                            terrain = other.Under[j];
                }
            }
            else if (kill && (terrain == types.Stinking || terrain == types.Cloudkill))
            {
                bool inFirst = terrain == types.Stinking;
                var cellsOf = inFirst ? CotabCloud.Cells1 : CotabCloud.Cells2;
                foreach (var other in inFirst ? first : own)
                {
                    if (ReferenceEquals(other, cloud))
                        continue;
                    bool found = false;
                    for (int j = 1; j < cellsOf.Length; j++)
                        if (other.Used[j] && other.Cell(cellsOf, j) == (x, y)
                            && other.Under[j] != types.Stinking && other.Under[j] != types.Cloudkill)
                        {
                            terrain = other.Under[j];
                            found = true;
                        }
                    if (found)
                        break;
                }
            }
            else if (types.IsBody(terrain))
            {
                // tpov_0113:29c5 reads every entry 1..DS:86CD without testing its creature pointer: an entry emptied
                // by the placement tpov_018b:10fa (FillChar 0 over its 7 bytes, null here) is square (0, 0), terrain 0.
                foreach (var b in map.Bodies)
                    if (b is null ? x == 0 && y == 0 : b.X == x && b.Y == y)
                        terrain = b?.Terrain ?? 0;
            }
            cloud.Under[i] = (byte)terrain;
            if (cloud.Used[i] && CombatArena.InArena(x, y))
            {
                cloud.Shown[i] = map.Arena[x, y];
                map.Arena[x, y] = kill ? types.Cloudkill : types.Stinking;
            }
        }
        return slots;
    }

    /// <summary>SotSB's record bytes the terrain check reads (CreatureLayout.Sotsb raw offsets): +0xF2 (stinking cloud
    /// passes when not 0; a monster flag known only by its readers, sotsb-party.md section 1) and +0x15E (bit 3: the same).</summary>
    public const int SotsbTerrainSkip = 0xF2, SotsbTerrainFlags = 0x15E;

    /// <summary>
    /// SotSB's terrain check <c>tpov_0145:0c52(moved, c)</c> (docs/re/sotsb-party.md section 4b "What 0x1D and 0x1B are"),
    /// Curse's <see cref="TerrainCotab"/> with SotSB's scan (<see cref="CombatMap.ScanSotsb"/>, direction 8, four out
    /// bytes) and tests: on a Stinking Cloud square (0x1D) after a move, with +0xF2 = 0, neither effect 0x1F nor 0x63
    /// and bit 3 of +0x15E clear, a saving throw (type 0, modifier 0): failed, nausea 0x1F for 1d4 + 1; made, coughing
    /// 0x1E for 1 (the cloud's caster made current for the call: <c>tpov_0145:0b15</c> on the stinking list DS:8D91,
    /// Curse's search with Curse's off-by-one cell pairing, fixed as Curse's: <see cref="CotabCloudCaster"/>). On a
    /// Cloudkill square (0x1B), in play: by the highest level +0xEE (signed) 0–4 dies, 5 unless a save with modifier
    /// −4, 6 unless a save, 7 and up nothing; the death: the poisoned message, effect 0x37, status 6. Run whole under
    /// emulation s161 (<c>sotsb_round_oracle.py --terrain</c>, <c>SotsbMovesProgramTests</c>).
    /// </summary>
    public void TerrainSotsb(EclCharacter c, bool moved)
    {
        if (c[InPlay] == 0)
            return;
        var calls = CotabTerrainCalls ?? this;
        if (Map is not { } map)
        {
            if (InCombat)
                Diag("(b) a host without that part (play wires it): SotSB terrain check needs the combat map; skipped");
            return;
        }
        byte slot = 0, terrain = 0, stinking = 0, cloudkill = 0;
        map.ScanSotsb(c, CombatTables.Center, ref slot, ref terrain, ref stinking, ref cloudkill);
        if (stinking != 0 && moved && c.Record[SotsbTerrainSkip] == 0 && FindEffect(c, 0x1F) is null
            && FindEffect(c, 0x63) is null && (c.Record[SotsbTerrainFlags] & 0x08) == 0)
        {
            bool saved = calls.Save(c, 0, 0);
            var current = F.Current;
            var (x, y) = map.Position(c);
            F.Current = CotabCloudCaster(x, y);
            if (!saved)
            {
                ushort minutes = (ushort)(Dice(1, 4) + 1);
                calls.AddWithMessage(c, 0x1F, minutes, 0xFF, false, 0, saved, EffectEvent.EffectGained, EffectTexts.Nausea);
                if (FindEffect(c, 0x1F) is { } node)
                    calls.Handler(0x1F, c, node);
            }
            else
            {
                calls.AddWithMessage(c, 0x1E, 1, 0xFF, false, 0, saved, EffectEvent.Coughing, EffectTexts.Coughs);
                if (FindEffect(c, 0x1E) is not null)
                    calls.Handler(0x1E, c, null);
            }
            F.Current = current;
        }
        if (cloudkill != 0 && c[InPlay] != 0)
        {
            sbyte level = (sbyte)c[CreatureField.LevelHighest];
            bool dies = level switch
            {
                >= 0 and <= 4 => true,
                5 => !calls.Save(c, 0, -4),
                6 => !calls.Save(c, 0, 0),
                _ => false,
            };
            if (dies)
            {
                calls.Poisoned(c);
                calls.AddEffect(c, 0x37, 0, 0xFF, false);
                calls.Dies(c, 6);
            }
        }
    }
}

public sealed partial class EffectHandlers
{
    /// <summary>
    /// SotSB's third cloud list DS:8D8D (0x1E-byte nodes as the other two): one cell, the aimed square +0x1A / +0x1B,
    /// its kept terrain +8 and "clouded" +0x11 (cell 1 of <see cref="CotabCloud"/>), the caster's number +0x1C. Built by
    /// <c>tpov_0113:5d90</c> (spell 0x73, Delayed Blast Fireball by its shape: a delay asked in tenths of a round
    /// (<c>tpov_013c:02cc</c>), 0 → the fireball at once (<c>tpov_0113:1046</c>), else effect 0x64 with param
    /// level + 16 × number and the square typed 0x1A when its terrain is not 0 and its cost not 0xFF); ended by the
    /// handler of 0x64, <c>tpov_00a4:30b1</c> (<see cref="SotsbBlastGoesOff"/>: the square given back as the other
    /// lists' handlers do, then the blast on the creatures within 3 squares). Dispel Magic and the redraw read it too.
    /// </summary>
    public List<CotabCloud> SotsbClouds3 { get; } = [];

    /// <summary>The third list's one cell: the aimed square (DS:349F + 1 = 8, the centre).</summary>
    public static readonly int[] SotsbCloud3Cells = [0, 8];

    /// <summary>The third list's square type (<c>tpov_0113:5d90</c>, <c>tpov_00a4:00dd</c>).</summary>
    public const byte SotsbCloud3Type = 0x1A;

    /// <summary>[Test seam] The body type a SotSB cloud's end puts back as the program decides it: by the status of the
    /// cloud's caster (the handler's creature), not of the body (<see cref="SotsbCloudBody"/>).</summary>
    internal bool SotsbCloudBodyAsProgram { get; set; }

    /// <summary>
    /// The body type a SotSB cloud's end gives back to a clouded square with a body on it (the handlers' writes
    /// <c>tpov_00a4:1225</c> in the 4-cell list's handler, <c>:2ddd</c> in the 9-cell list's, <c>:33d5</c> in the third
    /// list's): 0x1C or 0x1E as the body placement
    /// <c>tpov_018b:0deb</c> chose them (<see cref="CombatMap.SotsbBodyType"/>, petrified or not). <b>Original bug,
    /// fixed:</b> the handlers test the status of the creature whose effect ended (the cloud's caster) instead of the
    /// body's, so a petrified body under a cloud came back as 0x1E (and any body as 0x1C while the caster was
    /// petrified). The engine takes the last body listed on the square (the one the square showed).
    /// </summary>
    internal byte SotsbCloudBody(CombatMap.Body body, EclCharacter caster) =>
        CombatMap.SotsbBodyType(SotsbCloudBodyAsProgram ? caster : body.Creature);
}

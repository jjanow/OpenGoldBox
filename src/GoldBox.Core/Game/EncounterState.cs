using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Encounter state the program keeps in its data segment, not in VM memory (docs/re/ecl-format.md "Encounters").
/// The VM cells the encounter opcodes touch ($6DC0/$6DC1, $6DCA, $6DE2, $6E6C, menu destinations) stay in
/// <see cref="EclMemory"/>.
/// </summary>
public sealed class EncounterState
{
    /// <summary>Most monster records LOADMON adds before it stops (DS:4435 &lt; 63).</summary>
    public const int MaxMonsters = 63;
    /// <summary>First combat-icon slot for monsters after CLRMON (DS:6F83 = 8).</summary>
    public const int FirstMonsterIconSlot = 8;

    /// <summary>Sprite id of the encounter (DS:6F81): operand 1 of SETUPMON / ENCMENU, a <c>SPRIT&lt;d&gt;.DAX</c> block.</summary>
    public byte Sprite { get; set; }
    /// <summary>Close-up picture (DS:6F82): operand 3 of SETUPMON / ENCMENU, shown at distance 0.</summary>
    public byte Picture { get; set; }

    /// <summary>Monster records added since the last CLRMON (DS:4435).</summary>
    public int MonsterCount { get; set; }
    /// <summary>Next combat-icon slot (DS:6F83): 8 from the script init (0x76C3, read s173; Curse DS:761D, SotSB DS:8F67)
    /// and from CLRMON, so every ECL run starts at 8 (<see cref="EclMemory.ScriptInitialised"/>).</summary>
    public int IconSlot { get; set; } = FirstMonsterIconSlot;
    /// <summary>LOADMON ran since the last CLRMON (DS:84E7); COMBAT fights only when set (or for a duel).</summary>
    public bool MonstersLoaded { get; set; }
    /// <summary>Duel flag (DS:84D4, set by CALL $8000 / $8001, GAME.OVR 0x8F42); COMBAT fights and then clears it.</summary>
    public bool Duel { get; set; }

    /// <summary>
    /// Monster records LOADMON appended to the combat list (the same list as the party, DS:5D96), in order. CLRMON
    /// does not remove them; the after-combat step does (GAME.OVR 0x672A, <see cref="AfterCombat"/>).
    /// </summary>
    public List<EclCharacter> Monsters { get; } = [];

    /// <summary>What LOADMON last put into each combat-icon slot: the disk, the monster's number and its picture (ours, for the bestiary: a
    /// loaded record does not hold its number, and its hit points may be scaled).</summary>
    public Dictionary<int, (int Disk, byte Id, byte Picture)> LoadedFrom { get; } = [];

    /// <summary>
    /// Creatures whose combat record has byte +0x13 = 1: list positions past the party size $6E3E when the fight
    /// started (GAME.OVR 0xD8B2). The after-combat step removes them without lowering $6E3E.
    /// </summary>
    public HashSet<EclCharacter> NotParty { get; } = new(ReferenceEqualityComparer.Instance);

    /// <summary>TREASURE operands 1–7 (DS:67F4, seven dwords; Lee: copper, silver, electrum, gold, platinum, gems, jewellery).</summary>
    public uint[] Money { get; } = new uint[7];
    /// <summary>Treasure items (DS:6810 list, 63-byte records), head first.</summary>
    public List<byte[]> TreasureItems { get; } = [];

    /// <summary>
    /// DS:5D9A: the copy of the last thrown weapon a fight dropped into <see cref="TreasureItems"/> (GAME.OVR 0x14279,
    /// <see cref="FightRules.DropSpentWeapon"/>); nil at the fight start (0xE476). The experience for the items' plus
    /// stops at this item (0x5865). Compared by reference, like the program's far pointer.
    /// </summary>
    public byte[]? LastThrownItem { get; set; }

    /// <summary>CoK DS:609E: items held away from their owners during a fight (0x47-byte nodes: the item, the owner's far
    /// pointer +0x3F), filled by effect 67's routine <c>tpov_0065:1dc5</c> (a Baaz takes the weapon that
    /// struck it: <see cref="EffectHandlers"/> CokLosesWeapon) and given back after combat
    /// by <c>tpov_0047:185f</c> (<see cref="AfterCombat"/>). The Dark Queen of Krynn's DS:B415 as well (effects 153 and 187;
    /// given back by <see cref="Fight.DqkHandBack"/>).</summary>
    public List<(EclCharacter Owner, byte[] Item)> CokHeldItems { get; } = [];

    /// <summary>
    /// Display bookkeeping: DS:84E3, the sprite on screen (the picture's DS:84E0 is <see cref="Ecl.EclMemory.PictureShown"/>,
    /// which the VM clears too). Not compared with captures.
    /// </summary>
    public bool SpriteShown { get; set; }

    /// <summary>The ENCMENU loop is running (DS:84E9).</summary>
    public bool InEncounterMenu { get; set; }

    /// <summary>
    /// Curse DS:8B72: the experience share the after-combat step last computed (<c>tpov_0045:0037</c>). Written only
    /// when the party won, so the summary of a fight with no winner shows the value left from an earlier one.
    /// </summary>
    public int CotabLastShare { get; set; }

    /// <summary>CLRMON: counts, flags and treasure reset; the monster records stay.</summary>
    public void Clear()
    {
        MonsterCount = 0;
        MonstersLoaded = false;
        IconSlot = FirstMonsterIconSlot;
        Array.Clear(Money);
        TreasureItems.Clear();
    }
}

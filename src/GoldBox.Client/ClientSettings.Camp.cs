namespace GoldBox.Client;

// Lane A of phase 6: camp care (docs/qol-plan.md "Lane A"). FIX is the shell's, standard on every game (s193; backlog
// step 18b merge step 5): the CAMP FIX option and its POOLS choice are gone (old settings files with the keys load).
public sealed partial class ClientSettings
{
    /// <summary>
    /// Option, off = original: the camp menu's SETS (the Gold Box Companion's store / restore of memorised spells; no
    /// original has it): Store keeps each member's memorised spells in the engine save, Restore makes the missing ones
    /// pending again so the next rest memorises them.
    /// </summary>
    public bool CampSpellSets { get; set; }
}

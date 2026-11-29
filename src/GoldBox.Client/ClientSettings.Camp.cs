namespace GoldBox.Client;

// Lane A of phase 6: camp care (docs/qol-plan.md "Lane A"). Every option off = Pool of Radiance's camp.
public sealed partial class ClientSettings
{
    /// <summary>
    /// Option, off = original: the camp menu's FIX, ported from Curse of the Azure Bonds (docs/re/cotab-fix.md): the
    /// okay clerics' cures heal the party over a rest of game time, which an encounter can interrupt.
    /// </summary>
    public bool CampFix { get; set; }

    /// <summary>
    /// With <see cref="CampFix"/> on: Pools of Darkness's FIX instead of Curse's (docs/re/cotab-fix.md "PoD's FIX"): two
    /// rests, the first heals and casts the clerics' Cure Blindness and Remove Curse, the second casts what is still needed.
    /// </summary>
    public bool CampFixPools { get; set; }

    /// <summary>
    /// Option, off = original: the camp menu's SETS (the Gold Box Companion's store / restore of memorised spells; no
    /// original has it): Store keeps each member's memorised spells in the engine save, Restore makes the missing ones
    /// pending again so the next rest memorises them.
    /// </summary>
    public bool CampSpellSets { get; set; }

    /// <summary>
    /// Option, off = original (a cast spell's slot is emptied): a camp rest memorises again the spells cast since the
    /// last rest, as the later Gold Box games do (docs/qol-plan.md "Lane A").
    /// </summary>
    public bool CampRestRememorise { get; set; }
}

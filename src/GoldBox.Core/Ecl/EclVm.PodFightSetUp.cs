namespace GoldBox.Core.Ecl;

public sealed partial class EclVm
{
    /// <summary>
    /// COMBAT's terrain fighters (PoD <c>tpov_0055:1740</c>, <see cref="PodFightSetUp"/>): the loader through the
    /// host's LOADMON entry (monster, icon, slot); the records join <see cref="PodMonsters"/> so the fight's end takes
    /// them off the list with the rest.
    /// </summary>
    private void PodCombatFighters()
    {
        var party = Memory.Party ??= new EclParty();
        int loaded = PodMonstersLoaded, slot = PodIconSlot;
        var added = PodFightSetUp.Run(party, G(PodFightSetUp.TerrainGlobal), ref loaded, ref slot, (id, pic, s) =>
        {
            EclCharacter? rec = null;
            HostCall("LoadMonster", [Num(id), Num(pic), Num(s)], () => rec is null ? "none" : rec.Name,
                () => rec = Host.PodLoadMonster(id, pic, s));
            return rec;
        }, Diag, DqkHandlers);
        PodMonstersLoaded = loaded;
        PodIconSlot = slot;
        PodMonsters.AddRange(added);
    }

    /// <summary>What the last encounter draw (PoD <c>tpov_0055:046d</c>, SETUPMON / APPROACH) did; the drawing is the
    /// host's (<c>Host.SetupMonster</c> / <c>Host.Approach</c>).</summary>
    public GoldBox.Core.Explore.PodEncounterDrawResult? PodLastEncounterDraw { get; set; }

    /// <summary>PoD <c>tpov_0055:046d</c>'s view flags (C584, C586, C56E / C56F, A9F2, AE7E, D91E) and its view
    /// redraw, with the distance the global byte 0x36.</summary>
    private void PodEncounterDrawFlags(byte sprite, byte picture)
    {
        PodLastEncounterDraw = GoldBox.Core.Explore.PodEncounterDraw.Run(Memory, Memory.PodView, sprite, picture, G(0x36),
            () => GoldBox.Core.Explore.PodViewRedraw.Run(Memory, PodPartyGone, Memory.PodView));
    }
}

namespace GoldBox.Core.Ecl;

/// <summary>
/// The <c>Cok</c> handler set's record handlers (docs/re/cok-ecl.md section 7): the bodies live in
/// <see cref="CokEclRules"/>; EclVm's opcode cases call these for <see cref="Profiles.EclHandlerSet.Cok"/>.
/// </summary>
public sealed partial class EclVm
{
    private CokEclRules? _cokRules;

    /// <summary>CoK's party handlers, with their seams (to-hit, save, unready, stat recalculation) for the game to
    /// wire.</summary>
    public CokEclRules CokRules
    {
        get
        {
            if (_cokRules is null)
            {
                _cokRules = new CokEclRules(PartyRules);
                _cokRules.Diagnostic += Diag;
                // ROB / DESTROY ITEMS unready a readied item through tpov_00a8:1ea7 (CokItems.Unready); the item's
                // effect handler tpov_00a8:1d96 runs through CokItemHandler once the game binds it.
                _cokRules.Unready = (m, item) =>
                {
                    if (CokItemHandler is null && item[0x3E] > 0x7F && item[0x36] == 0)
                        Diag($"{m.Name}'s magic item unreadied without CoK's item handler tpov_00a8:1d96 (not wired)");
                    Game.CokItems.Unready(m, item, CokItemHandler is { } h ? (on, it) => h(m, on, it) : null);
                };
                // tpov_00db:0ffb / :113a ported (CokExploreRolls); the effect dispatcher :057c is still a seam.
                _cokRules.ToHit = (m, t) => CokExploreRolls.ToHit(PartyRules, m, t, null, Diag);
                _cokRules.Save = (m, type, bonus) => CokExploreRolls.Save(PartyRules, m, type, bonus, null, Diag);
            }
            return _cokRules;
        }
    }

    /// <summary>CoK's item handler tpov_00a8:1d96 (member, readied, item) for the unready seam of ROB / DESTROY ITEMS
    /// (<see cref="Game.CokItems.Handler"/> with the game's <see cref="Game.ICokItemsCalls"/>). Null: skipped with a
    /// diagnostic.</summary>
    public Action<EclCharacter, bool, byte[]>? CokItemHandler { get; set; }

    /// <summary>CoK ADDNPC's stat recalculation tpov_00e6:0d20 (null: skipped with a diagnostic).</summary>
    public Action<EclCharacter>? CokStatRecalc { get; set; }

    /// <summary>CoK ADDNPC's class step for a record with +0xE7 ≥ 0x80 (Curse's tpov_00fe:03c6 inside tpov_00a1:360a;
    /// CoK's partner in tpov_009e:18fc not read [?]). Null: skipped with a diagnostic.</summary>
    public Action<EclCharacter>? CokClassRecalc { get; set; }

    /// <summary>CHKPARTY for CoK (tpov_003e:1517): <see cref="CokEclRules.CheckParty"/>; null: nothing written.</summary>
    private EclPartyCheck? CokCheckParty(ushort field, ushort effect) => CokRules.CheckParty(field, effect);

    /// <summary>
    /// DESTROY ITEMS (tpov_003e:35a3): v1 = the item type; <see cref="CokEclRules.DestroyItems"/>. Without a party:
    /// a host call.
    /// </summary>
    private void DoDestroyItemsCok()
    {
        byte type = (byte)Value(1);
        if (Memory.Party is null)
        {
            Diag("DESTROYITEMS with no party attached: nothing removed");
            _step?.HostCalls.Add(new EclTraceHostCall("DestroyItems", [Num(type)], null));
            return;
        }
        CokRules.DestroyItems(type);
    }

    /// <summary>
    /// ADD EP (tpov_003e:36dc): amount = operand 2's 16-bit value (fetched first), who = operand 1's low byte. The
    /// message (window (1, 0x11)–(0x26, 0x16), the record's name for who = 0) is the host's; then
    /// <see cref="CokEclRules.AddEp"/> on the current record (who = 0) or every member.
    /// </summary>
    private void DoAddEpCok()
    {
        ushort amount = Value16(2);
        int who = Value(1) & 0xFF;
        var party = Memory.Party;
        if (party is null)
        {
            Diag("ADDEP with no party attached: nothing added");
            _step?.HostCalls.Add(new EclTraceHostCall("AddExperience", [Num(who), Num(amount)], null));
            return;
        }
        List<EclCharacter> members;
        if (who != 0)
        {
            HostCall("ExperienceMessage", ["party"], null, () => Host.ExperienceMessage(null));
            members = [.. party.Members];
        }
        else if (party.Current is { } c)
        {
            HostCall("ExperienceMessage", [c.Name], null, () => Host.ExperienceMessage(c.Name));
            members = [c];
        }
        else
        {
            Diag("(b) ADDEP for the current character with none current: the program reads through a nil pointer; nothing added");
            return;
        }
        foreach (var m in members)
            if (CokRules.AddEp(m, amount) is { } r)
                _step?.HostCalls.Add(new EclTraceHostCall("ExperienceAdded", [m.Name, Num(r.Share)], Num((int)r.Total)));
    }
}

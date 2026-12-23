using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Dqk;
using GoldBox.Data.Module.Pod;

namespace GoldBox.Data.Pod;

/// <summary>
/// The Dark Queen of Krynn's characters coming into a game: her roster files (<c>NAME.QCH</c>, 0x35507 and 0x33CA6: a member as in a saved game, 0x35360),
/// one Death Knights character (Add, 0x352F8 with 0x33CE2) and the party of a whole Death Knights save (Load, 0x35D2F).
/// </summary>
public static class DqkCharacterLoad
{
    /// <summary><see cref="PodAddCharacter.Mode"/> of her own characters and of Death Knights' (DS:B7AC); a Death Knights record is the joined one (<see cref="DkkRecord"/>).</summary>
    public const byte Own = 1, DeathKnights = 4;

    /// <summary>The roster's characters, without NPCs and the names in the party; a file that can't be read is left out.</summary>
    public static IReadOnlyList<PodAddCharacter> Roster(IPodRoster roster, IEnumerable<string> partyNames)
    {
        var party = partyNames.ToHashSet(StringComparer.Ordinal);
        var list = new List<PodAddCharacter>();
        foreach (var (file, bytes) in roster.Files(Own))
        {
            EclCharacter c;
            try
            {
                c = DqkSave.ReadMember(bytes);
            }
            catch (InvalidDataException e)
            {
                Console.Error.WriteLine($"add: {file}: {e.Message}");
                continue;
            }
            if (!Npc(c) && !party.Contains(c.Name))
                list.Add(new PodAddCharacter(c.Name, "", Own, c.Record, [.. c.Items.SelectMany(i => i)], [.. c.Effects.SelectMany(e => e)]));
        }
        return list;
    }

    /// <summary>A picked character ready to join: Death Knights' through the import; then for both the recalculations (0x352F8).</summary>
    public static EclCharacter Load(PodGame g, PodAddCharacter from)
    {
        var c = Read(from);
        Settle(g, c, from);
        return c;
    }

    private static EclCharacter Read(PodAddCharacter from)
    {
        var items = from.Items.Chunk(EclCharacter.ItemRecordSize).Where(i => i.Length == EclCharacter.ItemRecordSize);
        var effects = from.Effects.Chunk(EclCharacter.EffectRecordSize).Where(e => e.Length == EclCharacter.EffectRecordSize);
        EclCharacter c;
        if (from.Mode == DeathKnights)
            c = DqkDkkImport.Import(from.Record, items, effects);
        else
        {
            c = new EclCharacter([.. from.Record], DqkRecord.Size, CreatureLayout.Dqk);
            c.Items.AddRange(items);
            c.Effects.AddRange(effects);
        }
        from.WideHp?.RestoreCuts(c);
        return c;
    }

    /// <summary>
    /// The end of 0x33CE2: each readied item of type 0x3A that isn't cursed off and on again, which runs its effect with her number; then the recalculations. Only for
    /// characters from Death Knights, the manager's too (it converts without a game: <see cref="PodAddCharacter.Moved"/>): taken off, item effect 1 forgets memorised mage
    /// spells of level 5 and 9 ends effect 0x17, which her own characters keep.
    /// </summary>
    private static void Settle(PodGame g, EclCharacter c, PodAddCharacter from)
    {
        bool converted = from.Mode == DeathKnights || from.Moved;
        foreach (var item in c.Items.Where(i => converted && i[PodRecord.ItemType] == 0x3A && i[0x34] != 0 && i[0x36] == 0 && i[0x3E] > 0x7F).ToList())
        {
            PodHostScreens.DqkItemTakenOff(g, c, item);
            PodHostScreens.DqkItemPutOn(g, c, item);
        }
        if (g.Recalc is { } recalc)
            DqkDkkImport.Recalculations(recalc, g.PartyModifier)(c);
    }

    private static bool Npc(EclCharacter c) => c.Pools[PodAdd.Npc] >= 0x80;

    /// <summary>
    /// The party of a Death Knights save (0x35D2F): a new game with everybody but the NPCs. The program works out only the statistics here and leaves the class values
    /// and slots as Death Knights had them; ours works out both (original-bugs.md). Begin then starts the game.
    /// </summary>
    public static IReadOnlyList<EclCharacter> LoadParty(PodGame g, IEnumerable<PodAddCharacter> members)
    {
        g.NewDqk();
        var party = new EclParty();
        g.Memory.Party = party;
        g.Memory.PodGlobals[PodJoin.PartySizeGlobal] = 0;
        foreach (var from in members.Take(DqkSave.MaxMembers))
        {
            var c = Read(from);
            if (Npc(c))
                continue;
            Settle(g, c, from);
            PodJoin.Join(party, c, g.Memory.PodGlobals, g.Recalc is { } r ? r.Class : null);
        }
        party.CurrentIndex = party.Members.Count > 0 ? 0 : -1;
        g.Memory.GameMode = 0;
        g.SecretLoaded(); // a new game with this party, not a loaded one
        return party.Members;
    }
}

/// <summary>Dark Queen's roster folder: <c>NAME.QCH</c>. It keeps every character, as every game's.</summary>
public sealed class DqkRosterFolder(string folder) : IPodRoster
{
    public const string Extension = ".QCH";

    public IEnumerable<(string File, byte[] Bytes)> Files(byte mode)
    {
        if (mode != DqkCharacterLoad.Own || !Directory.Exists(folder))
            yield break;
        foreach (var f in Directory.EnumerateFiles(folder).Order(StringComparer.Ordinal))
            if (Path.GetExtension(f).Equals(Extension, StringComparison.OrdinalIgnoreCase))
                yield return (Path.GetFileName(f), File.ReadAllBytes(f));
    }

    public byte[]? Side(byte mode, string file) => Files(mode).FirstOrDefault(f => f.File.Equals(file, StringComparison.OrdinalIgnoreCase)).Bytes;

    public void Write(EclCharacter c)
    {
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(Path.Combine(folder, PodSaveRules.RosterStem(c.Name) + Extension), DqkSave.MemberBytes(c));
    }

    public void Erase(string name)
    {
    }
}

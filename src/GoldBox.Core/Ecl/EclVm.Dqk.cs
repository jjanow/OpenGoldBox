using GoldBox.Core.Ecl.Profiles;

namespace GoldBox.Core.Ecl;

/// <summary>
/// The Dark Queen of Krynn's opcode handlers where they are not Pools of Darkness' (docs/re/dqk-ecl.md section 5; addresses
/// are DQK.EXE v1.1 file offsets). Everything else runs <c>EclVm.Pod.cs</c>: the same program rewritten in C.
/// </summary>
public sealed partial class EclVm
{
    /// <summary>True for Dark Queen's handler set (<see cref="PodHandlers"/> is true too).</summary>
    private bool DqkHandlers => Profile.Handlers == EclHandlerSet.Dqk;

    /// <summary>The monsters a fight holds before the terrain's own join (0x42CD0: DS:C6F1 below 0x28).</summary>
    public const int DqkMostMonsters = 40;

    /// <summary>The first icon slot past LOADMON's queue (0x42C6C): slots 8-13, six entries.</summary>
    private const int DqkQueueEnd = 14;

    /// <summary>DS:C7C4 / C7CA / C7BE by icon slot: LOADMON's waiting entries (monster, count, picture), built at COMBAT.</summary>
    public List<(byte Monster, byte Count, byte Picture)> DqkMonsterQueue { get; } = [];

    /// <summary>LOADMON 0x42C63: queues (monster, count, picture) at the next icon slot; a seventh is dropped. Nothing is
    /// loaded before COMBAT.</summary>
    private void DqkLoadMon()
    {
        if (PodIconSlot >= DqkQueueEnd)
        {
            Diag("LOADMON: the queue holds six entries, this one is dropped");
            return;
        }
        byte id = PodByte(1), count = PodByte(2), picture = PodByte(3);
        DqkMonsterQueue.Add((id, count, picture));
        PodIconSlot++;
        PodMonstersPresent = true;
    }

    /// <summary>COMBAT's builder 0x43042: every queued entry through 0x42CBC, in icon-slot order.</summary>
    private void DqkBuildQueue()
    {
        for (int i = 0; i < DqkMonsterQueue.Count; i++)
            DqkBuildMonsters(DqkMonsterQueue[i], 8 + i);
        DqkMonsterQueue.Clear();
    }

    /// <summary>
    /// 0x42CBC: nothing once 40 monsters are loaded; the record (host), the difficulty scaling of a hostile monster's HP
    /// by $0027 (1-5: times ($0027 + 1) / 4, both 1 when either comes out 0), the undead count, then count - 1 copies up to
    /// 40, each with its item and effect lists in the reverse order (Pools' copies).
    /// </summary>
    private void DqkBuildMonsters((byte Monster, byte Count, byte Picture) entry, int slot)
    {
        if (PodMonstersLoaded >= DqkMostMonsters)
            return;
        EclCharacter? rec = null;
        HostCall("LoadMonster", [Num(entry.Monster), Num(entry.Picture), Num(slot)], () => rec is null ? "none" : rec.Name,
            () => rec = Host.PodLoadMonster(entry.Monster, entry.Picture, slot));
        if (rec is null)
        {
            Diag($"COMBAT: the host built no record for monster {entry.Monster}; nothing appended");
            return;
        }
        int g = G(0x26);
        if (rec[CreatureField.Hostile] == 1 && g is >= 1 and <= 5)
        {
            // The program keeps the low byte of each product; the engine keeps the whole (wide HP) unless PodLoadMonWraps.
            int hp = rec.Hp * (g + 1) >> 2, max = rec.HpMax * (g + 1) >> 2;
            if (PodLoadMonWraps)
                (hp, max) = (hp & 0xFF, max & 0xFF);
            if (hp == 0 || max == 0)
                hp = max = 1;
            rec.Hp = hp;
            rec.HpMax = max;
        }
        if (rec[CreatureField.UndeadTurnIndex] != 0)
            PodC592++; // DS:C2ED
        rec[CreatureField.IconOrder] = (byte)slot;
        var party = Memory.Party ??= new EclParty();
        var saved = party.Current;
        int count = Math.Max(1, (int)entry.Count);
        for (int k = 1; k <= count && (k == 1 || PodMonstersLoaded < DqkMostMonsters); k++)
        {
            var m = rec;
            if (k > 1)
            {
                m = new EclCharacter(rec.Record, rec.Record.Length, rec.Layout);
                m.CopyHpFrom(rec);
                m.Items.AddRange(Enumerable.Reverse(rec.Items).Select(i => (byte[])i.Clone()));
                m.Effects.AddRange(Enumerable.Reverse(rec.Effects).Select(e => (byte[])e.Clone()));
            }
            party.Members.Add(m);
            PodMonsters.Add(m);
            PodMonstersLoaded++;
        }
        party.SetCurrent(saved);
    }

    /// <summary>
    /// LOADFILES 0x42F3B: the map is always loaded ($0013 := v1, $0003 := 0; Pools skips 127 and above and the overland),
    /// then the wall set v2 unless it is 255 or the loaded one.
    /// </summary>
    private void DqkLoadFiles(byte map, byte walls)
    {
        SetG(0x12, map);
        HostCall("LoadMap", [Num(map)], null, () => Host.LoadMap(map));
        SetG(0x02, 0);
        if (walls != 255 && walls != Memory.PodWallSet)
        {
            Memory.PodWallSet = walls;
            HostCall("LoadWallSet", [Num(0), Num(walls)], null, () => Host.LoadWallSet(0, walls));
        }
        if (Memory.PreviousGameMode == 3 && Memory.GameMode != 3)
            Memory.PodLineDrawn();
    }

    /// <summary>
    /// ADDNPC 0x4333F with the join 0x359E6: with fewer than eight members the NPC is loaded, joins at the end of the
    /// list and becomes current, record 0x9B |= 0x80 and 0xBD := its id; then 0x9B := (v2 / 2) | 0x80. With eight the
    /// program marks the current member as an NPC instead (Pools' original bug, docs/re/original-bugs.md): nothing here.
    /// The stat recount that follows is the host's (G6).
    /// </summary>
    private void DqkAddNpc(byte id, byte morale)
    {
        var party = Memory.Party ??= new EclParty();
        if (G(0x1F) >= 8)
        {
            Diag($"ADDNPC {id}: the party is full, nobody joins");
            return;
        }
        EclCharacter? npc = null;
        HostCall("CreateNpc", [Num(id)], () => npc?.Name ?? "none", () => npc = Host.CreateNpc(id));
        if (npc is null)
        {
            HostCall("AddNpc", [Num(id), Num(morale)], null, () => Host.AddNpc(id, morale));
            return;
        }
        party.Members.Add(npc);
        party.SetCurrent(npc);
        SetG(0x1F, (byte)(G(0x1F) + 1));
        npc[DqkRecord.NpcId] = id;
        npc[CreatureField.Npc] = (byte)(morale / 2 | 0x80);
    }
}

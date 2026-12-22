using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// <see cref="CokRecordRules"/> against CoK v1.2's own routines under emulation (<c>tools/scripts/cok_record_oracle.py</c>
/// → private fixture <c>cok/program-v1.2/record.json</c>, 600 made-up records).
/// </summary>
public class CokRecordRulesTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cok", "program-v1.2", "record.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture cok/program-v1.2/record.json";
        }
    }

    [OracleFact]
    public void Record_routines_match_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllBytes(File_!));
        var fails = new List<string>();
        int n = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            var r = Convert.FromHexString(k.GetProperty("record").GetString()!);
            byte[]? weapon = k.GetProperty("item").ValueKind == JsonValueKind.Null
                ? null : Convert.FromHexString(k.GetProperty("item").GetString()!);
            var table = new byte[BaseItemTable.EntrySize * BaseItemTable.Count];
            if (weapon is not null)
                Convert.FromHexString(k.GetProperty("entry").GetString()!).CopyTo(table, (weapon[0x2E] & 0x7F) * BaseItemTable.EntrySize);
            var items = new BaseItemTable(table);
            void Check(string name, int got)
            {
                int want = k.GetProperty(name).GetInt32();
                if ((byte)got != want)
                    fails.Add($"case {n} {name}: {(byte)got} want {want}");
            }
            Check("dexac", CokRecordRules.DexAc(r[0x17]));
            Check("dexmissile", CokRecordRules.DexMissile(r[0x17]));
            Check("side", CokRecordRules.SideZero(r) ? 1 : 0);
            Check("ranged", CokRecordRules.HasRangedWeapon(weapon, items) ? 1 : 0);
            Check("throwable", CokRecordRules.HasThrowableWeapon(weapon, items) ? 1 : 0);
            Check("oldclass", CokRecordRules.FirstClass(r, CokRecordRules.OldLevels));
            Check("class", CokRecordRules.FirstClass(r, CokRecordRules.Levels));
            var c = new EclCharacter(r, r.Length, CreatureLayout.Cok);
            Check("side", FightSearch.EnemySide(c)); // tpov_00e6:2666 as the fight runs it
            Check("side", MonsterAi.EnemySide(c));
            Check("oldclass", FightSpells.FirstClassCotab(c, CreatureField.LevelsOld));
            Check("class", FightSpells.FirstClassCotab(c, CreatureField.Levels));
            // The fight's own callers (MonsterAi's move-attack, the throw test) on the same weapon, readied in the
            // weapon slot (ITEMS +0 = 0) of the CoK character: tpov_00e6:3043 / :30bd as the fight runs them.
            if (weapon is not null)
            {
                table[(weapon[0x2E] & 0x7F) * BaseItemTable.EntrySize + BaseItemTable.Slot] = (byte)FightRules.SlotWeapon;
                var readied = (byte[])weapon.Clone();
                readied[CombatRules.ItemEquipped] = 1;
                c.Items.Add(readied);
            }
            var slotted = new BaseItemTable(table);
            Check("ranged", FightRules.HasRangedWeapon(c, slotted) ? 1 : 0);
            Check("throwable", FightRules.HasThrowableWeapon(c, slotted) ? 1 : 0);
            n++;
        }
        Assert.True(n >= 600, $"{n} cases");
        Assert.True(fails.Count == 0, $"{fails.Count} differ:\n" + string.Join("\n", fails.Take(30)));
    }

    /// <summary>CoK's differences from Curse's ports: type 0x43 throws whatever its flags; the human is race 6.</summary>
    [Fact]
    public void Type_43_throws_and_the_human_is_race_6()
    {
        var table = new byte[BaseItemTable.EntrySize * BaseItemTable.Count];
        table[0x43 * BaseItemTable.EntrySize + BaseItemTable.Range] = 2;
        var items = new BaseItemTable(table);
        var weapon = new byte[0x3F];
        weapon[0x2E] = 0x43;
        Assert.True(CokRecordRules.HasThrowableWeapon(weapon, items));
        var r = new byte[0x199];
        r[0x5A] = 6;
        r[0xF9 + 2] = 3;
        Assert.Equal(2, CokRecordRules.FirstClass(r, CokRecordRules.Levels));
        r[0x5A] = 7;
        Assert.Equal(0x11, CokRecordRules.FirstClass(r, CokRecordRules.Levels));
    }

    /// <summary>The shared fight rules on a CoK record: the scroll test's first class finds race 6 human (Curse's 7
    /// is not), and a readied type 0x43 weapon with range 2 throws whatever its flags.</summary>
    [Fact]
    public void Fight_rules_on_a_cok_record_use_cok_human_and_type_43()
    {
        var r = new byte[0x199];
        r[0x5A] = 6;
        r[0xF9 + 2] = 3;
        var c = new EclCharacter(r, r.Length, CreatureLayout.Cok);
        Assert.Equal(2, FightSpells.FirstClassCotab(c, CreatureField.Levels));
        c[CreatureField.Race] = 7;
        Assert.Equal(0x11, FightSpells.FirstClassCotab(c, CreatureField.Levels));

        var table = new byte[BaseItemTable.EntrySize * BaseItemTable.Count];
        table[0x43 * BaseItemTable.EntrySize + BaseItemTable.Slot] = (byte)FightRules.SlotWeapon;
        table[0x43 * BaseItemTable.EntrySize + BaseItemTable.Range] = 2;
        var items = new BaseItemTable(table);
        var weapon = new byte[0x3F];
        weapon[0x2E] = 0x43;
        weapon[CombatRules.ItemEquipped] = 1;
        c.Items.Add(weapon);
        Assert.True(FightRules.HasThrowableWeapon(c, items));
        var curse = new EclCharacter();
        curse.Items.Add(weapon);
        Assert.False(FightRules.HasThrowableWeapon(curse, items));
    }
}

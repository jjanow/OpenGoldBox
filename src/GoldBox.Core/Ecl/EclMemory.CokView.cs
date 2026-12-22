using GoldBox.Core.Ecl.Profiles;

namespace GoldBox.Core.Ecl;

// CoK $7C00-area redirection (docs/re/cok-view.md: reader GAME.OVR 0x921A tpov_004e:07d9, writer OVR 0x9641
// tpov_004e:0c00). SotSB's case set re-pointed into the 409-byte record; checked by tools/scripts/cok_view_oracle.py.
public sealed partial class EclMemory
{
    private bool CokView => Profile.CharacterView == EclCharacterView.Cok7C00Redirection;

    /// <summary>
    /// CoK reader cases (OVR 0x921A), by offset from $7C00, on the current character's record (DS:6096). A case that
    /// sets no value reads stack residue; an offset with no case reads the cell.
    /// </summary>
    private bool TryRedirectReadCok(ushort a, out ushort v)
    {
        v = 0;
        int k = a - _view.Start;
        switch (k)
        {
            case 0x312: // the disk byte DS:5782
                v = Disk;
                return true;
            case 0x33E: // the cell $7F3E itself, read through the area pointer DS:4B2C
                return false;
            case 0x2B1 or 0x2B4:
            {
                // OVR 0x91B4 tpov_004e:0773: members before the current record (the list length if it is not listed).
                var p = Party;
                if (p is null)
                {
                    CurrentCharacter(a);
                    return false;
                }
                v = (byte)(p.Current is not null ? p.CurrentIndex : p.Members.Count);
                return true;
            }
            case 0x10D: // the case is there, but no value is set
                v = UndefinedRead($"read of ${a:X4}: the reader has a case for it but sets no value (stack residue)");
                return true;
            case 0x100 when MemberMissing: // DS:8855 set by LOADCHAR tpov_003e:02e9 → 0
                v = 0;
                return true;
        }
        bool record = k is 0x15 or 0x18 or 0x19 or 0x61 or 0x72 or 0x73 or 0x76 or 0x9B or 0xA0 or (>= 0xA5 and <= 0xAC)
            or 0xB8 or 0xBB or 0xBD or 0xBF or 0xC1 or 0xC3 or 0xC9 or 0xCC or 0xCD or 0xD0 or 0xD6 or 0xD8 or 0xF7
            or 0xF9 or 0x100 or 0x10C or 0x119 or 0x11B or 0x2CF;
        if (!record)
            return false;
        var c = CurrentCharacter(a);
        if (c is null)
            return false;
        v = k switch
        {
            0x15 => c[0x13],
            0x18 => c[0x19],
            0x19 => c[0x1B],
            0x61 => c[0x5C],
            0x72 => (ushort)(sbyte)c[0x5A],
            0x73 => (ushort)(sbyte)c[0x5B],
            0x76 => HpRead(c.HpMax), // record 0x62 (wide HP)
            0x9B => c[0xD1],
            0xA0 => (ushort)(sbyte)c[0xD6],
            >= 0xA5 and <= 0xAC => c[0xDB + (k - 0xA5)], // record 0xDA + (k − 0xA4)
            0xB8 => c[0xE7],
            0xBB or 0xBD or 0xBF or 0xC1 or 0xC3 => c.Word(0xEB + (k - 0xBB)),
            // f · record 0x106 + record 0xFE, signed bytes, 16-bit result; the other class bytes read plainly.
            0xC9 => (ushort)(CokSecondClassActive(c) * (sbyte)c[0x106] + (sbyte)c[0xFE]),
            0xCC => (ushort)(sbyte)c[0xFB],
            0xCD => (ushort)(sbyte)c[0x100],
            0xD0 => (ushort)(sbyte)c[0xFD],
            0xD6 => (ushort)(sbyte)c[0x109],
            0xD8 => (ushort)(sbyte)c[0x10A],
            0xF7 => c.Word(0x130),
            0xF9 => c[0x132],
            0x100 => c[0x188] switch { 0 => 1, 3 => 6, 4 => 5, 5 => 4, 6 => 3, 7 => 7, 8 => 2, _ => 0 },
            0x10C => (ushort)(c[0x18A] == 0 && c[0x18B] != 0 ? 0x80 : c[0x18A] == 1 ? 0x81 : 0),
            0x119 => HpRead(c.Hp), // record 0x197 (wide HP)
            0x11B => c[0x198],
            _ => SotsbAgeTable(a, c), // 0x2CF: PoR's $6DCF table keyed by record 0x1B, as SotSB
        };
        return true;
    }

    /// <summary>
    /// f (OVR 0x3AE0B tpov_00f7:0efb): 1 when L is greater than record 0xD7 (signed bytes), else 0. L (OVR 0x3ADBB
    /// tpov_00f7:0eab): when record 0x5A is 6, the first non-zero of record 0xF9–0xFF (record 0x100 when all seven are
    /// 0), else 0. The fields are the race, the class levels and the level at the class change (cok-records.md; nothing in CoK
    /// writes 0xD7).
    /// </summary>
    public static int CokSecondClassActive(EclCharacter c)
    {
        if (c.Layout?.Has(CreatureField.LevelAtChange) != true)
            return 0; // the Death Knights record has no such byte (no second class)
        int level = 0;
        if (c[CreatureField.Race] == 6)
        {
            int i = 0;
            while (i < 7 && c[CreatureField.Levels + i] == 0)
                i++;
            level = (sbyte)c[CreatureField.Levels + i];
        }
        return level > (sbyte)c[CreatureField.LevelAtChange] ? 1 : 0;
    }

    /// <summary>CoK writer cases (OVR 0x9641), after the cell is stored. Record cases write the current character.</summary>
    private void WriteSideEffectsCok(ushort a, ushort value)
    {
        int k = a - _view.Start;
        switch (k)
        {
            case 0:
                if (value == 0)
                    Ds84D3 = true; // DS:883B := 1 (arms LOADCHAR's removal with DS:883A)
                return;
            case 0x312:
                // START root:73fe: the old disk to DS:5783, then DS:5782 = (low byte + 1) div 2.
                PreviousDisk = Disk;
                Disk = (byte)(((value & 0xFF) + 1) / 2);
                return;
            case 0x322 or 0x324 or 0x326:
                if (value > 0x80) // wall set (v AND 0x7F) into slot 1/2/3 (OVR 0x3E2BB tpov_010b:1025)
                    WallSetRequested?.Invoke(1 + (k - 0x322) / 2, value & 0x7F);
                return;
        }
        bool hasEffect = k is (>= 0x20 and <= 0x59) or 0xB8 or 0xBB or 0xBD or 0xBF or 0xC1 or 0xC3 or 0xF7 or 0xF9
            or 0x100 or 0x10C or 0x119;
        if (!hasEffect)
            return;
        var c = CurrentCharacter(a);
        if (c is null)
            return;
        switch (k)
        {
            case >= 0x20 and <= 0x59:
                SetRecordCell(c, a, 0x1E + (k - 0x20), value);
                return;
            case 0xB8:
                SetRecordByte(c, a, 0xE7, (byte)(value > 0xB2 ? value - 0x32 : value));
                return;
            case 0xBB or 0xBD or 0xBF or 0xC1 or 0xC3:
                SetRecordWord(c, a, 0xEB + (k - 0xBB), value);
                return;
            case 0xF7:
                SetRecordWord(c, a, 0x130, value);
                return;
            case 0xF9:
                SetRecordByte(c, a, 0x132, (byte)value);
                return;
            case 0x100:
                if (value == 1)
                {
                    SetRecordByte(c, a, 0x188, 0);
                    SetRecordByte(c, a, 0x189, 1);
                }
                return;
            case 0x10C:
                switch (value)
                {
                    case 0: SetRecordByte(c, a, 0x18A, 0); SetRecordByte(c, a, 0x18B, 0); break;
                    case 0x80: SetRecordByte(c, a, 0x18A, 0); SetRecordByte(c, a, 0x18B, 1); break;
                    case 0x81: SetRecordByte(c, a, 0x18A, 1); SetRecordByte(c, a, 0x18B, 1); break;
                }
                return;
            case 0x119:
                SetRecordCell(c, a, 0x197, value); // the whole word (wide HP; the program keeps the low byte)
                return;
        }
    }
}

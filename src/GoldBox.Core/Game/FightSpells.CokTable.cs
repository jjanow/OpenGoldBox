using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// CoK v1.2's spell-routine table DS:6E3A + 4·id (ids 0..107), read under emulation after its builder tpov_00ba:58ed
// (tools/scripts/cok_oracle_tables.py; caller GAME.OVR 0x2F31D `lcall [di+6E3Ah]`; docs/re/cok-effects.md). Ids 0..100
// mostly keep Curse's routine; 101..107 are CoK's and run routines Curse runs for other ids (the routine reads the
// spell's own table entry, so the CoK id is passed on). A Curse routine CoK lacks (ledger "GONE") is never reached.
public sealed partial class FightSpells
{
    /// <summary>CoK's spell-routine table, index = spell id (0..107); <see cref="CokDispatchEntry.Curse"/> is the
    /// Curse routine's <c>tpov_00c2</c> offset.</summary>
    public static readonly CokDispatchEntry[] CokRoutines =
    [
        new(0x00BA127E, CokEffectKind.Variant, 0x114D), // 0 small variant (Curse tpov_00c2:114d)
        new(0x00BA1EFB, CokEffectKind.Curse, 0x1D60), // 1 reuse + CoK layout (Curse tpov_00c2:1d60)
        new(0x00BA1F2C, CokEffectKind.Curse, 0x1D91), // 2 reuse (Curse tpov_00c2:1d91)
        new(0x00BA1F57, CokEffectKind.Variant, 0x1DBC), // 3 variant (Curse tpov_00c2:1dbc)
        new(0x00BA1FC2, CokEffectKind.Curse, 0x1DF8), // 4 reuse (Curse tpov_00c2:1df8)
        new(0x00BA2004, CokEffectKind.Curse, 0x1E3A), // 5 reuse (Curse tpov_00c2:1e3a)
        new(0x00BA203E, CokEffectKind.Curse, 0x1E74), // 6 reuse (Curse tpov_00c2:1e74)
        new(0x00BA203E, CokEffectKind.Curse, 0x1E74), // 7 reuse (Curse tpov_00c2:1e74)
        new(0x00BA207D, CokEffectKind.Curse, 0x1EB3), // 8 reuse (Curse tpov_00c2:1eb3)
        new(0x00BA20AB, CokEffectKind.Curse, 0x1EE1), // 9 reuse (Curse tpov_00c2:1ee1)
        new(0x00BA20F8, CokEffectKind.Variant, 0x1F2E), // 10 variant (Curse tpov_00c2:1f2e)
        new(0x00BA2004, CokEffectKind.Curse, 0x1E3A), // 11 reuse (Curse tpov_00c2:1e3a)
        new(0x00BA21D7, CokEffectKind.Curse, 0x2005), // 12 reuse (Curse tpov_00c2:2005)
        new(0x00BA230C, CokEffectKind.Curse, 0x213A), // 13 reuse (Curse tpov_00c2:213a)
        new(0x00BA23AC, CokEffectKind.Curse, 0x21DA), // 14 reuse (Curse tpov_00c2:21da)
        new(0x00BA23F3, CokEffectKind.Curse, 0x2221), // 15 reuse (Curse tpov_00c2:2221)
        new(0x00BA203E, CokEffectKind.Curse, 0x1E74), // 16 reuse (Curse tpov_00c2:1e74)
        new(0x00BA203E, CokEffectKind.Curse, 0x1E74), // 17 reuse (Curse tpov_00c2:1e74)
        new(0x00BA2004, CokEffectKind.Curse, 0x1E3A), // 18 reuse (Curse tpov_00c2:1e3a)
        new(0x00BA2456, CokEffectKind.Curse, 0x2284), // 19 reuse (Curse tpov_00c2:2284)
        new(0x00BA2484, CokEffectKind.Curse, 0x22B2), // 20 reuse (Curse tpov_00c2:22b2)
        new(0x00BA24D8, CokEffectKind.Variant, 0x2306), // 21 small variant (Curse tpov_00c2:2306)
        new(0x00BA2004, CokEffectKind.Curse, 0x1E3A), // 22 reuse (Curse tpov_00c2:1e3a)
        new(0x00BA2616, CokEffectKind.Curse, 0x2444), // 23 reuse (Curse tpov_00c2:2444)
        new(0x00BA2679, CokEffectKind.Curse, 0x24A7), // 24 reuse (Curse tpov_00c2:24a7)
        new(0x00BA26B2, CokEffectKind.Curse, 0x24E0), // 25 reuse (Curse tpov_00c2:24e0)
        new(0x00BA26EB, CokEffectKind.Variant, 0x2519), // 26 variant (Curse tpov_00c2:2519)
        new(0x00BA279A, CokEffectKind.Variant, 0x25CD), // 27 variant (Curse tpov_00c2:25cd)
        new(0x00BA2877, CokEffectKind.Variant, 0x2681), // 28 variant (Curse tpov_00c2:2681)
        new(0x00BA2004, CokEffectKind.Curse, 0x1E3A), // 29 reuse (Curse tpov_00c2:1e3a)
        new(0x00BA28C7, CokEffectKind.Curse, 0x26D4), // 30 reuse (Curse tpov_00c2:26d4)
        new(0x00BA2900, CokEffectKind.Curse, 0x270D), // 31 reuse (Curse tpov_00c2:270d)
        new(0x00BA293B, CokEffectKind.Curse, 0x2748), // 32 reuse (Curse tpov_00c2:2748)
        new(0x00BA2999, CokEffectKind.Curse, 0x27A6), // 33 reuse (Curse tpov_00c2:27a6)
        new(0x00BA29DE, CokEffectKind.Variant, 0x27EB), // 34 small variant (Curse tpov_00c2:27eb)
        new(0x00BA2E4E, CokEffectKind.Curse, 0x2C5B), // 35 reuse + CoK layout (Curse tpov_00c2:2c5b)
        new(0x00BA3000, CokEffectKind.Own, 0x0000), // 36 new port
        new(0x00BA300D, CokEffectKind.Curse, 0x2FC4), // 37 reuse (Curse tpov_00c2:2fc4)
        new(0x00BA3053, CokEffectKind.Curse, 0x300A), // 38 reuse (Curse tpov_00c2:300a)
        new(0x00BA3107, CokEffectKind.Curse, 0x30DC), // 39 reuse (Curse tpov_00c2:30dc)
        new(0x00BA3124, CokEffectKind.Curse, 0x30F9), // 40 reuse (Curse tpov_00c2:30f9)
        new(0x00BA320F, CokEffectKind.Variant, 0x31E4), // 41 variant (Curse tpov_00c2:31e4)
        new(0x00BA358A, CokEffectKind.Curse, 0x359A), // 42 reuse + CoK layout (Curse tpov_00c2:359a)
        new(0x00BA35F5, CokEffectKind.Variant, 0x3605), // 43 variant (Curse tpov_00c2:3605)
        new(0x00BA3705, CokEffectKind.Curse, 0x371B), // 44 reuse (Curse tpov_00c2:371b)
        new(0x00BA373E, CokEffectKind.Curse, 0x3754), // 45 reuse (Curse tpov_00c2:3754)
        new(0x00BA320F, CokEffectKind.Variant, 0x31E4), // 46 variant (Curse tpov_00c2:31e4)
        new(0x00BA376C, CokEffectKind.Curse, 0x3782), // 47 reuse (Curse tpov_00c2:3782)
        new(0x00BA3991, CokEffectKind.Curse, 0x395C), // 48 reuse + CoK layout (Curse tpov_00c2:395c)
        new(0x00BA2616, CokEffectKind.Curse, 0x2444), // 49 reuse (Curse tpov_00c2:2444)
        new(0x00BA28C7, CokEffectKind.Curse, 0x26D4), // 50 reuse (Curse tpov_00c2:26d4)
        new(0x00BA3D04, CokEffectKind.Variant, 0x3CD9), // 51 small variant (Curse tpov_00c2:3cd9)
        new(0x00BA203E, CokEffectKind.Curse, 0x1E74), // 52 reuse (Curse tpov_00c2:1e74)
        new(0x00BA203E, CokEffectKind.Curse, 0x1E74), // 53 reuse (Curse tpov_00c2:1e74)
        new(0x00BA203E, CokEffectKind.Curse, 0x1E74), // 54 reuse (Curse tpov_00c2:1e74)
        new(0x00BA3D5E, CokEffectKind.Curse, 0x3D2E), // 55 reuse (Curse tpov_00c2:3d2e)
        new(0x00BA3D8C, CokEffectKind.Own, 0x0000), // 56 new port
        new(0x00BA3D9B, CokEffectKind.Curse, 0x3F2C), // 57 reuse (Curse tpov_00c2:3f2c)
        new(0x00BA3DDC, CokEffectKind.Variant, 0x3F6D), // 58 variant (Curse tpov_00c2:3f6d)
        new(0x00BA3E53, CokEffectKind.Variant, 0x3FB7), // 59 small variant (Curse tpov_00c2:3fb7)
        new(0x00BA3ED8, CokEffectKind.Variant, 0x403C), // 60 small variant (Curse tpov_00c2:403c)
        new(0x00BA3F2C, CokEffectKind.Curse, 0x408B), // 61 reuse (Curse tpov_00c2:408b)
        new(0x00BA3F63, CokEffectKind.Curse, 0x40C2), // 62 reuse (Curse tpov_00c2:40c2)
        new(0x00BA3FBD, CokEffectKind.Curse, 0x411C), // 63 reuse (Curse tpov_00c2:411c)
        new(0x00BA376C, CokEffectKind.Curse, 0x3782), // 64 reuse (Curse tpov_00c2:3782)
        new(0x00BA3FEB, CokEffectKind.Curse, 0x414A), // 65 reuse (Curse tpov_00c2:414a)
        new(0x00BA4026, CokEffectKind.Variant, 0x4185), // 66 variant (Curse tpov_00c2:4185)
        new(0x00BA4098, CokEffectKind.Curse, 0x41DA), // 67 reuse + CoK layout (Curse tpov_00c2:41da)
        new(0x00BA418E, CokEffectKind.Variant, 0x42D0), // 68 variant (Curse tpov_00c2:42d0)
        new(0x00BA203E, CokEffectKind.Curse, 0x1E74), // 69 reuse (Curse tpov_00c2:1e74)
        new(0x00BA4214, CokEffectKind.Variant, 0x435A), // 70 variant (Curse tpov_00c2:435a)
        new(0x00BA42A7, CokEffectKind.Variant, 0x4777), // 71 variant (Curse tpov_00c2:4777)
        new(0x00BA42B1, CokEffectKind.Own, 0x0000), // 72 new port
        new(0x00BA42B6, CokEffectKind.Own, 0x0000), // 73 new port
        new(0x00BA42BB, CokEffectKind.Own, 0x0000), // 74 new port
        new(0x00BA42C0, CokEffectKind.Own, 0x0000), // 75 SotSB variant
        new(0x00BA42CA, CokEffectKind.Own, 0x0000), // 76 SotSB variant
        new(0x00BA2004, CokEffectKind.Curse, 0x1E3A), // 77 reuse (Curse tpov_00c2:1e3a)
        new(0x00BA42D4, CokEffectKind.Own, 0x0000), // 78 SotSB variant
        new(0x00BA42DE, CokEffectKind.Own, 0x0000), // 79 new port
        new(0x00BA42E3, CokEffectKind.Own, 0x0000), // 80 new port
        new(0x00BA42F3, CokEffectKind.Variant, 0x47DC), // 81 variant (Curse tpov_00c2:47dc)
        new(0x00BA4382, CokEffectKind.Curse, 0x486D), // 82 reuse + CoK layout (Curse tpov_00c2:486d)
        new(0x00BA4446, CokEffectKind.Variant, 0x4931), // 83 variant (Curse tpov_00c2:4931)
        new(0x00BA44ED, CokEffectKind.Variant, 0x4AE2), // 84 small variant (Curse tpov_00c2:4ae2)
        new(0x00BA464D, CokEffectKind.Variant, 0x4C42), // 85 small variant (Curse tpov_00c2:4c42)
        new(0x00BA4801, CokEffectKind.Variant, 0x4DF6), // 86 variant (Curse tpov_00c2:4df6)
        new(0x00BA4914, CokEffectKind.Curse, 0x4F0B), // 87 reuse (Curse tpov_00c2:4f0b)
        new(0x00BA4957, CokEffectKind.Curse, 0x4F4E), // 88 reuse (Curse tpov_00c2:4f4e)
        new(0x00BA35F5, CokEffectKind.Variant, 0x3605), // 89 variant (Curse tpov_00c2:3605)
        new(0x00BA3000, CokEffectKind.Own, 0x0000), // 90 new port
        new(0x00BA4984, CokEffectKind.Own, 0x0000), // 91 new port
        new(0x00BA498E, CokEffectKind.Own, 0x0000), // 92 new port
        new(0x00BA4998, CokEffectKind.Own, 0x0000), // 93 new port
        new(0x00BA2616, CokEffectKind.Curse, 0x2444), // 94 reuse (Curse tpov_00c2:2444)
        new(0x00BA49A3, CokEffectKind.Curse, 0x569E), // 95 reuse (Curse tpov_00c2:569e)
        new(0x00BA49D1, CokEffectKind.Curse, 0x56CC), // 96 reuse (Curse tpov_00c2:56cc)
        new(0x00BA49FF, CokEffectKind.Curse, 0x56FA), // 97 reuse (Curse tpov_00c2:56fa)
        new(0x00BA4A2C, CokEffectKind.Own, 0x0000), // 98 new port
        new(0x00BA4A40, CokEffectKind.Curse, 0x57F1), // 99 reuse (Curse tpov_00c2:57f1)
        new(0x00BA3705, CokEffectKind.Curse, 0x371B), // 100 reuse (Curse tpov_00c2:371b)
        new(0x00BA203E, CokEffectKind.Curse, 0x1E74), // 101 reuse (Curse tpov_00c2:1e74)
        new(0x00BA26B2, CokEffectKind.Curse, 0x24E0), // 102 reuse (Curse tpov_00c2:24e0)
        new(0x00BA2004, CokEffectKind.Curse, 0x1E3A), // 103 reuse (Curse tpov_00c2:1e3a)
        new(0x00BA35F5, CokEffectKind.Variant, 0x3605), // 104 variant (Curse tpov_00c2:3605)
        new(0x00BA1EFB, CokEffectKind.Curse, 0x1D60), // 105 reuse + CoK layout (Curse tpov_00c2:1d60)
        new(0x00BA20F8, CokEffectKind.Variant, 0x1F2E), // 106 variant (Curse tpov_00c2:1f2e)
        new(0x00BA20AB, CokEffectKind.Curse, 0x1EE1), // 107 reuse (Curse tpov_00c2:1ee1)
    ];

    /// <summary>Whether Core runs CoK's routine of <paramref name="spell"/> as the program does (a Curse-graded entry
    /// whose Curse routine is modelled).</summary>
    public bool CokModelled(int spell) =>
        spell is >= 1 and <= 107 && CokRoutines[spell] is { Kind: CokEffectKind.Curse } e && CotabModelledRoutine(e.Curse);

    /// <summary>The CoK routine of <paramref name="spell"/> (DS:6E3A + 4·id).</summary>
    private void CokRoutine(int spell, EclCharacter caster)
    {
        if (spell is < 0 or > 107)
        {
            Diag($"CoK spell {spell}: outside the routine table DS:6E3A (ids 0..107); nothing done");
            return;
        }
        var e = CokRoutines[spell];
        switch (e.Kind)
        {
            case CokEffectKind.Own:
                CokSpellOwn(spell, e, caster);
                return;
            case CokEffectKind.Variant:
                Diag($"[?] CoK spell routine {spell} ({e.Address}): a CoK variant not ported; Curse's tpov_00c2:{e.Curse:x4} runs");
                break;
        }
        CotabRoutineAt(e.Curse, spell, caster);
    }

    /// <summary>CoK's own spell routines (<see cref="CokEffectKind.Own"/>): each a named stub until its lane ports it.</summary>
    private void CokSpellOwn(int spell, CokDispatchEntry e, EclCharacter caster)
    {
        _ = caster;
        switch (e.Routine)
        {
            case 0x00BA3000: CokSpell_00BA3000(spell); return;
            case 0x00BA3D8C: CokSpell_00BA3D8C(spell); return;
            case 0x00BA42B1: CokSpell_00BA42B1(spell); return;
            case 0x00BA42B6: CokSpell_00BA42B6(spell); return;
            case 0x00BA42BB: CokSpell_00BA42BB(spell); return;
            case 0x00BA42C0: CokSpell_00BA42C0(spell); return;
            case 0x00BA42CA: CokSpell_00BA42CA(spell); return;
            case 0x00BA42D4: CokSpell_00BA42D4(spell); return;
            case 0x00BA42DE: CokSpell_00BA42DE(spell); return;
            case 0x00BA42E3: CokSpell_00BA42E3(spell); return;
            case 0x00BA4984: CokSpell_00BA4984(spell); return;
            case 0x00BA498E: CokSpell_00BA498E(spell); return;
            case 0x00BA4998: CokSpell_00BA4998(spell); return;
            case 0x00BA4A2C: CokSpell_00BA4A2C(spell); return;
            default:
                Diag($"Missing: CoK spell routine {spell} ({e.Address}) has no stub");
                return;
        }
    }

    private void CokSpellMissing(int spell, string address) =>
        Diag($"Missing: CoK spell routine {spell} ({address}): CoK's own routine, not ported [?]; nothing done");

    /// <summary><c>tpov_00ba:3000</c> (CoK spell 36, 90): not ported [?].</summary>
    private void CokSpell_00BA3000(int spell) => CokSpellMissing(spell, "tpov_00ba:3000");

    /// <summary><c>tpov_00ba:3d8c</c> (CoK spell 56): not ported [?].</summary>
    private void CokSpell_00BA3D8C(int spell) => CokSpellMissing(spell, "tpov_00ba:3d8c");

    /// <summary><c>tpov_00ba:42b1</c> (CoK spell 72): not ported [?].</summary>
    private void CokSpell_00BA42B1(int spell) => CokSpellMissing(spell, "tpov_00ba:42b1");

    /// <summary><c>tpov_00ba:42b6</c> (CoK spell 73): not ported [?].</summary>
    private void CokSpell_00BA42B6(int spell) => CokSpellMissing(spell, "tpov_00ba:42b6");

    /// <summary><c>tpov_00ba:42bb</c> (CoK spell 74): not ported [?].</summary>
    private void CokSpell_00BA42BB(int spell) => CokSpellMissing(spell, "tpov_00ba:42bb");

    /// <summary><c>tpov_00ba:42c0</c> (CoK spell 75): not ported [?].</summary>
    private void CokSpell_00BA42C0(int spell) => CokSpellMissing(spell, "tpov_00ba:42c0");

    /// <summary><c>tpov_00ba:42ca</c> (CoK spell 76): not ported [?].</summary>
    private void CokSpell_00BA42CA(int spell) => CokSpellMissing(spell, "tpov_00ba:42ca");

    /// <summary><c>tpov_00ba:42d4</c> (CoK spell 78): not ported [?].</summary>
    private void CokSpell_00BA42D4(int spell) => CokSpellMissing(spell, "tpov_00ba:42d4");

    /// <summary><c>tpov_00ba:42de</c> (CoK spell 79): not ported [?].</summary>
    private void CokSpell_00BA42DE(int spell) => CokSpellMissing(spell, "tpov_00ba:42de");

    /// <summary><c>tpov_00ba:42e3</c> (CoK spell 80): not ported [?].</summary>
    private void CokSpell_00BA42E3(int spell) => CokSpellMissing(spell, "tpov_00ba:42e3");

    /// <summary><c>tpov_00ba:4984</c> (CoK spell 91): not ported [?].</summary>
    private void CokSpell_00BA4984(int spell) => CokSpellMissing(spell, "tpov_00ba:4984");

    /// <summary><c>tpov_00ba:498e</c> (CoK spell 92): not ported [?].</summary>
    private void CokSpell_00BA498E(int spell) => CokSpellMissing(spell, "tpov_00ba:498e");

    /// <summary><c>tpov_00ba:4998</c> (CoK spell 93): not ported [?].</summary>
    private void CokSpell_00BA4998(int spell) => CokSpellMissing(spell, "tpov_00ba:4998");

    /// <summary><c>tpov_00ba:4a2c</c> (CoK spell 98): not ported [?].</summary>
    private void CokSpell_00BA4A2C(int spell) => CokSpellMissing(spell, "tpov_00ba:4a2c");

}

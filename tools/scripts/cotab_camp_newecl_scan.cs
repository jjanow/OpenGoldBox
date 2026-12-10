// Which Curse ECL blocks reach a NEWECL from the camp vectors 2 (precamp) and 3 (after an interrupted rest) (s150).
// Each vector is walked alone by pointing every vector slot at it (EclAnalysis walks from the vector table).
// Usage: dotnet run tools/scripts/cotab_camp_newecl_scan.cs -- GOLDBOX_COTAB_DIR
// s150 result: ECL2 block 1, ECL3 block 17 and ECL4 block 32, vector 3 (hard-reached).
#:project ../../src/GoldBox.Data/GoldBox.Data.csproj
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Data.Games;
var dir = new CotabGameDirectory(args[0]);
var prof = EclProfiles.Cotab13;
int blocks = 0, hits = 0;
foreach (var (disk, file) in dir.EclFiles())
foreach (var e in file.Entries)
{
    var b = file.Decode(e);
    blocks++;
    var all = new EclAnalysis(b, prof);
    int newecls = all.Instructions.Values.Count(i => i.Mnemonic.Equals("NEWECL", StringComparison.OrdinalIgnoreCase));
    foreach (int v in new[] { 2, 3 })
    {
        var c = (byte[])b.Clone();
        int pv = prof.ScriptPrefix + 4 * v;
        for (int k = 0; k < prof.VectorCount; k++)
        {
            int p = prof.ScriptPrefix + 4 * k;
            c[p + 2] = c[pv + 2]; c[p + 3] = c[pv + 3];
        }
        var an = new EclAnalysis(c, prof);
        var found = an.Instructions.Where(kv => kv.Value.Mnemonic.Equals("NEWECL", StringComparison.OrdinalIgnoreCase)).ToList();
        if (found.Count > 0)
        {
            hits++;
            foreach (var kv in found)
                Console.WriteLine($"ECL{disk} block {e.Id} vector {v}: NEWECL at {prof.OffsetToAddress(kv.Key):X4} ({an.Reached[kv.Key]})");
        }
    }
    if (newecls > 0) Console.Error.WriteLine($"ECL{disk} block {e.Id}: {newecls} NEWECL in block");
}
Console.WriteLine($"blocks {blocks}, vector hits {hits}");

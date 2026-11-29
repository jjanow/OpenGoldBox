global using static GoldBox.Core.Tests.Support.PorOffsets;
using GoldBox.Core.Ecl;

namespace GoldBox.Core.Tests.Support;

/// <summary>PoR's byte offset of a creature field, for tests that index raw 285-byte records (captures, files).</summary>
public static class PorOffsets
{
    public static int Por(CreatureRef field) => CreatureLayout.Por.Offset(field);
}

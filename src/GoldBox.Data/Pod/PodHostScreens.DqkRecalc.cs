using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Data.Pod;

public static partial class PodHostScreens
{
    /// <summary>Dark Queen's class pass (0x624E1) took <paramref name="item"/> off a member who may no longer use it: its effect ends (0x5E2A7), as when he takes it off
    /// himself. Pools' item handler with her item kinds.</summary>
    internal static void DqkItemTakenOff(PodGame g, EclCharacter who, byte[] item) => DqkItemHandler(g, who, item, false);

    /// <summary>A class change took <paramref name="item"/> off: its handler, as when it is put away.</summary>
    internal static void ItemTakenOff(PodGame g, EclCharacter who, byte[] item) => DqkItemHandler(g, who, item, false);

    /// <summary>The same handler for an item put on.</summary>
    internal static void DqkItemPutOn(PodGame g, EclCharacter who, byte[] item) => DqkItemHandler(g, who, item, true);

    private static void DqkItemHandler(PodGame g, EclCharacter who, byte[] item, bool readied)
    {
        if (g.Recalc is { } recalc)
            PodReady.Handler(who, readied, item, recalc.D, new HandlerCalls(g, recalc, who));
    }
}

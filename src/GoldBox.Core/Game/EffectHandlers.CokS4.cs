using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// s221 lane S4: the creature variable of CoK's effect dispatcher tpov_00db:057c(var c, class). The dispatcher passes
// the address of its caller's creature variable to every per-id trigger tpov_00db:0352 (which hands it on to the
// handler call tpov_00db:01a8 as the handler's var record) and reads it again for each id, so a handler that writes
// it (handler 71, tpov_0065:23a4, spell turning: the caster) turns the rest of the class and the caller's own work
// onto the new creature: the damage tpov_00db:1db7 (class 6, then 0x14, the damage and its messages on param_4) and
// the effect add tpov_00db:20f7 (class 9, then the add on param_8). Read from the cok12 decompile s221 S4.
public sealed partial class EffectHandlers
{
    /// <summary>The creature variable of the CoK trigger under way (null outside one).</summary>
    private EclCharacter? _cokVar;

    /// <summary>The variable's value when the last CoK trigger ended.</summary>
    private EclCharacter? _cokVarOut;

    /// <summary>
    /// <see cref="Trigger"/> for a caller that passes its own creature variable (CoK's 1db7 and 20f7): the creature the
    /// caller goes on with, which a handler may have changed (CoK only; the other games return <paramref name="c"/>).
    /// </summary>
    private EclCharacter TriggerVar(int trigger, EclCharacter c)
    {
        _cokVarOut = null;
        Trigger(trigger, c, F);
        return Cok && _cokVarOut is { } r ? r : c;
    }

    /// <summary>A handler's write to its var record (<c>*param = creature</c>), inside a CoK trigger.</summary>
    private void CokSetVar(EclCharacter c)
    {
        if (_cokVar is not null)
            _cokVar = c;
    }

    /// <summary>[Test seam] A handler call with a creature variable, as the per-id trigger <c>tpov_00db:0352</c> makes
    /// it: the variable's value afterwards (the oracle logs the caller's cell).</summary>
    internal EclCharacter CokCallHandlerVar(byte id, EclCharacter c, byte[]? node, bool removed)
    {
        var outer = _cokVar;
        _cokVar = c;
        try
        {
            CallHandler(id, c, node, removed);
            return _cokVar;
        }
        finally
        {
            _cokVar = outer;
        }
    }
}

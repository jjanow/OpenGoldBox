using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;

namespace GoldBox.Data.Pod;

/// <summary>
/// The hall's Modify PoD <c>tpov_0075:2668</c> (<see cref="PodModify"/>, docs/re/pod-start-menu.md section 4) on the current
/// member: the gate PoD <c>tpov_00aa:3594</c>, the experience test (<see cref="PodModify.Allowed"/>, else the name and
/// <c>PartyMsg.CantModify</c>), then the shell's screen (<see cref="ShellModify"/>). After each step the stat pass PoD
/// <c>tpov_00ec:0ebf</c>; Keep runs the spell slots PoD <c>tpov_0102:0000</c> (<see cref="PodLevelStats.Recalc"/>).
/// </summary>
public sealed partial class PodStartMenuHost
{
    private void Modify()
    {
        if (Party.Current is null || !Gate() || Party.Current is not { } c) // the gate may light another member
            return;
        if (!PodModify.Allowed(c.Record))
        {
            Line(c.NameInText + T("PartyMsg.CantModify", " can't be modified"));
            return;
        }
        if (Ds is not { } ds || _g.Recalc is null)
        {
            P.Refused("MODIFY");
            return;
        }
        if (_g.IsDqk)
            DqkTakeOff(c);
        var m = new PodModify(c, ds, new ModifyCalls(this, ds));
        ShellModify.Run(P, c, new ModifyRules
        {
            Field = () => m.Field switch
            {
                PodModify.NameField => ShellSheetPage.NameField,
                PodModify.HpField => ShellSheetPage.HpField,
                var f => f,
            },
            Press = key =>
            {
                switch (key)
                {
                    case ModifyKey.Up: m.MenuKey(PodModify.KeyUp); break;
                    case ModifyKey.Down: m.MenuKey(PodModify.KeyDown); break;
                    case ModifyKey.Right: m.Menu(PodModify.Raise, false); break;
                    case ModifyKey.Left: m.Menu(PodModify.Lower, false); break;
                    case ModifyKey.Keep: m.Menu(PodModify.Keep, false); break;
                    case ModifyKey.Exit: m.Menu(PodModify.Exit, false); break;
                }
                return m.Done;
            },
            Sheet = () => PageSheet(c),
            SetName = m.SetName,
        });
    }

    private sealed class ModifyCalls(PodStartMenuHost h, byte[] ds) : IPodModifyCalls
    {
        public void Page() { }
        public void Draw(int field, bool lit) { }
        public void Recalc(EclCharacter x) => h._g.Recalc!.Stat(x, h._g.PartyModifier); // PoD tpov_00ec:0ebf
        public void PagePart() { }
        public void Kept(EclCharacter x)
        {
            if (h._g.IsDqk)
                h._g.Recalc!.DqkSlotsOf(x); // 0x61ED7
            else
                new PodLevelStats(ds).Recalc(x); // PoD tpov_0102:0000
        }
    }
}

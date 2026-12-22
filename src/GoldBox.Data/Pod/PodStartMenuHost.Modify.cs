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
        if (Party.Current is not { } c || !Gate())
            return;
        if (!PodModify.Allowed(c.Record))
        {
            Line(c.NameInText + T("PartyMsg.CantModify", " can't be modified"));
            return;
        }
        if (_program is null || _g.Recalc is null)
        {
            P.Refused("MODIFY");
            return;
        }
        var ds = _program.Program.Ds.ToArray();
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
        public void Kept(EclCharacter x) => new PodLevelStats(ds).Recalc(x); // PoD tpov_0102:0000
    }
}

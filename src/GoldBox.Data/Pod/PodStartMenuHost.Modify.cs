using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Data.Pod;

/// <summary>
/// The start menu's Modify PoD <c>tpov_0075:2668</c> (lane M2's <see cref="PodModify"/>, docs/re/pod-start-menu.md section
/// 4) on the current member (s176 lane W3): the gate PoD <c>tpov_00aa:3594</c>, the experience test
/// (<see cref="PodModify.Allowed"/>, else the name and <c>PartyMsg.CantModify</c>), the character page through
/// <see cref="IPodPlayer.Page"/> with the field lit (PoD <c>tpov_0075:2526</c>, <see cref="PodModifyField"/>: an
/// ability through PoD <c>tpov_00aa:0ae5</c>, the name in colour 13 with the cursor's character in 15; the hit points
/// PoD <c>tpov_00ec:0baa</c>(record, 0x1F, 3, lit): byte +0x1FC at (0x1F, 3) in colour 13 when lit, read s186 lane R2), the menu PoD <c>tpov_0108:1009</c> through
/// <see cref="IPodPlayer.KeyMenu"/> (its words DS:2DF2, Up / Down / Home / Escape handed back) and on the name the raw
/// keys (<see cref="IPodPlayer.ReadKey"/>). After each step the stat pass PoD <c>tpov_00ec:0ebf</c>; Keep runs the spell
/// slots PoD <c>tpov_0102:0000</c> (<see cref="PodLevelStats.Recalc"/>).
/// </summary>
public sealed partial class PodStartMenuHost
{
    private void Modify()
    {
        if (Party.Current is not { } c || !Gate())
            return;
        if (!PodModify.Allowed(c.Record))
        {
            Line(c.Name + T("PartyMsg.CantModify", " can't be modified"));
            return;
        }
        if (_program is null || _g.Recalc is null)
        {
            P.Refused("MODIFY");
            return;
        }
        var ds = _program.Program.Ds.ToArray();
        var words = T("PartyMsg.SotsbModifyWords", "Raise Lower Keep Exit").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var calls = new ModifyCalls(this, c, ds);
        try
        {
            var m = new PodModify(c, ds, calls);
            calls.Modify = m;
            calls.Show();
            while (!m.Done)
            {
                if (m.Field == PodModify.NameField)
                {
                    var (ascii, scan) = P.ReadKey();
                    var (key, ext) = m.NameKey(ascii, () => scan);
                    m.TypeKey(key, ext);
                }
                else
                {
                    var (answer, ext) = P.KeyMenu(null, words);
                    m.Menu(answer, ext);
                }
                calls.Show();
            }
        }
        finally
        {
            P.Page([]);
        }
    }

    private sealed class ModifyCalls(PodStartMenuHost h, EclCharacter c, byte[] ds) : IPodModifyCalls
    {
        public PodModify? Modify { get; set; }
        private int _lit = -1;

        /// <summary>The page with the lit field drawn over it.</summary>
        public void Show()
        {
            if (h._program is not { } program)
                return;
            var d = PodHostScreens.PageDraws(h._g, program, c).ToList();
            if (_lit is >= 0 and <= 5)
                PodCharacterPage.Ability(d, c.Record, _lit, true, at => PodHostScreens.Cs(program, PodHostScreens.Unit00aa, at));
            else if (_lit == PodModify.NameField)
                foreach (var x in PodModifyField.Draw(_lit, true, c.Record, Modify?.NameCursor ?? 1))
                {
                    if (x.Kind == "blank")
                        d.Add(new(x.Args[0], x.Args[1], 0, null, x.Args[0] + x.Args[3] - 1, x.Args[1])); // column, row, colour, count
                    else if (x.Kind == "text")
                        d.Add(new(x.Args[0], x.Args[1], x.Args[2], x.Text));
                }
            else if (_lit == PodModify.HpField)
                d.Add(new(0x1F, 3, 13, c.Record[0x1FC].ToString(System.Globalization.CultureInfo.InvariantCulture))); // tpov_00ec:0baa lit: colour 13
            h.P.Page(d);
        }

        public void Page() { }
        public void Draw(int field, bool lit)
        {
            if (lit)
                _lit = field;
            else if (_lit == field)
                _lit = -1;
        }
        public void Recalc(EclCharacter x) => h._g.Recalc!.Stat(x, h._g.PartyModifier); // PoD tpov_00ec:0ebf
        public void PagePart() { }
        public void Kept(EclCharacter x) => new PodLevelStats(ds).Recalc(x); // PoD tpov_0102:0000
    }
}

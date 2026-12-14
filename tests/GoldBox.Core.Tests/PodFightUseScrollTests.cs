using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Pod;

namespace GoldBox.Core.Tests;

/// <summary>
/// s186 lane U: the turn menu's Use on a scroll in a PoD fight (<c>tpov_005f:09c4</c> → the Items page → Use
/// <c>tpov_00aa:1e0a</c>): the scroll's list is <c>tpov_00aa:30f3</c>(2, 1) (PoD's spell menu <c>tpov_00bb:0123</c>(1):
/// "Choose Spell:", Cast / Exit, on the scroll's rows), the cast <c>tpov_00bb:121c</c> with DS:AE61 = 1 (no memorised
/// copy spent) on the turn menu's aim, the scroll loses the spell and the Items page closes (done). "Must be readied"
/// is <c>tpov_00ec:1aac</c>: a row-24 line for the game-speed delay, no key wait.
/// </summary>
[Collection("PodHostScreens")] // the static fight hooks (RunFight)
public class PodFightUseScrollTests
{
    private sealed class Chooser(Queue<AimKey> aims) : IFightMenuChooser
    {
        public List<string> Log { get; } = [];
        public FightCommand Choose(FightMenu menu, IReadOnlyList<FightCommand> entries) => FightCommand.End;
        public DoneCommand ChooseDone(FightMenu menu, IReadOnlyList<DoneCommand> entries) => DoneCommand.Exit;
        public MoveInput ChooseMove(FightMenu menu, int movementLeft) => MoveInput.Escape;
        public AimKey ChooseAim(FightMenu menu, AimView view)
        {
            Log.Add("aim " + view.Candidate?.Name);
            return aims.Count > 0 ? aims.Dequeue() : AimKey.Exit;
        }
        public ManualInput ChooseManual(FightMenu menu, ManualView view) => ManualInput.Exit;
        public bool ConfirmFlee(FightMenu menu) => false;
        public bool ConfirmAttackAlly(FightMenu menu, EclCharacter ally) => true;
        public int? ChooseSpell(FightMenu menu, IReadOnlyList<int> castable) => null;
        public void Notice(FightNotice notice, EclCharacter? who) => Log.Add("notice " + notice);
    }

    private const int CureLightWounds = 3, Restoration = 102;

    /// <summary>Runs the turn menu's Use (with the menu's aim) on a new readied cleric scroll of
    /// <paramref name="spells"/> for the save's first cleric, picking row <paramref name="row"/>.</summary>
    private static (bool? Used, PodGameTests.QueuePlayer Player, Chooser Chooser, EclCharacter Member, byte[] Scroll)
        UseScroll(byte[] spells, ushort row, Queue<AimKey> aims, byte readied = 1)
    {
        var player = new PodGameTests.QueuePlayer();
        var g = PodFightHostingTests.FromSave("dragons", player);
        var program = PodProgram.Open(PodData.Dir!)!;
        PodHostScreens.AttachItems(g.Hooks, program);
        var member = g.Memory.Party!.Members.First(m => m.Items.Count > 0 && PodRecalc.Level(m.Record, 0) > 0);
        var chooser = new Chooser(aims);
        var scroll = member.Items[0].ToArray();
        Fight? seen = null;
        bool? used = null;
        PodHostScreens.RunFight = f =>
        {
            if (seen is not null)
                return;
            seen = f;
            f.Record(member)[CombatRecord.ItemUseAllowed] = 1;
            scroll[0x2E] = 0x27; // a cleric scroll (tpov_00bb:6c36)
            scroll[0x34] = readied;
            scroll[0x35] = 0; // identified
            scroll[0x39] = 1;
            for (int k = 0; k < 3; k++)
                scroll[0x3C + k] = k < spells.Length ? spells[k] : (byte)0;
            member.Items.Add(scroll);
            member[0x1F0] = 0; // the player's
            member.Record[0x1E] = CureLightWounds; // a memorised copy the scroll's cast must not spend
            player.ListAnswers.Enqueue((1, member.Items.Count - 1)); // Use on the scroll
            player.Answers.Enqueue(row); // the scroll's spell
            used = new PodMenuCalls(new FightMenu(f, member, chooser)).Use(member);
        };
        try
        {
            g.Begin();
        }
        finally
        {
            PodHostScreens.RunFight = null;
        }
        Assert.NotNull(seen);
        return (used, player, chooser, member, scroll);
    }

    [PodFact]
    public void A_scroll_in_a_fight_lists_its_spells_in_PoDs_spell_menu_aims_casts_and_ends_the_turn()
    {
        var (used, player, chooser, member, scroll) = UseScroll([Restoration, CureLightWounds], 1, new([AimKey.Target]));
        Assert.Contains("menu Restoration/Cure Light Wounds/EXIT", player.Log); // tpov_00bb:0123(1) on :09de(2)'s rows
        Assert.Contains(chooser.Log, l => l.StartsWith("aim", StringComparison.Ordinal)); // the turn menu's aim
        Assert.DoesNotContain(player.Log, l => l.StartsWith("refused", StringComparison.Ordinal));
        Assert.True(used); // done: the Items page closes, the turn ends
        Assert.Equal([Restoration, 0, 0], scroll[0x3C..0x3F]); // the scroll lost the spell cast
        Assert.Equal(CureLightWounds, member.Record[0x1E]); // DS:AE61 = 1: no memorised copy spent
    }

    [PodFact]
    public void Restoration_from_a_scroll_in_a_fight_casts_on_the_caster_with_no_aim()
    {
        // Restoration's area byte is 0: the pick tpov_00a1:1f46 takes the caster, no aim; tpov_00bb:121c has no
        // combat-only refusal in a fight (DS:880C = 5)
        var (used, player, chooser, _, scroll) = UseScroll([Restoration], 0, new());
        Assert.Contains("menu Restoration/EXIT", player.Log);
        Assert.DoesNotContain(chooser.Log, l => l.StartsWith("aim", StringComparison.Ordinal));
        Assert.True(used);
        Assert.Equal(0, scroll[0x3C]);
    }

    [PodFact]
    public void Must_be_readied_is_a_row_24_line_for_the_game_speed_delay_with_no_key_wait()
    {
        var (used, player, _, _, scroll) = UseScroll([CureLightWounds], 0, new(), readied: 0);
        var bottom = Assert.Single(player.Log, l => l.StartsWith("bottom ", StringComparison.Ordinal));
        Assert.StartsWith("bottom Must be readied 10 ", bottom);
        Assert.False(used);
        Assert.Equal(CureLightWounds, scroll[0x3C]);
    }
}

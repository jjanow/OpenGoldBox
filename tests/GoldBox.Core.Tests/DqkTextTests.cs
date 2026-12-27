using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dqk;

namespace GoldBox.Core.Tests;

/// <summary>The Dark Queen's messages by key (docs/re/dqk-program-tables.md section 5), read from the player's DQK.EXE.</summary>
public sealed class DqkTextTests
{
    [Fact]
    public void Another_program_has_no_texts() => Assert.Empty(new DqkProgram(new byte[100]).Texts());

    [Fact]
    public void Keys_and_readers_are_well_formed()
    {
        Assert.All(DqkTextCatalog.Messages, m =>
        {
            Assert.InRange(m.Value.Reader, 0x2400, DqkProgram.DataSegment - 4);
            Assert.InRange(m.Value.Spaces, 0, 3);
        });
        Assert.All(DqkTextCatalog.Tables, t => Assert.DoesNotContain(DqkTextCatalog.Messages.Keys, k =>
            k.StartsWith(t.Key, StringComparison.Ordinal) && k[t.Key.Length..].All(char.IsDigit)));
    }

    [DqkFact]
    public void Every_message_is_found_by_the_instruction_that_passes_it()
    {
        var texts = DqkProgram.Open(DqkData.Open())!.Texts();
        Assert.Equal("", texts["PodCombat.AimPrompt"]); // the program's own: no prompt before the Aim menu's words
        Assert.All(DqkTextCatalog.Messages.Keys.Where(k => k != "PodCombat.AimPrompt"), k => Assert.False(string.IsNullOrWhiteSpace(texts.GetValueOrDefault(k)), k));
        Assert.All(texts, t => Assert.DoesNotContain('%', t.Value));
        Assert.Equal((607, 1114), (DqkTextCatalog.Messages.Count, texts.Count));

        // The spaces are the ones the shell's joins expect, whatever the program's format strings have.
        Assert.Matches("^[a-z]+ $", texts["CombatMsg.Takes"]);
        Assert.Matches("^[^ ].*[^ ]$", texts["CombatMsg.FromFire"]);
        Assert.Matches("^ .*[^ ]$", texts["EffectMsg.SotsbXpMemberEnd"]);
        // The tables start where the program's codes do.
        Assert.Equal((17, 8, 9, 9), (Named("PartyMsg.Class"), Named("PartyMsg.Race"), Named("PartyMsg.Alignment"), Named("PartyMsg.Status")));
        Assert.Contains('/', texts["PartyMsg.Class8"]);
        Assert.DoesNotContain('/', texts["PartyMsg.Class7"]);
        Assert.Matches("^[A-Za-z]+$", texts[DqkTextCatalog.AltXWordKey]);
        Assert.Matches("^[A-Za-z]+( [A-Za-z]+)+ *$", texts["PartyMsg.TitleWords"]); // the title menu's words, read by the table's pointer
        texts.Remove(DqkTextCatalog.AltXWordKey); // the hashes are of the rest
        texts.Remove("PartyMsg.TitleWords");
        Assert.True(Hash(texts) == "68D5160730F36685", Hash(texts));
        var others = texts.Where(t => !t.Key.StartsWith("PodFx.", StringComparison.Ordinal)).ToDictionary(); // all but the lines of effects (130) and spells (61)
        Assert.True((others.Count, Hash(others)) == (919, "7779EC192D4385AB"), $"{others.Count} {Hash(others)}");

        int Named(string key) => texts.Keys.Count(k => k.StartsWith(key, StringComparison.Ordinal) && k[key.Length..].All(char.IsDigit));
        Assert.Equal(30, texts.Keys.Count(k => k.StartsWith(DqkTextCatalog.QuestItemKey, StringComparison.Ordinal)));
    }

    private static string Hash(Dictionary<string, string> texts) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
        System.Text.Encoding.UTF8.GetBytes(string.Join('\n', texts.OrderBy(t => t.Key, StringComparer.Ordinal).Select(t => $"{t.Key}={t.Value}")))))[..16];
}

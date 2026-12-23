namespace GoldBox.Data.Por;

/// <summary>How far a commission is: still to do, done but not yet told to who gave it, or settled.</summary>
public enum QuestState
{
    Open,
    Report,
    Settled,
}

/// <summary>A commission the party was told of, in our words: its name, how far it is, what is next, and how much of its
/// place is done where the scripts count that.</summary>
public sealed record Quest(string Id, string Title, QuestState State, string Next, QuestCount? Count = null);

/// <summary>So many of so many, as the area's own script counts them.</summary>
public sealed record QuestCount(int Done, int Of)
{
    public override string ToString() => $"{Done} OF {Of}";
}

/// <summary>An area whose clearing the scripts count: null <paramref name="Count"/> = cleared.</summary>
public sealed record QuestBlock(string Title, QuestCount? Count);

/// <summary>
/// Pool of Radiance's commissions and cleared blocks, read from the scripts' own cells (docs/journal.md "Quests"). Block
/// 8's clerk offers what is open and pays for what is done: a commission's cell in $4AA6–$4ABF is 254 once it is done
/// and 255 once it is paid (9D20–9F5A). Some commissions have a second cell that says they were given (254 called, 255
/// given); the others leave no trace of having been told, so <see cref="Heard"/> reads that off the clerk's words and the caller
/// remembers it. Nothing is listed before the party was told, and the words are ours.
/// </summary>
public static class PorQuests
{
    /// <summary>The script the council's clerk speaks in.</summary>
    public const int CouncilScript = 8;

    private const int Done = 254, Paid = 255;

    /// <summary>The commissions without a cell for "told", and a word only the clerk's offer of each has.</summary>
    private static readonly (string Id, string Word)[] Offers =
    [
        ("slums", "SLUMS"), ("sokal", "SOKAL"), ("books", "TOMES"), ("kovel", "KOVEL"), ("nomads", "NOMADS"),
        ("kobolds", "KOBOLDS"), ("river", "POLLUTION"), ("lizardmen", "LIZARDMEN"),
    ];

    /// <summary>The commissions a text of <see cref="CouncilScript"/> tells of (their ids).</summary>
    public static IEnumerable<string> Heard(string text) =>
        Offers.Where(o => text.Contains(o.Word, StringComparison.OrdinalIgnoreCase)).Select(o => o.Id);

    /// <summary>The ids a save may hold.</summary>
    public static bool Known(string id) => Offers.Any(o => o.Id == id);

    /// <summary>The commissions the party knows of, in the clerk's order. <paramref name="cell"/> reads a script cell,
    /// <paramref name="told"/> says which of <see cref="Heard"/>'s the party has heard.</summary>
    public static IReadOnlyList<Quest> List(Func<int, int> cell, Func<string, bool> told)
    {
        var list = new List<Quest>();
        static QuestState Of(int v) => v >= Paid ? QuestState.Settled : v >= Done ? QuestState.Report : QuestState.Open;
        void Add(string id, string title, bool known, QuestState state, string next, QuestCount? count = null)
        {
            if (known || state == QuestState.Settled)
                list.Add(new Quest(id, title, state,
                    state switch { QuestState.Settled => "", QuestState.Report when next.Length == 0 => Clerk, _ => next },
                    state == QuestState.Open ? count : null));
        }
        void Offer(string id, string title, int done, string next, QuestCount? count = null)
        {
            var s = Of(cell(done));
            Add(id, title, told(id), s, s == QuestState.Open ? next : "", count);
        }

        Offer("slums", "CLEAR THE SLUMS", 0x4ABB, "FIGHT WHAT LIVES THERE, WEST OF THE CITY.", Slums(cell));
        Offer("sokal", "CLEAR SOKAL KEEP", 0x4AA7, "TAKE THE BOAT TO THORN ISLAND.");
        Offer("books", "BOOKS AND MAPS OF OLD PHLAN", 0x4AC2, "BRING WHAT YOU FIND TO THE CLERK.");
        {
            var s = Of(cell(0x4AB0));
            Add("auction", "THE AUCTION IN PODOL PLAZA", cell(0x4AB0) != 0, s,
                s == QuestState.Open ? "LEARN WHAT WEAPON IS FOR SALE THERE." : "");
        }
        {
            // Settled too once the council calls Cadorna a traitor ($4ABE): there is nobody left to bring it to.
            int given = cell(0x4A97), found = cell(0x4AB8);
            var s = found >= Paid || given >= Done && cell(0x4ABE) >= Done ? QuestState.Settled : Of(found);
            Add("heirloom", "CADORNA'S FAMILY TREASURE", given >= Done, s, s == QuestState.Report ? "TAKE IT TO CADORNA."
                : given == Done ? "CADORNA WANTS TO SEE YOU: THE COUNCIL'S EAST DOOR." : "IT IS IN THE TEXTILE HOUSE, SOUTH OF PODOL PLAZA.");
        }
        {
            var s = Of(cell(0x4ABD));
            Add("bishop", "THE BISHOP OF TYR", cell(0x4A9B) >= Done, s, s == QuestState.Open ? "HE ASKS FOR YOU AT TYR'S TEMPLE." : "");
        }
        Offer("kovel", "THE THIEVES OF KOVEL MANSION", 0x4AB2, "DRIVE THEM OUT OF THE MANSION.", Kovel(cell));
        Offer("nomads", "THE NOMADS", 0x4AB7, "KEEP THEM FROM JOINING THE ENEMY.");
        Offer("kobolds", "THE KOBOLDS", 0x4AB6, "KEEP THEM FROM JOINING THE ENEMY.");
        Offer("river", "THE FOUL RIVER", 0x4AB3, "FIND WHAT FOULS IT AND END IT.");
        Offer("lizardmen", "THE LIZARDMEN", 0x4AB5, "KEEP THEM FROM JOINING THE ENEMY.");
        {
            int heir = cell(0x4AA9); // 1 bought, 128 lost, 254 free, 255 settled
            var s = Of(heir);
            Add("heir", "THE HEIR OF BIVANT", cell(0x4A8C) == Paid, s, s == QuestState.Report ? ""
                : heir == 128 ? "THE CHILD IS LOST." : heir != 0 ? "BRING THE CHILD HOME." : "FIND THE CHILD AND BRING IT BACK.");
        }
        {
            int given = cell(0x4A98), done = cell(0x4AB4);
            var s = done == 253 ? QuestState.Report : Of(done); // 253: on the way back from the outpost
            Add("outpost", "THE MESSAGE TO ZHENTIL OUTPOST", given >= Done, s, s != QuestState.Open ? ""
                : given == Done ? "CADORNA WANTS TO SEE YOU: THE COUNCIL'S SOUTH DOOR." : "TAKE IT TO THE OUTPOST IN THE WEST.");
        }
        {
            int given = cell(0x4A99);
            var s = Of(cell(0x4AB9));
            Add("gate", "STOJANOW GATE", given >= Done, s, s != QuestState.Open ? ""
                : given == Done ? "URSLINGEN WANTS TO SEE YOU: THE COUNCIL'S SOUTH DOOR." : "SLIP INSIDE, TAKE IT AND HOLD IT.");
        }
        {
            // The call cannot come before the gate is paid for: an older save's $4A9A may be the pyramid's (original-bugs.md).
            int given = cell(0x4AB9) == Paid ? cell(0x4A9A) : 0;
            var s = Of(cell(0x4ABA));
            Add("castle", "VALJEVO CASTLE", given >= Done, s, s != QuestState.Open ? ""
                : given == Done ? "THE WHOLE COUNCIL WANTS TO SEE YOU." : "LEAD THE ATTACK ON THE CASTLE.");
        }
        {
            var s = Of(cell(0x4AB1));
            Add("graveyard", "THE GRAVEYARD", cell(0x4A96) == Paid, s, s == QuestState.Open ? "PUT AN END TO ITS UNDEAD." : "");
        }
        return list;
    }

    private const string Clerk = "DONE: TELL THE COUNCIL'S CLERK.";

    /// <summary>The areas the party has begun to clear or has cleared, with their scripts' counts (none begun: not listed).</summary>
    public static IReadOnlyList<QuestBlock> Blocks(Func<int, int> cell)
    {
        var list = new List<QuestBlock>();
        void Add(string title, bool cleared, QuestCount count)
        {
            if (cleared || count.Done > 0)
                list.Add(new QuestBlock(title, cleared ? null : count));
        }
        Add("THE SLUMS", cell(0x4ABB) >= Done, Slums(cell));
        Add("KUTO'S WELL", cell(0x4A22) >= 10, new QuestCount(cell(0x4A22), 10));
        // $4A34 is 64 while the auction is on: no count then.
        int plaza = cell(0x4A34);
        Add("PODOL PLAZA", cell(0x4AE7) >= Done, new QuestCount(plaza <= 9 ? plaza : 0, 9));
        // Nine chance fights and the chief ($4A75).
        Add("THE TEXTILE HOUSE", cell(0x4AE6) >= Done,
            new QuestCount(Math.Min(cell(0x4AE4), 9) + (cell(0x4A75) == 255 ? 1 : 0), 10));
        Add("KOVEL MANSION", cell(0x4AB2) >= Done, Kovel(cell));
        Add("THE WEALTHY AREA", cell(0x4AA8) >= Done, new QuestCount(0, 1));
        return list;
    }

    private static QuestCount Slums(Func<int, int> cell) => new(Math.Min(cell(0x4ABB), 25), 25);

    private static QuestCount Kovel(Func<int, int> cell) => new(Math.Min(cell(0x4A45), 21), 21);
}

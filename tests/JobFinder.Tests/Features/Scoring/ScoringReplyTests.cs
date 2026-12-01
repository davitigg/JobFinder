using System.Text.Json;
using JobFinder.Domain;
using JobFinder.Features.Scoring;

namespace JobFinder.Tests.Features.Scoring;

public class ScoringReplyTests
{
    private static readonly string[] Languages = ["en", "ka"];

    [Fact]
    public void Check_TurnsAValidEntryIntoATrimmedAssessment()
    {
        var check = Check(Batch(1), Entry(1) with { Title = " Senior Developer ", Stack = [" .NET ", "", "React"] });

        var assessment = Assert.Single(check.Assessments).Value;
        Assert.Equal("Senior Developer", assessment.Title);
        Assert.Equal([".NET", "React"], assessment.Stack);
        Assert.Equal(TestJobs.Now, assessment.AssessedAt);
        Assert.Empty(check.Problems);
    }

    [Fact]
    public void Check_ReportsEveryProblemByJob()
    {
        var check = Check(
            Batch(1, 2, 3, 4),
            Entry(1),
            Entry(2) with { Score = 101, Eligible = null },
            Entry(3) with { Stack = ["a", "b", "c", "d"], Position = " ", Language = "ru" },
            Entry(1));

        Assert.Empty(check.Assessments);
        Assert.Equal(["scored more than once"], check.Problems[1]);
        Assert.Equal(["score must be 0-100", "missing eligible"], check.Problems[2]);
        Assert.Equal(["stack has 4 items, keep the 3 most important", "missing position", "language must be one of en, ka"], check.Problems[3]);
        Assert.Equal(["the reply had no entry for it"], check.Problems[4]);
    }

    // Text in one ad could try to score another job, or invent an address to send your CV to.
    [Fact]
    public void Check_IgnoresJobsOutsideTheRequestAndAddressesNotInTheAd()
    {
        var jobs = Batch(1, 2);
        var check = Check(
            jobs,
            Entry(1) with { ApplyEmail = "HR@Bank.ge" },
            Entry(2) with { ApplyEmail = "jobs@evil.ge" },
            Entry(9));

        Assert.Equal("HR@Bank.ge", check.Assessments[1].ApplyEmail);
        Assert.Equal(["applyEmail \"jobs@evil.ge\" is not written in the ad; copy it exactly or leave it empty"], check.Problems[2]);
        Assert.Equal(["id 9 was not in the request"], check.Ignored);
    }

    [Fact]
    public void Check_RejectsAnApplyEmailThatIsNotOneAddress() =>
        Assert.Equal(
            ["applyEmail \"send your CV to hr@bank.ge\" is not one email address"],
            Check(Batch(1), Entry(1) with { ApplyEmail = "send your CV to hr@bank.ge" }).Problems[1]);

    // No job can be blamed for a reply that can't be read, so none is listed.
    [Fact]
    public void Check_MarksAReplyWithoutJsonUnreadable()
    {
        var check = ScoringReply.Check("I can't score these.", Batch(1, 2), Languages, TestJobs.Now);

        Assert.StartsWith("the reply was not valid JSON", check.Unreadable);
        Assert.Empty(check.Problems);
    }

    [Fact]
    public void Check_SkipsNullsInsteadOfFailing()
    {
        var reply = """{"scores": [null, {"id": 1, "score": 80, "eligible": true, "stack": ["Java", null], "position": "Developer", "language": "en"}]}""";

        var check = ScoringReply.Check(reply, Batch(1), Languages, TestJobs.Now);

        Assert.Equal(["Java"], check.Assessments[1].Stack);
        Assert.Equal(["an entry without an id"], check.Ignored);
    }

    [Fact]
    public void Check_ChargesAFieldOfTheWrongTypeToItsJobAlone()
    {
        var reply = """
            {"scores": [
              {"id": 1, "score": 80, "eligible": "yes", "stack": [], "position": "Developer", "language": "en"},
              {"id": 2, "score": 70, "eligible": true, "stack": [], "position": "Developer", "language": "en"}
            ]}
            """;

        var check = ScoringReply.Check(reply, Batch(1, 2), Languages, TestJobs.Now);

        Assert.StartsWith("a field has the wrong type", Assert.Single(check.Problems[1]));
        Assert.Equal(70, check.Assessments[2].Score);
    }

    [Fact]
    public void Check_MarksAReplyAboutNoneOfTheJobsUnreadable() =>
        Assert.Equal("the reply had no entry for any job in the request", Check(Batch(1, 2), Entry(9)).Unreadable);

    // A card has to fit in one Telegram message, whatever an ad talks the model into writing.
    [Fact]
    public void Check_RejectsTextTooLongForACard() =>
        Assert.Equal(
            ["requirements is 700 characters, keep it under 600"],
            Check(Batch(1), Entry(1) with { Requirements = new string('x', 700) }).Problems[1]);

    [Theory]
    [InlineData("""{"scores": [{"id": 7, "score": 80}]}""")]
    [InlineData("""[{"id": 7, "score": 80},]""")]
    [InlineData("```json\n{\"scores\": [{\"id\": 7, \"score\": 80}]}\n```")]
    [InlineData("""Scores [as asked], one per job: {"scores": [{"id": 7, "score": 80}]} Done [1].""")]
    public void Parse_FindsTheScoresWhereverTheyAre(string reply) =>
        Assert.Equal(7, (long)Assert.Single(ScoringReply.Parse(reply))!["id"]!);

    [Fact]
    public void Schema_RequiresEveryFieldAndListsTheLanguages()
    {
        var entry = ScoringReply.Schema(Languages).GetProperty("properties").GetProperty("scores").GetProperty("items");

        Assert.Equal(15, entry.GetProperty("required").GetArrayLength());
        Assert.False(entry.GetProperty("additionalProperties").GetBoolean());
        Assert.Equal(Languages, entry.GetProperty("properties").GetProperty("language").GetProperty("enum").Deserialize<string[]>());
    }

    private static ReplyCheck Check(IReadOnlyDictionary<long, Job> batch, params ScoreEntry[] entries) =>
        ScoringReply.Check(JsonSerializer.Serialize(new { scores = entries }, JsonSerializerOptions.Web), batch, Languages, TestJobs.Now);

    private static Dictionary<long, Job> Batch(params long[] ids) =>
        ids.ToDictionary(id => id, id => TestJobs.Create(id.ToString(), description: "Send your CV to hr@bank.ge"));

    private static ScoreEntry Entry(long id) =>
        new(id, Score: 80, Eligible: true, Title: "Developer", Domain: "Banking", Stack: [".NET"],
            Workplace: "Remote", Salary: "", Requirements: "", Strengths: "", Gaps: "",
            ApplyEmail: "", Position: "Developer", Language: "en", Subject: "");
}

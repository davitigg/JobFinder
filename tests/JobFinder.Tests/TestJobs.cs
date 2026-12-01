using JobFinder.Domain;

namespace JobFinder.Tests;

internal static class TestJobs
{
    public static readonly DateTime Now = new(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);
    public static readonly DateOnly Today = new(2026, 11, 30);

    public static Job Create(
        string sourceId = "1",
        string source = "hr.ge",
        string title = ".NET Developer",
        string? company = "Hash Bank",
        DateOnly? deadline = null,
        DateTime? fetchedAt = null,
        string description = "text") =>
        Job.Create(
            source,
            sourceId,
            title,
            $"https://example.ge/{sourceId}",
            description,
            fetchedAt ?? Now,
            company,
            location: "Tbilisi",
            publishedOn: Today,
            deadlineOn: deadline);

    public static Assessment Assessment(
        int score = 80,
        bool eligible = true,
        string title = "",
        string workplace = "On-site, Tbilisi",
        string salary = "",
        string requirements = "5+ years",
        string gaps = "Redis",
        List<string>? stack = null,
        string applyEmail = "",
        string position = "Developer",
        string language = "en",
        string subject = "") => new()
    {
        Score = score,
        Eligible = eligible,
        AssessedAt = Now,
        Title = title,
        Domain = "Banking",
        Stack = stack ?? [".NET", "SQL Server"],
        Workplace = workplace,
        Salary = salary,
        Requirements = requirements,
        Gaps = gaps,
        ApplyEmail = applyEmail,
        Position = position,
        Language = language,
        Subject = subject,
    };
}

using System.Text.RegularExpressions;
using Dapper;
using Npgsql;
using Reclaim.Api;
using Reclaim.Api.Data;
using Reclaim.Api.Matching;
using Xunit.Abstractions;

namespace Reclaim.Tests;

// Runs Smart Search over the 100 test reports in 08_SmartSearchReports.sql and reports how often
// the right item ranks first and how often it makes the saved top 5. Reports whose item has since been
// claimed or disposed are skipped, since Smart Search only offers stored items. Needs DATABASE_URL (.env.local).
public partial class SmartSearchAccuracyTests(ITestOutputHelper output)
{
    private record Row(int Id, string Name, string? Description, int? CategoryId, int? LocationId, DateOnly? Date);

    private record AnswerKeyRow(string Email, string ReportName, string ExpectedItem);

    [Fact]
    [Trait("Category", "Accuracy")]
    public async Task TestReportsFindTheirItem()
    {
        EnvFile.Load();
        DefaultTypeMap.MatchNamesWithUnderscores = true;
        var databaseUrl = Environment.GetEnvironmentVariable("DATABASE_URL");
        if (databaseUrl == null)
        {
            output.WriteLine("Skipped: DATABASE_URL is not set.");
            return;
        }

        await using var connection = new NpgsqlConnection(DatabaseUrl.ToConnectionString(databaseUrl));
        var items = (await connection.QueryAsync<Row>(
            """
            SELECT item_id AS id, name, description, category_id, found_location_id AS location_id, date_found AS date
            FROM items WHERE status = 'stored'
            """)).ToList();
        var itemIds = items.ToDictionary(item => item.Name, item => item.Id);
        var candidates = items.Select(item => (item.Id, ToInput(item))).ToList();

        var answerKey = ReadAnswerKey();
        Assert.Equal(100, answerKey.Count);
        var stillStored = answerKey.Where(answer => itemIds.ContainsKey(answer.ExpectedItem)).ToList();
        var top1 = 0;
        var top5 = 0;
        foreach (var answer in stillStored)
        {
            var report = await connection.QuerySingleAsync<Row>(
                """
                SELECT lr.report_id AS id, lr.name, lr.description, lr.category_id,
                       lr.last_seen_location_id AS location_id, lr.date_lost AS date
                FROM lostreports lr JOIN users u ON u.user_id = lr.user_id
                WHERE u.email = @Email AND lr.name = @ReportName
                """,
                answer);
            var ranked = MatchScorer.Rank(ToInput(report), candidates, MatchService.MaxCandidates, MatchService.MinScore);
            var rank = ranked.FindIndex(match => match.ItemId == itemIds[answer.ExpectedItem]) + 1;
            if (rank == 1) top1++;
            if (rank >= 1) top5++;
            if (rank != 1)
            {
                var best = ranked.Count > 0 ? items.First(item => item.Id == ranked[0].ItemId).Name : "nothing";
                output.WriteLine($"'{answer.ReportName}' -> rank {(rank == 0 ? "none" : rank)}; top was '{best}'");
            }
        }

        output.WriteLine($"Top-1: {top1}/{stillStored.Count}, top-5: {top5}/{stillStored.Count} " +
                         $"({answerKey.Count - stillStored.Count} skipped, item no longer stored)");
        Assert.True(top5 >= stillStored.Count * 0.9, $"Only {top5} of {stillStored.Count} test reports had their item in the top 5.");
    }

    private static MatchInput ToInput(Row row) =>
        new(row.Name, row.Description, row.CategoryId, row.LocationId, row.Date);

    // Pulls (email, report name, expected item) out of each VALUES row in the seed file.
    private static List<AnswerKeyRow> ReadAnswerKey()
    {
        var seed = File.ReadAllText(FindRepoFile("database/seed/08_SmartSearchReports.sql"));
        return ValuesRow().Matches(seed)
            .Select(match => new AnswerKeyRow(
                Unquote(match.Groups["email"].Value),
                Unquote(match.Groups["name"].Value),
                Unquote(match.Groups["expected"].Value)))
            .ToList();
    }

    private static string Unquote(string sqlText) => sqlText.Replace("''", "'");

    private static string FindRepoFile(string relativePath)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            var path = Path.Combine(dir.FullName, relativePath);
            if (File.Exists(path))
            {
                return path;
            }
        }
        throw new FileNotFoundException(relativePath);
    }

    // ('email', 'name', 'description', 'category', 'building', 'date', 'expected item')
    [GeneratedRegex(@"^\s*\('(?<email>[^']+)', '(?<name>(?:[^']|'')*)', '(?:[^']|'')*', '(?:[^']|'')*', '(?:[^']|'')*', '[\d-]+', '(?<expected>(?:[^']|'')*)'\)", RegexOptions.Multiline)]
    private static partial Regex ValuesRow();
}

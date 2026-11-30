using Dapper;
using Npgsql;

namespace Reclaim.Api.Matching;

// Runs Smart Search against the database and keeps MatchCandidates up to date.
public class MatchService(NpgsqlDataSource dataSource)
{
    public const int MaxCandidates = 5;
    public const decimal MinScore = 55;

    private record Row(int Id, string Name, string? Description, int? CategoryId, int? LocationId, DateOnly? Date);

    private const string SelectStoredItems = """
        SELECT item_id AS id, name, description, category_id, found_location_id AS location_id, date_found AS date
        FROM items WHERE status = 'stored'
        """;

    private const string SelectOpenReports = """
        SELECT report_id AS id, name, description, category_id, last_seen_location_id AS location_id, date_lost AS date
        FROM lostreports WHERE status = 'open'
        """;

    // Scores every stored item against one report and replaces its saved matches with the top few.
    public async Task<int> MatchReportAsync(int reportId)
    {
        await using var connection = await dataSource.OpenConnectionAsync();
        var report = await connection.QuerySingleOrDefaultAsync<Row>(
            SelectOpenReports + " AND report_id = @Id", new { Id = reportId });
        var items = await LoadCandidates(connection, SelectStoredItems);
        return report == null ? 0 : await SaveMatches(connection, report, items);
    }

    // Re-scores every open report. Used to backfill matches and after new items are logged.
    public async Task<int> MatchAllOpenReportsAsync()
    {
        await using var connection = await dataSource.OpenConnectionAsync();
        var reports = await connection.QueryAsync<Row>(SelectOpenReports);
        var items = await LoadCandidates(connection, SelectStoredItems);
        var saved = 0;
        foreach (var report in reports)
        {
            saved += await SaveMatches(connection, report, items);
        }
        return saved;
    }

    // A newly logged item is checked against open reports, so a report filed before the item
    // turned in still gets matched. Only reports the item would make the cut for are re-scored.
    public async Task MatchItemAsync(int itemId)
    {
        await using var connection = await dataSource.OpenConnectionAsync();
        var item = await connection.QuerySingleOrDefaultAsync<Row>(
            SelectStoredItems + " AND item_id = @Id", new { Id = itemId });
        if (item == null)
        {
            return;
        }
        var reports = await connection.QueryAsync<Row>(SelectOpenReports);
        var items = await LoadCandidates(connection, SelectStoredItems);
        var newItem = new[] { (item.Id, ToInput(item)) };
        foreach (var report in reports.Where(report => MatchScorer.Rank(ToInput(report), newItem, 1, MinScore).Count > 0))
        {
            await SaveMatches(connection, report, items);
        }
    }

    private static async Task<List<(int ItemId, MatchInput Item)>> LoadCandidates(NpgsqlConnection connection, string sql) =>
        (await connection.QueryAsync<Row>(sql)).Select(row => (row.Id, ToInput(row))).ToList();

    private static async Task<int> SaveMatches(NpgsqlConnection connection, Row report, List<(int ItemId, MatchInput Item)> items)
    {
        var matches = MatchScorer.Rank(ToInput(report), items, MaxCandidates, MinScore);
        await using var transaction = await connection.BeginTransactionAsync();
        await connection.ExecuteAsync(
            "DELETE FROM matchcandidates WHERE report_id = @Id", new { report.Id }, transaction);
        await connection.ExecuteAsync(
            """
            INSERT INTO matchcandidates (report_id, item_id, score, generated_at)
            VALUES (@ReportId, @ItemId, @Score, CURRENT_TIMESTAMP AT TIME ZONE 'America/New_York')
            """,
            matches.Select(match => new { ReportId = report.Id, match.ItemId, Score = match.Score.Total }),
            transaction);
        await transaction.CommitAsync();
        return matches.Count;
    }

    private static MatchInput ToInput(Row row) =>
        new(row.Name, row.Description, row.CategoryId, row.LocationId, row.Date);
}

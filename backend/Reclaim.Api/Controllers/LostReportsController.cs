using Dapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Npgsql;
using Reclaim.Api.Auth;
using Reclaim.Api.Matching;
using Reclaim.Api.Models;

namespace Reclaim.Api.Controllers;

[ApiController]
[Route("api/lost-reports")]
public class LostReportsController(NpgsqlDataSource dataSource, MatchService matchService) : ControllerBase
{
    // Shared by every read so reports come back with the reporter, category and building names.
    private const string SelectReports = """
        SELECT lr.report_id, lr.user_id, u.name AS reporter_name,
               lr.name, lr.description,
               lr.category_id, c.name AS category_name,
               lr.last_seen_location_id, l.building,
               lr.date_lost, lr.status
        FROM lostreports lr
        JOIN users u ON u.user_id = lr.user_id
        LEFT JOIN categories c ON c.category_id = lr.category_id
        LEFT JOIN locations l ON l.location_id = lr.last_seen_location_id
        """;

    // Staff see every report; everyone else sees only their own.
    [HttpGet]
    public async Task<IEnumerable<LostReport>> Search([FromQuery] LostReportSearch filters)
    {
        if (!User.IsStaff())
        {
            filters = filters with { UserId = User.GetUserId() };
        }
        await using var connection = await dataSource.OpenConnectionAsync();
        return await connection.QueryAsync<LostReport>(
            SelectReports + """
             WHERE (@Search IS NULL OR lr.name ILIKE '%' || @Search || '%' OR lr.description ILIKE '%' || @Search || '%')
               AND (@UserId IS NULL OR lr.user_id = @UserId)
               AND (@Status IS NULL OR lr.status = @Status)
             ORDER BY lr.date_lost DESC NULLS LAST, lr.report_id DESC
            """,
            filters);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<LostReport>> GetById(int id)
    {
        await using var connection = await dataSource.OpenConnectionAsync();
        var report = await FindReport(connection, id);
        if (report == null)
        {
            return NotFound();
        }
        return CanAccess(report.UserId) ? report : Forbid();
    }

    [HttpPost]
    public async Task<ActionResult<LostReport>> Create(LostReportRequest request)
    {
        if (!CanAccess(request.UserId))
        {
            return Forbid();
        }
        await using var connection = await dataSource.OpenConnectionAsync();
        try
        {
            var id = await connection.ExecuteScalarAsync<int>(
                """
                INSERT INTO lostreports (user_id, name, description, category_id, last_seen_location_id, date_lost, status)
                VALUES (@UserId, @Name, @Description, @CategoryId, @LastSeenLocationId, @DateLost, @Status)
                RETURNING report_id
                """,
                request);
            await matchService.MatchReportAsync(id);
            return CreatedAtAction(nameof(GetById), new { id }, await FindReport(connection, id));
        }
        catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.ForeignKeyViolation)
        {
            return BadRequest("The user, category, or location does not exist.");
        }
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<LostReport>> Update(int id, LostReportRequest request)
    {
        await using var connection = await dataSource.OpenConnectionAsync();
        var ownerId = await FindOwner(connection, id);
        if (ownerId == null)
        {
            return NotFound();
        }
        if (!CanAccess(ownerId) || !CanAccess(request.UserId))
        {
            return Forbid();
        }
        try
        {
            var updated = await connection.ExecuteAsync(
                """
                UPDATE lostreports
                SET user_id = @UserId, name = @Name, description = @Description, category_id = @CategoryId,
                    last_seen_location_id = @LastSeenLocationId, date_lost = @DateLost, status = @Status
                WHERE report_id = @Id
                """,
                new { Id = id, request.UserId, request.Name, request.Description, request.CategoryId,
                      request.LastSeenLocationId, request.DateLost, request.Status });
            if (updated == 0)
            {
                return NotFound();
            }
            await matchService.MatchReportAsync(id);
            return (await FindReport(connection, id))!;
        }
        catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.ForeignKeyViolation)
        {
            return BadRequest("The user, category, or location does not exist.");
        }
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        await using var connection = await dataSource.OpenConnectionAsync();
        var ownerId = await FindOwner(connection, id);
        if (ownerId == null)
        {
            return NotFound();
        }
        if (!CanAccess(ownerId))
        {
            return Forbid();
        }
        try
        {
            var deleted = await connection.ExecuteAsync("DELETE FROM lostreports WHERE report_id = @Id", new { Id = id });
            return deleted == 0 ? NotFound() : NoContent();
        }
        catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.ForeignKeyViolation)
        {
            return Conflict("This report is linked to a claim and can't be deleted. Close it instead.");
        }
    }

    // Smart Search results for one report: stored items only, best match first.
    [HttpGet("{id:int}/matches")]
    public async Task<ActionResult<IEnumerable<MatchCandidate>>> GetMatches(int id)
    {
        await using var connection = await dataSource.OpenConnectionAsync();
        var ownerId = await FindOwner(connection, id);
        if (ownerId == null)
        {
            return NotFound();
        }
        if (!CanAccess(ownerId))
        {
            return Forbid();
        }
        var matches = await connection.QueryAsync<MatchCandidate>(
            """
            SELECT i.item_id, i.name, i.description, c.name AS category_name, l.building,
                   i.date_found, mc.score, mc.generated_at
            FROM matchcandidates mc
            JOIN items i ON i.item_id = mc.item_id
            LEFT JOIN categories c ON c.category_id = i.category_id
            LEFT JOIN locations l ON l.location_id = i.found_location_id
            WHERE mc.report_id = @Id AND i.status = 'stored'
            ORDER BY mc.score DESC, i.item_id
            """,
            new { Id = id });
        return matches.ToList();
    }

    // Re-runs Smart Search for one report, e.g. after new items were logged.
    [HttpPost("{id:int}/matches")]
    public async Task<ActionResult<IEnumerable<MatchCandidate>>> RefreshMatches(int id)
    {
        await using var connection = await dataSource.OpenConnectionAsync();
        var ownerId = await FindOwner(connection, id);
        if (ownerId == null)
        {
            return NotFound();
        }
        if (!CanAccess(ownerId))
        {
            return Forbid();
        }
        await matchService.MatchReportAsync(id);
        return await GetMatches(id);
    }

    // Re-runs Smart Search for every open report. Returns how many matches were saved.
    [Authorize(Policy = Policies.Staff)]
    [HttpPost("matches")]
    public async Task<IActionResult> RefreshAllMatches() => Ok(new { saved = await matchService.MatchAllOpenReportsAsync() });

    // Staff can act on any report; everyone else only on their own.
    private bool CanAccess(int? ownerId) => User.IsStaff() || ownerId == User.GetUserId();

    private static Task<int?> FindOwner(NpgsqlConnection connection, int id) =>
        connection.ExecuteScalarAsync<int?>("SELECT user_id FROM lostreports WHERE report_id = @Id", new { Id = id });

    private static Task<LostReport?> FindReport(NpgsqlConnection connection, int id) =>
        connection.QuerySingleOrDefaultAsync<LostReport>(SelectReports + " WHERE lr.report_id = @Id", new { Id = id });
}

using Dapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Npgsql;
using Reclaim.Api.Auth;
using Reclaim.Api.Matching;
using Reclaim.Api.Models;

namespace Reclaim.Api.Controllers;

[ApiController]
[Route("api/items")]
public class ItemsController(NpgsqlDataSource dataSource, MatchService matchService) : ControllerBase
{
    private const string ClaimedByClaimsOnly = "An item becomes claimed only by approving a claim, and goes back to stored by undoing it.";

    // Shared by every read so items always come back with their category, building and pickup desk.
    private const string SelectItems = """
        SELECT i.item_id, i.name, i.description,
               i.category_id, c.name AS category_name,
               i.found_location_id, l.building,
               i.held_at_location_id, h.building AS held_at_building, h.room_or_area AS held_at_room,
               i.date_found, i.status, i.photo_url
        FROM items i
        LEFT JOIN categories c ON c.category_id = i.category_id
        LEFT JOIN locations l ON l.location_id = i.found_location_id
        JOIN locations h ON h.location_id = i.held_at_location_id
        """;

    [HttpGet]
    public async Task<IEnumerable<Item>> Search([FromQuery] ItemSearch filters)
    {
        await using var connection = await dataSource.OpenConnectionAsync();
        return await connection.QueryAsync<Item>(
            SelectItems + """
             WHERE (@Search IS NULL OR i.name ILIKE '%' || @Search || '%' OR i.description ILIKE '%' || @Search || '%')
               AND (@CategoryId IS NULL OR i.category_id = @CategoryId)
               AND (@LocationId IS NULL OR i.found_location_id = @LocationId)
               AND (@Status IS NULL OR i.status = @Status)
             ORDER BY i.date_found DESC, i.item_id DESC
            """,
            filters);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<Item>> GetById(int id)
    {
        await using var connection = await dataSource.OpenConnectionAsync();
        var item = await FindItem(connection, id);
        return item == null ? NotFound() : item;
    }

    // The Stage 2 multi-table join: item, category, location, the staff who logged it,
    // its claim, the claimant, the approving staff, and the lost report behind the claim.
    // Claimant email and failed attempts are staff-only.
    [HttpGet("{id:int}/history")]
    public async Task<ActionResult<ItemHistory>> GetHistory(int id)
    {
        await using var connection = await dataSource.OpenConnectionAsync();
        var history = await connection.QuerySingleOrDefaultAsync<ItemHistory>(
            """
            SELECT i.item_id, i.name, i.description, i.status, i.date_found,
                   c.name AS category_name,
                   l.building, l.room_or_area,
                   h.building AS held_at_building, h.room_or_area AS held_at_room,
                   logger.name AS logged_by_name,
                   cl.claim_id, cl.claim_date,
                   claimant.name AS claimant_name, claimant.email AS claimant_email,
                   approver.name AS approved_by_name,
                   lr.report_id, lr.name AS report_name, lr.date_lost,
                   (SELECT count(*) FROM verificationattempts va
                    WHERE va.item_id = i.item_id AND NOT va.passed) AS failed_attempts
            FROM items i
            LEFT JOIN categories c ON c.category_id = i.category_id
            LEFT JOIN locations l ON l.location_id = i.found_location_id
            JOIN locations h ON h.location_id = i.held_at_location_id
            LEFT JOIN users logger ON logger.user_id = i.logged_by
            LEFT JOIN claims cl ON cl.item_id = i.item_id
            LEFT JOIN users claimant ON claimant.user_id = cl.user_id
            LEFT JOIN users approver ON approver.user_id = cl.approved_by
            LEFT JOIN lostreports lr ON lr.report_id = cl.report_id
            WHERE i.item_id = @Id
            """,
            new { Id = id });
        if (history == null)
        {
            return NotFound();
        }
        return User.IsStaff() ? history : history with { ClaimantEmail = null, FailedAttempts = null };
    }

    [Authorize(Policy = Policies.Staff)]
    [HttpPost]
    public async Task<ActionResult<Item>> Create(ItemRequest request)
    {
        if (request.Status == "claimed")
        {
            return BadRequest(ClaimedByClaimsOnly);
        }
        await using var connection = await dataSource.OpenConnectionAsync();
        if (!await IsDropoffPoint(connection, request.HeldAtLocationId))
        {
            return BadRequest("Items must be held at a drop-off point.");
        }
        try
        {
            await using var transaction = await connection.BeginTransactionAsync();
            var id = await connection.ExecuteScalarAsync<int>(
                """
                INSERT INTO items (name, description, category_id, found_location_id, held_at_location_id, date_found, status, photo_url, logged_by)
                VALUES (@Name, @Description, @CategoryId, @FoundLocationId, @HeldAtLocationId, @DateFound, @Status, @PhotoUrl, @LoggedBy)
                RETURNING item_id
                """,
                new { request.Name, request.Description, request.CategoryId, request.FoundLocationId,
                      request.HeldAtLocationId, request.DateFound, request.Status, request.PhotoUrl, LoggedBy = User.GetUserId() },
                transaction);
            await SaveSecretDetails(connection, transaction, id, request.SecretDetails);
            await transaction.CommitAsync();
            await matchService.MatchItemAsync(id);
            return CreatedAtAction(nameof(GetById), new { id }, await FindItem(connection, id));
        }
        catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.ForeignKeyViolation)
        {
            return BadRequest("The category or location does not exist.");
        }
    }

    [Authorize(Policy = Policies.Staff)]
    [HttpPut("{id:int}")]
    public async Task<ActionResult<Item>> Update(int id, ItemRequest request)
    {
        await using var connection = await dataSource.OpenConnectionAsync();
        if (!await IsDropoffPoint(connection, request.HeldAtLocationId))
        {
            return BadRequest("Items must be held at a drop-off point.");
        }
        try
        {
            await using var transaction = await connection.BeginTransactionAsync();
            var currentStatus = await connection.ExecuteScalarAsync<string?>(
                "SELECT status FROM items WHERE item_id = @Id FOR UPDATE", new { Id = id }, transaction);
            if (currentStatus == null)
            {
                return NotFound();
            }
            if ((currentStatus == "claimed") != (request.Status == "claimed"))
            {
                return Conflict(ClaimedByClaimsOnly);
            }
            await connection.ExecuteAsync(
                """
                UPDATE items
                SET name = @Name, description = @Description, category_id = @CategoryId,
                    found_location_id = @FoundLocationId, held_at_location_id = @HeldAtLocationId, date_found = @DateFound,
                    status = @Status, photo_url = @PhotoUrl
                WHERE item_id = @Id
                """,
                new { Id = id, request.Name, request.Description, request.CategoryId,
                      request.FoundLocationId, request.HeldAtLocationId, request.DateFound, request.Status, request.PhotoUrl },
                transaction);
            await SaveSecretDetails(connection, transaction, id, request.SecretDetails);
            await transaction.CommitAsync();
            await matchService.MatchItemAsync(id);
            return (await FindItem(connection, id))!;
        }
        catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.ForeignKeyViolation)
        {
            return BadRequest("The category or location does not exist.");
        }
    }

    [Authorize(Policy = Policies.Staff)]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        await using var connection = await dataSource.OpenConnectionAsync();
        try
        {
            var deleted = await connection.ExecuteAsync("DELETE FROM items WHERE item_id = @Id", new { Id = id });
            return deleted == 0 ? NotFound() : NoContent();
        }
        catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.ForeignKeyViolation)
        {
            return Conflict("This item has claims or verification attempts and can't be deleted.");
        }
    }

    // Hidden details only the owner would know. Staff only: regular users never see these.
    [Authorize(Policy = Policies.Staff)]
    [HttpGet("{id:int}/secret-details")]
    public async Task<ActionResult<IEnumerable<SecretDetail>>> GetSecretDetails(int id)
    {
        await using var connection = await dataSource.OpenConnectionAsync();
        var exists = await connection.ExecuteScalarAsync<bool>(
            "SELECT EXISTS (SELECT 1 FROM items WHERE item_id = @Id)", new { Id = id });
        if (!exists)
        {
            return NotFound();
        }
        var details = await connection.QueryAsync<SecretDetail>(
            "SELECT detail_id, detail_text FROM itemsecretdetails WHERE item_id = @Id ORDER BY detail_id", new { Id = id });
        return details.ToList();
    }

    // Replaces the item's hidden details with the given list. A null list leaves them unchanged.
    private static async Task SaveSecretDetails(NpgsqlConnection connection, NpgsqlTransaction transaction, int itemId, List<string>? details)
    {
        if (details == null)
        {
            return;
        }
        await connection.ExecuteAsync(
            "DELETE FROM itemsecretdetails WHERE item_id = @ItemId", new { ItemId = itemId }, transaction);
        await connection.ExecuteAsync(
            "INSERT INTO itemsecretdetails (item_id, detail_text) VALUES (@ItemId, @DetailText)",
            details.Select(text => text.Trim()).Where(text => text.Length > 0)
                .Select(text => new { ItemId = itemId, DetailText = text }),
            transaction);
    }

    private static Task<bool> IsDropoffPoint(NpgsqlConnection connection, int? locationId) =>
        connection.ExecuteScalarAsync<bool>(
            "SELECT EXISTS (SELECT 1 FROM locations WHERE location_id = @Id AND is_dropoff_point)",
            new { Id = locationId });

    private static Task<Item?> FindItem(NpgsqlConnection connection, int id) =>
        connection.QuerySingleOrDefaultAsync<Item>(SelectItems + " WHERE i.item_id = @Id", new { Id = id });
}

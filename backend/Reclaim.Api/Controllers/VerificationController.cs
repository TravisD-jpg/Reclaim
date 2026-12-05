using Dapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Npgsql;
using Reclaim.Api.Auth;
using Reclaim.Api.Models;
using Reclaim.Api.Verification;

namespace Reclaim.Api.Controllers;

// Identity Verification: staff type in what a claimant says about an item, and the server checks it
// against the item's hidden details. Every attempt is logged, and repeated failures lock the claimant out.
[Authorize(Policy = Policies.Staff)]
[ApiController]
public class VerificationController(NpgsqlDataSource dataSource) : ControllerBase
{
    private const string Now = "CURRENT_TIMESTAMP AT TIME ZONE 'America/New_York'";

    private record ItemText(string Name, string? Description, string Status);

    [HttpGet("api/items/{id:int}/verification")]
    public async Task<ActionResult<VerificationStatus>> GetStatus(int id, [FromQuery, BindRequired] int userId)
    {
        await using var connection = await dataSource.OpenConnectionAsync();
        if (await FindItem(connection, null, id) == null)
        {
            return NotFound();
        }
        return await FindStatus(connection, null, id, userId);
    }

    [HttpPost("api/items/{id:int}/verification")]
    public async Task<ActionResult<VerificationStatus>> Verify(int id, VerificationRequest request)
    {
        await using var connection = await dataSource.OpenConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();

        var item = await FindItem(connection, transaction, id, lockRow: true);
        if (item == null)
        {
            return NotFound();
        }
        if (item.Status != "stored")
        {
            return Conflict($"This item is already {item.Status}.");
        }
        var userExists = await connection.ExecuteScalarAsync<bool>(
            "SELECT EXISTS (SELECT 1 FROM users WHERE user_id = @UserId)", request, transaction);
        if (!userExists)
        {
            return BadRequest("The claimant does not exist.");
        }

        var details = (await connection.QueryAsync<string>(
            "SELECT detail_text FROM itemsecretdetails WHERE item_id = @Id", new { Id = id }, transaction)).ToList();
        if (details.Count == 0)
        {
            return BadRequest("This item has no hidden details to check. Confirm ownership another way.");
        }

        var status = await FindStatus(connection, transaction, id, request.UserId!.Value);
        if (status.LockedUntil != null)
        {
            return StatusCode(StatusCodes.Status423Locked,
                $"Too many failed attempts. This claimant can try again after {status.LockedUntil:MMM d, h:mm tt}.");
        }

        var passed = IdentityVerifier.Check(details, $"{item.Name} {item.Description}", request.Answer);
        await connection.ExecuteAsync(
            $"INSERT INTO verificationattempts (item_id, user_id, attempt_time, passed) VALUES (@Id, @UserId, {Now}, @Passed)",
            new { Id = id, request.UserId, Passed = passed },
            transaction);
        status = await FindStatus(connection, transaction, id, request.UserId.Value);
        await transaction.CommitAsync();
        return status;
    }

    // Staff review of attempts. Defaults to every attempt, newest first.
    [HttpGet("api/verification-attempts")]
    public async Task<IEnumerable<VerificationAttempt>> SearchAttempts([FromQuery] VerificationAttemptSearch filters)
    {
        await using var connection = await dataSource.OpenConnectionAsync();
        return await connection.QueryAsync<VerificationAttempt>(
            """
            SELECT va.attempt_id, va.item_id, i.name AS item_name,
                   va.user_id, u.name AS user_name, u.email AS user_email,
                   va.attempt_time, va.passed
            FROM verificationattempts va
            JOIN items i ON i.item_id = va.item_id
            JOIN users u ON u.user_id = va.user_id
            WHERE (@ItemId IS NULL OR va.item_id = @ItemId)
              AND (@UserId IS NULL OR va.user_id = @UserId)
              AND (@Passed IS NULL OR va.passed = @Passed)
            ORDER BY va.attempt_time DESC, va.attempt_id DESC
            """,
            filters);
    }

    private static Task<ItemText?> FindItem(NpgsqlConnection connection, NpgsqlTransaction? transaction, int id, bool lockRow = false) =>
        connection.QuerySingleOrDefaultAsync<ItemText>(
            "SELECT name, description, status FROM items WHERE item_id = @Id" + (lockRow ? " FOR UPDATE" : ""),
            new { Id = id },
            transaction);

    private static async Task<VerificationStatus> FindStatus(NpgsqlConnection connection, NpgsqlTransaction? transaction, int itemId, int userId)
    {
        var args = new { ItemId = itemId, UserId = userId };
        var detailCount = await connection.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM itemsecretdetails WHERE item_id = @ItemId", args, transaction);
        var attempts = (await connection.QueryAsync<(DateTime AttemptTime, bool Passed)>(
            "SELECT attempt_time, passed FROM verificationattempts WHERE item_id = @ItemId AND user_id = @UserId",
            args, transaction)).ToList();
        var now = await connection.ExecuteScalarAsync<DateTime>($"SELECT {Now}", transaction: transaction);

        var passed = attempts.Any(attempt => attempt.Passed);
        var failures = attempts.Where(attempt => !attempt.Passed).Select(attempt => attempt.AttemptTime).ToList();
        var lockedUntil = passed ? null : IdentityVerifier.LockedUntil(failures, now);
        var recentFailures = failures.Count(time => time > now - IdentityVerifier.LockoutWindow);
        return new VerificationStatus(detailCount, passed, recentFailures, IdentityVerifier.MaxFailedAttempts, lockedUntil);
    }
}

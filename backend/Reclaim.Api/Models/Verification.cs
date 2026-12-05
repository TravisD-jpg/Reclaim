using System.ComponentModel.DataAnnotations;
using Reclaim.Api.Verification;

namespace Reclaim.Api.Models;

// Staff only. Never part of any response a regular user can reach.
public record SecretDetail(int DetailId, string DetailText);

// Where a claimant stands on one item: how many details there are to identify, whether they
// have already passed, their recent failures, and when a lockout lifts.
public record VerificationStatus(int DetailCount, bool Passed, int RecentFailures, int MaxFailedAttempts, DateTime? LockedUntil);

public record VerificationAttempt(
    int AttemptId,
    int ItemId,
    string ItemName,
    int UserId,
    string UserName,
    string UserEmail,
    DateTime AttemptTime,
    bool Passed);

public record VerificationAttemptSearch(int? ItemId, int? UserId, bool? Passed);

public class VerificationRequest
{
    [Required]
    public int? UserId { get; init; }

    // What the claimant says identifies the item, typed in by staff at the desk.
    [Required, MaxLength(IdentityVerifier.MaxAnswerLength)]
    public string Answer { get; init; } = "";
}

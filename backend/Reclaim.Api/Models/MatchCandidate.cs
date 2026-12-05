namespace Reclaim.Api.Models;

// A stored item Smart Search thinks a lost report may describe.
public record MatchCandidate(
    int ItemId,
    string Name,
    string? Description,
    string? CategoryName,
    string? Building,
    DateOnly DateFound,
    decimal Score,
    DateTime GeneratedAt);

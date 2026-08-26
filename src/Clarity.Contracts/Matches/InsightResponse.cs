namespace Clarity.Contracts.Matches;

/// <summary>GET /api/v1/matches/{id}/insights — one Spec §19.1 structured, already-labelled fact.</summary>
public sealed record InsightResponse(Guid Id, string Summary, string Classification, decimal Confidence, DateTimeOffset CreatedAtUtc);

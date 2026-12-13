namespace Clarity.Contracts.Player;

/// <summary>PUT /api/v1/player/locale — persists which language the frontend's ES/EN toggle is set to, so background jobs with no per-request context (Clarity.Worker's scheduled root-cause hypothesis generation) can still respect it.</summary>
public sealed record SetLocaleRequest(string Locale);

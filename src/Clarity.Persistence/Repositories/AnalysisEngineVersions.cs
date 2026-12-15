using Clarity.Domain.ValueObjects;

namespace Clarity.Persistence.Repositories;

/// <summary>The engine versions an analysis pass writes with. Persistence has no reference to the engines; the Worker passes them in.</summary>
public readonly record struct AnalysisEngineVersions(EngineVersion Decisions, EngineVersion Knowledge);

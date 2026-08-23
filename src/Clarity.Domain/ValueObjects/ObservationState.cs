using Clarity.Domain.Enums;

namespace Clarity.Domain.ValueObjects;

/// <summary>
/// Per Spec §13: how one piece of information reached the Player Knowledge Engine — the
/// knowledge classification, the source it was derived from, and how confident that
/// derivation is. Embedded wherever a fact must carry its own epistemic status
/// (Principle 2 / Principle 7), rather than being asserted as bare truth.
/// </summary>
public sealed record ObservationState(KnowledgeState State, InformationSource Source, Confidence Confidence);

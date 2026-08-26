using System.Security.Cryptography;
using System.Text;

namespace Clarity.Analysis.Errors;

/// <summary>
/// Deterministic, content-addressed <see cref="Guid"/> derivation for evidence references.
///
/// <see cref="Domain.Entities.Error.EvidenceEventIds"/>/<see cref="Domain.Entities.Strength.EvidenceEventIds"/>
/// are typed as a plain <c>Guid</c> list (Phase 1's schema), but Clarity.Analysis's Timeline events
/// (<see cref="GameState.Models.Events.NormalizedGameEvent"/>) and knowledge observations
/// (<see cref="Knowledge.Models.KnowledgeObservation"/>) were deliberately designed with no persisted
/// identity of their own — they are recomputed fresh from raw Timeline JSON on every analysis run
/// (Phase 7/8), not rows in a database table a foreign key could reference. Fabricating a random Guid
/// per run would make evidence non-reproducible between re-analyses of the same match; leaving
/// evidence empty would silently drop the provenance Spec §15 requires ("evidence — linked timeline
/// events + knowledge-state snapshot"). The resolution: hash a stable textual identity for the real
/// event/observation into a Guid. It is not a foreign key — nothing dereferences it — but two
/// analysis runs over the same match produce byte-identical evidence references, and the identifier is
/// traceable back to a genuine fact (a specific timestamp + type that really occurred), never invented.
/// </summary>
internal static class EvidenceId
{
    public static Guid ForEvent(long timestamp, string type) => Derive($"event:{timestamp}:{type}");

    public static Guid ForObservation(long timestamp, string subject) => Derive($"observation:{timestamp}:{subject}");

    private static Guid Derive(string seed)
    {
        var hash = MD5.HashData(Encoding.UTF8.GetBytes(seed));
        return new Guid(hash);
    }
}

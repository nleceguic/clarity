using Clarity.AiCoach.Guardrails;
using Xunit;

namespace Clarity.AiCoach.Tests.Guardrails;

public sealed class ClaimVerifierTests
{
    private static readonly Guid PatternId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid InsightId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid HallucinatedId = Guid.Parse("99999999-9999-9999-9999-999999999999");

    private static readonly HashSet<Guid> AllowedIds = [PatternId, InsightId];

    [Fact]
    public void Verify_ResponseWithAValidCitation_Passes()
    {
        var response = $"You have a recurring gank-timing pattern [cite:{PatternId}] that shows up across your recent games.";

        var result = ClaimVerifier.Verify(response, AllowedIds);

        Assert.True(result.IsValid);
        Assert.Equal([PatternId], result.CitedIds);
    }

    [Fact]
    public void Verify_ResponseWithAFabricatedCitationId_Fails()
    {
        var response = $"You have a recurring gank-timing pattern [cite:{HallucinatedId}] that shows up across your recent games.";

        var result = ClaimVerifier.Verify(response, AllowedIds);

        Assert.False(result.IsValid);
        Assert.Contains(HallucinatedId.ToString(), result.FailureReason);
    }

    [Fact]
    public void Verify_ResponseWithAnUncitedFactualClaim_Fails()
    {
        var response = "You have a recurring gank-timing pattern that shows up across your recent games and it is getting worse over time.";

        var result = ClaimVerifier.Verify(response, AllowedIds);

        Assert.False(result.IsValid);
        Assert.Empty(result.CitedIds);
    }

    [Fact]
    public void Verify_CannotDetermineSentence_PassesWithoutRequiringACitation()
    {
        var response = SystemPromptTemplates.CannotDetermineSentence;

        var result = ClaimVerifier.Verify(response, AllowedIds);

        Assert.True(result.IsValid);
        Assert.Empty(result.CitedIds);
    }

    [Fact]
    public void Verify_ShortNonSubstantiveAcknowledgement_PassesWithoutACitation()
    {
        var response = "Sure!";

        var result = ClaimVerifier.Verify(response, AllowedIds);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Verify_MultipleValidCitations_CollectsAllOfThem()
    {
        var response = $"Your ganks are trending up [cite:{PatternId}], and this insight backs it up [cite:{InsightId}].";

        var result = ClaimVerifier.Verify(response, AllowedIds);

        Assert.True(result.IsValid);
        Assert.Equal(2, result.CitedIds.Count);
        Assert.Contains(PatternId, result.CitedIds);
        Assert.Contains(InsightId, result.CitedIds);
    }

    [Fact]
    public void Verify_OneValidAndOneHallucinatedCitation_Fails()
    {
        var response = $"This is real [cite:{PatternId}], but this part is made up [cite:{HallucinatedId}].";

        var result = ClaimVerifier.Verify(response, AllowedIds);

        Assert.False(result.IsValid);
    }

    [Fact]
    public void Verify_EmptyAllowedIdSet_StillPassesTheCannotDetermineSentence()
    {
        var result = ClaimVerifier.Verify(SystemPromptTemplates.CannotDetermineSentence, []);

        Assert.True(result.IsValid);
    }
}

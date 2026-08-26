namespace Clarity.AiCoach.Tests.Fakes;

/// <summary>Phase 4's fake-handler pattern (this session's established convention for testing an outbound HTTP API client without touching the network) — duplicated locally per the same reasoning <c>Clarity.Api.IntegrationTests.Fakes.FixtureHttpMessageHandler</c> already documents.</summary>
internal sealed class FixtureHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(responder(request));
    }
}

namespace Clarity.Api.IntegrationTests.Fakes;

/// <summary>Local copy of the Phase 4 Ingestion.Tests pattern — routes every request through a caller-supplied responder, never touches the network. Duplicated rather than shared across test assemblies since the Phase 4 original is internal to a different project.</summary>
internal sealed class FixtureHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
    : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(responder(request));
    }
}

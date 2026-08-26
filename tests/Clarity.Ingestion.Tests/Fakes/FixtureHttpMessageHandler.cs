namespace Clarity.Ingestion.Tests.Fakes;

/// <summary>Routes every request through a caller-supplied responder — never touches the network.</summary>
internal sealed class FixtureHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
    : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
        => Task.FromResult(responder(request));
}

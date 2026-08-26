namespace Clarity.Ingestion.Tests.Fakes;

/// <summary>Minimal IHttpClientFactory that always hands back the same pre-wired HttpClient, regardless of the requested name.</summary>
internal sealed class SingleClientHttpClientFactory(HttpClient client) : IHttpClientFactory
{
    public HttpClient CreateClient(string name) => client;
}

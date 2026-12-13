using Microsoft.AspNetCore.Http;

namespace Clarity.Api.Localization;

/// <summary>Reads the caller-requested locale from the `X-Locale` header the frontend sends on every
/// request (see `frontend/lib/api-client.ts`'s `doFetch`) — never the browser's own Accept-Language,
/// so the toggle in the UI is the single source of truth. Anything other than exactly "es" is English.</summary>
public static class LocaleResolver
{
    public const string HeaderName = "X-Locale";

    public static string Resolve(HttpRequest request) =>
        request.Headers.TryGetValue(HeaderName, out var value) && string.Equals(value.ToString(), "es", StringComparison.OrdinalIgnoreCase)
            ? "es"
            : "en";
}

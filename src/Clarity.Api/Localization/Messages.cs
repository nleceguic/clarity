namespace Clarity.Api.Localization;

/// <summary>
/// Every server-generated, user-facing sentence the API returns directly (never AI-generated prose —
/// that's <c>Clarity.AiCoach</c>'s own locale-aware system prompt), keyed by the caller's requested
/// locale (see <see cref="Controllers.ClarityControllerBase.GetLocale"/>). English is the fallback for
/// any locale this doesn't recognize.
/// </summary>
public static class Messages
{
    public static string NoPlayerProfile(string locale) => locale == "es"
        ? "Todavía no existe un perfil de jugador — no hay suficientes partidas analizadas."
        : "No player profile exists yet — not enough analyzed matches.";

    public static string InsufficientAnalyzedMatches(string locale, int gamesSampled, int minimumRequired) => locale == "es"
        ? $"Solo {gamesSampled} partidas analizadas — se necesitan {minimumRequired}."
        : $"Only {gamesSampled} analyzed matches — {minimumRequired} required.";

    public static string TimelineNotReconstructed(string locale) => locale == "es"
        ? "La cronología de esta partida aún no se ha reconstruido."
        : "This match's timeline has not been reconstructed yet.";

    public static string ValidAccessTokenRequired(string locale) => locale == "es"
        ? "Se requiere un token de acceso válido."
        : "A valid access token is required.";

    public static string AccountLinkFieldsRequired(string locale) => locale == "es"
        ? "gameName, tagLine y region son obligatorios."
        : "gameName, tagLine, and region are all required.";

    public static string UnsupportedRegion(string locale, string region) => locale == "es"
        ? $"La región '{region}' no está soportada."
        : $"Region '{region}' is not supported.";

    public static string AccountNotFoundOnRiot(string locale, string gameName, string tagLine) => locale == "es"
        ? $"No se encontró ninguna cuenta de Riot para '{gameName}#{tagLine}'."
        : $"No Riot account found for '{gameName}#{tagLine}'.";

    public static string AccountAlreadyLinked(string locale, string puuid) => locale == "es"
        ? $"La cuenta de Riot '{puuid}' ya está vinculada a otro jugador."
        : $"Riot account '{puuid}' is already linked to a different player.";

    public static string RiotApiRateLimited(string locale) => locale == "es"
        ? "La API de Riot está limitando las peticiones ahora mismo. Inténtalo de nuevo en unos segundos."
        : "Riot's API is rate-limiting requests right now. Please try again shortly.";

    public static string RiotApiUnexpectedResponse(string locale) => locale == "es"
        ? "La API de Riot devolvió una respuesta inesperada. Inténtalo de nuevo más tarde."
        : "Riot's API returned an unexpected response. Please try again later.";

    public static string AccountNotFound(string locale, Guid id) => locale == "es"
        ? $"No se encontró ninguna cuenta con id '{id}'."
        : $"No account found with id '{id}'.";

    public static string NotYourAccount(string locale) => locale == "es"
        ? "Esta cuenta está vinculada a otro jugador."
        : "This account is linked to a different player.";

    public static string QuestionRequired(string locale) => locale == "es"
        ? "El campo question es obligatorio."
        : "question is required.";
}

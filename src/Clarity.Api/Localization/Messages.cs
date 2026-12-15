using Clarity.Domain.Enums;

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

    public static string AnalysisRunNotFound(string locale, Guid id) => locale == "es"
        ? $"No existe ningún análisis con id '{id}'."
        : $"No analysis run found with id '{id}'.";

    public static string NotYourAnalysisRun(string locale) => locale == "es"
        ? "Este análisis pertenece a otro jugador."
        : "This analysis run belongs to a different player.";

    public static string AnalysisRunFailed(string locale, AnalysisRunErrorCode errorCode) => (errorCode, locale == "es") switch
    {
        (AnalysisRunErrorCode.RiotApiUnavailable, true) => "No pudimos obtener tus partidas de Riot. Inténtalo de nuevo en unos minutos.",
        (AnalysisRunErrorCode.RiotApiUnavailable, false) => "We couldn't get your matches from Riot. Please try again in a few minutes.",
        (AnalysisRunErrorCode.RiotApiKeyRejected, true) => "Riot rechazó la clave de API de Clarity. Es un problema de configuración del servidor, no de tu cuenta: avisa al administrador.",
        (AnalysisRunErrorCode.RiotApiKeyRejected, false) => "Riot rejected Clarity's API key. This is a server configuration problem, not an issue with your account: let the administrator know.",
        (AnalysisRunErrorCode.RiotDataUnreadable, true) => "Riot devolvió datos que no pudimos leer. Inténtalo de nuevo más tarde.",
        (AnalysisRunErrorCode.RiotDataUnreadable, false) => "Riot returned data we couldn't read. Please try again later.",
        (AnalysisRunErrorCode.AccountNotFound, true) => "La cuenta ya no está vinculada.",
        (AnalysisRunErrorCode.AccountNotFound, false) => "This account is no longer linked.",
        (AnalysisRunErrorCode.AllMatchesFailed, true) => "No pudimos procesar ninguna de tus partidas. Se reintentarán en la próxima sincronización.",
        (AnalysisRunErrorCode.AllMatchesFailed, false) => "None of your matches could be processed. They will be retried on the next sync.",
        (AnalysisRunErrorCode.Interrupted, true) => "Este análisis se interrumpió y se sustituyó por uno nuevo.",
        (AnalysisRunErrorCode.Interrupted, false) => "This analysis was interrupted and replaced by a newer one.",
        (_, true) => "Algo salió mal durante el análisis. Inténtalo de nuevo.",
        (_, false) => "Something went wrong during the analysis. Please try again.",
    };

    public static string AnalysisRunPartiallyCompleted(string locale, int matchesFailed, int stepsFailed) => (locale == "es", matchesFailed, stepsFailed) switch
    {
        (true, > 0, 0) => $"{matchesFailed} partida(s) no se pudieron procesar; se reintentarán en la próxima sincronización.",
        (false, > 0, 0) => $"{matchesFailed} match(es) couldn't be processed; they will be retried on the next sync.",
        (true, 0, _) => "Tus partidas se analizaron, pero algunos resúmenes no se pudieron actualizar.",
        (false, 0, _) => "Your matches were analyzed, but some summaries couldn't be updated.",
        (true, _, _) => $"{matchesFailed} partida(s) no se pudieron procesar y algunos resúmenes no se actualizaron.",
        (false, _, _) => $"{matchesFailed} match(es) couldn't be processed and some summaries weren't updated.",
    };
}

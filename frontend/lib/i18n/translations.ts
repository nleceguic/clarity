export type Locale = "en" | "es";

export const LOCALES: Locale[] = ["en", "es"];

// Flat, dot-namespaced keys — deliberately not nested objects, so a missing translation is a single
// flat lookup miss (falls back to the key itself) rather than a runtime crash on nested access.
const en = {
  "nav.dashboard": "Dashboard",
  "nav.champions": "Champions",
  "nav.training": "Training",
  "nav.logout": "Log out",

  "login.title": "Log in",
  "login.registerTitle": "Create your account",
  "login.displayName": "Display name",
  "login.email": "Email",
  "login.password": "Password",
  "login.submitLogin": "Log in",
  "login.submitRegister": "Create account",
  "login.switchToRegister": "Need an account? Register",
  "login.switchToLogin": "Already have an account? Log in",
  "login.errorLogin": "Invalid email or password.",
  "login.errorRegister": "Could not register — that email may already be in use.",

  "dashboard.title": "Dashboard",
  "dashboard.loading": "Loading dashboard…",
  "dashboard.loadError": "Could not load your dashboard right now. Please try again shortly.",
  "dashboard.winrate": "Winrate",
  "dashboard.topStrength": "Top strength",
  "dashboard.topStrengthUnavailable": "not enough data yet",
  "dashboard.topWeakness": "Top weakness",
  "dashboard.topWeaknessUnavailable": "not enough data yet",
  "dashboard.currentFocus": "Current focus",
  "dashboard.currentFocusUnavailable": "no active training goal",
  "dashboard.mostImproved": "Most improved",
  "dashboard.mostImprovedUnavailable": "no improving pattern yet",
  "dashboard.noPatterns": "No recurring patterns identified yet — check back after more matches are analyzed.",
  "dashboard.recurringPattern": "Recurring pattern",
  "dashboard.recurringPatternBody": "Affecting {gamesAffected} of {gamesSampled} games sampled, trend: {trend}.",
  "dashboard.recentMatches": "Recent matches",
  "dashboard.noMatches": "No matches analyzed yet.",
  "dashboard.victory": "Victory",
  "dashboard.defeat": "Defeat",

  "account.linkTitle": "Link your Riot account",
  "account.linkSubtitle": "Connect your League of Legends account (EUW) to start seeing your matches and analysis.",
  "account.riotId": "Riot ID",
  "account.gameName": "Game name",
  "account.tag": "Tag",
  "account.linkButton": "Link account",
  "account.linking": "Linking…",
  "account.linkGenericError": "Could not link that account right now. Please try again.",
  "account.linkedAs": "Linked as",
  "account.syncNow": "Sync now",
  "account.syncing": "Syncing…",
  "account.syncError": "Sync failed. Please try again.",

  "analysisRun.queued": "Waiting for the sync to start…",
  "analysisRun.fetchingMatchList": "Getting your match list from Riot…",
  "analysisRun.fetchingMatches": "Downloading matches: {done} of {total}",
  "analysisRun.analyzingMatches": "Analyzing matches: {done} of {total}",
  "analysisRun.preparingAnalysis": "Preparing the analysis…",
  "analysisRun.computingProfile": "Updating your profile…",
  "analysisRun.computingPatterns": "Looking for recurring patterns…",
  "analysisRun.computingChampionRecommendations": "Updating champion recommendations…",
  "analysisRun.completed": "Sync complete: {analyzed} new matches analyzed.",
  "analysisRun.completedNothingNew": "Sync complete: no new matches to analyze.",
  "analysisRun.failed": "The sync failed. Please try again.",
  "analysisRun.pollError": "Could not check the sync's progress. Retrying…",

  "insufficientData.notice": "Not enough matches analyzed yet for {what} — {gamesSampled} of {minimumRequired} matches analyzed.",
  "insufficientData.patterns": "recurring patterns",
  "insufficientData.strengths": "strength patterns",

  "training.title": "Training",
  "training.loading": "Loading training…",
  "training.loadError": "Could not load training data right now.",
  "training.proposedRules": "Proposed prevention rules",
  "training.acceptGoal": "Accept as goal",
  "training.acceptError": "Could not accept this goal right now. Please try again.",
  "training.noActiveGoal": "No active training goal yet — accept a proposed prevention rule from a recurring pattern to start one.",
  "training.currentTrend": "Current trend: {trend} ({occurrences} occurrences)",
  "training.goalLabel": "Goal",
  "training.frequencyChip": "{occurrences}/{gamesSampled} games",

  "champions.title": "Champion Advisor",
  "champions.loading": "Loading champion recommendations…",
  "champions.loadError": "Could not load champion recommendations right now.",
  "champions.noneYet": "No champion recommendations yet — generation runs once enough matches are analyzed.",
  "champions.emptyBucket": "No recommendations in this bucket yet.",
  "champions.bucket.BestFit.label": "BEST FIT",
  "champions.bucket.BestFit.description": "Your performance and play style closely match what these champions need — the safest picks to lean into right now.",
  "champions.bucket.Potential.label": "POTENTIAL",
  "champions.bucket.Potential.description": "A solid match with one or two gaps — worth trying, with a specific dimension to watch.",
  "champions.bucket.Challenge.label": "CHALLENGE",
  "champions.bucket.Challenge.description": "Several dimensions don't line up with how you currently play — playable, but expect a learning curve.",
  "champions.bucket.Avoid.label": "AVOID",
  "champions.bucket.Avoid.description": "Little overlap with your current style or performance profile — not recommended until that changes.",

  "match.notFound": "Match not found, or you weren't a participant in it.",
  "match.loading": "Loading match report…",
  "match.decisionQualityBreakdown": "Decision quality breakdown",
  "match.timeline": "Timeline",
  "match.decisions": "Decisions",
  "match.keyMoments": "Key moments",
  "match.noInsights": "No additional insights recorded for this match.",
  "match.noDecisions": "No decision points recorded for this match.",
  "match.replayButton": "View in Replay",
  "match.minutesAbbrev": "min",

  "theme.toggleLabel": "Color theme",
  "theme.dark": "Dark",
  "theme.light": "Light",
} as const;

export type TranslationKey = keyof typeof en;

const es: Record<TranslationKey, string> = {
  "nav.dashboard": "Panel",
  "nav.champions": "Campeones",
  "nav.training": "Entrenamiento",
  "nav.logout": "Cerrar sesión",

  "login.title": "Iniciar sesión",
  "login.registerTitle": "Crea tu cuenta",
  "login.displayName": "Nombre para mostrar",
  "login.email": "Correo electrónico",
  "login.password": "Contraseña",
  "login.submitLogin": "Iniciar sesión",
  "login.submitRegister": "Crear cuenta",
  "login.switchToRegister": "¿No tienes cuenta? Regístrate",
  "login.switchToLogin": "¿Ya tienes cuenta? Inicia sesión",
  "login.errorLogin": "Correo o contraseña incorrectos.",
  "login.errorRegister": "No se pudo registrar — ese correo puede que ya esté en uso.",

  "dashboard.title": "Panel",
  "dashboard.loading": "Cargando panel…",
  "dashboard.loadError": "No se pudo cargar tu panel ahora mismo. Inténtalo de nuevo en breve.",
  "dashboard.winrate": "Ratio de victorias",
  "dashboard.topStrength": "Principal fortaleza",
  "dashboard.topStrengthUnavailable": "sin datos suficientes todavía",
  "dashboard.topWeakness": "Principal debilidad",
  "dashboard.topWeaknessUnavailable": "sin datos suficientes todavía",
  "dashboard.currentFocus": "Foco actual",
  "dashboard.currentFocusUnavailable": "sin objetivo de entrenamiento activo",
  "dashboard.mostImproved": "Mayor mejora",
  "dashboard.mostImprovedUnavailable": "sin patrón en mejora todavía",
  "dashboard.noPatterns": "Todavía no se han identificado patrones recurrentes — vuelve a mirar cuando se analicen más partidas.",
  "dashboard.recurringPattern": "Patrón recurrente",
  "dashboard.recurringPatternBody": "Afecta a {gamesAffected} de {gamesSampled} partidas muestreadas, tendencia: {trend}.",
  "dashboard.recentMatches": "Partidas recientes",
  "dashboard.noMatches": "Todavía no hay partidas analizadas.",
  "dashboard.victory": "Victoria",
  "dashboard.defeat": "Derrota",

  "account.linkTitle": "Vincula tu cuenta de Riot",
  "account.linkSubtitle": "Conecta tu cuenta de League of Legends (EUW) para empezar a ver tus partidas y análisis.",
  "account.riotId": "Riot ID",
  "account.gameName": "Nombre",
  "account.tag": "Tag",
  "account.linkButton": "Vincular cuenta",
  "account.linking": "Vinculando…",
  "account.linkGenericError": "No se pudo vincular esa cuenta ahora mismo. Inténtalo de nuevo.",
  "account.linkedAs": "Vinculado como",
  "account.syncNow": "Sincronizar ahora",
  "account.syncing": "Sincronizando…",
  "account.syncError": "Falló la sincronización. Inténtalo de nuevo.",

  "analysisRun.queued": "Esperando a que empiece la sincronización…",
  "analysisRun.fetchingMatchList": "Obteniendo tu lista de partidas de Riot…",
  "analysisRun.fetchingMatches": "Descargando partidas: {done} de {total}",
  "analysisRun.analyzingMatches": "Analizando partidas: {done} de {total}",
  "analysisRun.preparingAnalysis": "Preparando el análisis…",
  "analysisRun.computingProfile": "Actualizando tu perfil…",
  "analysisRun.computingPatterns": "Buscando patrones recurrentes…",
  "analysisRun.computingChampionRecommendations": "Actualizando las recomendaciones de campeones…",
  "analysisRun.completed": "Sincronización completada: {analyzed} partidas nuevas analizadas.",
  "analysisRun.completedNothingNew": "Sincronización completada: no hay partidas nuevas que analizar.",
  "analysisRun.failed": "Falló la sincronización. Inténtalo de nuevo.",
  "analysisRun.pollError": "No se pudo consultar el progreso de la sincronización. Reintentando…",

  "insufficientData.notice": "Todavía no hay suficientes partidas analizadas para {what} — {gamesSampled} de {minimumRequired} partidas analizadas.",
  "insufficientData.patterns": "patrones recurrentes",
  "insufficientData.strengths": "patrones de fortaleza",

  "training.title": "Entrenamiento",
  "training.loading": "Cargando entrenamiento…",
  "training.loadError": "No se pudieron cargar los datos de entrenamiento ahora mismo.",
  "training.proposedRules": "Reglas de prevención propuestas",
  "training.acceptGoal": "Aceptar como objetivo",
  "training.acceptError": "No se pudo aceptar este objetivo ahora mismo. Inténtalo de nuevo.",
  "training.noActiveGoal": "Todavía no tienes un objetivo de entrenamiento activo — acepta una regla de prevención propuesta a partir de un patrón recurrente para empezar uno.",
  "training.currentTrend": "Tendencia actual: {trend} ({occurrences} apariciones)",
  "training.goalLabel": "Objetivo",
  "training.frequencyChip": "{occurrences}/{gamesSampled} partidas",

  "champions.title": "Consejero de Campeones",
  "champions.loading": "Cargando recomendaciones de campeones…",
  "champions.loadError": "No se pudieron cargar las recomendaciones de campeones ahora mismo.",
  "champions.noneYet": "Todavía no hay recomendaciones de campeones — se generan cuando haya suficientes partidas analizadas.",
  "champions.emptyBucket": "Todavía no hay recomendaciones en esta categoría.",
  "champions.bucket.BestFit.label": "MEJOR OPCIÓN",
  "champions.bucket.BestFit.description": "Tu rendimiento y estilo de juego coinciden estrechamente con lo que necesitan estos campeones — las opciones más seguras para apoyarte ahora mismo.",
  "champions.bucket.Potential.label": "POTENCIAL",
  "champions.bucket.Potential.description": "Un buen encaje con una o dos carencias — vale la pena probarlo, vigilando una dimensión concreta.",
  "champions.bucket.Challenge.label": "RETO",
  "champions.bucket.Challenge.description": "Varias dimensiones no encajan con tu forma de jugar actual — jugable, pero con curva de aprendizaje.",
  "champions.bucket.Avoid.label": "EVITAR",
  "champions.bucket.Avoid.description": "Poco solapamiento con tu estilo o rendimiento actual — no recomendado hasta que eso cambie.",

  "match.notFound": "Partida no encontrada, o no participaste en ella.",
  "match.loading": "Cargando informe de la partida…",
  "match.decisionQualityBreakdown": "Desglose de calidad de decisión",
  "match.timeline": "Cronología",
  "match.decisions": "Decisiones",
  "match.keyMoments": "Momentos clave",
  "match.noInsights": "No hay más información registrada para esta partida.",
  "match.noDecisions": "No hay puntos de decisión registrados para esta partida.",
  "match.replayButton": "Ver en Replay",
  "match.minutesAbbrev": "min",

  "theme.toggleLabel": "Tema de color",
  "theme.dark": "Oscuro",
  "theme.light": "Claro",
};

export const translations: Record<Locale, Record<TranslationKey, string>> = { en, es };

// ---- Backend enum-value display labels — the wire values themselves (ErrorTaxonomyCode,
// DecisionPointType, DecisionQualityLevel, PatternTrend, Role, ChampionFitBucket, MetricClassification,
// severity strings, Timeline-V5 event types) are a stable API contract and never change; only how
// they're displayed does. ----

export const TAXONOMY_LABELS: Record<Locale, Record<string, string>> = {
  en: {
    GankError: "Gank error",
    InformationError: "Information error",
    VisionError: "Vision error",
    PathingError: "Pathing error",
    ResourceAllocationError: "Resource allocation error",
    MechanicalError: "Mechanical error",
    TempoError: "Tempo error",
    AdvantageConversionError: "Advantage conversion error",
    ObjectiveError: "Objective error",
    ResetError: "Reset error",
    PositioningError: "Positioning error",
    OverforceGreed: "Overforcing/greed",
    Chase: "Chase error",
  },
  es: {
    GankError: "Error de gank",
    InformationError: "Error de información",
    VisionError: "Error de visión",
    PathingError: "Error de pathing",
    ResourceAllocationError: "Error de asignación de recursos",
    MechanicalError: "Error mecánico",
    TempoError: "Error de tempo",
    AdvantageConversionError: "Error al convertir ventaja",
    ObjectiveError: "Error de objetivo",
    ResetError: "Error de reset",
    PositioningError: "Error de posicionamiento",
    OverforceGreed: "Sobreforzar/codicia",
    Chase: "Error de persecución",
  },
};

export const DECISION_TYPE_LABELS: Record<Locale, Record<string, string>> = {
  en: {
    Gank: "Gank",
    Countergank: "Countergank",
    Invade: "Invade",
    Counterjungle: "Counterjungle",
    Dive: "Dive",
    Chase: "Chase",
    ObjectiveContest: "Objective contest",
    Recall: "Recall",
    Reset: "Reset",
  },
  es: {
    Gank: "Gank",
    Countergank: "Contragank",
    Invade: "Invasión",
    Counterjungle: "Contrajungla",
    Dive: "Dive",
    Chase: "Persecución",
    ObjectiveContest: "Disputa de objetivo",
    Recall: "Recall",
    Reset: "Reset",
  },
};

export const QUALITY_LEVEL_LABELS: Record<Locale, Record<string, string>> = {
  en: { Excellent: "Excellent", Good: "Good", Neutral: "Neutral", Questionable: "Questionable", Bad: "Bad", Critical: "Critical" },
  es: { Excellent: "Excelente", Good: "Buena", Neutral: "Neutra", Questionable: "Cuestionable", Bad: "Mala", Critical: "Crítica" },
};

export const TREND_LABELS: Record<Locale, Record<string, string>> = {
  en: { Increasing: "Increasing", Stable: "Stable", Decreasing: "Decreasing" },
  es: { Increasing: "En aumento", Stable: "Estable", Decreasing: "En descenso" },
};

export const ROLE_LABELS: Record<Locale, Record<string, string>> = {
  en: { Top: "Top", Jungle: "Jungle", Middle: "Middle", Bottom: "Bottom", Support: "Support" },
  es: { Top: "Top", Jungle: "Jungla", Middle: "Mid", Bottom: "ADC", Support: "Soporte" },
};

export const SEVERITY_LABELS: Record<Locale, Record<string, string>> = {
  en: { High: "High", Medium: "Medium", Low: "Low" },
  es: { High: "Alta", Medium: "Media", Low: "Baja" },
};

export const EVENT_TYPE_LABELS: Record<Locale, Record<string, string>> = {
  en: {
    CHAMPION_KILL: "Kill",
    ELITE_MONSTER_KILL: "Objective",
    WARD_PLACED: "Ward",
    WARD_KILLED: "Ward cleared",
    BUILDING_KILL: "Structure",
  },
  es: {
    CHAMPION_KILL: "Kill",
    ELITE_MONSTER_KILL: "Objetivo",
    WARD_PLACED: "Ward",
    WARD_KILLED: "Ward destruida",
    BUILDING_KILL: "Estructura",
  },
};

export function localize(map: Record<Locale, Record<string, string>>, locale: Locale, code: string): string {
  return map[locale][code] ?? code;
}

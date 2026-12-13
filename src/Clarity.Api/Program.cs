using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Threading.RateLimiting;
using Clarity.AiCoach;
using Clarity.AiCoach.Anthropic;
using Clarity.Analysis.Decisions;
using Clarity.Analysis.Errors;
using Clarity.Analysis.GameState;
using Clarity.Analysis.Knowledge;
using Clarity.Analysis.Patterns;
using Clarity.Analysis.Prevention;
using Clarity.Api.Auth;
using Clarity.Api.HealthChecks;
using Clarity.Api.Middleware;
using Clarity.Api.Services;
using Clarity.ChampionAdvisor;
using Clarity.Ingestion.AccountLinking;
using Clarity.Ingestion.MatchIngestion;
using Clarity.Ingestion.RateLimiting;
using Clarity.Ingestion.RiotApi;
using Clarity.Persistence;
using Clarity.Persistence.Repositories;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.IdentityModel.Tokens;
using OpenTelemetry.Metrics;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((context, services, configuration) =>
{
    configuration
        .ReadFrom.Configuration(context.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext();

    if (context.HostingEnvironment.IsDevelopment())
    {
        configuration.WriteTo.Console();
    }
    else
    {
        // Single-line JSON per event — appropriate for Docker's log driver to collect from stdout.
        configuration.WriteTo.Console(new Serilog.Formatting.Compact.CompactJsonFormatter());
    }
});

// Add services to the container.

builder.Services.AddControllers();

var jwtSecret = builder.Configuration["JWT_SIGNING_KEY"]
    ?? throw new InvalidOperationException("JWT_SIGNING_KEY is not configured.");
var jwtSettingsSection = builder.Configuration.GetSection(JwtSettings.SectionName);
var jwtIssuer = jwtSettingsSection["Issuer"] ?? "Clarity";
var jwtAudience = jwtSettingsSection["Audience"] ?? "ClarityClients";

builder.Services.Configure<JwtSettings>(options =>
{
    options.Secret = jwtSecret;
    options.Issuer = jwtIssuer;
    options.Audience = jwtAudience;
    options.AccessTokenExpirationMinutes = jwtSettingsSection.GetValue("AccessTokenExpirationMinutes", 15);
    options.RefreshTokenExpirationDays = jwtSettingsSection.GetValue("RefreshTokenExpirationDays", 7);
});

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret)),
            ValidateIssuer = true,
            ValidIssuer = jwtIssuer,
            ValidateAudience = true,
            ValidAudience = jwtAudience,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero,
        };
    });

builder.Services.AddAuthorization();

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? ["http://localhost:3000"];

builder.Services.AddCors(options =>
{
    // No AllowCredentials(): the frontend sends the JWT in the Authorization header, not a
    // cookie, so the browser never needs to send credentials cross-origin for this to work.
    options.AddPolicy("Frontend", policy => policy
        .WithOrigins(allowedOrigins)
        .AllowAnyHeader()
        .AllowAnyMethod());
});

var rateLimitPermitLimit = builder.Configuration.GetValue("RateLimiting:PermitLimit", 100);
var rateLimitWindowSeconds = builder.Configuration.GetValue("RateLimiting:WindowSeconds", 60);

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    // Partitioned by authenticated player id where available (every ClarityControllerBase
    // endpoint), falling back to remote IP for the anonymous /api/v1/auth/* endpoints — distinct
    // from and in addition to Clarity.Ingestion.RateLimiting's outbound, Riot-API-facing limiter.
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
    {
        var partitionKey = httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier) is { } playerId
            ? $"player:{playerId}"
            : $"ip:{httpContext.Connection.RemoteIpAddress}";

        return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = rateLimitPermitLimit,
            Window = TimeSpan.FromSeconds(rateLimitWindowSeconds),
            QueueLimit = 0,
        });
    });
});

builder.Services.AddScoped<IPlayerRepository, PlayerRepository>();
builder.Services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
builder.Services.AddScoped<ITokenService, TokenService>();
builder.Services.AddScoped<IAuthService, AuthService>();

// Phase 14: Swashbuckle replaces the built-in Microsoft.AspNetCore.OpenApi generator used through
// Phase 5 — one OpenAPI generator, with the snapshot contract test (Clarity.Api.IntegrationTests)
// pointed at Swashbuckle's own /swagger/v1/swagger.json output.
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new Microsoft.OpenApi.OpenApiInfo
    {
        Title = "Clarity API",
        Version = "v1",
        Description = "Project Spec §20 (REQ-API-001) — the Clarity coaching product's REST surface.",
    });
});

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("ConnectionStrings:Default is not configured.");
builder.Services.AddDbContext<ClarityDbContext>(options =>
    ((DbContextOptionsBuilder<ClarityDbContext>)options).UseClarityDefaults(connectionString));

var redisConnectionString = builder.Configuration["Redis:ConnectionString"] ?? "localhost:6379";
builder.Services.AddHealthChecks()
    .AddNpgSql(connectionString, name: "postgres", tags: ["ready"])
    .AddRedis(redisConnectionString, name: "redis", tags: ["ready"])
    .AddCheck<ApiKeysHealthCheck>("api-keys", tags: ["ready"]);

builder.Services.AddRiotApiClient(options =>
{
    options.ApiKey = builder.Configuration["RIOT_API_KEY"]
        ?? throw new InvalidOperationException("RIOT_API_KEY is not configured.");
    options.PlatformRegion = builder.Configuration["RiotApi:PlatformRegion"] ?? "euw1";
    options.ContinentalRegion = builder.Configuration["RiotApi:ContinentalRegion"] ?? "europe";
});

builder.Services.AddTokenBucketLimiter(options =>
{
    options.AppShortWindowCapacity = builder.Configuration.GetValue("RateLimiter:AppShortWindowCapacity", options.AppShortWindowCapacity);
    options.AppShortWindowRefillPerSecond = builder.Configuration.GetValue("RateLimiter:AppShortWindowRefillPerSecond", options.AppShortWindowRefillPerSecond);
    options.AppLongWindowCapacity = builder.Configuration.GetValue("RateLimiter:AppLongWindowCapacity", options.AppLongWindowCapacity);
    options.AppLongWindowRefillPerSecond = builder.Configuration.GetValue("RateLimiter:AppLongWindowRefillPerSecond", options.AppLongWindowRefillPerSecond);
    options.MatchBucketCapacity = builder.Configuration.GetValue("RateLimiter:MatchBucketCapacity", options.MatchBucketCapacity);
    options.MatchBucketRefillPerSecond = builder.Configuration.GetValue("RateLimiter:MatchBucketRefillPerSecond", options.MatchBucketRefillPerSecond);
    options.MaxQueueDepth = builder.Configuration.GetValue("RateLimiter:MaxQueueDepth", options.MaxQueueDepth);
});

builder.Services.AddScoped<IAccountRepository, AccountRepository>();
builder.Services.AddScoped<IAccountLinkingService, AccountLinkingService>();
builder.Services.AddMatchIngestion();

builder.Services.AddScoped<IMatchRepository, MatchRepository>();
builder.Services.AddScoped<IParticipantRepository, ParticipantRepository>();
builder.Services.AddScoped<IReconstructedTimelineRepository, ReconstructedTimelineRepository>();
builder.Services.AddScoped<IDecisionPointRepository, DecisionPointRepository>();
builder.Services.AddScoped<IInsightRepository, InsightRepository>();

builder.Services.AddScoped<IGameStateReconstructor, GameStateReconstructor>();
builder.Services.AddScoped<IPlayerKnowledgeEngine, PlayerKnowledgeEngine>();
builder.Services.AddScoped<IPlayerKnowledgeStateRepository, PlayerKnowledgeStateRepository>();
builder.Services.AddScoped<IDecisionPointDetector, DecisionPointDetector>();
builder.Services.AddScoped<IDecisionScorer, DecisionScorer>();
builder.Services.AddScoped<IDecisionQualityClassifier, DecisionQualityClassifier>();
builder.Services.AddScoped<IErrorClassifier, ErrorClassifier>();
builder.Services.AddScoped<IStrengthClassifier, StrengthClassifier>();
builder.Services.AddScoped<IMatchAnalysisRunner, MatchAnalysisRunner>();
builder.Services.AddScoped<IPlayerProfileCalculator, PlayerProfileCalculator>();

builder.Services.AddScoped<IPlayerProfileRepository, PlayerProfileRepository>();
builder.Services.AddScoped<IPatternRepository, PatternRepository>();
builder.Services.AddScoped<IRootCauseRepository, RootCauseRepository>();
builder.Services.AddScoped<IPreventionRuleRepository, PreventionRuleRepository>();
builder.Services.AddScoped<ITrainingGoalRepository, TrainingGoalRepository>();

builder.Services.AddScoped<IChampionRecommendationRepository, ChampionRecommendationRepository>();
builder.Services.AddScoped<IChampionProfileRepository, ChampionProfileRepository>();
builder.Services.AddScoped<IChampionRecommendationCalculator, ChampionRecommendationCalculator>();

builder.Services.AddScoped<IPatternEngine, PatternEngine>();
// The API's own on-demand POST /analysis/run keeps the placeholder provider — Phase 15's real AI
// fallback (AiCausalHypothesisAdapter) lives in Clarity.Worker, which the API deliberately does not
// reference (a separate deployable); only the Worker's scheduled batch pipeline gets the real
// fallback this phase. See IAiCausalHypothesisProvider's doc comment for the seam this satisfies.
builder.Services.AddScoped<IAiCausalHypothesisProvider, DefaultUnavailableCausalHypothesisProvider>();
builder.Services.AddScoped<IRootCauseEngine, RootCauseEngine>();

builder.Services.AddSingleton<IAnalysisRunStore, InMemoryAnalysisRunStore>();
builder.Services.AddScoped<IPlayerAnalysisRunner, PlayerAnalysisRunner>();

builder.Services.AddScoped<IAiCoachInteractionRepository, AiCoachInteractionRepository>();
builder.Services.AddAnthropicClient(options =>
{
    options.ApiKey = builder.Configuration["ANTHROPIC_API_KEY"]
        ?? throw new InvalidOperationException("ANTHROPIC_API_KEY is not configured.");
    options.Model = builder.Configuration["Anthropic:Model"] ?? options.Model;
    options.MaxTokens = builder.Configuration.GetValue("Anthropic:MaxTokens", options.MaxTokens);
    options.TimeoutSeconds = builder.Configuration.GetValue("Anthropic:TimeoutSeconds", options.TimeoutSeconds);
});
builder.Services.AddAiCoach();

// Metrics: System.Diagnostics.Metrics instruments (see each *.Observability.*Metrics class) plus
// ASP.NET Core/Kestrel/HttpClient's own built-in meters, exported as OpenMetrics/Prometheus text
// via /metrics — no collector, no external service, just an in-process endpoint a future lightweight
// scraper (or curl) can read. Deliberately not a full Prometheus/Grafana deployment (Spec's scale
// doesn't justify that operational overhead).
builder.Services.AddOpenTelemetry().WithMetrics(metrics => metrics
    .AddMeter("Microsoft.AspNetCore.Hosting", "Microsoft.AspNetCore.Server.Kestrel", "System.Net.Http")
    .AddMeter("Clarity.Ingestion", "Clarity.AiCoach")
    .AddPrometheusExporter());

var app = builder.Build();

// Configure the HTTP request pipeline.

// HttpContext.TraceIdentifier is Kestrel's own per-request unique id — pushed into every log
// scope for the lifetime of the request so a support engineer can grep one request's full story
// out of the structured JSON stream by a single correlation id.
app.Use(async (context, next) =>
{
    using (Serilog.Context.LogContext.PushProperty("TraceId", context.TraceIdentifier))
    {
        await next();
    }
});
app.UseSerilogRequestLogging();

app.UseMiddleware<ExceptionHandlingMiddleware>();

app.UseSwagger();
if (app.Environment.IsDevelopment())
{
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseCors("Frontend");
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

// Liveness — Predicate = _ => false means NO registered check ever runs here, so this always
// returns 200 quickly regardless of Postgres/Redis/anything else being down. A liveness probe that
// itself depends on a flaky dependency defeats its own purpose (Kubernetes/Docker would restart a
// perfectly-fine process just because its database had a blip).
app.MapHealthChecks("/health", new HealthCheckOptions { Predicate = _ => false }).DisableRateLimiting();

// Readiness — only the checks tagged "ready" run: Postgres, Redis, API key presence.
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready"),
    ResponseWriter = WriteHealthCheckResponseAsync,
}).DisableRateLimiting();

app.MapPrometheusScrapingEndpoint("/metrics").DisableRateLimiting();

app.MapControllers();

// Idempotent per-patch seed of ChampionReferenceData into the ChampionProfile table (Spec §18.1c) —
// nothing else populates it, and ChampionRecommendationCalculator needs the rows to exist before it
// can generate anything. Upsert makes re-running this on every startup safe. Best-effort: a database
// that isn't reachable yet at startup must never take the whole process down with it — /health's own
// contract (see HealthEndpointTests) is that it stays up regardless of DB reachability.
try
{
    using var seedScope = app.Services.CreateScope();
    var championProfileRepository = seedScope.ServiceProvider.GetRequiredService<IChampionProfileRepository>();

    // Cheap short-circuit: once any champion is seeded for the current patch, they all were (this
    // loop always runs to completion together) — skip the other 17 round trips on every subsequent
    // process start against an already-seeded database, rather than re-upserting on every boot.
    var alreadySeeded = await championProfileRepository.GetByChampionAndPatchAsync(
        ChampionReferenceData.Champions[0].ChampionId, ChampionReferenceData.CurrentPatchVersion) is not null;

    foreach (var champion in alreadySeeded ? [] : ChampionReferenceData.Champions)
    {
        await championProfileRepository.UpsertAsync(new Clarity.Domain.Entities.ChampionProfile
        {
            Id = Guid.CreateVersion7(),
            ChampionId = champion.ChampionId,
            ChampionName = champion.ChampionName,
            PatchVersion = champion.PatchVersion,
            MechanicalDifficulty = champion.MechanicalDifficulty,
            MacroComplexity = champion.MacroComplexity,
            SkillshotDependency = champion.SkillshotDependency,
            ComboComplexity = champion.ComboComplexity,
            TeamDependency = champion.TeamDependency,
            ScalingCurve = champion.ScalingCurve,
            SnowballPotential = champion.SnowballPotential,
            MetaStrength = champion.MetaStrength,
            LastReviewedAtUtc = DateTimeOffset.UtcNow,
        });
    }
}
catch (Exception ex)
{
    app.Logger.LogError(ex, "ChampionProfile seed failed at startup — champion recommendations will stay unavailable until this succeeds on a later restart.");
}

app.Run();

// Never includes a connection string or key value — only check name/status/duration/description,
// and the description text for the Npgsql/Redis checks is library-controlled generic text, not the
// connection string itself (see Phase 18's secrets audit).
static Task WriteHealthCheckResponseAsync(HttpContext context, HealthReport report)
{
    context.Response.ContentType = "application/json";
    var payload = new
    {
        status = report.Status.ToString(),
        checks = report.Entries.Select(entry => new
        {
            name = entry.Key,
            status = entry.Value.Status.ToString(),
            description = entry.Value.Description,
            durationMs = entry.Value.Duration.TotalMilliseconds,
        }),
    };
    return context.Response.WriteAsync(JsonSerializer.Serialize(payload));
}

// Exposed for WebApplicationFactory-based integration tests (the OpenAPI snapshot contract test —
// see the Phase 5 plan's original "Design decision — integration test shape" note for why every
// other test in this project instead instantiates controllers directly against a real Postgres).
public partial class Program;

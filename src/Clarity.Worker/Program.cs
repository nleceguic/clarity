using Clarity.AiCoach.Anthropic;
using Clarity.Analysis.Decisions;
using Clarity.Analysis.Errors;
using Clarity.Analysis.GameState;
using Clarity.Analysis.Knowledge;
using Clarity.Analysis.Patterns;
using Clarity.Analysis.Prevention;
using Clarity.Ingestion.MatchIngestion;
using Clarity.Ingestion.RateLimiting;
using Clarity.Ingestion.RiotApi;
using Clarity.Ingestion.Runs;
using Clarity.Persistence;
using Clarity.Persistence.Locking;
using Clarity.Persistence.Repositories;
using Clarity.Worker.Adapters;
using Clarity.Worker.Analysis;
using Clarity.Worker.Jobs;
using Clarity.Worker.Profile;
using Hangfire;
using Hangfire.PostgreSql;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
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
        configuration.WriteTo.Console(new Serilog.Formatting.Compact.CompactJsonFormatter());
    }
});

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("ConnectionStrings:Default is not configured.");

builder.Services.AddDbContext<ClarityDbContext>(options =>
    ((DbContextOptionsBuilder<ClarityDbContext>)options).UseClarityDefaults(connectionString));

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
}, RateLimiterOptions.WorkerShare());

builder.Services.AddScoped<IAccountRepository, AccountRepository>();
builder.Services.AddScoped<IMatchRepository, MatchRepository>();
builder.Services.AddScoped<IPlayerRepository, PlayerRepository>();
builder.Services.AddMatchIngestion();
builder.Services.AddScoped<RecurringIngestionScheduler>();

builder.Services.AddScoped<IReconstructedTimelineRepository, ReconstructedTimelineRepository>();
builder.Services.AddScoped<IGameStateReconstructor, GameStateReconstructor>();
builder.Services.AddScoped<IParticipantRepository, ParticipantRepository>();
builder.Services.AddScoped<IPlayerKnowledgeEngine, PlayerKnowledgeEngine>();
builder.Services.AddScoped<IPlayerKnowledgeStateRepository, PlayerKnowledgeStateRepository>();
builder.Services.AddScoped<IDecisionPointDetector, DecisionPointDetector>();
builder.Services.AddScoped<IDecisionScorer, DecisionScorer>();
builder.Services.AddScoped<IDecisionQualityClassifier, DecisionQualityClassifier>();
builder.Services.AddScoped<IErrorClassifier, ErrorClassifier>();
builder.Services.AddScoped<IStrengthClassifier, StrengthClassifier>();
builder.Services.AddScoped<IPatternEngine, PatternEngine>();

builder.Services.AddAnthropicClient(options =>
{
    options.ApiKey = builder.Configuration["ANTHROPIC_API_KEY"]
        ?? throw new InvalidOperationException("ANTHROPIC_API_KEY is not configured.");
    options.Model = builder.Configuration["Anthropic:Model"] ?? options.Model;
    options.MaxTokens = builder.Configuration.GetValue("Anthropic:MaxTokens", options.MaxTokens);
    options.TimeoutSeconds = builder.Configuration.GetValue("Anthropic:TimeoutSeconds", options.TimeoutSeconds);
});
// Phase 15: the real AI fallback for Phase 12's Root Cause Engine — Clarity.Analysis itself still
// has zero reference to Clarity.AiCoach; this adapter is the only bridge, and it lives here.
builder.Services.AddScoped<IAiCausalHypothesisProvider, AiCausalHypothesisAdapter>();
builder.Services.AddScoped<IRootCauseEngine, RootCauseEngine>();
builder.Services.AddScoped<IDecisionPointRepository, DecisionPointRepository>();
builder.Services.AddScoped<IPatternRepository, PatternRepository>();
builder.Services.AddScoped<IRootCauseRepository, RootCauseRepository>();
builder.Services.AddScoped<IPreventionRuleRepository, PreventionRuleRepository>();
builder.Services.AddScoped<IAdvisoryLock, PostgresAdvisoryLock>();
builder.Services.AddScoped<IAnalysisPipelineOrchestrator, AnalysisPipelineOrchestrator>();
builder.Services.AddScoped<DecisionKnowledgeBackfillJob>();

builder.Services.AddScoped<IPlayerProfileRepository, PlayerProfileRepository>();
builder.Services.AddScoped<IChampionProfileRepository, ChampionProfileRepository>();
builder.Services.AddScoped<IChampionRecommendationRepository, ChampionRecommendationRepository>();
builder.Services.AddScoped<IPlayerProfileCalculator, PlayerProfileCalculator>();
builder.Services.AddScoped<IChampionRecommendationCalculator, ChampionRecommendationCalculator>();

// Runs the API enqueues (POST /accounts/{id}/ingest, account linking, POST /analysis/run). Hangfire
// resolves the job by its interface, which is what the API serialized into the queue.
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<IAnalysisRunRepository, AnalysisRunRepository>();
builder.Services.AddScoped<IAnalysisRunJob, AnalysisRunJob>();

// Liveness only (Predicate = _ => false below skips every check, so none need registering here) —
// Worker serves no user-facing requests, so there's no load-balancer readiness decision to make;
// a dependency being down already surfaces as failed-job logs/metrics instead.
builder.Services.AddHealthChecks();

builder.Services.AddOpenTelemetry().WithMetrics(metrics => metrics
    .AddMeter("Microsoft.AspNetCore.Hosting", "Microsoft.AspNetCore.Server.Kestrel", "System.Net.Http")
    .AddMeter("Clarity.Ingestion", "Clarity.Analysis")
    .AddPrometheusExporter());

// Hangfire.PostgreSql polls the queue every 15 s by default, so a sync the user just requested could
// sit in Queued that long. One cheap query every couple of seconds is worth the faster start.
var queuePollInterval = TimeSpan.FromSeconds(builder.Configuration.GetValue("Hangfire:QueuePollIntervalSeconds", 2));
builder.Services.AddHangfire(config => config
    .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
    .UseSimpleAssemblyNameTypeSerializer()
    .UseRecommendedSerializerSettings()
    .UsePostgreSqlStorage(
        c => c.UseNpgsqlConnection(connectionString),
        new PostgreSqlStorageOptions { QueuePollInterval = queuePollInterval }));
builder.Services.AddHangfireServer();

var app = builder.Build();

// Phase 19: converted from Host.CreateApplicationBuilder to WebApplication.CreateBuilder purely to
// give this process a Kestrel listener for /health and /metrics — DI/config wiring above is
// unchanged either way. Hangfire's own dashboard UI (Hangfire.AspNetCore's UseHangfireDashboard)
// is still deliberately not mapped — see the Phase 6 completion summary; AddHangfireServer() is
// fully functional without it, job execution shows up in the logs.
app.MapHealthChecks("/health", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions { Predicate = _ => false });
app.MapPrometheusScrapingEndpoint("/metrics");

// Phase 19: the static RecurringJob facade depends on the process-global JobStorage.Current,
// which was never reliably initialized by this point in a fresh container start — surfaced by
// finally running `docker compose up --build` against an empty volume, something no earlier phase
// had actually exercised end-to-end. Hangfire's own exception message recommends exactly this fix:
// the DI-resolved IRecurringJobManager instance instead of the static one.
var ingestionCron = app.Services.GetRequiredService<IConfiguration>()["Ingestion:CronExpression"] ?? Cron.Hourly();
var recurringJobManager = app.Services.GetRequiredService<IRecurringJobManager>();
recurringJobManager.AddOrUpdate<RecurringIngestionScheduler>(
    "recurring-match-ingestion",
    scheduler => scheduler.RunForAllLinkedAccountsAsync(CancellationToken.None),
    ingestionCron);

// Off by default: the knowledge backfill only runs when an operator sets
// KnowledgeBackfill__RunOnStartup=true and restarts the worker. It is idempotent, so leaving the
// flag on only costs one gap query per start.
if (app.Services.GetRequiredService<IConfiguration>().GetValue("KnowledgeBackfill:RunOnStartup", false))
{
    app.Services.GetRequiredService<IBackgroundJobClient>()
        .Enqueue<DecisionKnowledgeBackfillJob>(job => job.RunAsync(CancellationToken.None));
}

app.Run();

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
using Clarity.Persistence;
using Clarity.Persistence.Repositories;
using Clarity.Worker.Adapters;
using Clarity.Worker.Analysis;
using Clarity.Worker.Jobs;
using Hangfire;
using Hangfire.PostgreSql;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

var builder = Host.CreateApplicationBuilder(args);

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
});

builder.Services.AddScoped<IAccountRepository, AccountRepository>();
builder.Services.AddScoped<IMatchRepository, MatchRepository>();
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
builder.Services.AddScoped<IAnalysisPipelineOrchestrator, AnalysisPipelineOrchestrator>();

builder.Services.AddHangfire(config => config
    .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
    .UseSimpleAssemblyNameTypeSerializer()
    .UseRecommendedSerializerSettings()
    .UsePostgreSqlStorage(c => c.UseNpgsqlConnection(connectionString)));
builder.Services.AddHangfireServer();

var host = builder.Build();

// Dashboard UI (Hangfire.AspNetCore's UseHangfireDashboard) needs a Kestrel/IApplicationBuilder
// pipeline, which this Worker Service host doesn't have — see the Phase 6 completion summary.
// AddHangfireServer() above is fully functional without it; job execution shows up in the logs.
var ingestionCron = host.Services.GetRequiredService<IConfiguration>()["Ingestion:CronExpression"] ?? Cron.Hourly();
RecurringJob.AddOrUpdate<RecurringIngestionScheduler>(
    "recurring-match-ingestion",
    scheduler => scheduler.RunForAllLinkedAccountsAsync(CancellationToken.None),
    ingestionCron);

host.Run();

using Clarity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Clarity.Persistence;

/// <summary>
/// The single EF Core context spanning the four module schemas from Spec §12 (ingestion,
/// analysis, profile, champion) — one PostgreSQL database, schema-per-module (Spec §10.1).
/// Exposes a <see cref="DbSet{TEntity}"/> per aggregate root; entities that are only ever
/// accessed through an aggregate root (GameEvent/GameState via Timeline, Decision/Alternative/
/// Error/Strength via DecisionPoint) are mapped via <see cref="ModelBuilder.ApplyConfigurationsFromAssembly"/>
/// but have no dedicated DbSet, matching Repositories/'s aggregate-scoped boundaries.
/// </summary>
public sealed class ClarityDbContext(DbContextOptions<ClarityDbContext> options) : DbContext(options)
{
    public DbSet<Player> Players => Set<Player>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<Match> Matches => Set<Match>();
    public DbSet<Participant> Participants => Set<Participant>();
    public DbSet<Timeline> Timelines => Set<Timeline>();

    public DbSet<PlayerKnowledgeState> PlayerKnowledgeStates => Set<PlayerKnowledgeState>();
    public DbSet<DecisionPoint> DecisionPoints => Set<DecisionPoint>();
    public DbSet<ParticipantAnalysis> ParticipantAnalyses => Set<ParticipantAnalysis>();
    public DbSet<Insight> Insights => Set<Insight>();
    public DbSet<Entities.ReconstructedTimeline> ReconstructedTimelines => Set<Entities.ReconstructedTimeline>();

    public DbSet<Pattern> Patterns => Set<Pattern>();
    public DbSet<RootCause> RootCauses => Set<RootCause>();
    public DbSet<PreventionRule> PreventionRules => Set<PreventionRule>();
    public DbSet<TrainingGoal> TrainingGoals => Set<TrainingGoal>();
    public DbSet<PlayerProfile> PlayerProfiles => Set<PlayerProfile>();
    public DbSet<DuoProfile> DuoProfiles => Set<DuoProfile>();
    public DbSet<AiCoachInteraction> AiCoachInteractions => Set<AiCoachInteraction>();

    public DbSet<ChampionProfile> ChampionProfiles => Set<ChampionProfile>();
    public DbSet<ChampionRecommendation> ChampionRecommendations => Set<ChampionRecommendation>();

    public DbSet<AnalysisRun> AnalysisRuns => Set<AnalysisRun>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ClarityDbContext).Assembly);
    }
}

namespace Clarity.Domain.Knowledge;

/// <summary>
/// Subject keys of persisted <see cref="Entities.PlayerKnowledgeState"/> rows. Declared here rather
/// than in Clarity.Analysis so read-side modules (Api, AiCoach) can interpret persisted rows without
/// referencing the analysis engines.
/// </summary>
public static class KnowledgeSubjects
{
    public const string EnemyJunglerPosition = "ENEMY_JUNGLER_POSITION";
    public const string EnemyWardNearby = "ENEMY_WARD_NEARBY";

    /// <summary>Prefix of every enemy-jungler summoner spell subject, e.g. <c>ENEMY_JUNGLER_FLASH</c>.</summary>
    public const string EnemyJunglerSpellPrefix = "ENEMY_JUNGLER_";

    public static string EnemyJunglerSpell(string spellName) =>
        EnemyJunglerSpellPrefix + spellName.ToUpperInvariant();

    public static bool IsEnemyJunglerSpell(string subject) =>
        subject.StartsWith(EnemyJunglerSpellPrefix, StringComparison.Ordinal) &&
        !string.Equals(subject, EnemyJunglerPosition, StringComparison.Ordinal);
}

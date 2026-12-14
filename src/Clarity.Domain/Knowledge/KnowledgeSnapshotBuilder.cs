using System.Text.Json;
using Clarity.Domain.Entities;
using Clarity.Domain.Enums;

namespace Clarity.Domain.Knowledge;

/// <summary>
/// Pure mapping from persisted <see cref="PlayerKnowledgeState"/> rows to a <see cref="KnowledgeSnapshot"/>
/// at one exact timestamp. Only rows whose <see cref="PlayerKnowledgeState.TimestampMs"/> equals the
/// requested timestamp are used: a row from an earlier frame is never carried forward, since that
/// would misstate both the state (Observed vs LastKnown) and anything that happened in between.
/// </summary>
public static class KnowledgeSnapshotBuilder
{
    public const int MaxObservations = 5;

    public static KnowledgeSnapshot Build(long timestampMs, IEnumerable<PlayerKnowledgeState> rows)
    {
        // Re-running analysis appends a new set of rows rather than replacing the old one, so one
        // subject can appear more than once: keep the newest engine version, then a stable pick.
        var bySubject = rows
            .Where(r => r.TimestampMs == timestampMs)
            .GroupBy(r => r.Subject, StringComparer.Ordinal)
            .Select(g => g
                .OrderByDescending(r => r.EngineVersion.Major)
                .ThenByDescending(r => r.EngineVersion.Minor)
                .ThenByDescending(r => r.EngineVersion.Patch)
                .ThenBy(r => r.Id)
                .First())
            .ToList();

        if (bySubject.Count == 0)
        {
            return KnowledgeSnapshot.Unavailable(timestampMs);
        }

        var junglerRow = bySubject.SingleOrDefault(r => r.Subject == KnowledgeSubjects.EnemyJunglerPosition);
        var spells = bySubject
            .Where(r => KnowledgeSubjects.IsEnemyJunglerSpell(r.Subject))
            .Select(ToSpellKnowledge)
            .OrderBy(s => SpellRank(s.Spell))
            .ThenBy(s => s.Spell, StringComparer.Ordinal)
            .ToList();
        var observations = bySubject
            .OrderBy(r => RelevanceRank(r.Subject))
            .ThenBy(r => r.Subject, StringComparer.Ordinal)
            .Take(MaxObservations)
            .Select(r => new KnowledgeSnapshotObservation(r.Id, r.Subject, r.State, r.Source, r.Confidence))
            .ToList();

        return new KnowledgeSnapshot(timestampMs, true, null, ToJunglerKnowledge(junglerRow), spells, observations);
    }

    private static JunglerKnowledge ToJunglerKnowledge(PlayerKnowledgeState? row)
    {
        if (row is null)
        {
            return new JunglerKnowledge(null, KnowledgeState.Unknown, null, null, null, null, null);
        }

        using var details = ParseDetails(row.ValueJson);
        var root = details?.RootElement;
        return new JunglerKnowledge(
            row.Id,
            row.State,
            row.Source,
            row.Confidence,
            ReadInt64(root, "lastSeenTimestamp"),
            ReadString(root, "region"),
            ReadInt64(root, "secondsAgo"));
    }

    private static SpellKnowledge ToSpellKnowledge(PlayerKnowledgeState row)
    {
        using var details = ParseDetails(row.ValueJson);
        var root = details?.RootElement;
        var spell = ReadString(root, "spell") ?? row.Subject[KnowledgeSubjects.EnemyJunglerSpellPrefix.Length..];
        var secondsUntilReady = ReadInt64(root, "secondsUntilReady");
        return new SpellKnowledge(row.Id, spell, row.State, row.Source, row.Confidence, (int?)secondsUntilReady);
    }

    private static int RelevanceRank(string subject) => subject switch
    {
        KnowledgeSubjects.EnemyJunglerPosition => 0,
        KnowledgeSubjects.EnemyWardNearby => 1,
        _ when subject == KnowledgeSubjects.EnemyJunglerSpell("Flash") => 2,
        _ when KnowledgeSubjects.IsEnemyJunglerSpell(subject) => 3,
        _ => 4,
    };

    private static int SpellRank(string spell) =>
        string.Equals(spell, "Flash", StringComparison.OrdinalIgnoreCase) ? 0 : 1;

    private static JsonDocument? ParseDetails(string? valueJson)
    {
        if (string.IsNullOrWhiteSpace(valueJson))
        {
            return null;
        }

        try
        {
            return JsonDocument.Parse(valueJson);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? ReadString(JsonElement? root, string name) =>
        TryGet(root, name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static long? ReadInt64(JsonElement? root, string name) =>
        TryGet(root, name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var number)
            ? number
            : null;

    private static bool TryGet(JsonElement? root, string name, out JsonElement value)
    {
        value = default;
        return root is { ValueKind: JsonValueKind.Object } element && element.TryGetProperty(name, out value);
    }
}

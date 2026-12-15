using System.Text.Json;
using Clarity.Analysis.GameState.Json;
using Clarity.Analysis.GameState.Models;
using Clarity.Analysis.GameState.Raw;

namespace Clarity.Analysis.GameState;

public sealed class GameStateReconstructor : IGameStateReconstructor
{
    public const string CurrentEngineVersion = "1.1.0";

    public ReconstructedTimeline Reconstruct(string rawTimelineJson, string rawMatchJson)
    {
        var timeline = JsonSerializer.Deserialize<RawTimelineDto>(rawTimelineJson, GameStateJsonOptions.Default)
            ?? throw new GameStateReconstructionException("Timeline JSON deserialized to null.");
        var match = JsonSerializer.Deserialize<RawMatchDto>(rawMatchJson, GameStateJsonOptions.Default)
            ?? throw new GameStateReconstructionException("Match JSON deserialized to null.");

        var participantMeta = match.Info.Participants.ToDictionary(p => p.ParticipantId);

        var framesByParticipant = new Dictionary<int, List<ParticipantFrame>>();
        var events = new List<Models.Events.NormalizedGameEvent>();

        foreach (var frame in timeline.Info.Frames)
        {
            foreach (var (participantIdKey, rawFrame) in frame.ParticipantFrames)
            {
                var participantId = int.Parse(participantIdKey);
                var participantFrame = new ParticipantFrame
                {
                    Timestamp = frame.Timestamp,
                    Position = rawFrame.Position is null ? null : new Position(rawFrame.Position.X, rawFrame.Position.Y),
                    CurrentGold = rawFrame.CurrentGold,
                    TotalGold = rawFrame.TotalGold,
                    Level = rawFrame.Level,
                    Xp = rawFrame.Xp,
                    MinionsKilled = rawFrame.MinionsKilled,
                    JungleMinionsKilled = rawFrame.JungleMinionsKilled,
                    TotalDamageDoneToChampions = rawFrame.DamageStats?.TotalDamageDoneToChampions,
                };

                if (!framesByParticipant.TryGetValue(participantId, out var list))
                {
                    list = [];
                    framesByParticipant[participantId] = list;
                }

                list.Add(participantFrame);
            }

            events.AddRange(frame.Events);
        }

        var series = framesByParticipant
            .OrderBy(kv => kv.Key)
            .Select(kv =>
            {
                participantMeta.TryGetValue(kv.Key, out var meta);
                return new ParticipantFrameSeries
                {
                    ParticipantId = kv.Key,
                    Puuid = meta?.Puuid ?? string.Empty,
                    ChampionId = meta?.ChampionId ?? 0,
                    ChampionName = meta?.ChampionName ?? string.Empty,
                    TeamId = meta?.TeamId ?? 0,
                    TeamPosition = meta?.TeamPosition ?? string.Empty,
                    Summoner1Id = meta?.Summoner1Id ?? 0,
                    Summoner2Id = meta?.Summoner2Id ?? 0,
                    Frames = [.. kv.Value.OrderBy(f => f.Timestamp)],
                };
            })
            .ToList();

        return new ReconstructedTimeline
        {
            RiotMatchId = timeline.Metadata.MatchId,
            GameVersion = match.Info.GameVersion,
            QueueId = match.Info.QueueId,
            FrameIntervalMs = timeline.Info.FrameInterval,
            ParticipantFrameSeries = series,
            Events = [.. events.OrderBy(e => e.Timestamp)],
        };
    }
}

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Skyrift.Core;
using Skyrift.Services.Abstractions;

namespace Skyrift.Services.Adapters
{
    /// <summary>Offline Play Games stub (TECH_DOC §4.17): one local leaderboard and an achievement set.</summary>
    public sealed class LocalPlayGamesService : IPlayGamesService
    {
        private readonly Dictionary<string, long> _scores = new Dictionary<string, long>(StringComparer.Ordinal);
        private readonly HashSet<string> _achievements = new HashSet<string>(StringComparer.Ordinal);

        public bool IsSignedIn { get; private set; }
        public string PlayerName { get; set; } = "You";
        public IReadOnlyCollection<string> UnlockedAchievements => _achievements;

        public LocalPlayGamesService(bool initiallySignedIn = false)
        {
            IsSignedIn = initiallySignedIn;
        }

        public Task<Result> SignInAsync(CancellationToken ct)
        {
            if (ct.IsCancellationRequested) return Task.FromResult(Result.Fail(ErrorCodes.Cancelled));
            IsSignedIn = true;
            return Task.FromResult(Result.Ok());
        }

        public Task<Result> UnlockAchievementAsync(string achievementId, CancellationToken ct)
        {
            if (ct.IsCancellationRequested) return Task.FromResult(Result.Fail(ErrorCodes.Cancelled));
            if (string.IsNullOrEmpty(achievementId)) return Task.FromResult(Result.Fail(ErrorCodes.InvalidArgument));
            _achievements.Add(achievementId);
            return Task.FromResult(Result.Ok());
        }

        public Task<Result> SubmitScoreAsync(string leaderboardId, long score, CancellationToken ct)
        {
            if (ct.IsCancellationRequested) return Task.FromResult(Result.Fail(ErrorCodes.Cancelled));
            if (string.IsNullOrEmpty(leaderboardId)) return Task.FromResult(Result.Fail(ErrorCodes.InvalidArgument));
            if (!IsSignedIn) return Task.FromResult(Result.Fail(ErrorCodes.NotAvailable, "Not signed in."));
            if (!_scores.TryGetValue(leaderboardId, out long existing) || score > existing) _scores[leaderboardId] = score;
            return Task.FromResult(Result.Ok());
        }

        public Task<Result<IReadOnlyList<LeaderboardEntry>>> GetLeaderboardAsync(string leaderboardId, int maxEntries, CancellationToken ct)
        {
            if (ct.IsCancellationRequested) return Task.FromResult(Result<IReadOnlyList<LeaderboardEntry>>.Fail(ErrorCodes.Cancelled));
            var entries = new List<LeaderboardEntry>(1);
            if (IsSignedIn && _scores.TryGetValue(leaderboardId ?? string.Empty, out long score))
                entries.Add(new LeaderboardEntry(1, PlayerName, score, true));
            if (maxEntries > 0 && entries.Count > maxEntries) entries.RemoveRange(maxEntries, entries.Count - maxEntries);
            return Task.FromResult(Result<IReadOnlyList<LeaderboardEntry>>.Ok(entries));
        }
    }
}

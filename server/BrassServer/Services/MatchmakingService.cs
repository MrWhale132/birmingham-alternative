using System;
using System.Collections.Generic;
using System.Linq;
using BrassEngine.Core;
using BrassServer.Protocol;

namespace BrassServer.Services
{
    public sealed class MatchmakingService
    {
        private static readonly TimeSpan StaleEntryTimeout = TimeSpan.FromSeconds(45);

        private sealed class QueueEntry
        {
            public string QueueId;
            public string Token;
            public string PlayerName;
            public int TargetPlayerCount;
            public DateTime LastSeenUtc;
            public bool Matched;
            public string MatchedRoomCode;
            public int MatchedPlayerId;
        }

        private readonly object _gate = new object();
        private readonly RoomManager _roomManager;
        private readonly Dictionary<string, QueueEntry> _entries = new Dictionary<string, QueueEntry>();

        public MatchmakingService(RoomManager roomManager)
        {
            _roomManager = roomManager;
        }

        public QueueJoinResponse JoinQueue(string playerName, int playerCount)
        {
            var config = DefaultBrassConfig.Create();
            int targetCount = Math.Clamp(playerCount, config.MinPlayers, config.MaxPlayers);

            lock (_gate)
            {
                PruneStaleUnsafe();

                var entry = new QueueEntry
                {
                    QueueId = Guid.NewGuid().ToString("N"),
                    Token = GameRoom.GenerateToken(),
                    PlayerName = GameRoom.SanitizeName(playerName, "Player"),
                    TargetPlayerCount = targetCount,
                    LastSeenUtc = DateTime.UtcNow
                };
                _entries[entry.QueueId] = entry;

                TryFormMatchUnsafe(targetCount, config);

                if (entry.Matched)
                {
                    return new QueueJoinResponse
                    {
                        QueueId = entry.QueueId,
                        Token = entry.Token,
                        Status = "matched",
                        WaitingCount = 0,
                        TargetPlayerCount = targetCount,
                        RoomCode = entry.MatchedRoomCode,
                        PlayerId = entry.MatchedPlayerId
                    };
                }

                return new QueueJoinResponse
                {
                    QueueId = entry.QueueId,
                    Token = entry.Token,
                    Status = "waiting",
                    WaitingCount = CountWaitingUnsafe(targetCount),
                    TargetPlayerCount = targetCount
                };
            }
        }

        public QueueStatusResponse GetStatus(string queueId, string token)
        {
            if (string.IsNullOrWhiteSpace(queueId) || string.IsNullOrWhiteSpace(token))
                return null;

            lock (_gate)
            {
                PruneStaleUnsafe();

                if (!_entries.TryGetValue(queueId, out var entry) || !string.Equals(entry.Token, token, StringComparison.Ordinal))
                {
                    return new QueueStatusResponse { Status = "not_found" };
                }

                entry.LastSeenUtc = DateTime.UtcNow;

                if (entry.Matched)
                {
                    return new QueueStatusResponse
                    {
                        Status = "matched",
                        WaitingCount = 0,
                        TargetPlayerCount = entry.TargetPlayerCount,
                        RoomCode = entry.MatchedRoomCode,
                        PlayerId = entry.MatchedPlayerId,
                        Token = entry.Token
                    };
                }

                return new QueueStatusResponse
                {
                    Status = "waiting",
                    WaitingCount = CountWaitingUnsafe(entry.TargetPlayerCount),
                    TargetPlayerCount = entry.TargetPlayerCount
                };
            }
        }

        public bool LeaveQueue(string queueId, string token)
        {
            if (string.IsNullOrWhiteSpace(queueId) || string.IsNullOrWhiteSpace(token))
                return false;

            lock (_gate)
            {
                if (!_entries.TryGetValue(queueId, out var entry))
                    return false;
                if (!string.Equals(entry.Token, token, StringComparison.Ordinal))
                    return false;

                return _entries.Remove(queueId);
            }
        }

        public int WaitingPlayerCount
        {
            get
            {
                lock (_gate)
                {
                    PruneStaleUnsafe();
                    int count = 0;
                    foreach (var e in _entries.Values)
                        if (!e.Matched) count++;
                    return count;
                }
            }
        }

        private void TryFormMatchUnsafe(int targetCount, GameConfig config)
        {
            var waiting = _entries.Values
                .Where(e => !e.Matched && e.TargetPlayerCount == targetCount)
                .OrderBy(e => e.LastSeenUtc)
                .ToList();

            if (waiting.Count < targetCount) return;

            var matched = waiting.Take(targetCount).ToList();
            var room = _roomManager.CreateRoom(isPrivate: false, config);

            for (int i = 0; i < matched.Count; i++)
            {
                var seat = room.AddSeat(matched[i].PlayerName, isHost: i == 0, fixedToken: matched[i].Token);
                matched[i].Matched = true;
                matched[i].MatchedRoomCode = room.RoomCode;
                matched[i].MatchedPlayerId = seat.PlayerId;
                matched[i].LastSeenUtc = DateTime.UtcNow;
            }

            room.StartGame(requesterPlayerId: 0, requireHost: false);
        }

        private int CountWaitingUnsafe(int targetCount)
        {
            int count = 0;
            foreach (var e in _entries.Values)
                if (!e.Matched && e.TargetPlayerCount == targetCount) count++;
            return count;
        }

        private void PruneStaleUnsafe()
        {
            var cutoff = DateTime.UtcNow - StaleEntryTimeout;
            var toRemove = new List<string>();
            foreach (var kvp in _entries)
            {
                if (!kvp.Value.Matched && kvp.Value.LastSeenUtc < cutoff)
                    toRemove.Add(kvp.Key);
            }
            for (int i = 0; i < toRemove.Count; i++)
                _entries.Remove(toRemove[i]);
        }
    }
}

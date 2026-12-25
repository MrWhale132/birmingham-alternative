using System;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using BrassEngine.Core;

namespace BrassServer.Services
{
    public sealed class RoomManager
    {
        private const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"; // Excludes 0/O/1/I
        private readonly ConcurrentDictionary<string, GameRoom> _rooms =
            new ConcurrentDictionary<string, GameRoom>(StringComparer.OrdinalIgnoreCase);

        public GameRoom CreateRoom(bool isPrivate, GameConfig config = null)
        {
            config ??= DefaultBrassConfig.Create();

            for (int attempt = 0; attempt < 50; attempt++)
            {
                string code = GenerateRoomCode(4);
                var room = new GameRoom(code, config, isPrivate);
                if (_rooms.TryAdd(code, room))
                    return room;
            }

            // Fallback to 6-character code under high load
            string longCode = GenerateRoomCode(6);
            var fallbackRoom = new GameRoom(longCode, config, isPrivate);
            _rooms[longCode] = fallbackRoom;
            return fallbackRoom;
        }

        public GameRoom GetRoom(string roomCode)
        {
            if (string.IsNullOrWhiteSpace(roomCode)) return null;
            _rooms.TryGetValue(roomCode.Trim().ToUpperInvariant(), out var room);
            return room;
        }

        public int ActiveRoomCount => _rooms.Count;

        public int CleanupStaleRooms(TimeSpan maxIdle)
        {
            int removed = 0;
            var cutoff = DateTime.UtcNow - maxIdle;
            foreach (var kvp in _rooms)
            {
                if (kvp.Value.LastActivityUtc < cutoff)
                {
                    if (_rooms.TryRemove(kvp.Key, out _))
                        removed++;
                }
            }
            return removed;
        }

        private static string GenerateRoomCode(int length)
        {
            Span<char> chars = stackalloc char[length];
            Span<byte> bytes = stackalloc byte[length];
            RandomNumberGenerator.Fill(bytes);
            for (int i = 0; i < length; i++)
                chars[i] = CodeAlphabet[bytes[i] % CodeAlphabet.Length];
            return new string(chars);
        }
    }
}

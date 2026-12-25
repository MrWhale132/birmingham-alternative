using System.Text.Json;
using BrassEngine.Core;
using BrassServer.Protocol;
using BrassServer.Services;
using Xunit;

namespace BrassServer.Tests
{
    public class MatchmakingAndRoomTests
    {
        [Fact]
        public void QuickMatch_TwoPlayers_MatchesAndStartsGame()
        {
            var rooms = new RoomManager();
            var mm = new MatchmakingService(rooms);

            var alice = mm.JoinQueue("Alice", 2);
            Assert.Equal("waiting", alice.Status);
            Assert.Equal(1, alice.WaitingCount);

            var bob = mm.JoinQueue("Bob", 2);
            Assert.Equal("matched", bob.Status);
            Assert.False(string.IsNullOrEmpty(bob.RoomCode));

            var aliceStatus = mm.GetStatus(alice.QueueId, alice.Token);
            Assert.Equal("matched", aliceStatus.Status);
            Assert.Equal(bob.RoomCode, aliceStatus.RoomCode);
            Assert.NotEqual(aliceStatus.PlayerId, bob.PlayerId);

            var room = rooms.GetRoom(bob.RoomCode);
            Assert.NotNull(room);
            Assert.True(room.IsStarted());

            var aliceView = room.BuildStateResponse(aliceStatus.PlayerId, 0, out bool unchanged);
            Assert.False(unchanged);
            Assert.NotNull(aliceView.View);
            Assert.Equal(aliceStatus.PlayerId, aliceView.View.ViewerPlayerId);

            // Polling with the same version should report unchanged (204 No Content on HTTP)
            var same = room.BuildStateResponse(aliceStatus.PlayerId, aliceView.Version, out bool isUnchanged);
            Assert.True(isUnchanged);
            Assert.Null(same);
        }

        [Fact]
        public void PrivateRoom_CreateJoinStart_AndSanitizesHands()
        {
            var rooms = new RoomManager();
            var room = rooms.CreateRoom(isPrivate: true);
            var host = room.AddSeat("Host", isHost: true);
            var guest = room.AddSeat("Guest", isHost: false);

            // Guest cannot start the game
            var denied = room.StartGame(guest.PlayerId, seed: 42, requireHost: true);
            Assert.False(denied.Success);

            // Host starts the game
            var started = room.StartGame(host.PlayerId, seed: 42, requireHost: true);
            Assert.True(started.Success);

            var hostState = room.BuildStateResponse(host.PlayerId, 0, out _);
            var guestState = room.BuildStateResponse(guest.PlayerId, 0, out _);

            Assert.Equal(host.PlayerId, hostState.View.ViewerPlayerId);
            Assert.Equal(guest.PlayerId, guestState.View.ViewerPlayerId);
            Assert.NotEmpty(hostState.View.MyHand);
            Assert.NotEmpty(guestState.View.MyHand);

            // Hands must be distinct (no leakage of opponent cards)
            Assert.NotEqual(hostState.View.MyHand[0].CardId, guestState.View.MyHand[0].CardId);

            // Wrong token fails auth
            Assert.Null(room.Authenticate("wrong-token"));
            Assert.Equal(host.PlayerId, room.Authenticate(host.Token).PlayerId);
        }

        [Fact]
        public void JsonSerialization_UsesPascalCaseAndIntegerEnums()
        {
            var rooms = new RoomManager();
            var room = rooms.CreateRoom(isPrivate: true);
            var host = room.AddSeat("Alice", isHost: true);
            room.AddSeat("Bob", isHost: false);
            room.StartGame(host.PlayerId, seed: 99, requireHost: true);

            var state = room.BuildStateResponse(host.PlayerId, 0, out _);
            string json = JsonSerializer.Serialize(state, BrassJson.Options);

            Assert.Contains("\"Version\":", json);
            Assert.Contains("\"RoomCode\":", json);
            Assert.Contains("\"MyHand\":", json);
            Assert.Contains("\"Phase\":1", json); // GamePhase.Active = 1 (integer enum for JsonUtility)

            // Verify Pass action round-trips cleanly
            var passAction = new PlayerAction
            {
                Type = ActionType.Pass,
                CardId = state.View.MyHand[0].CardId
            };
            string actionJson = JsonSerializer.Serialize(passAction, BrassJson.Options);
            var parsed = JsonSerializer.Deserialize<PlayerAction>(actionJson, BrassJson.Options);
            Assert.Equal(ActionType.Pass, parsed.Type);
            Assert.Equal(passAction.CardId, parsed.CardId);

            // Ensure current player can submit action and version increments
            int beforeVersion = state.Version;
            int activePlayer = state.View.CurrentPlayerId;
            var activeState = room.BuildStateResponse(activePlayer, 0, out _);
            var res = room.ApplyAction(activePlayer, new PlayerAction
            {
                Type = ActionType.Pass,
                CardId = activeState.View.MyHand[0].CardId
            });
            Assert.True(res.Success);
            Assert.Equal(beforeVersion + 1, res.Version);
        }
    }
}

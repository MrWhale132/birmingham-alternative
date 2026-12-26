using System;
using System.Collections;
using System.Text;
using BrassEngine.Core;
using UnityEngine;
using UnityEngine.Networking;

namespace BrassEngine.Networking
{
    /// <summary>
    /// Stateless REST + short-polling client for BrassServer.
    /// Uses UnityWebRequest so the exact same code works in Unity Editor and WebGL without any .jslib bridge.
    /// </summary>
    public class RestGameClient : MonoBehaviour
    {
        private const string PrefServerUrl = "brass_rest_server_url";
        private const string PrefRoomCode = "brass_rest_room_code";
        private const string PrefPlayerId = "brass_rest_player_id";
        private const string PrefToken = "brass_rest_token";
        private const string PrefIsHost = "brass_rest_is_host";

        public const string LocalServerUrl = "http://localhost:5000";
        public const string ProdServerUrl = "https://birmingham-alternative.fly.dev";

        /// <summary>
        /// Automatically picks local server in the Unity Editor, development builds,
        /// or WebGL hosted on localhost/127.0.0.1; uses production Fly.io server otherwise.
        /// </summary>
        public static string DefaultServerUrl
        {
            get
            {
#if UNITY_EDITOR
                return LocalServerUrl;
#else
                if (Debug.isDebugBuild)
                    return LocalServerUrl;

                string url = Application.absoluteURL;
                if (!string.IsNullOrEmpty(url))
                {
                    if (url.StartsWith("http://localhost", StringComparison.OrdinalIgnoreCase) ||
                        url.StartsWith("https://localhost", StringComparison.OrdinalIgnoreCase) ||
                        url.StartsWith("http://127.0.0.1", StringComparison.OrdinalIgnoreCase) ||
                        url.StartsWith("https://127.0.0.1", StringComparison.OrdinalIgnoreCase))
                    {
                        return LocalServerUrl;
                    }
                }

                return ProdServerUrl;
#endif
            }
        }

        private const float PollIntervalSeconds = 1.5f;

        private string _serverUrl;
        private string _queueId;
        private string _token;
        private string _roomCode;
        private int _playerId = -1;
        private bool _isHost;
        private int _lastVersion;
        private bool _isQueueing;
        private bool _isInRoom;
        private bool _isPollingState;
        private bool _isPollingQueue;

        public bool IsQueueing => _isQueueing;
        public bool IsInRoom => _isInRoom;
        public bool IsHost => _isHost;
        public string RoomCode => _roomCode;
        public int PlayerId => _playerId;

        public bool HasSavedSession =>
            !string.IsNullOrEmpty(PlayerPrefs.GetString(PrefRoomCode, "")) &&
            !string.IsNullOrEmpty(PlayerPrefs.GetString(PrefToken, ""));

        public string SavedRoomCode => PlayerPrefs.GetString(PrefRoomCode, "");
        public string SavedServerUrl => PlayerPrefs.GetString(PrefServerUrl, DefaultServerUrl);

        public event Action<string> OnStatus;
        public event Action<string> OnError;
        public event Action<LobbyUpdateMsg> OnLobbyUpdated;
        public event Action<GameConfig, PlayerViewState> OnGameStarted;
        public event Action<PlayerViewState> OnStateUpdated;

        private void Awake()
        {
            if (string.IsNullOrEmpty(_serverUrl))
                _serverUrl = DefaultServerUrl;
        }

        private void OnDisable()
        {
            StopAllCoroutines();
            _isPollingState = false;
            _isPollingQueue = false;
        }

        public void JoinQuickMatch(string serverUrl, string playerName, int playerCount)
        {
            LeaveCurrentSession(clearSaved: false);
            _serverUrl = NormalizeUrl(serverUrl);
            var payload = JsonUtility.ToJson(new RestQueueJoinRequest
            {
                PlayerName = playerName,
                PlayerCount = playerCount
            });

            OnStatus?.Invoke($"Searching for a {playerCount}-player match...");
            StartCoroutine(PostJson($"{_serverUrl}/api/queue/join", payload, null, (code, body) =>
            {
                if (code < 200 || code >= 300)
                {
                    OnError?.Invoke(ExtractError(body, $"Queue failed ({code})."));
                    return;
                }

                var res = JsonUtility.FromJson<RestQueueJoinResponse>(body);
                if (res == null)
                {
                    OnError?.Invoke("Invalid matchmaking response.");
                    return;
                }

                _queueId = res.QueueId;
                _token = res.Token;

                if (res.Status == "matched")
                {
                    EnterRoomSession(res.RoomCode, res.PlayerId, res.Token, isHost: res.PlayerId == 0);
                }
                else
                {
                    _isQueueing = true;
                    OnStatus?.Invoke($"In queue ({res.WaitingCount}/{res.TargetPlayerCount})...");
                    StartQueuePolling();
                }
            }));
        }

        public void LeaveQueue()
        {
            if (!_isQueueing || string.IsNullOrEmpty(_queueId))
            {
                _isQueueing = false;
                return;
            }

            string queueId = _queueId;
            string token = _token;
            _isQueueing = false;
            _isPollingQueue = false;
            _queueId = null;

            StartCoroutine(PostJson($"{_serverUrl}/api/queue/{queueId}/leave", "{}", token, (_, __) =>
            {
                OnStatus?.Invoke("Left matchmaking queue.");
            }));
        }

        public void CreatePrivateRoom(string serverUrl, string playerName)
        {
            LeaveCurrentSession(clearSaved: false);
            _serverUrl = NormalizeUrl(serverUrl);
            var payload = JsonUtility.ToJson(new RestCreateRoomRequest { PlayerName = playerName });

            OnStatus?.Invoke("Creating private room...");
            StartCoroutine(PostJson($"{_serverUrl}/api/rooms", payload, null, (code, body) =>
            {
                if (code < 200 || code >= 300)
                {
                    OnError?.Invoke(ExtractError(body, $"Failed to create room ({code})."));
                    return;
                }

                var res = JsonUtility.FromJson<RestRoomSessionResponse>(body);
                if (res == null)
                {
                    OnError?.Invoke("Invalid room response.");
                    return;
                }

                EnterRoomSession(res.RoomCode, res.PlayerId, res.Token, res.IsHost);
            }));
        }

        public void JoinPrivateRoom(string serverUrl, string playerName, string roomCode)
        {
            if (string.IsNullOrWhiteSpace(roomCode))
            {
                OnError?.Invoke("Enter a room code first.");
                return;
            }

            LeaveCurrentSession(clearSaved: false);
            _serverUrl = NormalizeUrl(serverUrl);
            string normalizedCode = roomCode.Trim().ToUpperInvariant();
            var payload = JsonUtility.ToJson(new RestJoinRoomRequest { PlayerName = playerName });

            OnStatus?.Invoke($"Joining room {normalizedCode}...");
            StartCoroutine(PostJson($"{_serverUrl}/api/rooms/{normalizedCode}/join", payload, null, (code, body) =>
            {
                if (code < 200 || code >= 300)
                {
                    OnError?.Invoke(ExtractError(body, $"Failed to join room ({code})."));
                    return;
                }

                var res = JsonUtility.FromJson<RestRoomSessionResponse>(body);
                if (res == null)
                {
                    OnError?.Invoke("Invalid join response.");
                    return;
                }

                EnterRoomSession(res.RoomCode, res.PlayerId, res.Token, res.IsHost);
            }));
        }

        public void ReconnectSavedSession()
        {
            if (!HasSavedSession)
            {
                OnError?.Invoke("No saved online session found.");
                return;
            }

            _serverUrl = NormalizeUrl(PlayerPrefs.GetString(PrefServerUrl, DefaultServerUrl));
            string roomCode = PlayerPrefs.GetString(PrefRoomCode, "");
            int playerId = PlayerPrefs.GetInt(PrefPlayerId, -1);
            string token = PlayerPrefs.GetString(PrefToken, "");
            bool isHost = PlayerPrefs.GetInt(PrefIsHost, 0) == 1;

            OnStatus?.Invoke($"Reconnecting to room {roomCode}...");
            EnterRoomSession(roomCode, playerId, token, isHost);
        }

        public void StartPrivateRoom()
        {
            if (!_isInRoom || !_isHost) return;
            OnStatus?.Invoke("Starting game...");
            StartCoroutine(PostJson($"{_serverUrl}/api/rooms/{_roomCode}/start", "{}", _token, (code, body) =>
            {
                if (code < 200 || code >= 300)
                {
                    OnError?.Invoke(ExtractError(body, $"Failed to start game ({code})."));
                    return;
                }

                var res = JsonUtility.FromJson<RestRoomStateResponse>(body);
                if (res != null) ApplyStateResponse(res);
            }));
        }

        public void SubmitAction(PlayerAction action)
        {
            if (!_isInRoom || string.IsNullOrEmpty(_roomCode)) return;
            var req = new RestSubmitActionRequest { ActionJson = JsonUtility.ToJson(action) };
            var payload = JsonUtility.ToJson(req);

            StartCoroutine(PostJson($"{_serverUrl}/api/rooms/{_roomCode}/action", payload, _token, (code, body) =>
            {
                if (code < 200 || code >= 300)
                {
                    var rejected = TryParseSubmitResponse(body);
                    OnError?.Invoke(rejected != null && !string.IsNullOrEmpty(rejected.Error)
                        ? rejected.Error
                        : ExtractError(body, $"Action failed ({code})."));
                    return;
                }

                var res = TryParseSubmitResponse(body);
                if (res != null && res.Success && res.View != null)
                {
                    _lastVersion = Math.Max(_lastVersion, res.Version);
                    OnStateUpdated?.Invoke(res.View);
                }
            }));
        }

        public void LeaveCurrentSession(bool clearSaved)
        {
            if (_isQueueing) LeaveQueue();
            _isInRoom = false;
            _isPollingState = false;
            _isPollingQueue = false;
            _roomCode = null;
            _playerId = -1;
            _isHost = false;
            _lastVersion = 0;

            if (clearSaved)
            {
                PlayerPrefs.DeleteKey(PrefRoomCode);
                PlayerPrefs.DeleteKey(PrefPlayerId);
                PlayerPrefs.DeleteKey(PrefToken);
                PlayerPrefs.DeleteKey(PrefIsHost);
                PlayerPrefs.Save();
            }
        }

        private void EnterRoomSession(string roomCode, int playerId, string token, bool isHost)
        {
            _isQueueing = false;
            _isPollingQueue = false;
            _queueId = null;

            _roomCode = roomCode;
            _playerId = playerId;
            _token = token;
            _isHost = isHost;
            _lastVersion = 0;
            _isInRoom = true;

            PlayerPrefs.SetString(PrefServerUrl, _serverUrl);
            PlayerPrefs.SetString(PrefRoomCode, _roomCode);
            PlayerPrefs.SetInt(PrefPlayerId, _playerId);
            PlayerPrefs.SetString(PrefToken, _token);
            PlayerPrefs.SetInt(PrefIsHost, _isHost ? 1 : 0);
            PlayerPrefs.Save();

            OnStatus?.Invoke($"Connected to room {_roomCode} (Seat {_playerId + 1}).");
            StartStatePolling();
        }

        private void StartQueuePolling()
        {
            if (_isPollingQueue) return;
            _isPollingQueue = true;
            StartCoroutine(QueuePollLoop());
        }

        private IEnumerator QueuePollLoop()
        {
            while (_isQueueing && !string.IsNullOrEmpty(_queueId))
            {
                yield return new WaitForSeconds(PollIntervalSeconds);
                if (!_isQueueing || string.IsNullOrEmpty(_queueId)) break;

                yield return GetJson($"{_serverUrl}/api/queue/{_queueId}", _token, (code, body) =>
                {
                    if (code == 404)
                    {
                        _isQueueing = false;
                        OnError?.Invoke("Queue ticket expired. Please search again.");
                        return;
                    }
                    if (code < 200 || code >= 300) return;

                    var status = JsonUtility.FromJson<RestQueueStatusResponse>(body);
                    if (status == null) return;

                    if (status.Status == "matched")
                    {
                        EnterRoomSession(status.RoomCode, status.PlayerId, status.Token, isHost: status.PlayerId == 0);
                    }
                    else
                    {
                        OnStatus?.Invoke($"In queue ({status.WaitingCount}/{status.TargetPlayerCount})...");
                    }
                });
            }
            _isPollingQueue = false;
        }

        private void StartStatePolling()
        {
            if (_isPollingState) return;
            _isPollingState = true;
            StartCoroutine(StatePollLoop());
        }

        private IEnumerator StatePollLoop()
        {
            bool firstPoll = true;
            while (_isInRoom && !string.IsNullOrEmpty(_roomCode))
            {
                if (!firstPoll)
                    yield return new WaitForSeconds(PollIntervalSeconds);
                firstPoll = false;

                if (!_isInRoom || string.IsNullOrEmpty(_roomCode)) break;

                string url = $"{_serverUrl}/api/rooms/{_roomCode}/state?sinceVersion={_lastVersion}";
                yield return GetJson(url, _token, (code, body) =>
                {
                    if (code == 204) return; // Unchanged
                    if (code == 401 || code == 404)
                    {
                        OnError?.Invoke(ExtractError(body, $"Session ended ({code})."));
                        LeaveCurrentSession(clearSaved: true);
                        return;
                    }
                    if (code < 200 || code >= 300) return;

                    var state = JsonUtility.FromJson<RestRoomStateResponse>(body);
                    if (state != null) ApplyStateResponse(state);
                });
            }
            _isPollingState = false;
        }

        private void ApplyStateResponse(RestRoomStateResponse res)
        {
            bool wasBeforeStart = _lastVersion == 0;
            _lastVersion = Math.Max(_lastVersion, res.Version);

            if (res.Lobby != null)
            {
                var lobby = new LobbyUpdateMsg { RoomCode = res.Lobby.RoomCode };
                for (int i = 0; i < res.Lobby.Players.Count; i++)
                {
                    var p = res.Lobby.Players[i];
                    lobby.Players.Add(new LobbyPlayerInfo
                    {
                        PlayerId = p.PlayerId,
                        PeerId = p.PlayerId.ToString(),
                        Name = p.Name,
                        IsHost = p.IsHost
                    });
                }
                OnLobbyUpdated?.Invoke(lobby);
            }

            if (res.GameStarted && res.View != null && res.View.Phase != GamePhase.Lobby)
            {
                if (wasBeforeStart || !string.IsNullOrEmpty(res.ConfigJson))
                {
                    var cfg = !string.IsNullOrEmpty(res.ConfigJson)
                        ? JsonUtility.FromJson<GameConfig>(res.ConfigJson)
                        : null;
                    if (cfg != null)
                    {
                        OnGameStarted?.Invoke(cfg, res.View);
                        return;
                    }
                }
                OnStateUpdated?.Invoke(res.View);
            }
        }

        private static string NormalizeUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return DefaultServerUrl;
            return url.Trim().TrimEnd('/');
        }

        private static RestSubmitActionResponse TryParseSubmitResponse(string body)
        {
            if (string.IsNullOrWhiteSpace(body)) return null;
            try { return JsonUtility.FromJson<RestSubmitActionResponse>(body); }
            catch { return null; }
        }

        private static string ExtractError(string body, string fallback)
        {
            if (string.IsNullOrWhiteSpace(body)) return fallback;
            try
            {
                var err = JsonUtility.FromJson<RestErrorResponse>(body);
                return err != null && !string.IsNullOrEmpty(err.Error) ? err.Error : fallback;
            }
            catch
            {
                return fallback;
            }
        }

        private static IEnumerator GetJson(string url, string token, Action<long, string> onDone)
        {
            using (var req = UnityWebRequest.Get(url))
            {
                if (!string.IsNullOrEmpty(token))
                    req.SetRequestHeader("Authorization", "Bearer " + token);

                yield return req.SendWebRequest();
                onDone?.Invoke(req.responseCode, req.downloadHandler != null ? req.downloadHandler.text : "");
            }
        }

        private static IEnumerator PostJson(string url, string jsonBody, string token, Action<long, string> onDone)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(string.IsNullOrEmpty(jsonBody) ? "{}" : jsonBody);
            using (var req = new UnityWebRequest(url, "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(bytes);
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                if (!string.IsNullOrEmpty(token))
                    req.SetRequestHeader("Authorization", "Bearer " + token);

                yield return req.SendWebRequest();
                onDone?.Invoke(req.responseCode, req.downloadHandler != null ? req.downloadHandler.text : "");
            }
        }
    }
}

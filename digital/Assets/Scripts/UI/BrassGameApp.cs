using System;
using System.Collections.Generic;
using BrassEngine.Core;
using BrassEngine.Networking;
using UnityEngine;

namespace BrassEngine.UI
{
    /// <summary>
    /// Self-bootstrapping UI and session controller so the project runs immediately in Unity Editor or WebGL.
    /// Uses IMGUI for zero-prefab portability; can be replaced or extended with uGUI/UI Toolkit screens.
    /// </summary>
    public class BrassGameApp : MonoBehaviour
    {
        private GameConfig _config;
        private HostGameController _host;
        private ClientGameController _client;
        private PlayerViewState _view;
        private LobbyUpdateMsg _lobby;

        // Lobby UI state
        private string _playerName = "Player 1";
        private string _roomCode = "4821";
        private string _serverUrl = RestGameClient.DefaultServerUrl;
        private int _matchmakingPlayerCount = 2;
        private string _statusMessage = "Ready. Find a match, create/join a room, or test locally.";
        private bool _isHostMode;
        private bool _isRestMode;
        private RestGameClient _restClient;

        // Local 2-player test mode (uses LocalLoopbackTransport in Editor)
        private ClientGameController _localSecondClient;
        private bool _isLocalHotseat;

        // Turn interaction state
        private string _selectedCardId;
        private ActionType _pendingAction = ActionType.Build;
        private string _selectedIndustryToBuild = DefaultBrassConfig.CoalMine;
        private string _pendingSellSlotId;
        private Vector2 _logScroll;
        private Vector2 _playerBoardScroll;
        private Vector2 _handScroll;
        private int _sidebarTab = 0; // 0 = Player Board, 1 = Players & Log
        private int _inspectedPlayerId = -1;

        // Map zoom & pan state
        private const float MinMapZoom = 0.75f;
        private const float MaxMapZoom = 2.5f;
        private float _mapZoom = 1.0f;
        private Vector2 _mapPan = Vector2.zero;
        private bool _isDraggingMap;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindFirstObjectByType<BrassGameApp>() != null) return;
            var go = new GameObject("BrassNetworkBridge");
            DontDestroyOnLoad(go);
            go.AddComponent<WebGLWebRtcTransport>();
            go.AddComponent<BrassGameApp>();
        }

        private Texture2D _lineTex;

        private void Awake()
        {
            _config = DefaultBrassConfig.Create();
            _lineTex = new Texture2D(1, 1);
            _lineTex.SetPixel(0, 0, Color.white);
            _lineTex.Apply();

            _restClient = GetComponent<RestGameClient>();
            if (_restClient == null) _restClient = gameObject.AddComponent<RestGameClient>();
            _serverUrl = _restClient.SavedServerUrl;
            _restClient.OnStatus += msg => _statusMessage = msg;
            _restClient.OnError += err => _statusMessage = $"Error: {err}";
            _restClient.OnLobbyUpdated += msg =>
            {
                _lobby = msg;
                _roomCode = msg.RoomCode;
            };
            _restClient.OnGameStarted += (cfg, view) =>
            {
                _isRestMode = true;
                _config = cfg;
                _view = view;
                ClearSelection();
            };
            _restClient.OnStateUpdated += view =>
            {
                _view = view;
                ClearSelection();
            };
        }

        private INetworkTransport CreateTransport()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return GetComponent<WebGLWebRtcTransport>();
#else
            return new LocalLoopbackTransport();
#endif
        }

        private void HostRoom()
        {
            _restClient?.LeaveCurrentSession(clearSaved: false);
            _isRestMode = false;
            _isHostMode = true;
            _isLocalHotseat = false;
            var transport = CreateTransport();
            _host = new HostGameController(transport, _config, _roomCode, _playerName);
            _host.OnLobbyChanged += msg => { _lobby = msg; _statusMessage = $"Hosting room {msg.RoomCode} ({msg.Players.Count} players)"; };
            _host.OnHostViewUpdated += view => { _view = view; ClearSelection(); };
            _host.OnLog += log => _statusMessage = log;
            _host.StartHosting();
        }

        private void JoinRoom()
        {
            _restClient?.LeaveCurrentSession(clearSaved: false);
            _isRestMode = false;
            _isHostMode = false;
            _isLocalHotseat = false;
            var transport = CreateTransport();
            _client = new ClientGameController(transport, _playerName);
            _client.OnLobbyUpdated += msg => { _lobby = msg; _statusMessage = $"Joined room {msg.RoomCode}"; };
            _client.OnGameStarted += (cfg, view) => { _config = cfg; _view = view; ClearSelection(); };
            _client.OnStateUpdated += view => { _view = view; ClearSelection(); };
            _client.OnError += err => _statusMessage = $"Error: {err}";
            _client.JoinRoom(_roomCode);
        }

        private void StartLocalTwoPlayerTest()
        {
            _restClient?.LeaveCurrentSession(clearSaved: false);
            _isRestMode = false;
            _isHostMode = true;
            _isLocalHotseat = true;
            var hostTransport = new LocalLoopbackTransport();
            _host = new HostGameController(hostTransport, _config, "LOCAL", "Alice (Host)");
            _host.OnHostViewUpdated += view => { if (_view == null || view.CurrentPlayerId == 0) _view = view; };
            _host.OnLog += log => _statusMessage = log;
            _host.StartHosting();

            var clientTransport = new LocalLoopbackTransport();
            _localSecondClient = new ClientGameController(clientTransport, "Bob (Guest)");
            _localSecondClient.OnGameStarted += (cfg, view) => { if (view.CurrentPlayerId == 1) _view = view; };
            _localSecondClient.OnStateUpdated += view =>
            {
                if (_host.AuthoritativeState.CurrentPlayerId == 1) _view = view;
                else _view = PlayerViewState.FromGameState(_host.AuthoritativeState, 0);
            };
            _localSecondClient.OnError += err => _statusMessage = $"Bob Error: {err}";
            _localSecondClient.JoinRoom("LOCAL");

            _host.StartGame(42);
            _view = PlayerViewState.FromGameState(_host.AuthoritativeState, 0);
        }

        private void SubmitAction(PlayerAction action)
        {
            if (_isRestMode && _restClient != null)
            {
                _restClient.SubmitAction(action);
                return;
            }
            if (_isLocalHotseat && _host != null && _host.AuthoritativeState.CurrentPlayerId == 1)
            {
                _localSecondClient.SubmitAction(action);
                return;
            }
            if (_isHostMode && _host != null) _host.SubmitHostAction(action);
            else if (_client != null) _client.SubmitAction(action);
        }

        private void ClearSelection()
        {
            _selectedCardId = null;
            _pendingSellSlotId = null;
        }

        private void OnGUI()
        {
            GUI.backgroundColor = new Color(0.18f, 0.16f, 0.14f);
            if (_view == null || _view.Phase == GamePhase.Lobby)
            {
                DrawLobby();
            }
            else
            {
                DrawGameBoard();
            }
        }

        private void DrawLobby()
        {
            GUILayout.BeginArea(new Rect(Screen.width * 0.2f, Screen.height * 0.08f, Screen.width * 0.6f, Screen.height * 0.84f), GUI.skin.box);
            GUILayout.Label($"<b>{_config.DisplayName}</b>", new GUIStyle(GUI.skin.label) { richText = true, fontSize = 20 });
            GUILayout.Space(8);

            GUILayout.BeginHorizontal();
            GUILayout.Label("Player Name:", GUILayout.Width(100));
            _playerName = GUILayout.TextField(_playerName);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("Server URL:", GUILayout.Width(100));
            _serverUrl = GUILayout.TextField(_serverUrl);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("Room Code:", GUILayout.Width(100));
            _roomCode = GUILayout.TextField(_roomCode);
            GUILayout.EndHorizontal();

            GUILayout.Space(10);
            GUILayout.Label("<b>Online Matchmaking (REST Server)</b>", new GUIStyle(GUI.skin.label) { richText = true });
            GUILayout.BeginHorizontal();
            GUILayout.Label("Players:", GUILayout.Width(60));
            if (GUILayout.Toggle(_matchmakingPlayerCount == 2, "2P", GUI.skin.button, GUILayout.Width(45))) _matchmakingPlayerCount = 2;
            if (GUILayout.Toggle(_matchmakingPlayerCount == 3, "3P", GUI.skin.button, GUILayout.Width(45))) _matchmakingPlayerCount = 3;
            if (GUILayout.Toggle(_matchmakingPlayerCount == 4, "4P", GUI.skin.button, GUILayout.Width(45))) _matchmakingPlayerCount = 4;

            if (_restClient != null && _restClient.IsQueueing)
            {
                if (GUILayout.Button("Cancel Search", GUILayout.Height(30)))
                    _restClient.LeaveQueue();
            }
            else
            {
                if (GUILayout.Button("Find Match", GUILayout.Height(30)))
                {
                    _isRestMode = true;
                    _isHostMode = false;
                    _isLocalHotseat = false;
                    _restClient.JoinQuickMatch(_serverUrl, _playerName, _matchmakingPlayerCount);
                }
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Create Private Room", GUILayout.Height(32)))
            {
                _isRestMode = true;
                _isHostMode = false;
                _isLocalHotseat = false;
                _restClient.CreatePrivateRoom(_serverUrl, _playerName);
            }
            if (GUILayout.Button("Join Private Room", GUILayout.Height(32)))
            {
                _isRestMode = true;
                _isHostMode = false;
                _isLocalHotseat = false;
                _restClient.JoinPrivateRoom(_serverUrl, _playerName, _roomCode);
            }
            GUILayout.EndHorizontal();

            if (_restClient != null && _restClient.HasSavedSession && !_restClient.IsInRoom && !_restClient.IsQueueing)
            {
                if (GUILayout.Button($"Reconnect to Room {_restClient.SavedRoomCode}", GUILayout.Height(28)))
                {
                    _isRestMode = true;
                    _isHostMode = false;
                    _isLocalHotseat = false;
                    _restClient.ReconnectSavedSession();
                }
            }

            GUILayout.Space(10);
            GUILayout.Label("<b>Local / P2P</b>", new GUIStyle(GUI.skin.label) { richText = true });
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Host Room (WebRTC)", GUILayout.Height(28))) HostRoom();
            if (GUILayout.Button("Join Room (WebRTC)", GUILayout.Height(28))) JoinRoom();
            GUILayout.EndHorizontal();

            if (GUILayout.Button("Quick Local 2-Player Test (Editor/Hotseat)", GUILayout.Height(28)))
                StartLocalTwoPlayerTest();

            GUILayout.Space(8);
            GUILayout.Label(_statusMessage);

            if (_lobby != null)
            {
                GUILayout.Space(8);
                GUILayout.Label($"Lobby {_lobby.RoomCode} ({_lobby.Players.Count}/{_config.MaxPlayers} players):");
                foreach (var p in _lobby.Players)
                {
                    GUILayout.Label($"  [{p.PlayerId}] {p.Name} {(p.IsHost ? "(Host)" : "")}");
                }
                if (_isRestMode && _restClient != null && _restClient.IsInRoom && _restClient.IsHost && _lobby.Players.Count >= _config.MinPlayers)
                {
                    if (GUILayout.Button("Start Online Game", GUILayout.Height(36)))
                        _restClient.StartPrivateRoom();
                }
                else if (!_isRestMode && _isHostMode && _lobby.Players.Count >= _config.MinPlayers)
                {
                    if (GUILayout.Button("Start Game", GUILayout.Height(36)))
                        _host.StartGame();
                }
            }
            GUILayout.EndArea();
        }

        private void DrawGameBoard()
        {
            // Top bar (info + dedicated status line)
            GUILayout.BeginArea(new Rect(10, 10, Screen.width - 20, 52), GUI.skin.box);
            GUILayout.BeginHorizontal();
            var curPlayer = _view.Players.Find(p => p.PlayerId == _view.CurrentPlayerId);
            GUILayout.Label($"Era: {_view.Era} | Round: {_view.Round} | Turn: {(curPlayer != null ? curPlayer.Name : "-")} ({_view.ActionsRemainingThisTurn} left)");
            GUILayout.Label($"Coal: {_view.MarketCoal} (£{_config.Market.GetCoalBuyPrice(_view.MarketCoal)}) | Iron: {_view.MarketIron} (£{_config.Market.GetIronBuyPrice(_view.MarketIron)})");
            GUILayout.EndHorizontal();
            GUILayout.Label($"<b>Status:</b> {_statusMessage}", new GUIStyle(GUI.skin.label) { richText = true });
            GUILayout.EndArea();

            float bodyTop = 68f;
            float bodyHeight = Screen.height - bodyTop - 10f;
            float actionWidth = Mathf.Clamp(Screen.width * 0.19f, 200f, 260f);
            float sideWidth = Mathf.Clamp(Screen.width * 0.25f, 250f, 360f);
            float mapWidth = Mathf.Max(300f, Screen.width - actionWidth - sideWidth - 40f);

            // 1. Left: Map area
            Rect mapRect = new Rect(10, bodyTop, mapWidth, bodyHeight);
            GUI.Box(mapRect, "");
            DrawMapNodesAndLinks(mapRect);

            // 2. Middle: Vertical Actions, Industry & Hand
            Rect actionRect = new Rect(mapRect.xMax + 10, bodyTop, actionWidth, bodyHeight);
            GUILayout.BeginArea(actionRect, GUI.skin.box);
            DrawActionBar();
            GUILayout.EndArea();

            // 3. Right: Tabbed Player Board / Players & Log
            Rect sideRect = new Rect(actionRect.xMax + 10, bodyTop, sideWidth, bodyHeight);
            GUILayout.BeginArea(sideRect, GUI.skin.box);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(_sidebarTab == 0 ? "[Player Board]" : "Player Board")) _sidebarTab = 0;
            if (GUILayout.Button(_sidebarTab == 1 ? "[Players & Log]" : "Players & Log")) _sidebarTab = 1;
            GUILayout.EndHorizontal();

            if (_sidebarTab == 0)
            {
                DrawPlayerBoardTab();
            }
            else
            {
                GUILayout.Label("<b>Players</b>", new GUIStyle(GUI.skin.label) { richText = true });
                foreach (var p in _view.Players)
                {
                    string marker = p.PlayerId == _view.CurrentPlayerId ? "▶ " : "  ";
                    GUILayout.Label($"{marker}{p.Name}: £{p.Money} | Inc £{IncomeTrack.GetIncomeValue(p.IncomeIndex)} | VP {p.VictoryPoints} | Cards {p.HandCount}");
                }
                GUILayout.Space(8);
                GUILayout.Label("<b>Action Log</b>", new GUIStyle(GUI.skin.label) { richText = true });
                _logScroll = GUILayout.BeginScrollView(_logScroll);
                for (int i = Mathf.Max(0, _view.ActionLog.Count - 15); i < _view.ActionLog.Count; i++)
                {
                    GUILayout.Label(_view.ActionLog[i]);
                }
                GUILayout.EndScrollView();
            }
            GUILayout.EndArea();
        }

        private void DrawPlayerBoardTab()
        {
            if (_inspectedPlayerId < 0 || _view.Players.Find(p => p.PlayerId == _inspectedPlayerId) == null)
                _inspectedPlayerId = _view.ViewerPlayerId;

            // Player selector tabs
            GUILayout.BeginHorizontal();
            for (int i = 0; i < _view.Players.Count; i++)
            {
                var p = _view.Players[i];
                string tag = p.PlayerId == _inspectedPlayerId ? $"[{p.Name}]" : p.Name;
                if (GUILayout.Button(tag)) _inspectedPlayerId = p.PlayerId;
            }
            GUILayout.EndHorizontal();

            var target = _view.Players.Find(p => p.PlayerId == _inspectedPlayerId);
            if (target == null) return;

            // Stats header
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label($"<b>{target.Name}</b> {(target.PlayerId == _view.ViewerPlayerId ? "(You)" : "")}", new GUIStyle(GUI.skin.label) { richText = true });
            GUILayout.Label($"Money: £{target.Money} | Income: £{IncomeTrack.GetIncomeValue(target.IncomeIndex)} (idx {target.IncomeIndex})");
            GUILayout.Label($"VP: {target.VictoryPoints} | Loans: {target.LoansTaken} | Spent: £{target.SpentThisRound} | Hand: {target.HandCount}");
            GUILayout.EndVertical();

            // Industry Stacks
            _playerBoardScroll = GUILayout.BeginScrollView(_playerBoardScroll);
            for (int i = 0; i < target.IndustryStacks.Count; i++)
            {
                var stack = target.IndustryStacks[i];
                bool isSelected = _selectedIndustryToBuild == stack.IndustryId;

                Color prevBg = GUI.backgroundColor;
                if (isSelected) GUI.backgroundColor = new Color(0.30f, 0.45f, 0.30f);

                GUILayout.BeginVertical(GUI.skin.box);
                GUI.backgroundColor = prevBg;

                string displayName = stack.IndustryId;
                if (stack.RemainingLevels.Count > 0)
                {
                    var sample = _config.GetIndustryLevel(stack.IndustryId, stack.RemainingLevels[0]);
                    if (sample != null) displayName = sample.DisplayName;
                }

                if (GUILayout.Button($"{(isSelected ? "▶ " : "")}{displayName} ({stack.RemainingLevels.Count} left)"))
                {
                    _selectedIndustryToBuild = stack.IndustryId;
                }

                if (stack.RemainingLevels.Count == 0)
                {
                    GUILayout.Label("  All tiles built or developed.");
                }
                else
                {
                    for (int t = 0; t < stack.RemainingLevels.Count; t++)
                    {
                        int lvl = stack.RemainingLevels[t];
                        var cfg = _config.GetIndustryLevel(stack.IndustryId, lvl);
                        if (cfg == null) continue;

                        string nextTag = t == 0 ? "NEXT ▶ " : "       ";
                        string resCost = $"{cfg.CoalCost}C {cfg.IronCost}I";
                        string eraTag = cfg.AllowedInCanalEra && cfg.AllowedInRailEra ? "C/R"
                            : (cfg.AllowedInCanalEra ? "Canal" : "Rail");
                        GUILayout.Label($"{nextTag}L{lvl} | £{cfg.Cost} | {resCost} | +{cfg.IncomeSteps}inc | {cfg.VictoryPoints}VP | Lnk:{cfg.LinkVictoryPoints} | [{eraTag}]");
                    }
                }
                GUILayout.EndVertical();
            }
            GUILayout.EndScrollView();
        }

        private void HandleMapInput(Rect mapRect)
        {
            Event e = Event.current;
            if (e == null) return;

            if (e.type == EventType.ScrollWheel && mapRect.Contains(e.mousePosition))
            {
                float oldZoom = _mapZoom;
                float newZoom = Mathf.Clamp(_mapZoom - e.delta.y * 0.08f, MinMapZoom, MaxMapZoom);
                if (!Mathf.Approximately(newZoom, oldZoom))
                {
                    Vector2 mapCenter = mapRect.center;
                    Vector2 worldUnderCursor = (e.mousePosition - mapCenter - _mapPan) / oldZoom;
                    _mapZoom = newZoom;
                    _mapPan = e.mousePosition - mapCenter - worldUnderCursor * _mapZoom;
                    ClampMapPan(mapRect);
                }
                e.Use();
            }
            else if (e.type == EventType.MouseDown && mapRect.Contains(e.mousePosition))
            {
                if (e.button == 0 || e.button == 1 || e.button == 2)
                {
                    _isDraggingMap = true;
                }
            }
            else if (e.type == EventType.MouseDrag && _isDraggingMap)
            {
                _mapPan += e.delta;
                ClampMapPan(mapRect);
                e.Use();
            }
            else if (e.type == EventType.MouseUp)
            {
                _isDraggingMap = false;
            }
        }

        private void ClampMapPan(Rect mapRect)
        {
            float extraX = Mathf.Max(0f, (mapRect.width * _mapZoom - mapRect.width) * 0.5f) + 60f;
            float extraY = Mathf.Max(0f, (mapRect.height * _mapZoom - mapRect.height) * 0.5f) + 60f;
            _mapPan.x = Mathf.Clamp(_mapPan.x, -extraX, extraX);
            _mapPan.y = Mathf.Clamp(_mapPan.y, -extraY, extraY);
        }

        private Vector2 ToMapLocal(Rect mapRect, float normX, float normY)
        {
            Vector2 localCenter = new Vector2(mapRect.width * 0.5f, mapRect.height * 0.5f);
            return localCenter + _mapPan + new Vector2((normX - 0.5f) * mapRect.width * _mapZoom, (normY - 0.5f) * mapRect.height * _mapZoom);
        }

        private void DrawMapNodesAndLinks(Rect mapRect)
        {
            HandleMapInput(mapRect);
            ClampMapPan(mapRect);

            GUI.BeginGroup(mapRect);

            // 1. Draw link lines first (underneath nodes)
            for (int i = 0; i < _config.Links.Count; i++)
            {
                var linkCfg = _config.Links[i];
                var linkState = _view.Links.Find(l => l.LinkId == linkCfg.LinkId);
                var nodeA = _config.GetNode(linkCfg.NodeA);
                var nodeB = _config.GetNode(linkCfg.NodeB);
                if (nodeA == null || nodeB == null) continue;

                Vector2 pA = ToMapLocal(mapRect, nodeA.X, nodeA.Y);
                Vector2 pB = ToMapLocal(mapRect, nodeB.X, nodeB.Y);

                Color lineColor = GetUnbuiltLinkColor(linkCfg);
                float width = 2f;
                if (linkState != null && linkState.IsBuilt)
                {
                    lineColor = GetPlayerColor(linkState.OwnerPlayerId);
                    width = 4f;
                }
                else if (_pendingAction == ActionType.Network && IsLinkAllowedInCurrentEra(linkCfg))
                {
                    lineColor = new Color(0.95f, 0.8f, 0.25f, 0.9f);
                    width = 3f;
                }

                DrawLine(pA, pB, lineColor, width);
            }

            // 2. Draw city & merchant nodes
            for (int i = 0; i < _config.Nodes.Count; i++)
            {
                var node = _config.Nodes[i];
                Vector2 pos = ToMapLocal(mapRect, node.X, node.Y);
                float nx = pos.x;
                float ny = pos.y;

                var merchantPort = node.IsMerchant
                    ? _view.MerchantPorts.Find(mp => mp.NodeId == node.NodeId)
                    : null;
                var merchantTiles = node.IsMerchant
                    ? _view.MerchantTiles.FindAll(mt => mt.NodeId == node.NodeId)
                    : null;

                bool awaitingBeerSource = _pendingAction == ActionType.Sell && !string.IsNullOrEmpty(_pendingSellSlotId);
                float boxW = node.IsMerchant ? 175 : 145;
                float boxH = node.IsMerchant
                    ? 46 + (merchantTiles != null ? merchantTiles.Count * 20 : 0) + (awaitingBeerSource && merchantPort != null && merchantPort.BeerCount > 0 ? 22 : 0)
                    : 24 + node.Slots.Count * 22;
                Rect nodeRect = new Rect(nx - boxW * 0.5f, ny - boxH * 0.5f, boxW, boxH);

                GUILayout.BeginArea(nodeRect, GUI.skin.box);
                GUILayout.Label(node.IsMerchant ? $"⚓ {node.Name} [Lnk:{node.MerchantLinkVp}]" : node.Name);

                if (node.IsMerchant && merchantPort != null)
                {
                    string rewardText = FormatMerchantReward(merchantPort.RewardType, merchantPort.RewardAmount);
                    GUILayout.Label($"  🍺x{merchantPort.BeerCount} | Bonus: {rewardText}", GUILayout.Height(18));
                    if (awaitingBeerSource && merchantPort.BeerCount > 0)
                    {
                        Color prevBg = GUI.backgroundColor;
                        GUI.backgroundColor = new Color(0.95f, 0.8f, 0.25f);
                        if (GUILayout.Button("Use Port 🍺", GUILayout.Height(18)))
                        {
                            SubmitAction(new PlayerAction
                            {
                                Type = ActionType.Sell,
                                CardId = _selectedCardId,
                                SellSlotIds = new List<string> { _pendingSellSlotId },
                                BeerSourcePortNodeId = node.NodeId
                            });
                            _pendingSellSlotId = null;
                        }
                        GUI.backgroundColor = prevBg;
                    }
                }

                if (node.IsMerchant && merchantTiles != null)
                {
                    for (int m = 0; m < merchantTiles.Count; m++)
                    {
                        var mt = merchantTiles[m];
                        string accepted = mt.IsEmpty ? "(empty)" : string.Join(", ", mt.AcceptedIndustries);
                        GUILayout.Label($"  Tile {m + 1}: {accepted}", GUILayout.Height(18));
                    }
                }
                for (int s = 0; s < node.Slots.Count; s++)
                {
                    var slotCfg = node.Slots[s];
                    var slotState = _view.Slots.Find(sl => sl.SlotId == slotCfg.SlotId);
                    string slotText = (slotState != null && slotState.HasTile)
                        ? $"P{slotState.Tile.OwnerPlayerId} {slotState.Tile.IndustryId} L{slotState.Tile.Level}{(slotState.Tile.IsFlipped ? "★" : $"({slotState.Tile.RemainingResource})")}"
                        : string.Join("/", slotCfg.AllowedIndustries);

                    bool isSelectableBeer = awaitingBeerSource && slotState != null && slotState.HasTile && !slotState.Tile.IsFlipped && slotState.Tile.RemainingResource > 0;
                    if (isSelectableBeer)
                    {
                        var beerCfg = _config.GetIndustryLevel(slotState.Tile.IndustryId, slotState.Tile.Level);
                        isSelectableBeer = beerCfg != null && beerCfg.ProducesResource == ResourceType.Beer;
                    }

                    Color prevSlotBg = GUI.backgroundColor;
                    if (isSelectableBeer) GUI.backgroundColor = new Color(0.95f, 0.8f, 0.25f);
                    else if (awaitingBeerSource && _pendingSellSlotId == slotCfg.SlotId) GUI.backgroundColor = new Color(0.35f, 0.75f, 0.45f);

                    if (GUILayout.Button(isSelectableBeer ? $"🍺 {slotText}" : slotText, GUILayout.Height(18)))
                    {
                        if (string.IsNullOrEmpty(_selectedCardId))
                        {
                            _statusMessage = "Select a card from your hand first!";
                        }
                        else if (_pendingAction == ActionType.Build)
                        {
                            SubmitAction(new PlayerAction
                            {
                                Type = ActionType.Build,
                                CardId = _selectedCardId,
                                SlotId = slotCfg.SlotId,
                                IndustryId = _selectedIndustryToBuild
                            });
                        }
                        else if (_pendingAction == ActionType.Sell)
                        {
                            if (string.IsNullOrEmpty(_pendingSellSlotId))
                            {
                                if (slotState == null || !slotState.HasTile || slotState.Tile.OwnerPlayerId != _view.ViewerPlayerId || slotState.Tile.IsFlipped)
                                {
                                    _statusMessage = "Select one of your unflipped sellable industry tiles first.";
                                }
                                else
                                {
                                    var sellCfg = _config.GetIndustryLevel(slotState.Tile.IndustryId, slotState.Tile.Level);
                                    if (sellCfg != null && !sellCfg.CanSell)
                                    {
                                        _statusMessage = $"{sellCfg.DisplayName} cannot be sold.";
                                    }
                                    else if (sellCfg != null && sellCfg.SellBeerCost == 0)
                                    {
                                        SubmitAction(new PlayerAction
                                        {
                                            Type = ActionType.Sell,
                                            CardId = _selectedCardId,
                                            SellSlotIds = new List<string> { slotCfg.SlotId }
                                        });
                                    }
                                    else
                                    {
                                        _pendingSellSlotId = slotCfg.SlotId;
                                        _statusMessage = "Step 2: Click a Beer source on the map (your Brewery anywhere, or connected Brewery / Port 🍺).";
                                    }
                                }
                            }
                            else
                            {
                                SubmitAction(new PlayerAction
                                {
                                    Type = ActionType.Sell,
                                    CardId = _selectedCardId,
                                    SellSlotIds = new List<string> { _pendingSellSlotId },
                                    BeerSourceSlotId = slotCfg.SlotId
                                });
                                _pendingSellSlotId = null;
                            }
                        }
                        else
                        {
                            _statusMessage = $"Current action is {_pendingAction}. Click a link for Network, or switch to Build/Sell.";
                        }
                    }
                    GUI.backgroundColor = prevSlotBg;
                }
                GUILayout.EndArea();
            }

            // 3. Draw clickable link buttons on top of nodes so they are never occluded
            for (int i = 0; i < _config.Links.Count; i++)
            {
                var linkCfg = _config.Links[i];
                var linkState = _view.Links.Find(l => l.LinkId == linkCfg.LinkId);
                var nodeA = _config.GetNode(linkCfg.NodeA);
                var nodeB = _config.GetNode(linkCfg.NodeB);
                if (nodeA == null || nodeB == null) continue;

                Vector2 mid = ToMapLocal(mapRect, (nodeA.X + nodeB.X) * 0.5f, (nodeA.Y + nodeB.Y) * 0.5f);
                float mx = mid.x;
                float my = mid.y;

                bool isBuilt = linkState != null && linkState.IsBuilt;
                bool allowedNow = IsLinkAllowedInCurrentEra(linkCfg);
                string eraShort = linkCfg.AllowedEras == LinkEraMask.CanalOnly ? "C"
                    : (linkCfg.AllowedEras == LinkEraMask.RailOnly ? "R" : "C/R");
                string label = isBuilt
                    ? $"P{linkState.OwnerPlayerId}:{linkState.EraBuilt}"
                    : (!allowedNow ? $"({eraShort})"
                    : (_pendingAction == ActionType.Network ? (_view.Era == Era.Canal ? "+Canal" : "+Rail") : eraShort));
                float btnW = isBuilt ? 64 : (_pendingAction == ActionType.Network && allowedNow ? 54 : 34);

                Color prevBg = GUI.backgroundColor;
                if (!isBuilt && _pendingAction == ActionType.Network && allowedNow)
                    GUI.backgroundColor = new Color(0.95f, 0.8f, 0.25f);
                else if (!isBuilt && !allowedNow)
                    GUI.backgroundColor = new Color(0.25f, 0.25f, 0.25f, 0.6f);

                if (GUI.Button(new Rect(mx - btnW * 0.5f, my - 11, btnW, 22), label))
                {
                    if (_pendingAction != ActionType.Network)
                    {
                        _pendingAction = ActionType.Network;
                        _statusMessage = string.IsNullOrEmpty(_selectedCardId)
                            ? "Network mode selected. Now select a card from your hand and click a link."
                            : "Network mode selected. Click the link again to build it.";
                    }
                    else if (string.IsNullOrEmpty(_selectedCardId))
                    {
                        _statusMessage = "Select a card from your hand first, then click a link to build!";
                    }
                    else
                    {
                        SubmitAction(new PlayerAction { Type = ActionType.Network, CardId = _selectedCardId, LinkId = linkCfg.LinkId });
                    }
                }
                GUI.backgroundColor = prevBg;
            }

            // 4. Zoom HUD in top-left of map window
            GUILayout.BeginArea(new Rect(8, 8, 215, 28));
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("-", GUILayout.Width(26)))
            {
                _mapZoom = Mathf.Clamp(_mapZoom - 0.2f, MinMapZoom, MaxMapZoom);
                ClampMapPan(mapRect);
            }
            GUILayout.Label($"Zoom: {Mathf.RoundToInt(_mapZoom * 100f)}%", GUILayout.Width(76));
            if (GUILayout.Button("+", GUILayout.Width(26)))
            {
                _mapZoom = Mathf.Clamp(_mapZoom + 0.2f, MinMapZoom, MaxMapZoom);
                ClampMapPan(mapRect);
            }
            if (GUILayout.Button("Reset", GUILayout.Width(52)))
            {
                _mapZoom = 1.0f;
                _mapPan = Vector2.zero;
            }
            GUILayout.EndHorizontal();
            GUILayout.EndArea();

            GUI.EndGroup();
        }

        private string FormatMerchantReward(MerchantRewardType rewardType, int amount)
        {
            switch (rewardType)
            {
                case MerchantRewardType.Money: return $"+£{amount}";
                case MerchantRewardType.VictoryPoints: return $"+{amount}VP";
                case MerchantRewardType.IncomeSteps: return $"+{amount}inc";
                case MerchantRewardType.FreeDevelop: return "+Dev";
                default: return "";
            }
        }

        private bool IsLinkAllowedInCurrentEra(MapLinkConfig linkCfg)
        {
            if (_view == null || linkCfg == null) return false;
            return _view.Era == Era.Canal
                ? (linkCfg.AllowedEras & LinkEraMask.CanalOnly) != 0
                : (linkCfg.AllowedEras & LinkEraMask.RailOnly) != 0;
        }

        private Color GetUnbuiltLinkColor(MapLinkConfig linkCfg)
        {
            if (linkCfg.AllowedEras == LinkEraMask.CanalOnly)
                return new Color(0.30f, 0.65f, 0.85f, 0.65f);
            if (linkCfg.AllowedEras == LinkEraMask.RailOnly)
                return new Color(0.80f, 0.45f, 0.25f, 0.65f);
            return new Color(0.45f, 0.42f, 0.38f, 0.7f);
        }

        private Color GetPlayerColor(int playerId)
        {
            switch (playerId % 4)
            {
                case 0: return new Color(0.85f, 0.33f, 0.31f);
                case 1: return new Color(0.20f, 0.48f, 0.72f);
                case 2: return new Color(0.94f, 0.68f, 0.31f);
                default: return new Color(0.36f, 0.72f, 0.36f);
            }
        }

        private void DrawLine(Vector2 a, Vector2 b, Color color, float width)
        {
            if (_lineTex == null) return;
            Matrix4x4 savedMatrix = GUI.matrix;
            Color savedColor = GUI.color;

            Vector2 delta = b - a;
            float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
            float len = delta.magnitude;

            GUI.color = color;
            GUIUtility.RotateAroundPivot(angle, a);
            GUI.DrawTexture(new Rect(a.x, a.y - width * 0.5f, len, width), _lineTex);

            GUI.matrix = savedMatrix;
            GUI.color = savedColor;
        }

        private void DrawActionBar()
        {
            bool isMyTurn = _view.CurrentPlayerId == _view.ViewerPlayerId;
            GUILayout.Label(isMyTurn ? "<b>YOUR TURN</b>" : $"<b>Waiting for P{_view.CurrentPlayerId}...</b>", new GUIStyle(GUI.skin.label) { richText = true });

            GUILayout.Space(4);
            GUILayout.Label("<b>1) Action</b>", new GUIStyle(GUI.skin.label) { richText = true });
            string[] actions = { "Build", "Network", "Develop", "Sell", "Loan", "Pass" };
            for (int i = 0; i < actions.Length; i += 2)
            {
                GUILayout.BeginHorizontal();
                for (int j = i; j < i + 2 && j < actions.Length; j++)
                {
                    var at = (ActionType)Enum.Parse(typeof(ActionType), actions[j]);
                    if (GUILayout.Button(_pendingAction == at ? $"[{actions[j]}]" : actions[j], GUILayout.Height(24)))
                    {
                        _pendingAction = at;
                        if (at != ActionType.Sell) _pendingSellSlotId = null;
                        if ((at == ActionType.Loan || at == ActionType.Pass) && !string.IsNullOrEmpty(_selectedCardId))
                        {
                            SubmitAction(new PlayerAction { Type = at, CardId = _selectedCardId });
                        }
                        else if (at == ActionType.Develop && !string.IsNullOrEmpty(_selectedCardId))
                        {
                            SubmitAction(new PlayerAction
                            {
                                Type = ActionType.Develop,
                                CardId = _selectedCardId,
                                DevelopIndustryIds = new List<string> { _selectedIndustryToBuild }
                            });
                        }
                    }
                }
                GUILayout.EndHorizontal();
            }

            GUILayout.Space(6);
            GUILayout.Label("<b>2) Industry</b>", new GUIStyle(GUI.skin.label) { richText = true });
            string[] inds = { DefaultBrassConfig.CoalMine, DefaultBrassConfig.IronWorks, DefaultBrassConfig.Brewery, DefaultBrassConfig.CottonMill, DefaultBrassConfig.Manufacturer, DefaultBrassConfig.Pottery };
            for (int i = 0; i < inds.Length; i += 2)
            {
                GUILayout.BeginHorizontal();
                for (int j = i; j < i + 2 && j < inds.Length; j++)
                {
                    string ind = inds[j];
                    if (GUILayout.Button(_selectedIndustryToBuild == ind ? $"[{ind}]" : ind, GUILayout.Height(22)))
                        _selectedIndustryToBuild = ind;
                }
                GUILayout.EndHorizontal();
            }

            GUILayout.Space(6);
            GUILayout.Label($"<b>3) Hand ({_view.MyHand.Count})</b>", new GUIStyle(GUI.skin.label) { richText = true });
            _handScroll = GUILayout.BeginScrollView(_handScroll);
            for (int i = 0; i < _view.MyHand.Count; i++)
            {
                var card = _view.MyHand[i];
                string label = card.Kind == CardKind.WildLocation ? "WILD LOC"
                    : card.Kind == CardKind.WildIndustry ? "WILD IND"
                    : card.TargetId;
                if (GUILayout.Button(_selectedCardId == card.CardId ? $"▶ [{label}]" : label, GUILayout.Height(26)))
                {
                    _selectedCardId = card.CardId;
                    if (card.Kind == CardKind.Industry && !string.IsNullOrEmpty(card.TargetId))
                    {
                        _selectedIndustryToBuild = card.TargetId;
                    }
                }
            }
            GUILayout.EndScrollView();

            GUILayout.FlexibleSpace();
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label("<b>Turn Order (Spent)</b>", new GUIStyle(GUI.skin.label) { richText = true });
            for (int i = 0; i < _view.TurnOrder.Count; i++)
            {
                int pid = _view.TurnOrder[i];
                var p = _view.Players.Find(pl => pl.PlayerId == pid);
                if (p == null) continue;
                string marker = pid == _view.CurrentPlayerId ? "▶ " : "  ";
                GUILayout.Label($"{marker}{i + 1}. {p.Name} — £{p.SpentThisRound}");
            }
            GUILayout.EndVertical();
        }
    }
}

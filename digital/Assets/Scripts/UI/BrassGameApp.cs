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
        private string _statusMessage = "Ready. Host a room or join with a code.";
        private bool _isHostMode;

        // Local 2-player test mode (uses LocalLoopbackTransport in Editor)
        private ClientGameController _localSecondClient;
        private bool _isLocalHotseat;

        // Turn interaction state
        private string _selectedCardId;
        private ActionType _pendingAction = ActionType.Build;
        private string _selectedIndustryToBuild = DefaultBrassConfig.CoalMine;
        private Vector2 _logScroll;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindFirstObjectByType<BrassGameApp>() != null) return;
            var go = new GameObject("BrassNetworkBridge");
            DontDestroyOnLoad(go);
            go.AddComponent<WebGLWebRtcTransport>();
            go.AddComponent<BrassGameApp>();
        }

        private void Awake()
        {
            _config = DefaultBrassConfig.Create();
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
            GUILayout.BeginArea(new Rect(Screen.width * 0.25f, Screen.height * 0.15f, Screen.width * 0.5f, Screen.height * 0.7f), GUI.skin.box);
            GUILayout.Label($"<b>{_config.DisplayName}</b> — P2P Player-as-Host", new GUIStyle(GUI.skin.label) { richText = true, fontSize = 20 });
            GUILayout.Space(10);

            GUILayout.BeginHorizontal();
            GUILayout.Label("Player Name:", GUILayout.Width(100));
            _playerName = GUILayout.TextField(_playerName);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("Room Code:", GUILayout.Width(100));
            _roomCode = GUILayout.TextField(_roomCode);
            GUILayout.EndHorizontal();

            GUILayout.Space(10);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Host Room (WebRTC)", GUILayout.Height(35))) HostRoom();
            if (GUILayout.Button("Join Room (WebRTC)", GUILayout.Height(35))) JoinRoom();
            GUILayout.EndHorizontal();

            if (GUILayout.Button("Quick Local 2-Player Test (Editor/Hotseat)", GUILayout.Height(30)))
                StartLocalTwoPlayerTest();

            GUILayout.Space(10);
            GUILayout.Label(_statusMessage);

            if (_lobby != null)
            {
                GUILayout.Space(10);
                GUILayout.Label($"Lobby ({_lobby.Players.Count}/{_config.MaxPlayers} players):");
                foreach (var p in _lobby.Players)
                {
                    GUILayout.Label($"  [{p.PlayerId}] {p.Name} {(p.IsHost ? "(Host)" : "")}");
                }
                if (_isHostMode && _lobby.Players.Count >= _config.MinPlayers)
                {
                    if (GUILayout.Button("Start Game", GUILayout.Height(40)))
                        _host.StartGame();
                }
            }
            GUILayout.EndArea();
        }

        private void DrawGameBoard()
        {
            // Top bar
            GUILayout.BeginArea(new Rect(10, 10, Screen.width - 20, 40), GUI.skin.box);
            GUILayout.BeginHorizontal();
            var curPlayer = _view.Players.Find(p => p.PlayerId == _view.CurrentPlayerId);
            GUILayout.Label($"Era: {_view.Era} | Round: {_view.Round} | Turn: {(curPlayer != null ? curPlayer.Name : "-")} ({_view.ActionsRemainingThisTurn} left)");
            GUILayout.Label($"Coal Market: {_view.MarketCoal} (£{_config.Market.GetCoalBuyPrice(_view.MarketCoal)}) | Iron Market: {_view.MarketIron} (£{_config.Market.GetIronBuyPrice(_view.MarketIron)})");
            GUILayout.Label(_statusMessage);
            GUILayout.EndHorizontal();
            GUILayout.EndArea();

            // Map area
            Rect mapRect = new Rect(10, 58, Screen.width * 0.72f, Screen.height - 210);
            GUI.Box(mapRect, "");
            DrawMapNodesAndLinks(mapRect);

            // Right sidebar: Players & Log
            Rect sideRect = new Rect(mapRect.xMax + 10, 58, Screen.width - mapRect.xMax - 20, Screen.height - 210);
            GUILayout.BeginArea(sideRect, GUI.skin.box);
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
            GUILayout.EndArea();

            // Bottom Hand & Action Bar
            Rect bottomRect = new Rect(10, mapRect.yMax + 8, Screen.width - 20, 135);
            GUILayout.BeginArea(bottomRect, GUI.skin.box);
            DrawActionBar();
            GUILayout.EndArea();
        }

        private void DrawMapNodesAndLinks(Rect mapRect)
        {
            // Links as clickable midpoint buttons
            for (int i = 0; i < _config.Links.Count; i++)
            {
                var linkCfg = _config.Links[i];
                var linkState = _view.Links.Find(l => l.LinkId == linkCfg.LinkId);
                var nodeA = _config.GetNode(linkCfg.NodeA);
                var nodeB = _config.GetNode(linkCfg.NodeB);
                if (nodeA == null || nodeB == null) continue;

                float mx = mapRect.x + ((nodeA.X + nodeB.X) * 0.5f) * mapRect.width;
                float my = mapRect.y + ((nodeA.Y + nodeB.Y) * 0.5f) * mapRect.height;

                string label = linkState != null && linkState.IsBuilt
                    ? $"[P{linkState.OwnerPlayerId}:{linkState.EraBuilt}]"
                    : "·";

                if (GUI.Button(new Rect(mx - 28, my - 11, 56, 22), label))
                {
                    if (_pendingAction == ActionType.Network && !string.IsNullOrEmpty(_selectedCardId))
                    {
                        SubmitAction(new PlayerAction { Type = ActionType.Network, CardId = _selectedCardId, LinkId = linkCfg.LinkId });
                    }
                }
            }

            // Nodes & slots
            for (int i = 0; i < _config.Nodes.Count; i++)
            {
                var node = _config.Nodes[i];
                float nx = mapRect.x + node.X * mapRect.width;
                float ny = mapRect.y + node.Y * mapRect.height;

                float boxW = node.IsMerchant ? 130 : 145;
                float boxH = node.IsMerchant ? 34 : 24 + node.Slots.Count * 22;
                Rect nodeRect = new Rect(nx - boxW * 0.5f, ny - boxH * 0.5f, boxW, boxH);

                GUILayout.BeginArea(nodeRect, GUI.skin.box);
                GUILayout.Label(node.IsMerchant ? $"⚓ {node.Name}" : node.Name);
                for (int s = 0; s < node.Slots.Count; s++)
                {
                    var slotCfg = node.Slots[s];
                    var slotState = _view.Slots.Find(sl => sl.SlotId == slotCfg.SlotId);
                    string slotText = slotState?.Tile != null
                        ? $"P{slotState.Tile.OwnerPlayerId} {slotState.Tile.IndustryId} L{slotState.Tile.Level}{(slotState.Tile.IsFlipped ? "★" : $"({slotState.Tile.RemainingResource})")}"
                        : string.Join("/", slotCfg.AllowedIndustries);

                    if (GUILayout.Button(slotText, GUILayout.Height(18)))
                    {
                        if (!string.IsNullOrEmpty(_selectedCardId))
                        {
                            if (_pendingAction == ActionType.Build)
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
                                SubmitAction(new PlayerAction
                                {
                                    Type = ActionType.Sell,
                                    CardId = _selectedCardId,
                                    SellSlotIds = new List<string> { slotCfg.SlotId }
                                });
                            }
                        }
                    }
                }
                GUILayout.EndArea();
            }
        }

        private void DrawActionBar()
        {
            bool isMyTurn = _view.CurrentPlayerId == _view.ViewerPlayerId;
            GUILayout.BeginHorizontal();
            GUILayout.Label(isMyTurn ? "YOUR TURN — 1) Pick Action & Card:" : $"Waiting for Player {_view.CurrentPlayerId}...");

            string[] actions = { "Build", "Network", "Develop", "Sell", "Loan", "Pass" };
            for (int i = 0; i < actions.Length; i++)
            {
                var at = (ActionType)Enum.Parse(typeof(ActionType), actions[i]);
                if (GUILayout.Button(_pendingAction == at ? $"[{actions[i]}]" : actions[i], GUILayout.Width(75)))
                {
                    _pendingAction = at;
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

            // Industry selector for Build / Develop
            GUILayout.BeginHorizontal();
            GUILayout.Label("Industry:", GUILayout.Width(65));
            string[] inds = { DefaultBrassConfig.CoalMine, DefaultBrassConfig.IronWorks, DefaultBrassConfig.Brewery, DefaultBrassConfig.CottonMill, DefaultBrassConfig.Manufacturer, DefaultBrassConfig.Pottery };
            foreach (var ind in inds)
            {
                if (GUILayout.Button(_selectedIndustryToBuild == ind ? $"[{ind}]" : ind, GUILayout.Width(105)))
                    _selectedIndustryToBuild = ind;
            }
            GUILayout.EndHorizontal();

            // Hand cards
            GUILayout.BeginHorizontal();
            GUILayout.Label("Hand:", GUILayout.Width(45));
            for (int i = 0; i < _view.MyHand.Count; i++)
            {
                var card = _view.MyHand[i];
                string label = card.Kind == CardKind.WildLocation ? "WILD LOC"
                    : card.Kind == CardKind.WildIndustry ? "WILD IND"
                    : card.TargetId;
                if (GUILayout.Button(_selectedCardId == card.CardId ? $"[{label}]" : label, GUILayout.Height(36)))
                {
                    _selectedCardId = card.CardId;
                }
            }
            GUILayout.EndHorizontal();
        }
    }
}

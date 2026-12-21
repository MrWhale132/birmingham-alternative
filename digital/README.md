# Brass-Like Digital Tabletop Engine (Unity 6 + WebGL P2P)

A configurable, Brass-inspired economic strategy game built in **C# / Unity 6 (`6000.3.14f1`)** with a **Player-as-the-Host** WebRTC multiplayer architecture for zero-cost static web publishing.

## Project Structure

- `Assets/Scripts/Core/` — Pure C# game engine (zero `UnityEngine` dependencies):
  - `Models/Enums.cs`, `GameConfig.cs`, `GameState.cs`, `PlayerAction.cs`, `PlayerViewState.cs`
  - `Models/DefaultBrassConfig.cs` — Ready-to-play 10-node Midlands-style board, 6 industry types, Coal/Iron markets, and deck.
  - `Engine/GameEngine.cs`, `NetworkGraph.cs`, `IncomeTrack.cs` — Full Canal & Rail Era rules, turn order by money spent, resource networks, auto-flipping producers, loans, develop, sell, and scout.
- `Assets/Scripts/Networking/` — Authoritative Host + Client P2P layer:
  - `INetworkTransport.cs`, `NetworkMessages.cs`
  - `HostGameController.cs` — Validates all actions and sends sanitized `PlayerViewState` per peer (hiding opponents' hands).
  - `ClientGameController.cs` — Sends `ActionRequestMsg` to the Host and renders state updates.
  - `WebGLWebRtcTransport.cs` + `Assets/Plugins/WebGL/WebRtcBridge.jslib` — WebRTC DataChannel bridge via PeerJS.
  - `LocalLoopbackTransport.cs` — In-memory transport for local Editor testing.
- `Assets/Scripts/UI/BrassGameApp.cs` — Self-bootstrapping lobby + interactive board UI (`RuntimeInitializeOnLoadMethod`).
- `Assets/WebGLTemplates/BrassP2P/index.html` — Custom WebGL template loading PeerJS for browser P2P.
- `CoreTests/` — .NET 9 xUnit test suite (`dotnet test`).

## Running & Testing

### 1. Run Core Rules Unit Tests
```bash
dotnet test CoreTests/CoreTests.csproj
```

### 2. Play in Unity Editor
1. Open `digital/` in **Unity Hub** using Unity **6000.3.14f1**.
2. Press **Play** (no scene setup required — `BrassGameApp` auto-bootstraps).
3. Click **Quick Local 2-Player Test (Editor/Hotseat)** to play both sides locally.

### 3. Build & Publish Online (Player-as-the-Host)
1. In Unity: **Edit → Project Settings → Player → WebGL → Resolution and Presentation**, select the **BrassP2P** WebGL template.
2. **File → Build Profiles → WebGL → Build** into a folder (e.g., `Builds/WebGL`).
3. Upload the contents of `Builds/WebGL` to any static host (**GitHub Pages**, **Cloudflare Pages**, **Netlify**, or **itch.io**).
4. One player clicks **Host Room (WebRTC)** and shares the Room Code; friends open the same URL and click **Join Room (WebRTC)**.

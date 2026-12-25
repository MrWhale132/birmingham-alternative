# AGENTS.md

## Overview

This project is a **digital implementation of a configurable Brass-like tabletop game** built with a **C# / Unity 6 (`6000.3.14f1`)** client using a **Player-as-the-Host** WebRTC P2P multiplayer model designed for static web hosting (e.g., GitHub Pages).

The Unity project lives in the sibling directory: `../digital/`.

## Directory Structure (`../digital/`)

- `Assets/Scripts/Core/` — **Pure C# game engine** (no `UnityEngine` dependencies, C# 9 compatible, compiles in both Unity 6 and `.NET 9`):
  - `BrassEngine.Core.asmdef` — Assembly definition with `noEngineReferences: true`.
  - `Models/Enums.cs` — `Era`, `LinkEraMask` (`CanalOnly`, `RailOnly`, `Both`), `ResourceType`, `CardKind`, `ActionType`, `GamePhase`, `MerchantRewardType`.
  - `Models/GameConfig.cs` — Data-driven board/rules config (`GameConfig`, `MapNodeConfig`, `SlotConfig`, `MapLinkConfig`, `MerchantTileConfig`, `IndustryLevelConfig`, `MarketConfig`, `CardConfig`).
  - `Models/DefaultBrassConfig.cs` — Default 10-node Midlands-style board (8 cities + 2 merchant ports), 6 industry types, Coal/Iron markets, and deck.
  - `Models/GameState.cs` — Serializable runtime state (`GameState`, `PlayerState`, `SlotState`, `LinkState`, `MerchantPortState`, `MerchantTileState`, `PlacedTile`, `Card`).
  - `Models/PlayerAction.cs` — `PlayerAction` (including `BeerSourceSlotId` / `BeerSourcePortNodeId` for two-step `Sell`) and `ActionResult`.
  - `Models/PlayerViewState.cs` — Sanitized per-player view sent by the Host to Clients (hides opponents' hands and the draw deck).
  - `Engine/GameEngine.cs` — Authoritative game creation, action validation/application, turn/round/era transitions, scoring, and end-of-round logging.
  - `Engine/NetworkGraph.cs` — BFS reachability, distances, player network checks, merchant port/tile resolution, and link VP scoring.
  - `Engine/IncomeTrack.cs` — Brass-style income track index ↔ `£` conversion and loan drop logic.
- `Assets/Scripts/Networking/` — **Player-as-the-Host P2P layer**:
  - `INetworkTransport.cs` & `NetworkMessages.cs` — Transport interface and `JsonUtility`-serializable message envelopes.
  - `HostGameController.cs` — Authoritative host lobby and game loop; validates actions via `GameEngine.ApplyAction` and broadcasts per-player `PlayerViewState`.
  - `ClientGameController.cs` — Connects to host, submits `ActionRequestMsg`, and updates local view from `StateUpdateMsg`.
  - `WebGLWebRtcTransport.cs` — WebGL transport invoking `Assets/Plugins/WebGL/WebRtcBridge.jslib` and receiving JS `SendMessage` callbacks on the `BrassNetworkBridge` GameObject.
  - `LocalLoopbackTransport.cs` — In-memory transport for local testing in the Unity Editor.
- `Assets/Plugins/WebGL/WebRtcBridge.jslib` — JS ↔ C# bridge for PeerJS WebRTC DataChannels.
- `Assets/WebGLTemplates/BrassP2P/index.html` — Custom WebGL template loading `peerjs@1.5.4` and exposing `window.BrassP2P`.
- `Assets/Scripts/UI/BrassGameApp.cs` — Self-bootstrapping IMGUI client (`[RuntimeInitializeOnLoadMethod(AfterSceneLoad)]`), no manual scene setup required.
- `Assets/Scripts/Editor/WebGLBuildTool.cs` — Adds **Brass → Build WebGL (BrassP2P)** menu item; ensures `Assets/Scenes/Main.unity` exists, selects `PROJECT:BrassP2P`, disables compression, and outputs to `Builds/WebGL/`.
- `CoreTests/` — `.NET 9` xUnit test suite referencing `../Assets/Scripts/Core/**/*.cs` directly.

## Key Implementation Details & Constraints

- **C# 9 Compatibility**: Keep all code in `Assets/Scripts/Core/` compatible with Unity 6's C# 9 compiler (no file-scoped namespaces, no global usings, no `record` types requiring `IsExternalInit`).
- **`UnityEngine.JsonUtility` Safety**: All serialized types are `[Serializable]` classes using `List<T>` (no `Dictionary<K, V>`). Because `JsonUtility` deserializes `null` reference fields as empty default-constructed objects, **always check `SlotState.HasTile`** instead of `SlotState.Tile != null`.
- **Network Links**: Links support `LinkEraMask.CanalOnly`, `RailOnly`, and `Both`. `GameEngine` enforces era restrictions; the UI color-codes unbuilt links and highlights only era-legal links in `Network` mode.
- **Port Cities & Merchant Tiles**:
  - **Port City** (`MapNodeConfig` / `MerchantPortState`) owns `MerchantLinkVp`, **1 type of bonus reward** (`MerchantRewardType`, `MerchantRewardAmount`), and `BeerCount`.
  - **Merchant Tiles** (`MerchantTileConfig` / `MerchantTileState`) only own `AcceptedIndustries` (0–3 industries; 0 = empty/blank tile). Each port has 0, 1, or 2 merchant tiles, and starts with `BeerCount` equal to its count of **non-empty** tiles.
- **Two-Step Sell & Beer Sources**:
  - `Sell` selects (1) the industry tile to sell, and (2) the specific Beer source on the map (`BeerSourceSlotId` or `BeerSourcePortNodeId`) if `SellBeerCost > 0`.
  - Own Breweries can be used from anywhere on the map (no connection required). Opponent Breweries and Port Beer require a connected path of built links regardless of who owns the links.
- **UI Layout (`BrassGameApp.cs`)**:
  - 3-column layout: **Left** (zoomable/draggable map clipped via `GUI.BeginGroup`, zoom clamped `75%–250%`), **Middle** (vertical Action, Industry, scrollable Hand, and bottom-anchored **Turn Order (Spent)** table), **Right** (tabbed **Player Board** and **Players & Log**).
  - Clicking an `Industry` card in hand automatically selects that industry in `_selectedIndustryToBuild`.
  - End of each round logs how much each player spent and the new turn order.

## Testing & Building

- **Run Core Unit Tests**:
  ```powershell
  dotnet test "..\digital\CoreTests\CoreTests.csproj"
  ```
- **Run Locally in Unity**: Open `digital/` in Unity `6000.3.14f1`, press **Play**, and click **Quick Local 2-Player Test (Editor/Hotseat)**.
- **Build for WebGL / GitHub Pages**: Click **Brass → Build WebGL (BrassP2P)** in Unity to output static files to `digital/Builds/WebGL/`. Serve over HTTP (never `file://`) or push the contents of `Builds/WebGL/` to GitHub Pages.

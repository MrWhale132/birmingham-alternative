# BrassServer (REST Matchmaking & Authoritative Game Backend)

A lightweight `.NET 9` ASP.NET Core backend that reuses `digital/Assets/Scripts/Core/` directly for:
- **Quick Matchmaking** (2 / 3 / 4-player queues)
- **Private Rooms** (4-character room codes)
- **Stateless REST + short polling** (`GET /api/rooms/{code}/state?sinceVersion=N` returns `204 No Content` when unchanged)
- **Authoritative rules & hidden-hand sanitization** via `GameEngine.ApplyAction` and `PlayerViewState.FromGameState`

## Run Locally

```powershell
dotnet run --project server/BrassServer/BrassServer.csproj --urls http://localhost:5000
```

Health check: `GET http://localhost:5000/health`

## Run Tests

```powershell
dotnet test server/BrassServer.Tests/BrassServer.Tests.csproj
dotnet test digital/CoreTests/CoreTests.csproj
```

## API Endpoints

| Method | Path | Auth | Description |
| :--- | :--- | :--- | :--- |
| `GET` | `/health` | None | Status, active room count, queue count |
| `POST` | `/api/queue/join` | None | Join 2/3/4P quick-match queue |
| `GET` | `/api/queue/{queueId}` | `Bearer <token>` | Poll queue status (`waiting` / `matched`) |
| `POST` | `/api/queue/{queueId}/leave` | `Bearer <token>` | Leave queue |
| `POST` | `/api/rooms` | None | Create private room (caller becomes host) |
| `POST` | `/api/rooms/{code}/join` | None | Join private room |
| `POST` | `/api/rooms/{code}/start` | `Bearer <token>` | Host starts the private room |
| `GET` | `/api/rooms/{code}/state?sinceVersion=N` | `Bearer <token>` | `204` if unchanged, else lobby + sanitized `PlayerViewState` |
| `POST` | `/api/rooms/{code}/action` | `Bearer <token>` | Submit `ActionJson`; returns updated view immediately |

## Docker / Deployment

Build from the repository root so `digital/Assets/Scripts/Core/` is included in the context:

```powershell
docker build -f server/BrassServer/Dockerfile -t brass-server .
docker run -p 8080:8080 -e ALLOWED_ORIGINS=https://your-username.github.io brass-server
```

- Set `ALLOWED_ORIGINS` (comma-separated) in production to restrict CORS to your GitHub Pages origin.
- If unset, all origins are allowed (convenient for local testing).
- Note: Active rooms are stored in memory, so keep 1 always-on instance on your host (e.g., Fly.io, Railway, or Render).

using System;
using System.Text.Json;
using BrassEngine.Core;
using BrassServer.Protocol;
using BrassServer.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

var builder = WebApplication.CreateBuilder(args);

// Match Unity JsonUtility serialization conventions on all HTTP JSON endpoints.
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.IncludeFields = true;
    options.SerializerOptions.PropertyNamingPolicy = null;
    options.SerializerOptions.PropertyNameCaseInsensitive = true;
});

builder.Services.AddSingleton<RoomManager>();
builder.Services.AddSingleton<MatchmakingService>();
builder.Services.AddHostedService<RoomCleanupService>();

var allowedOriginsEnv = Environment.GetEnvironmentVariable("ALLOWED_ORIGINS");
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        if (string.IsNullOrWhiteSpace(allowedOriginsEnv))
        {
            policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod();
        }
        else
        {
            var origins = allowedOriginsEnv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod();
        }
    });
});

var app = builder.Build();
app.UseCors();

static string ExtractBearerToken(HttpRequest request)
{
    var auth = request.Headers["Authorization"].ToString();
    if (!string.IsNullOrEmpty(auth) && auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        return auth.Substring(7).Trim();

    var headerToken = request.Headers["X-Player-Token"].ToString();
    return string.IsNullOrWhiteSpace(headerToken) ? null : headerToken.Trim();
}

app.MapGet("/health", (RoomManager rooms, MatchmakingService matchmaking) =>
    Results.Ok(new
    {
        Status = "ok",
        ActiveRooms = rooms.ActiveRoomCount,
        WaitingInQueue = matchmaking.WaitingPlayerCount,
        UtcNow = DateTime.UtcNow.ToString("O")
    }));

// --- Matchmaking ---

app.MapPost("/api/queue/join", (QueueJoinRequest req, MatchmakingService matchmaking) =>
{
    var res = matchmaking.JoinQueue(req?.PlayerName, req?.PlayerCount ?? 2);
    return Results.Ok(res);
});

app.MapGet("/api/queue/{queueId}", (string queueId, HttpRequest request, MatchmakingService matchmaking) =>
{
    var token = ExtractBearerToken(request);
    if (string.IsNullOrEmpty(token))
        return Results.Json(new ErrorResponse { Error = "Missing player token." }, statusCode: StatusCodes.Status401Unauthorized);

    var res = matchmaking.GetStatus(queueId, token);
    if (res.Status == "not_found")
        return Results.Json(new ErrorResponse { Error = "Queue ticket not found." }, statusCode: StatusCodes.Status404NotFound);

    return Results.Ok(res);
});

app.MapPost("/api/queue/{queueId}/leave", (string queueId, HttpRequest request, MatchmakingService matchmaking) =>
{
    var token = ExtractBearerToken(request);
    if (string.IsNullOrEmpty(token))
        return Results.Json(new ErrorResponse { Error = "Missing player token." }, statusCode: StatusCodes.Status401Unauthorized);

    matchmaking.LeaveQueue(queueId, token);
    return Results.Ok(new { Success = true });
});

// --- Private Rooms ---

app.MapPost("/api/rooms", (CreateRoomRequest req, RoomManager rooms) =>
{
    var room = rooms.CreateRoom(isPrivate: true);
    var seat = room.AddSeat(req?.PlayerName, isHost: true);
    return Results.Ok(new RoomSessionResponse
    {
        RoomCode = room.RoomCode,
        PlayerId = seat.PlayerId,
        Token = seat.Token,
        IsHost = seat.IsHost,
        Version = room.GetVersion()
    });
});

app.MapPost("/api/rooms/{roomCode}/join", (string roomCode, JoinRoomRequest req, RoomManager rooms) =>
{
    var room = rooms.GetRoom(roomCode);
    if (room == null)
        return Results.Json(new ErrorResponse { Error = "Room not found." }, statusCode: StatusCodes.Status404NotFound);

    if (room.IsStarted())
        return Results.Json(new ErrorResponse { Error = "Game has already started." }, statusCode: StatusCodes.Status409Conflict);

    var seat = room.AddSeat(req?.PlayerName, isHost: false);
    if (seat == null)
        return Results.Json(new ErrorResponse { Error = "Room is full." }, statusCode: StatusCodes.Status409Conflict);

    return Results.Ok(new RoomSessionResponse
    {
        RoomCode = room.RoomCode,
        PlayerId = seat.PlayerId,
        Token = seat.Token,
        IsHost = seat.IsHost,
        Version = room.GetVersion()
    });
});

app.MapPost("/api/rooms/{roomCode}/start", (string roomCode, HttpRequest request, RoomManager rooms) =>
{
    var room = rooms.GetRoom(roomCode);
    if (room == null)
        return Results.Json(new ErrorResponse { Error = "Room not found." }, statusCode: StatusCodes.Status404NotFound);

    var seat = room.Authenticate(ExtractBearerToken(request));
    if (seat == null)
        return Results.Json(new ErrorResponse { Error = "Unauthorized." }, statusCode: StatusCodes.Status401Unauthorized);

    var started = room.StartGame(seat.PlayerId, requireHost: true);
    if (!started.Success)
        return Results.Json(new ErrorResponse { Error = started.Error }, statusCode: StatusCodes.Status400BadRequest);

    var state = room.BuildStateResponse(seat.PlayerId, 0, out _);
    return Results.Ok(state);
});

// --- Gameplay (Polling + Actions) ---

app.MapGet("/api/rooms/{roomCode}/state", (string roomCode, int? sinceVersion, HttpRequest request, RoomManager rooms) =>
{
    var room = rooms.GetRoom(roomCode);
    if (room == null)
        return Results.Json(new ErrorResponse { Error = "Room not found." }, statusCode: StatusCodes.Status404NotFound);

    var seat = room.Authenticate(ExtractBearerToken(request));
    if (seat == null)
        return Results.Json(new ErrorResponse { Error = "Unauthorized." }, statusCode: StatusCodes.Status401Unauthorized);

    var state = room.BuildStateResponse(seat.PlayerId, sinceVersion ?? 0, out bool unchanged);
    if (unchanged)
        return Results.NoContent();

    return Results.Ok(state);
});

app.MapPost("/api/rooms/{roomCode}/action", (string roomCode, SubmitActionRequest req, HttpRequest request, RoomManager rooms) =>
{
    var room = rooms.GetRoom(roomCode);
    if (room == null)
        return Results.Json(new ErrorResponse { Error = "Room not found." }, statusCode: StatusCodes.Status404NotFound);

    var seat = room.Authenticate(ExtractBearerToken(request));
    if (seat == null)
        return Results.Json(new ErrorResponse { Error = "Unauthorized." }, statusCode: StatusCodes.Status401Unauthorized);

    PlayerAction action;
    try
    {
        action = string.IsNullOrWhiteSpace(req?.ActionJson)
            ? null
            : JsonSerializer.Deserialize<PlayerAction>(req.ActionJson, BrassJson.Options);
    }
    catch (JsonException)
    {
        return Results.Json(new ErrorResponse { Error = "Malformed ActionJson." }, statusCode: StatusCodes.Status400BadRequest);
    }

    var res = room.ApplyAction(seat.PlayerId, action);
    if (!res.Success)
        return Results.Json(res, statusCode: StatusCodes.Status400BadRequest);

    return Results.Ok(res);
});

app.Run();

public partial class Program { }

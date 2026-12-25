using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;

namespace BrassServer.Services
{
    public sealed class RoomCleanupService : BackgroundService
    {
        private static readonly TimeSpan SweepInterval = TimeSpan.FromMinutes(10);
        private static readonly TimeSpan MaxRoomIdle = TimeSpan.FromHours(6);

        private readonly RoomManager _roomManager;

        public RoomCleanupService(RoomManager roomManager)
        {
            _roomManager = roomManager;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await Task.Delay(SweepInterval, stoppingToken);
                    _roomManager.CleanupStaleRooms(MaxRoomIdle);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
    }
}

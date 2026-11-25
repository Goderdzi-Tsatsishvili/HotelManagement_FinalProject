using HotelManagement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace HotelManagement.API.Jobs
{
    public class ReservationStatusChangeJob(IServiceScopeFactory scopeFactory, 
                                            ILogger<ReservationStatusChangeJob> logger,
                                            IConfiguration config) : BackgroundService
    {
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            var expiryMinutes = config.GetValue<int>("Jobs:ReservationStatusUpdateJob:ExpiryMinutes");

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using var scope = scopeFactory.CreateScope();
                    var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                    var now = DateTime.UtcNow;

                    await context.Reservations
                        .Where(r => r.Status == "Upcoming" && r.CheckInDate <= now && r.CheckOutDate > now)
                        .ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, "Active"), stoppingToken);

                    await context.Reservations
                        .Where(r => r.Status != "Completed" && r.CheckOutDate <= now)
                        .ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, "Completed"), stoppingToken);
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Failed to update reservation statuses");
                }

                await Task.Delay(TimeSpan.FromMinutes(expiryMinutes), stoppingToken);
            }
        }
    }
}

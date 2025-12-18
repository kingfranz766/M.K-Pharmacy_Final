using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace MK.Pharmacy.Services
{
    public class AutomaticBackupService : BackgroundService
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly ILogger<AutomaticBackupService> _logger;
        private readonly TimeSpan _checkInterval = TimeSpan.FromHours(4); // Check every 4 hours

        public AutomaticBackupService(IServiceProvider serviceProvider, ILogger<AutomaticBackupService> logger)
        {
            _serviceProvider = serviceProvider;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("Automatic Backup Service is starting.");

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await CheckAndPerformBackupAsync();
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error occurred while checking for automatic backup.");
                }

                await Task.Delay(_checkInterval, stoppingToken);
            }
        }

        private async Task CheckAndPerformBackupAsync()
        {
            using (var scope = _serviceProvider.CreateScope())
            {
                var backupService = scope.ServiceProvider.GetRequiredService<IBackupService>();
                var latestBackupTime = backupService.GetLatestBackupTime();

                if (latestBackupTime.HasValue)
                {
                    // Convert current time to PH time (UTC+8) to match the stored backup time
                    var currentPhTime = DateTime.UtcNow.AddHours(8);

                    var timeSinceLastBackup = currentPhTime - latestBackupTime.Value;
                    if (timeSinceLastBackup.TotalDays >= 7)
                    {
                        _logger.LogInformation($"Last backup was {timeSinceLastBackup.TotalDays:N1} days ago. Starting automatic backup...");
                        var result = await backupService.CreateBackupAsync();
                        if (result.Success)
                        {
                            _logger.LogInformation("Automatic backup completed successfully.");
                        }
                        else
                        {
                            _logger.LogError($"Automatic backup failed: {result.Message}");
                        }
                    }
                }
                else
                {
                    // No backups exist yet. Create one?
                    // Maybe we should allow at least one backup to exist
                    _logger.LogInformation("No backups found. creating initial automatic backup.");
                    await backupService.CreateBackupAsync();
                }
            }
        }
    }
}

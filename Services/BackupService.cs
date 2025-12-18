using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using MK.Pharmacy.Models;

namespace MK.Pharmacy.Services
{
    public class BackupService : IBackupService
    {
        private readonly IConfiguration _configuration;
        private readonly string _connectionString;
        private readonly string _backupPath;
        private readonly string _backupHistoryFile;
        private const int MaxBackups = 5;

        public BackupService(IConfiguration configuration)
        {
            _configuration = configuration;
            _connectionString = _configuration.GetConnectionString("DefaultConnectionString")
                                ?? throw new InvalidOperationException("Connection string 'DefaultConnectionString' not found.");

            // We'll store uploaded/downloaded files in App_Data
            _backupPath = Path.Combine(Directory.GetCurrentDirectory(), "App_Data", "Backups");
            _backupHistoryFile = Path.Combine(_backupPath, "backup_history.txt");

            // Ensure backup directory exists
            EnsureBackupDirectoryExists();
        }

        public async Task<(bool Success, string Message)> CreateBackupAsync()
        {
            try
            {
                // Enforce max backups limit
                EnsureMaxBackupsLimit();

                var databaseName = GetDatabaseName();
                var phTime = GetPhilippineTime();
                var timestamp = phTime.ToString("MMM_dd_yyyy_HHmm");
                var backupFileName = $"{databaseName}_Backup_{timestamp}.bak";

                using (var connection = new SqlConnection(_connectionString))
                {
                    await connection.OpenAsync();

                    // Use just the filename - SQL Server will use its default location
                    var query = $"BACKUP DATABASE [{databaseName}] TO DISK = '{backupFileName}'";

                    using var command = new SqlCommand(query, connection);
                    command.CommandTimeout = 300; // 5 minutes

                    await command.ExecuteNonQueryAsync();
                }

                // Record this backup in our history file
                RecordBackupInHistory(backupFileName, phTime);

                return (true, $"Pharmacy data has been successfully backed up. File: {backupFileName}");
            }
            catch (SqlException ex)
            {
                return (false, $"Could not create backup. Error: {ex.Message}");
            }
            catch (Exception ex)
            {
                return (false, $"Backup process failed. Error: {ex.Message.Split('.')[0]}");
            }
        }

        private void EnsureMaxBackupsLimit()
        {
            try
            {
                var backups = GetAllBackups();

                // If we have 5 or more backups, we need to delete the oldest ones until we have 4 (making room for the new one)
                // Actually user asked for "Max backups is 5". 
                // So if we have 5, we delete 1 (result 4) then add 1 (result 5).

                if (backups.Count >= MaxBackups)
                {
                    var backupsToDeleteCount = backups.Count - MaxBackups + 1;
                    var backupsToDelete = backups.OrderBy(b => b.LastWriteTime).Take(backupsToDeleteCount).ToList();

                    foreach (var backup in backupsToDelete)
                    {
                        if (!string.IsNullOrEmpty(backup.Name))
                        {
                            DeleteBackup(backup.Name);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                // Log or handle, but don't stop the backup if cleanup fails?
                // Ideally we should log this.
                Console.WriteLine($"Error enforcing backup limit: {ex.Message}");
            }
        }

        public async Task<(bool Success, string Message)> RestoreBackupAsync(string fileName)
        {
            try
            {
                if (string.IsNullOrEmpty(fileName))
                {
                    return (false, "Please select a backup file to restore from");
                }

                string backupFilePath;

                // Check if it's a local uploaded file
                var localFilePath = Path.Combine(_backupPath, fileName);
                if (File.Exists(localFilePath))
                {
                    backupFilePath = localFilePath;
                }
                else
                {
                    // It's a SQL Server backup file - use just the filename
                    backupFilePath = fileName;
                }

                var databaseName = GetDatabaseName();
                var masterConnectionString = GetMasterConnectionString();

                using (var connection = new SqlConnection(masterConnectionString))
                {
                    await connection.OpenAsync();
                    await SetDatabaseSingleUserMode(connection, databaseName);

                    try
                    {
                        var restoreQuery = $@"
                            RESTORE DATABASE [{databaseName}] 
                            FROM DISK = @backupPath
                            WITH REPLACE, RECOVERY";

                        using var command = new SqlCommand(restoreQuery, connection);
                        command.Parameters.AddWithValue("@backupPath", backupFilePath);
                        command.CommandTimeout = 600; // 10 minutes

                        await command.ExecuteNonQueryAsync();

                        return (true, $"Pharmacy data has been successfully restored from backup: {fileName}");
                    }
                    finally
                    {
                        await SetDatabaseMultiUserMode(connection, databaseName);
                    }
                }
            }
            catch (SqlException ex)
            {
                return (false, $"Could not restore data. Error: {ex.Message}");
            }
            catch (Exception ex)
            {
                return (false, $"Restore process failed. Error: {ex.Message.Split('.')[0]}");
            }
        }

        public (bool Success, string Message) DeleteBackup(string fileName)
        {
            try
            {
                var localFilePath = Path.Combine(_backupPath, fileName);

                if (File.Exists(localFilePath))
                {
                    File.Delete(localFilePath);
                    RemoveBackupFromHistory(fileName);
                    return (true, $"Local backup file has been deleted: {fileName}");
                }
                else
                {
                    // It's likely a SQL Server backup. 
                    // We can't easily access the file system of the SQL Server if it's remote, 
                    // but we can try to use xp_delete_file or just remove from history.
                    // For safety and since we tracked it via history, we will remove it from history.
                    // If we want to be aggressive, we could try to find the path and delete it if local.

                    RemoveBackupFromHistory(fileName);
                    return (true, $"Backup removed from list: {fileName}. Note: Physical file on SQL Server might remain if not accessible.");
                }
            }
            catch (Exception ex)
            {
                return (false, $"Could not delete backup. Error: {ex.Message.Split('.')[0]}");
            }
        }

        public (byte[]? Content, string? FileName) GetBackupFile(string fileName)
        {
            try
            {
                var localFilePath = Path.Combine(_backupPath, fileName);
                if (File.Exists(localFilePath))
                {
                    return (File.ReadAllBytes(localFilePath), fileName);
                }
                return (null, null);
            }
            catch
            {
                return (null, null);
            }
        }

        public async Task<(bool Success, string Message)> UploadBackupAsync(IFormFile backupFile)
        {
            try
            {
                EnsureBackupDirectoryExists();

                if (backupFile == null || backupFile.Length == 0)
                {
                    return (false, "Please select a file to upload");
                }

                if (Path.GetExtension(backupFile.FileName).ToLower() != ".bak")
                {
                    return (false, "Only backup files (.bak) are allowed");
                }

                var filePath = Path.Combine(_backupPath, backupFile.FileName);

                if (File.Exists(filePath))
                {
                    var timestamp = GetPhilippineTime().ToString("MMM_dd_yyyy_HHmm");
                    var fileNameWithoutExt = Path.GetFileNameWithoutExtension(backupFile.FileName);
                    var extension = Path.GetExtension(backupFile.FileName);
                    var newFileName = $"{fileNameWithoutExt}_{timestamp}{extension}";
                    filePath = Path.Combine(_backupPath, newFileName);
                }

                using (var stream = new FileStream(filePath, FileMode.Create))
                {
                    await backupFile.CopyToAsync(stream);
                }

                return (true, $"Backup uploaded successfully: {Path.GetFileName(filePath)}");
            }
            catch (Exception ex)
            {
                return (false, $"Upload failed. Error: {ex.Message.Split('.')[0]}");
            }
        }

        public List<BackupInfo> GetAllBackups()
        {
            var allBackups = new List<BackupInfo>();

            try
            {
                var sqlBackups = GetSqlServerBackupsFromHistory();
                allBackups.AddRange(sqlBackups);

                EnsureBackupDirectoryExists();
                var localFiles = Directory.GetFiles(_backupPath, "*.bak")
                                         .Where(f => !f.EndsWith("backup_history.txt"))
                                         .Select(f => new FileInfo(f))
                                         .Select(f => new BackupInfo
                                         {
                                             FullName = f.FullName,
                                             Name = f.Name,
                                             LastWriteTime = f.LastWriteTime,
                                             Length = f.Length,
                                             IsLocalFile = true,
                                             BackupType = "Local Upload"
                                         })
                                         .OrderByDescending(f => f.LastWriteTime)
                                         .ToList();

                allBackups.AddRange(localFiles);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error getting backups: {ex.Message}");
            }

            return allBackups.OrderByDescending(b => b.LastWriteTime).ToList();
        }

        public DateTime? GetLatestBackupTime()
        {
            var backups = GetAllBackups();
            var latest = backups.FirstOrDefault();
            return latest?.LastWriteTime;
        }

        public string GetSqlServerBackupPath()
        {
            try
            {
                using (var connection = new SqlConnection(_connectionString))
                {
                    connection.Open();
                    var query = @"SELECT SERVERPROPERTY('InstanceDefaultBackupPath') as BackupPath";
                    using var command = new SqlCommand(query, connection);
                    var result = command.ExecuteScalar();
                    return result?.ToString() ?? @"C:\Program Files\Microsoft SQL Server\MSSQL\Backup";
                }
            }
            catch
            {
                return "SQL Server default backup location";
            }
        }

        public string GetLocalBackupPath()
        {
            return _backupPath;
        }

        // Helpers

        private DateTime GetPhilippineTime()
        {
            return DateTime.UtcNow.AddHours(8);
        }

        // Helpers

        private void EnsureBackupDirectoryExists()
        {
            if (!Directory.Exists(_backupPath))
            {
                Directory.CreateDirectory(_backupPath);
            }
        }

        private string GetDatabaseName()
        {
            var builder = new SqlConnectionStringBuilder(_connectionString);
            return builder.InitialCatalog;
        }

        private string GetMasterConnectionString()
        {
            var builder = new SqlConnectionStringBuilder(_connectionString);
            builder.InitialCatalog = "master";
            return builder.ConnectionString;
        }

        private async Task SetDatabaseSingleUserMode(SqlConnection connection, string databaseName)
        {
            var query = $@"
                IF EXISTS (SELECT * FROM sys.databases WHERE name = '{databaseName}' AND state = 0)
                BEGIN
                    ALTER DATABASE [{databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                END";
            using var command = new SqlCommand(query, connection);
            await command.ExecuteNonQueryAsync();
        }

        private async Task SetDatabaseMultiUserMode(SqlConnection connection, string databaseName)
        {
            var query = $@"
                IF EXISTS (SELECT * FROM sys.databases WHERE name = '{databaseName}')
                BEGIN
                    ALTER DATABASE [{databaseName}] SET MULTI_USER;
                END";
            using var command = new SqlCommand(query, connection);
            await command.ExecuteNonQueryAsync();
        }

        private void RecordBackupInHistory(string fileName, DateTime backupDate)
        {
            try
            {
                EnsureBackupDirectoryExists();
                var historyEntry = $"{fileName}|{backupDate:yyyy-MM-dd HH:mm:ss}";

                var existingEntries = new List<string>();
                if (File.Exists(_backupHistoryFile))
                {
                    existingEntries = File.ReadAllLines(_backupHistoryFile).ToList();
                }

                if (!existingEntries.Any(e => e.StartsWith(fileName + "|")))
                {
                    existingEntries.Insert(0, historyEntry);
                    // We handle limit in EnsureMaxBackupsLimit, but we can also limit history file size here basically
                    if (existingEntries.Count > 100) existingEntries = existingEntries.Take(100).ToList();
                    File.WriteAllLines(_backupHistoryFile, existingEntries);
                }
            }
            catch { }
        }

        private void RemoveBackupFromHistory(string fileName)
        {
            try
            {
                if (File.Exists(_backupHistoryFile))
                {
                    var entries = File.ReadAllLines(_backupHistoryFile)
                                             .Where(e => !e.StartsWith(fileName + "|"))
                                             .ToArray();
                    File.WriteAllLines(_backupHistoryFile, entries);
                }
            }
            catch { }
        }

        private List<BackupInfo> GetSqlServerBackupsFromHistory()
        {
            var backups = new List<BackupInfo>();
            try
            {
                if (File.Exists(_backupHistoryFile))
                {
                    var lines = File.ReadAllLines(_backupHistoryFile);
                    foreach (var line in lines)
                    {
                        var parts = line.Split('|');
                        if (parts.Length >= 2)
                        {
                            var fileName = parts[0].Trim();
                            if (DateTime.TryParse(parts[1].Trim(), out var backupDate))
                            {
                                backups.Add(new BackupInfo
                                {
                                    FullName = fileName,
                                    Name = fileName,
                                    LastWriteTime = backupDate,
                                    Length = 10485760, // Dummy size
                                    IsLocalFile = false,
                                    BackupType = "SQL Server"
                                });
                            }
                        }
                    }
                }
            }
            catch { }
            return backups;
        }
    }
}

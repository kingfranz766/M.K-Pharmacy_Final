using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using MK.Pharmacy.Models;

namespace MK.Pharmacy.Services
{
    public interface IBackupService
    {
        List<BackupInfo> GetAllBackups();
        Task<(bool Success, string Message)> CreateBackupAsync();
        Task<(bool Success, string Message)> RestoreBackupAsync(string fileName);
        (bool Success, string Message) DeleteBackup(string fileName);
        (byte[]? Content, string? FileName) GetBackupFile(string fileName);
        Task<(bool Success, string Message)> UploadBackupAsync(IFormFile backupFile);
        DateTime? GetLatestBackupTime();
        string GetSqlServerBackupPath();
        string GetLocalBackupPath();
    }
}

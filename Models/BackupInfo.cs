using System;

namespace MK.Pharmacy.Models
{
    public class BackupInfo
    {
        public string? FullName { get; set; }
        public string? Name { get; set; }
        public DateTime LastWriteTime { get; set; }
        public long Length { get; set; }
        public bool IsLocalFile { get; set; }
        public string? BackupType { get; set; } // "SQL Server" or "Local Upload"
    }
}

using Microsoft.EntityFrameworkCore;
using MK.Pharmacy.Data;
using MK.Pharmacy.Models;

namespace MK.Pharmacy.Services
{
    public class AuditService
    {
        private readonly CoreLinkContext _context;
        private readonly IHttpContextAccessor _httpContextAccessor;

        public AuditService(CoreLinkContext context, IHttpContextAccessor httpContextAccessor)
        {
            _context = context;
            _httpContextAccessor = httpContextAccessor;
        }

        public async Task LogAsync(string action, string domain, string? details = null, int? recordId = null)
        {
            var httpContext = _httpContextAccessor.HttpContext;
            int? userId = httpContext?.Session.GetInt32("UserId");
            string? userName = httpContext?.Session.GetString("UserName");

            string? userRole = null;

            if (userId.HasValue)
            {
                userRole = await _context.Users
                    .Where(u => u.Id == userId.Value)
                    .Select(u => u.Role)
                    .FirstOrDefaultAsync();
            }

            var log = new AuditLog
            {
                UserId = userId ?? 0,
                UserName = userName,
                UserRole = userRole,
                Action = action,
                Domain = domain,
                RecordId = recordId,
                Details = details,
                Timestamp = DateTime.UtcNow
            };

            _context.AuditLogs.Add(log);
            await _context.SaveChangesAsync();
        }

    }
}

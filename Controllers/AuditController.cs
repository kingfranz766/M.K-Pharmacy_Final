using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MK.Pharmacy.Data;
using MK.Pharmacy.Models;
using MK.Pharmacy.Services;

namespace MK.Pharmacy.Controllers
{
    public class AuditController : Controller
    {
        private readonly CoreLinkContext _context;

        public AuditController(CoreLinkContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            var storeId = HttpContext.Session.GetInt32("StoreId");
            if (storeId == null)
            {
                TempData["Error"] = "You need to be logged-in to access Corelink.";
                return RedirectToAction("Index", "Login");
            }

            var audits = await _context.AuditLogs
            .Where(a => a.User.StoreId == storeId)
            .OrderByDescending(a => a.Timestamp)
            .ToListAsync();

            var model = new AuditViewModel
            {
                AuditLogs = audits
            };

            return View(model);
        }


    }
}

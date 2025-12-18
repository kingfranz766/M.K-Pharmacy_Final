using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MK.Pharmacy.Data;
using MK.Pharmacy.Models;
using MK.Pharmacy.Services;

namespace MK.Pharmacy.Controllers
{
    public class PurchaseOrderController : Controller
    {
        private readonly CoreLinkContext _context;
        private readonly AuditService _auditService;

        public PurchaseOrderController(CoreLinkContext context, AuditService auditService)
        {
            _context = context;
            _auditService = auditService;
        }

        public async Task<IActionResult> Index()
        {
            var storeId = HttpContext.Session.GetInt32("StoreId");
            if (storeId == null)
            {
                TempData["Error"] = "You need to be logged-in to access Corelink.";
                return RedirectToAction("Index", "Login");
            }

            var pos = await _context.PurchaseOrders
                .Where(p => p.StoreId == storeId)
                .Include(p => p.Items)
                .ThenInclude(i => i.Product)
                .OrderByDescending(p => p.CreatedAt)
                .ToListAsync();

            var products = await _context.Products
                 .Where(p => p.StoreId == storeId && !p.IsArchived)
                 .OrderBy(p => p.Name)
                 .ToListAsync();

            var model = new PurchaseOrderViewModel
            {
                PurchaseOrders = pos,
                Products = products
            };

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(string poNumber, string supplier, Dictionary<int, int> items)
        {
            var storeId = HttpContext.Session.GetInt32("StoreId");
            if (storeId == null) return RedirectToAction("Index", "Login");

            if (string.IsNullOrWhiteSpace(poNumber) || items == null || !items.Any())
            {
                TempData["ErrorMessage"] = "Invalid PO details.";
                return RedirectToAction("Index");
            }

            // Check if PO Number exists
            if (await _context.PurchaseOrders.AnyAsync(p => p.StoreId == storeId && p.PONumber == poNumber))
            {
                TempData["ErrorMessage"] = "PO Number already exists.";
                return RedirectToAction("Index");
            }

            var po = new PurchaseOrder
            {
                StoreId = storeId.Value,
                PONumber = poNumber,
                Supplier = supplier,
                Status = "Pending"
            };

            foreach (var item in items)
            {
                if (item.Value > 0)
                {
                    po.Items.Add(new PurchaseOrderItem
                    {
                        ProductId = item.Key,
                        QuantityOrdered = item.Value,
                        QuantityReceived = 0
                    });
                }
            }

            _context.PurchaseOrders.Add(po);
            await _context.SaveChangesAsync();

            await _auditService.LogAsync(
                 action: "Create",
                 domain: "PurchaseOrder",
                 recordId: po.Id,
                 details: $"Created PO {po.PONumber} for {supplier ?? "Unknown"}"
             );

            TempData["SuccessMessage"] = "Purchase Order created successfully.";
            return RedirectToAction("Index");
        }
    }
}

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using MK.Pharmacy.Data;
using MK.Pharmacy.Models;

namespace MK.Pharmacy.Controllers
{
    public class SalesController : Controller
    {
        private readonly CoreLinkContext _context;
        private readonly Services.PdfReportService _pdfService;
        private readonly Services.AuditService _auditService;

        public SalesController(CoreLinkContext context, Services.PdfReportService pdfService, Services.AuditService auditService)
        {
            _context = context;
            _pdfService = pdfService;
            _auditService = auditService;
        }

        public async Task<IActionResult> Index(string range = "today", DateTime? startDate = null, DateTime? endDate = null)
        {
            var storeId = HttpContext.Session.GetInt32("StoreId");
            if (storeId == null)
            {
                TempData["Error"] = "You need to be logged-in to access Corelink.";
                return RedirectToAction("Index", "Login");
            }

            var (dateStart, dateEnd) = GetDateRange(range, startDate, endDate);

            // Set custom date values for form
            if (range == "custom" && startDate.HasValue && endDate.HasValue)
            {
                ViewBag.CustomStartDate = startDate.Value.ToString("yyyy-MM-dd");
                ViewBag.CustomEndDate = endDate.Value.ToString("yyyy-MM-dd");
            }
            else
            {
                ViewBag.CustomStartDate = "";
                ViewBag.CustomEndDate = "";
            }

            var products = await _context.Products
                .Include(p => p.Brand)
                .Where(p => p.StoreId == storeId && !p.IsArchived)
                .OrderBy(p => p.Name)
                .ToListAsync();

            var sales = await _context.Sales
                .Include(s => s.Product)
                .ThenInclude(p => p.Brand)
                .Include(s => s.Transaction)
                .Where(s => s.StoreId == storeId)
                .Where(s => range != "all" ? s.Date >= dateStart.AddHours(-8) && s.Date <= dateEnd.AddHours(-8) : true)
                .OrderByDescending(s => s.Date)
                .ToListAsync();

            var totalRevenue = sales.Sum(s => s.Total);
            var salesByBrand = sales
                .Where(s => s.Product?.Brand != null)
                .GroupBy(s => s.Product.Brand.Name)
                .Select(g => new SalesByBrandDto
                {
                    BrandName = g.Key,
                    TotalRevenue = g.Sum(s => s.Total),
                    Percentage = totalRevenue > 0
                        ? (float)(g.Sum(s => s.Total) / totalRevenue * 100) // ✅ Use s.Total instead of calculation
                        : 0
                })
                .ToList();

            var salesOrders = sales.Count;
            var productsPriced = sales.Select(s => s.Product?.Sku).Where(s => s != null).Distinct().Count();
            var salesRevenue = totalRevenue;

            var fastMoving = sales
                .Where(s => s.Product != null)
                .GroupBy(s => s.Product!.Name)
                .Select(g => new ProductPerformanceDto
                {
                    ProductName = g.Key,
                    UnitsSold = g.Sum(s => s.Quantity),
                    TotalRevenue = g.Sum(s => s.Total)
                })
                .OrderByDescending(x => x.UnitsSold)
                .Take(5)
                .ToList();

            var slowMoving = sales
                .Where(s => s.Product != null)
                .GroupBy(s => s.Product!.Name)
                .Select(g => new ProductPerformanceDto
                {
                    ProductName = g.Key,
                    UnitsSold = g.Sum(s => s.Quantity),
                    TotalRevenue = g.Sum(s => s.Total)
                })
                .OrderBy(x => x.UnitsSold)
                .Take(5)

                .ToList();

            var transactionQuery = _context.Transactions
                .Where(t => t.Sales.Any(s => s.StoreId == storeId));

            if (range.ToLower() != "all")
            {
                transactionQuery = transactionQuery.Where(t => t.TransactionDate >= dateStart.AddHours(-8) && t.TransactionDate <= dateEnd.AddHours(-8));
            }

            var transactions = await transactionQuery.ToListAsync();

            var customerStats = transactions
                 .GroupBy(t => t.CustomerType)
                 .Select(g => new ChartDataDto
                 {
                     Label = string.IsNullOrEmpty(g.Key) ? "Regular" : g.Key,
                     Value = g.Count()
                 })
                 .ToList();

            var viewModel = new SalesViewModel
            {
                Products = products,
                Sales = sales,
                SalesByBrand = salesByBrand,
                SelectedRange = range,
                SalesOrders = salesOrders,
                ProductsPriced = productsPriced,
                SalesRevenue = salesRevenue,
                FastMovingProducts = fastMoving,
                SlowMovingProducts = slowMoving,
                CustomerTypeStats = customerStats
            };

            ViewBag.RangeOptions = new SelectList(
                new[]
                {
                    new { Value = "today", Text = "Today" },
                    new { Value = "week", Text = "This Week" },
                    new { Value = "last-week", Text = "Last Week" },
                    new { Value = "month", Text = "This Month" },
                    new { Value = "last-month", Text = "Last Month" },
                    new { Value = "quarter", Text = "This Quarter" },
                    new { Value = "year", Text = "This Year" },
                    new { Value = "all", Text = "All Time" },
                    new { Value = "custom", Text = "Custom Range" }
                }, "Value", "Text", viewModel.SelectedRange);

            ViewBag.Range = range;
            ViewBag.StartDate = dateStart;
            ViewBag.EndDate = dateEnd;
            ViewBag.DateRangeDisplay = GetDateRangeDisplay(range, dateStart, dateEnd, startDate, endDate);

            return View(viewModel);
        }

        private (DateTime start, DateTime end) GetDateRange(string range, DateTime? customStart = null, DateTime? customEnd = null)
        {
            var now = Services.TimeZoneHelper.GetManilaTime();

            // Handle custom range
            if (range.ToLower() == "custom" && customStart.HasValue && customEnd.HasValue)
            {
                return (customStart.Value.Date, customEnd.Value.Date.AddHours(23).AddMinutes(59).AddSeconds(59));
            }

            switch (range.ToLower())
            {
                case "today":
                    var todayStart = now.Date;
                    var todayEnd = now.Date.AddHours(23).AddMinutes(59).AddSeconds(59);
                    return (todayStart, todayEnd);

                case "week":
                    var startOfWeek = now.Date.AddDays(-(int)now.DayOfWeek + (int)DayOfWeek.Sunday);
                    var endOfWeek = startOfWeek.AddDays(6);
                    return (startOfWeek, endOfWeek);

                case "last-week":
                    var startOfLastWeek = now.Date.AddDays(-(int)now.DayOfWeek + (int)DayOfWeek.Sunday - 7);
                    var endOfLastWeek = startOfLastWeek.AddDays(6);
                    return (startOfLastWeek, endOfLastWeek);

                case "month":
                    var startOfMonth = new DateTime(now.Year, now.Month, 1);
                    var endOfMonth = startOfMonth.AddMonths(1).AddDays(-1);
                    return (startOfMonth, endOfMonth);

                case "last-month":
                    var startOfLastMonth = new DateTime(now.Year, now.Month, 1).AddMonths(-1);
                    var endOfLastMonth = startOfLastMonth.AddMonths(1).AddDays(-1);
                    return (startOfLastMonth, endOfLastMonth);

                case "quarter":
                    int quarterNumber = (now.Month - 1) / 3 + 1;
                    var startOfQuarter = new DateTime(now.Year, (quarterNumber - 1) * 3 + 1, 1);
                    var endOfQuarter = startOfQuarter.AddMonths(3).AddDays(-1);
                    return (startOfQuarter, endOfQuarter);

                case "year":
                    var startOfYear = new DateTime(now.Year, 1, 1);
                    var endOfYear = new DateTime(now.Year, 12, 31);
                    return (startOfYear, endOfYear);

                case "all":
                default:
                    return (DateTime.MinValue, DateTime.MaxValue);
            }
        }

        private string GetDateRangeDisplay(string range, DateTime startDate, DateTime endDate, DateTime? customStart = null, DateTime? customEnd = null)
        {
            switch (range.ToLower())
            {
                case "today":
                    return $"{startDate:MMM dd, yyyy}";
                case "week":
                    return $"{startDate:MMM dd} - {endDate:MMM dd, yyyy}";
                case "last-week":
                    return $"{startDate:MMM dd} - {endDate:MMM dd, yyyy}";
                case "month":
                    return startDate.ToString("MMMM yyyy");
                case "last-month":
                    return startDate.ToString("MMMM yyyy");
                case "quarter":
                    int quarter = (startDate.Month - 1) / 3 + 1;
                    return $"Q{quarter} {startDate.Year}";
                case "year":
                    return startDate.Year.ToString();
                case "all":
                    return "All Time";
                case "custom":
                    if (customStart.HasValue && customEnd.HasValue)
                    {
                        return $"{customStart.Value:MMM dd, yyyy} - {customEnd.Value:MMM dd, yyyy}";
                    }
                    return "Custom Range";
                default:
                    return $"{startDate:MMM dd, yyyy} - {endDate:MMM dd, yyyy}";
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult UpdatePrice(InventoryViewModel model)
        {
            var product = _context.Products.Find(model.EditedProduct.Id);
            if (product != null)
            {
                product.SellingPrice = model.EditedProduct.SellingPrice;
                _context.SaveChanges();
                TempData["SuccessMessage"] = "Price updated successfully!";
            }
            return RedirectToAction("Index");
        }

        [HttpGet]
        public async Task<IActionResult> ExportPdf(string range = "today", DateTime? startDate = null, DateTime? endDate = null)
        {
            var storeId = HttpContext.Session.GetInt32("StoreId");
            if (storeId == null) return RedirectToAction("Index", "Login");

            var (dateStart, dateEnd) = GetDateRange(range, startDate, endDate);

            var sales = await _context.Sales
                .Include(s => s.Product)
                .ThenInclude(p => p.Brand)
                .Include(s => s.Transaction)
                .Where(s => s.StoreId == storeId)
                .Where(s => range != "all" ? s.Date >= dateStart.AddHours(-8) && s.Date <= dateEnd.AddHours(-8) : true)
                .OrderByDescending(s => s.Date)
                .ToListAsync();

            var totalRevenue = sales.Sum(s => s.Total);
            var customerStats = sales
                 .Where(s => s.Transaction != null)
                 .GroupBy(s => s.Transaction.CustomerType)
                 .Select(g => new ChartDataDto
                 {
                     Label = string.IsNullOrEmpty(g.Key) ? "Regular" : g.Key,
                     Value = g.Count()
                 })
                 .ToList();

            var viewModel = new SalesViewModel
            {
                Sales = sales,
                SalesOrders = sales.Count,
                ProductsPriced = sales.Select(s => s.Product?.Sku).Where(s => s != null).Distinct().Count(),
                SalesRevenue = totalRevenue,
                CustomerTypeStats = customerStats
            };

            var rangeDisplay = GetDateRangeDisplay(range, dateStart, dateEnd, startDate, endDate);
            var userName = HttpContext.Session.GetString("UserName") ?? "User";

            var pdfBytes = _pdfService.GenerateSalesReport(viewModel, rangeDisplay, userName);

            await _auditService.LogAsync(
                action: "Create",
                domain: "Export",
                details: $"Exported sales report for range: {range} ({rangeDisplay})"
            );

            return File(pdfBytes, "application/pdf", $"Sales_Report_{range}_{DateTime.Now:yyyyMMddHHmmss}.pdf");
        }
    }
}
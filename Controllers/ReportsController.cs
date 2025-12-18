using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using MK.Pharmacy.Data;
using MK.Pharmacy.Data;
using MK.Pharmacy.Models;
using MK.Pharmacy.Services;

namespace MK.Pharmacy.Controllers
{
    public class ReportsController : Controller
    {
        private readonly CoreLinkContext _context;
        private readonly PdfReportService _pdfReportService;
        private readonly AuditService _auditService;

        public ReportsController(CoreLinkContext context, PdfReportService pdfReportService, AuditService auditService)
        {
            _context = context;
            _pdfReportService = pdfReportService;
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

            var viewModel = await GetReportViewModel(storeId.Value, range, startDate, endDate);

            // Populate ViewBags for UI controls
            var (rangeStart, rangeEnd) = GetDateRange(range);
            if (range.ToLower() == "custom" && startDate.HasValue && endDate.HasValue)
            {
                rangeStart = startDate.Value;
                rangeEnd = endDate.Value.AddHours(23).AddMinutes(59).AddSeconds(59);
                ViewBag.CustomStartDate = startDate.Value.ToString("yyyy-MM-dd");
                ViewBag.CustomEndDate = endDate.Value.ToString("yyyy-MM-dd");
            }
            else
            {
                ViewBag.CustomStartDate = "";
                ViewBag.CustomEndDate = "";
            }

            ViewBag.Range = range;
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
                }, "Value", "Text", range);

            ViewBag.StartDate = rangeStart;
            ViewBag.EndDate = rangeEnd;
            ViewBag.DateRangeDisplay = GetDateRangeDisplay(range, rangeStart, rangeEnd, startDate, endDate);

            return View(viewModel);
        }

        public async Task<IActionResult> ExportPdf(string range = "today", DateTime? startDate = null, DateTime? endDate = null)
        {
            var storeId = HttpContext.Session.GetInt32("StoreId");
            if (storeId == null) return RedirectToAction("Index", "Login");

            var viewModel = await GetReportViewModel(storeId.Value, range, startDate, endDate);

            // Calculate range display for PDF title
            var (rangeStart, rangeEnd) = GetDateRange(range);
            if (range.ToLower() == "custom" && startDate.HasValue && endDate.HasValue)
            {
                rangeStart = startDate.Value;
                rangeEnd = endDate.Value.AddHours(23).AddMinutes(59).AddSeconds(59);
            }
            var rangeDisplay = GetDateRangeDisplay(range, rangeStart, rangeEnd, startDate, endDate);
            var userName = HttpContext.Session.GetString("UserName") ?? "Admin";

            var pdfBytes = _pdfReportService.GenerateDashboardReport(viewModel, rangeDisplay, userName);

            await _auditService.LogAsync(
                action: "Create",
                domain: "Export",
                details: $"Exported comprehensive report for range: {range} ({rangeDisplay})"
            );

            return File(pdfBytes, "application/pdf", $"MKPharmacy_Report_{DateTime.Now:yyyyMMdd_HHmm}.pdf");
        }

        private async Task<ReportsViewModel> GetReportViewModel(int storeId, string range, DateTime? startDate, DateTime? endDate)
        {
            DateTime rangeStartDate, rangeEndDate;

            if (range.ToLower() == "custom" && startDate.HasValue && endDate.HasValue)
            {
                rangeStartDate = startDate.Value.Date;
                rangeEndDate = endDate.Value.Date.AddHours(23).AddMinutes(59).AddSeconds(59);
            }
            else
            {
                (rangeStartDate, rangeEndDate) = GetDateRange(range);
            }

            var products = await _context.Products
                .Where(p => p.StoreId == storeId && !p.IsArchived)
                .ToListAsync();

            var expenses = await _context.Expenses
                .Where(f => f.StoreId == storeId &&
                           (range == "all" || (f.Date >= rangeStartDate.AddHours(-8) && f.Date <= rangeEndDate.AddHours(-8))))
                .OrderBy(f => f.Date)
                .ToListAsync();

            var salesQuery = _context.Sales
                .Where(s => s.StoreId == storeId)
                .Include(s => s.Product)
                .ThenInclude(p => p.Category)
                .Include(s => s.Transaction)
                .AsQueryable();

            if (range.ToLower() != "all")
            {
                salesQuery = salesQuery.Where(s => s.Date >= rangeStartDate.AddHours(-8) && s.Date <= rangeEndDate.AddHours(-8));
            }

            var sales = await salesQuery.ToListAsync();

            // Fetch Transactions for Payment/Customer Analysis
            var transactions = await _context.Transactions
                .Where(t => t.Cashier != null &&
                           t.Cashier.StoreId == storeId &&
                           (range == "all" || (t.TransactionDate >= rangeStartDate.AddHours(-8) && t.TransactionDate <= rangeEndDate.AddHours(-8))))
                .OrderBy(t => t.TransactionDate)
                .ToListAsync();

            var paymentStats = transactions
                .GroupBy(t => t.PaymentMethod)
                .Select(g => new ChartDataDto
                {
                    Label = (string.IsNullOrEmpty(g.Key) ? "Cash" : g.Key) == "Digital" ? "Gcash" : (string.IsNullOrEmpty(g.Key) ? "Cash" : g.Key),
                    Value = g.Sum(t => t.Total)
                })
                .ToList();

            var salesWithProducts = sales
                .Join(products,
                      s => s.ProductId,
                      p => p.Id,
                      (s, p) => new { s.Quantity, s.UnitPrice, s.Total, p.CostPrice })
                .ToList();

            var totalSales = sales.Sum(x => x.Total);
            var unitsSold = sales.Sum(x => x.Quantity);

            var transactionIds = sales.Select(s => s.TransactionId).Distinct().ToList();
            var avgOrderValue = transactionIds.Any()
                ? totalSales / transactionIds.Count
                : 0;

            var totalCost = salesWithProducts.Sum(x => x.Quantity * x.CostPrice);
            var grossMargin = totalSales > 0 ? (totalSales - totalCost) / totalSales * 100 : 0;

            // Inventory Valuation
            var inventoryTotalCost = products.Sum(p => p.CostPrice * p.QuantityOnHand);
            var inventoryTotalRevenue = products.Sum(p => p.SellingPrice * p.QuantityOnHand);

            // Expiring Batches (Next 90 Days)
            var today = DateOnly.FromDateTime(Services.TimeZoneHelper.GetManilaTime());
            var expiryThreshold = today.AddDays(90);

            var expiringBatches = await _context.ProductBatches
                .Include(b => b.Product)
                .Where(b => b.Product.StoreId == storeId && b.ExpirationDate > today && b.ExpirationDate <= expiryThreshold)
                .OrderBy(b => b.ExpirationDate)
                .Select(b => new ExpiringBatchDto
                {
                    BatchNumber = b.BatchNumber,
                    ProductName = b.Product.Name,
                    ExpirationDate = b.ExpirationDate,
                    Quantity = b.Quantity,
                    DaysUntilExpiry = b.ExpirationDate.DayNumber - today.DayNumber
                })
                .ToListAsync();

            List<string> salesTrendLabels;
            List<float> salesTrendData;
            var now = Services.TimeZoneHelper.GetManilaTime();

            // Adjust trend calculation for custom range
            if (range.ToLower() == "custom" && startDate.HasValue && endDate.HasValue)
            {
                var daysDiff = (endDate.Value - startDate.Value).Days + 1;

                if (daysDiff <= 31)
                {
                    // Show daily trend
                    salesTrendLabels = Enumerable.Range(0, daysDiff)
                        .Select(d => startDate.Value.AddDays(d).ToString("MMM dd"))
                        .ToList();
                    salesTrendData = Enumerable.Range(0, daysDiff)
                        .Select(d => sales
                            .Where(s => s.Date.AddHours(8).Date == startDate.Value.AddDays(d).Date)
                            .Sum(s => s.Total))
                        .ToList();
                }
                else if (daysDiff <= 365)
                {
                    // Show monthly trend
                    var months = new List<DateTime>();
                    var current = new DateTime(startDate.Value.Year, startDate.Value.Month, 1);
                    var end = new DateTime(endDate.Value.Year, endDate.Value.Month, 1);

                    while (current <= end)
                    {
                        months.Add(current);
                        current = current.AddMonths(1);
                    }

                    salesTrendLabels = months.Select(m => m.ToString("MMM yyyy")).ToList();
                    salesTrendData = months
                        .Select(m => sales
                            .Where(s => s.Date.AddHours(8).Year == m.Year && s.Date.AddHours(8).Month == m.Month)
                            .Sum(s => s.Total))
                        .ToList();
                }
                else
                {
                    // Show yearly trend
                    var years = sales.Select(s => s.Date.Year).Distinct().OrderBy(y => y).ToList();
                    salesTrendLabels = years.Select(y => y.ToString()).ToList();
                    salesTrendData = years
                        .Select(y => sales
                            .Where(s => s.Date.AddHours(8).Year == y)
                            .Sum(s => s.Total))
                        .ToList();
                }
            }
            else
            {
                switch (range.ToLower())
                {
                    case "today":
                        // For today, show hourly trend
                        salesTrendLabels = Enumerable.Range(0, 24)
                            .Select(h => $"{h:00}:00")
                            .ToList();
                        salesTrendData = Enumerable.Range(0, 24)
                                .Select(h => sales
                                    .Where(s => s.Date.AddHours(8).Hour == h && s.Date.AddHours(8).Date == now.Date)
                                    .Sum(s => s.Total))
                                .ToList();
                        break;

                    case "week":
                    case "last-week":
                        // For weekly ranges, show daily trend
                        var daysInWeek = 7;
                        salesTrendLabels = Enumerable.Range(0, daysInWeek)
                            .Select(d => rangeStartDate.AddDays(d).ToString("ddd"))
                            .ToList();
                        salesTrendData = Enumerable.Range(0, daysInWeek)
                            .Select(d => sales
                                .Where(s => s.Date.AddHours(8).Date == rangeStartDate.AddDays(d).Date)
                                .Sum(s => s.Total))
                            .ToList();
                        break;

                    case "month":
                    case "last-month":
                        int daysInMonth = DateTime.DaysInMonth(rangeStartDate.Year, rangeStartDate.Month);
                        salesTrendLabels = Enumerable.Range(1, daysInMonth).Select(d => d.ToString()).ToList();
                        salesTrendData = Enumerable.Range(1, daysInMonth)
                            .Select(d => sales
                                .Where(s => s.Date.AddHours(8).Day == d && s.Date.AddHours(8).Month == rangeStartDate.Month && s.Date.AddHours(8).Year == rangeStartDate.Year)
                                .Sum(s => s.Total))
                            .ToList();
                        break;

                    case "quarter":
                        int currentQuarter = (rangeStartDate.Month - 1) / 3 + 1;
                        var quarterMonths = Enumerable.Range((currentQuarter - 1) * 3 + 1, 3).ToList();
                        salesTrendLabels = quarterMonths.Select(m => new DateTime(rangeStartDate.Year, m, 1).ToString("MMM")).ToList();
                        salesTrendData = quarterMonths
                            .Select(m => sales
                                .Where(s => s.Date.AddHours(8).Month == m && s.Date.AddHours(8).Year == rangeStartDate.Year)
                                .Sum(s => s.Total))
                            .ToList();
                        break;

                    case "year":
                        salesTrendLabels = Enumerable.Range(1, 12)
                            .Select(m => new DateTime(rangeStartDate.Year, m, 1).ToString("MMM"))
                            .ToList();
                        salesTrendData = Enumerable.Range(1, 12)
                            .Select(m => sales
                                .Where(s => s.Date.AddHours(8).Month == m && s.Date.AddHours(8).Year == rangeStartDate.Year)
                                .Sum(s => s.Total))
                            .ToList();
                        break;

                    case "all":
                    default:
                        var years = sales.Select(s => s.Date.Year).Distinct().OrderBy(y => y).ToList();
                        salesTrendLabels = years.Select(y => y.ToString()).ToList();
                        salesTrendData = years
                            .Select(y => sales
                                .Where(s => s.Date.AddHours(8).Year == y)
                                .Sum(s => s.Total))
                            .ToList();
                        break;
                }
            }

            var topProducts = sales
                .GroupBy(s => s.ProductId)
                .Select(g => new
                {
                    ProductId = g.Key,
                    UnitsSold = g.Sum(x => x.Quantity),
                    TotalSales = g.Sum(x => x.Total)
                })
                .OrderByDescending(x => x.TotalSales)
                .Take(5)
                .ToList();

            var topSellingProducts = topProducts
                .Join(products, t => t.ProductId, p => p.Id, (t, p) => new TopSellingProductDto
                {
                    ProductName = p.Name,
                    UnitsSold = t.UnitsSold,
                    TotalSales = t.TotalSales,
                }).ToList();

            var lowStockProducts = products
                .Where(p => p.QuantityOnHand <= 10)
                .Select(p => new LowStockProductDto
                {
                    Sku = p.Sku,
                    ProductName = p.Name,
                    Quantity = p.QuantityOnHand
                })
                .OrderBy(p => p.Quantity)
                .ToList();

            var categoryMix = sales
                .Where(s => s.Product != null && s.Product.Category != null)
                .GroupBy(s => s.Product.Category.Name)
                .Select(g => new CategoryMixDto
                {
                    CategoryName = g.Key,
                    UnitsSold = g.Sum(x => x.Quantity)
                })
                .OrderByDescending(c => c.UnitsSold)
                .ToList();

            return new ReportsViewModel
            {
                Products = products,
                Sales = sales,
                TopSellingProducts = topSellingProducts,
                LowStockProducts = lowStockProducts,
                CategoryMix = categoryMix,
                TotalSales = totalSales,
                UnitsSold = unitsSold,
                AvgOrderValue = avgOrderValue,
                GrossMargin = grossMargin,
                SalesTrendLabels = salesTrendLabels,
                SalesTrendData = salesTrendData,
                InventoryTotalCost = inventoryTotalCost,
                InventoryTotalRevenue = inventoryTotalRevenue,
                ExpiringBatches = expiringBatches,
                PaymentMethodStats = paymentStats
            };
        }

        private (DateTime start, DateTime end) GetDateRange(string range)
        {
            var now = Services.TimeZoneHelper.GetManilaTime();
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
                    int quarter = (now.Month - 1) / 3 + 1;
                    var startOfQuarter = new DateTime(now.Year, (quarter - 1) * 3 + 1, 1);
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
                    return $"{startDate:MMM dd} - {endDate:MMM dd, yyyy}";
            }
        }
    }
}
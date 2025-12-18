using System.Globalization;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MK.Pharmacy.Data;
using MK.Pharmacy.Models;
using MK.Pharmacy.Services;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace MK.Pharmacy.Controllers
{
    public class FinanceController : Controller
    {
        private readonly CoreLinkContext _context;
        private readonly AuditService _auditService;
        private readonly PdfReportService _pdfService;
        private const decimal INCOME_TAX_RATE = 0.03m; // 3% income tax rate

        public FinanceController(CoreLinkContext context, AuditService auditService, PdfReportService pdfService)
        {
            _context = context;
            _auditService = auditService;
            _pdfService = pdfService;
        }

        [HttpGet]
        public async Task<IActionResult> Index(string range = "today", DateTime? startDate = null, DateTime? endDate = null)
        {
            var storeId = HttpContext.Session.GetInt32("StoreId");
            if (storeId == null)
            {
                TempData["Error"] = "You need to be logged-in to access Corelink.";
                return RedirectToAction("Index", "Login");
            }

            // Get date range based on selection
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

            ViewBag.SelectedRange = range;
            ViewBag.RangeOptions = new Dictionary<string, string>
            {
                {"today", "Today"},
                {"week", "This Week"},
                {"last-week", "Last Week"},
                {"month", "This Month"},
                {"last-month", "Last Month"},
                {"quarter", "This Quarter"},
                {"year", "This Year"},
                {"all", "All Time"},
                {"custom", "Custom Range"}
            };

            var vm = new FinanceViewModel();

            ViewBag.StartDate = dateStart;
            ViewBag.EndDate = dateEnd;
            ViewBag.DateRangeDisplay = GetDateRangeDisplay(range, dateStart, dateEnd, startDate, endDate);

            // Initialize collections to avoid null references
            vm.RevenueExpenseTrend = new List<RevenueExpensePoint>();
            vm.ExpenseBreakdown = new List<ExpenseBreakdownPoint>();
            vm.RecentExpenses = new List<FinanceExpenseDto>();

            // Transactions filtered by date (Adjusted for UTC+8)
            var transactions = _context.Transactions
                .Where(t =>
                    t.Cashier != null &&
                    t.Cashier.StoreId == storeId &&
                    (range == "all" || (t.TransactionDate >= dateStart.AddHours(-8) && t.TransactionDate <= dateEnd.AddHours(-8))));

            // Expenses filtered by date (Adjusted for UTC+8)
            var finances = _context.Expenses
                .Where(f =>
                    f.StoreId == storeId &&
                    (range == "all" || (f.Date >= dateStart.AddHours(-8) && f.Date <= dateEnd.AddHours(-8))));

            // Calculate Totals
            vm.TotalSales = await transactions.SumAsync(t => (float?)t.Total) ?? 0;
            vm.TotalExpenses = await finances.SumAsync(f => (float?)f.Amount) ?? 0;

            // Calculate Net Profit and Margin
            vm.NetProfit = vm.TotalSales - vm.TotalExpenses;
            vm.NetMargin = vm.TotalSales > 0 ? vm.NetProfit / vm.TotalSales : 0;

            // Calculate current month's Income Tax
            var manilaNow = TimeZoneHelper.GetManilaTime();
            var currentMonthStart = new DateTime(manilaNow.Year, manilaNow.Month, 1);
            var currentMonthEnd = currentMonthStart.AddMonths(1).AddDays(-1);

            var currentMonthTransactions = await _context.Transactions
                .Where(t =>
                    t.Cashier != null &&
                    t.Cashier.StoreId == storeId &&
                    t.TransactionDate >= currentMonthStart.AddHours(-8) &&
                    t.TransactionDate <= currentMonthEnd.AddHours(-8))
                .ToListAsync();

            // Current month Income Tax (3% of total sales)
            var currentMonthSales = currentMonthTransactions.Sum(t => t.Total);
            vm.CurrentMonthTax = (float)((decimal)currentMonthSales * INCOME_TAX_RATE);

            // Recent Expenses
            vm.RecentExpenses = await finances
                .OrderByDescending(f => f.Date)
                .Take(10)
                .Select(f => new FinanceExpenseDto
                {
                    Category = f.Category,
                    Amount = f.Amount,
                    Date = f.Date,
                    RefNo = f.RefNo
                })
                .ToListAsync();

            // Expense breakdown
            var breakdown = await finances
                .GroupBy(f => f.Category)
                .Select(g => new { Category = g.Key, Amount = g.Sum(f => f.Amount) })
                .ToListAsync();

            if (breakdown.Count != 0)
            {
                var totalExpenses = breakdown.Sum(b => b.Amount);
                vm.ExpenseBreakdown = breakdown
                    .Select(b => new ExpenseBreakdownPoint
                    {
                        Category = b.Category,
                        Amount = b.Amount,
                        Percentage = totalExpenses > 0 ? (double)(b.Amount / totalExpenses * 100) : 0
                    })
                    .ToList();
            }

            // Revenue vs Expenses trend
            await BuildRevenueExpenseTrend(vm, transactions, finances, range, dateStart, dateEnd);

            var today = TimeZoneHelper.GetManilaTime().Date;

            // Income Tax History (3% of sales)
            vm.MonthlyTaxHistory = await _context.Transactions
                .Where(t => t.Cashier != null && t.Cashier.StoreId == storeId && t.TransactionDate.AddHours(8).Year == today.Year)
                .GroupBy(t => new { Year = t.TransactionDate.AddHours(8).Year, Month = t.TransactionDate.AddHours(8).Month })
                .OrderBy(g => g.Key.Year)
                .ThenBy(g => g.Key.Month)
                .Select(g => new TaxHistoryPoint
                {
                    Label = $"{CultureInfo.CurrentCulture.DateTimeFormat.GetMonthName(g.Key.Month)} {g.Key.Year}",
                    Amount = (float)((decimal)(g.Sum(t => (float?)t.Total) ?? 0) * INCOME_TAX_RATE)
                })
                .Take(12)
                .ToListAsync();

            vm.YearlyTaxHistory = await _context.Transactions
                .Where(t => t.Cashier != null && t.Cashier.StoreId == storeId)
                .GroupBy(t => t.TransactionDate.AddHours(8).Year)
                .OrderBy(g => g.Key)
                .Select(g => new TaxHistoryPoint
                {
                    Label = g.Key.ToString(),
                    Amount = (float)((decimal)(g.Sum(t => (float?)t.Total) ?? 0) * INCOME_TAX_RATE)
                })
                .Take(3)
                .ToListAsync();
            return View(vm);
        }


        private (DateTime start, DateTime end) GetDateRange(string range, DateTime? customStart = null, DateTime? customEnd = null)
        {
            var now = TimeZoneHelper.GetManilaTime();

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
                case "last-week":
                    return $"{startDate:MMM dd} - {endDate:MMM dd, yyyy}";
                case "month":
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

        private async Task BuildRevenueExpenseTrend(FinanceViewModel vm,
            IQueryable<Transaction> transactions,
            IQueryable<Expense> finances,
            string range,
            DateTime startDate,
            DateTime endDate)
        {
            switch (range.ToLower())
            {
                case "today":
                    await BuildHourlyTrend(vm, transactions, finances, startDate, endDate);
                    break;
                case "week":
                case "last-week":
                    await BuildWeeklyTrend(vm, transactions, finances, startDate, endDate);
                    break;
                case "month":
                case "last-month":
                    await BuildMonthlyTrend(vm, transactions, finances, startDate, endDate);
                    break;
                case "quarter":
                    await BuildQuarterlyTrend(vm, transactions, finances, startDate, endDate);
                    break;
                case "year":
                    await BuildYearlyTrend(vm, transactions, finances, startDate, endDate);
                    break;
                case "all":
                    await BuildAllTimeTrend(vm, transactions, finances);
                    break;
                case "custom":
                    var duration = (endDate - startDate).Days;
                    if (duration <= 1)
                    {
                        await BuildHourlyTrend(vm, transactions, finances, startDate, endDate);
                    }
                    else if (duration <= 31)
                    {
                        await BuildMonthlyTrend(vm, transactions, finances, startDate, endDate);
                    }
                    else if (duration <= 120)
                    {
                        await BuildQuarterlyTrend(vm, transactions, finances, startDate, endDate);
                    }
                    else
                    {
                        await BuildYearlyTrend(vm, transactions, finances, startDate, endDate);
                    }
                    break;
                default:
                    await BuildMonthlyTrend(vm, transactions, finances, startDate, endDate);
                    break;
            }
        }

        private async Task BuildHourlyTrend(FinanceViewModel vm,
            IQueryable<Transaction> transactions,
            IQueryable<Expense> finances,
            DateTime startDate,
            DateTime endDate)
        {
            var revenueByHour = await transactions
                .GroupBy(t => t.TransactionDate.AddHours(8).Hour)
                .Select(g => new
                {
                    Hour = g.Key,
                    Revenue = g.Sum(t => (float?)t.Total) ?? 0
                })
                .OrderBy(x => x.Hour)
                .ToListAsync();

            var expensesByHour = await finances
                .GroupBy(f => f.Date.AddHours(8).Hour)
                .Select(g => new
                {
                    Hour = g.Key,
                    Expenses = g.Sum(f => (float?)f.Amount) ?? 0
                })
                .OrderBy(x => x.Hour)
                .ToListAsync();

            var allHours = Enumerable.Range(0, 24).Select(hour => hour).ToList();

            vm.RevenueExpenseTrend = allHours.Select(hour => new RevenueExpensePoint
            {
                Period = $"{hour:00}:00",
                Revenue = revenueByHour.FirstOrDefault(r => r.Hour == hour)?.Revenue ?? 0,
                Expenses = expensesByHour.FirstOrDefault(e => e.Hour == hour)?.Expenses ?? 0
            }).ToList();
        }

        private async Task BuildWeeklyTrend(FinanceViewModel vm,
            IQueryable<Transaction> transactions,
            IQueryable<Expense> finances,
            DateTime startDate,
            DateTime endDate)
        {
            var revenueByDay = await transactions
                .GroupBy(t => t.TransactionDate.AddHours(8).Date)
                .Select(g => new
                {
                    Date = g.Key,
                    Revenue = g.Sum(t => (float?)t.Total) ?? 0
                })
                .OrderBy(x => x.Date)
                .ToListAsync();

            var expensesByDay = await finances
                .GroupBy(f => f.Date.AddHours(8).Date)
                .Select(g => new
                {
                    Date = g.Key,
                    Expenses = g.Sum(f => (float?)f.Amount) ?? 0
                })
                .OrderBy(x => x.Date)
                .ToListAsync();

            var allDays = new List<DateTime>();
            for (var date = startDate; date <= endDate; date = date.AddDays(1))
            {
                allDays.Add(date);
            }

            vm.RevenueExpenseTrend = allDays.Select(date => new RevenueExpensePoint
            {
                Period = date.ToString("ddd"),
                Revenue = revenueByDay.FirstOrDefault(r => r.Date == date)?.Revenue ?? 0,
                Expenses = expensesByDay.FirstOrDefault(e => e.Date == date)?.Expenses ?? 0
            }).ToList();
        }

        private async Task BuildMonthlyTrend(FinanceViewModel vm,
            IQueryable<Transaction> transactions,
            IQueryable<Expense> finances,
            DateTime startDate,
            DateTime endDate)
        {
            var revenueByDay = await transactions
                .GroupBy(t => t.TransactionDate.AddHours(8).Date)
                .Select(g => new
                {
                    Date = g.Key,
                    Revenue = g.Sum(t => (float?)t.Total) ?? 0
                })
                .OrderBy(x => x.Date)
                .ToListAsync();

            var expensesByDay = await finances
                .GroupBy(f => f.Date.AddHours(8).Date)
                .Select(g => new
                {
                    Date = g.Key,
                    Expenses = g.Sum(f => (float?)f.Amount) ?? 0
                })
                .OrderBy(x => x.Date)
                .ToListAsync();

            var allDays = new List<DateTime>();
            for (var date = startDate; date <= endDate; date = date.AddDays(1))
            {
                allDays.Add(date);
            }

            vm.RevenueExpenseTrend = allDays.Select(date => new RevenueExpensePoint
            {
                Period = date.ToString("MMM dd"),
                Revenue = revenueByDay.FirstOrDefault(r => r.Date == date)?.Revenue ?? 0,
                Expenses = expensesByDay.FirstOrDefault(e => e.Date == date)?.Expenses ?? 0
            }).ToList();
        }

        private async Task BuildQuarterlyTrend(FinanceViewModel vm,
            IQueryable<Transaction> transactions,
            IQueryable<Expense> finances,
            DateTime startDate,
            DateTime endDate)
        {
            var revenueByMonth = await transactions
                .GroupBy(t => new { Year = t.TransactionDate.AddHours(8).Year, Month = t.TransactionDate.AddHours(8).Month })
                .Select(g => new
                {
                    g.Key.Year,
                    g.Key.Month,
                    Revenue = g.Sum(t => (float?)t.Total) ?? 0
                })
                .OrderBy(x => x.Year)
                .ThenBy(x => x.Month)
                .ToListAsync();

            var expensesByMonth = await finances
                .GroupBy(f => new { Year = f.Date.AddHours(8).Year, Month = f.Date.AddHours(8).Month })
                .Select(g => new
                {
                    g.Key.Year,
                    g.Key.Month,
                    Expenses = g.Sum(f => (float?)f.Amount) ?? 0
                })
                .OrderBy(x => x.Year)
                .ThenBy(x => x.Month)
                .ToListAsync();

            var allMonths = new List<DateTime>();
            for (var date = startDate; date <= endDate; date = date.AddMonths(1))
            {
                allMonths.Add(new DateTime(date.Year, date.Month, 1));
            }

            vm.RevenueExpenseTrend = allMonths.Select(month => new RevenueExpensePoint
            {
                Period = month.ToString("MMM yyyy"),
                Revenue = revenueByMonth.FirstOrDefault(r => r.Year == month.Year && r.Month == month.Month)?.Revenue ?? 0,
                Expenses = expensesByMonth.FirstOrDefault(e => e.Year == month.Year && e.Month == month.Month)?.Expenses ?? 0
            }).ToList();
        }

        private async Task BuildYearlyTrend(FinanceViewModel vm,
            IQueryable<Transaction> transactions,
            IQueryable<Expense> finances,
            DateTime startDate,
            DateTime endDate)
        {
            var revenueByMonth = await transactions
                .GroupBy(t => new { Year = t.TransactionDate.AddHours(8).Year, Month = t.TransactionDate.AddHours(8).Month })
                .Select(g => new
                {
                    g.Key.Year,
                    g.Key.Month,
                    Revenue = g.Sum(t => (float?)t.Total) ?? 0
                })
                .OrderBy(x => x.Year)
                .ThenBy(x => x.Month)
                .ToListAsync();

            var expensesByMonth = await finances
                .GroupBy(f => new { Year = f.Date.AddHours(8).Year, Month = f.Date.AddHours(8).Month })
                .Select(g => new
                {
                    g.Key.Year,
                    g.Key.Month,
                    Expenses = g.Sum(f => (float?)f.Amount) ?? 0
                })
                .OrderBy(x => x.Year)
                .ThenBy(x => x.Month)
                .ToListAsync();

            var allMonths = new List<DateTime>();
            for (int month = 1; month <= 12; month++)
            {
                allMonths.Add(new DateTime(startDate.Year, month, 1));
            }

            vm.RevenueExpenseTrend = allMonths.Select(month => new RevenueExpensePoint
            {
                Period = CultureInfo.CurrentCulture.DateTimeFormat.GetAbbreviatedMonthName(month.Month),
                Revenue = revenueByMonth.FirstOrDefault(r => r.Year == month.Year && r.Month == month.Month)?.Revenue ?? 0,
                Expenses = expensesByMonth.FirstOrDefault(e => e.Year == month.Year && e.Month == month.Month)?.Expenses ?? 0
            }).ToList();
        }

        private async Task BuildAllTimeTrend(FinanceViewModel vm,
            IQueryable<Transaction> transactions,
            IQueryable<Expense> finances)
        {
            var revenueByYear = await transactions
                .GroupBy(t => t.TransactionDate.AddHours(8).Year)
                .Select(g => new
                {
                    Year = g.Key,
                    Revenue = g.Sum(t => (float?)t.Total) ?? 0
                })
                .OrderBy(x => x.Year)
                .ToListAsync();

            var expensesByYear = await finances
                .GroupBy(f => f.Date.AddHours(8).Year)
                .Select(g => new
                {
                    Year = g.Key,
                    Expenses = g.Sum(f => (float?)f.Amount) ?? 0
                })
                .OrderBy(x => x.Year)
                .ToListAsync();

            var allYears = revenueByYear.Select(r => r.Year)
                .Union(expensesByYear.Select(e => e.Year))
                .OrderBy(y => y)
                .ToList();

            vm.RevenueExpenseTrend = allYears.Select(year => new RevenueExpensePoint
            {
                Period = year.ToString(),
                Revenue = revenueByYear.FirstOrDefault(r => r.Year == year)?.Revenue ?? 0,
                Expenses = expensesByYear.FirstOrDefault(e => e.Year == year)?.Expenses ?? 0
            }).ToList();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddExpense(FinanceViewModel vm, string range = "month")
        {
            var storeId = HttpContext.Session.GetInt32("StoreId");
            if (storeId == null)
            {
                TempData["Error"] = "You need to be logged-in to access Corelink.";
                return Json(new { success = false, message = "You need to be logged-in to access Corelink." });
            }

            if (!ModelState.IsValid || vm.NewExpense == null)
            {
                var errorMessage = "Invalid data provided.";
                TempData["Error"] = errorMessage;
                return Json(new { success = false, message = errorMessage });
            }

            try
            {
                string categoryCode = vm.NewExpense.Category switch
                {
                    "Rent" => "RNT",
                    "Utilities" => "UTL",
                    "Supplies" => "SUP",
                    "Salaries" => "SAL",
                    "Miscellaneous" => "MSC",
                    _ => "EXP"
                };

                var expenseDateOnly = vm.NewExpense.Date.Date;

                int existingCount = await _context.Expenses
                    .Where(e => e.Category == vm.NewExpense.Category && e.Date.Date == expenseDateOnly)
                    .CountAsync();

                int nextNumber = existingCount + 1;

                string refNo = $"{categoryCode}-{expenseDateOnly:yyyyMMdd}-{nextNumber:D3}";

                var expense = new Expense
                {
                    Category = vm.NewExpense.Category,
                    Amount = vm.NewExpense.Amount,
                    Date = vm.NewExpense.Date,
                    StoreId = storeId.Value,
                    RefNo = refNo
                };

                _context.Expenses.Add(expense);
                await _context.SaveChangesAsync();

                await _auditService.LogAsync(
                    action: "Create",
                    domain: "Finance",
                    details: $"Added expense '{expense.Category}' amounting to ₱{expense.Amount:N2} on {expense.Date:yyyy-MM-dd}. RefNo: {expense.RefNo}",
                    recordId: expense.Id
                );

                // Use TempData with the keys your view expects
                TempData["Success"] = "Expense added successfully!";

                return Json(new
                {
                    success = true,
                    message = "Expense added successfully!",
                    expense = new
                    {
                        category = expense.Category,
                        amount = expense.Amount,
                        date = expense.Date.ToString("MMM dd, yyyy"),
                        refNo = expense.RefNo
                    }
                });
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"Error adding expense: {ex.Message}";
                return Json(new { success = false, message = $"Error adding expense: {ex.Message}" });
            }
        }

        //PDF Making 
        [HttpGet]
        public async Task<IActionResult> ExportToPdf(string range = "month", DateTime? startDate = null, DateTime? endDate = null)
        {
            var storeId = HttpContext.Session.GetInt32("StoreId");
            var store = _context.Stores.FirstOrDefault(s => s.Id == storeId.Value);
            var storeName = store != null ? store.Name.Replace(" ", "_") : "Store";

            if (storeId == null)
            {
                TempData["Error"] = "You need to be logged-in to access Corelink.";
                return RedirectToAction("Index", "Login");
            }

            var (dateStart, dateEnd) = GetDateRange(range, startDate, endDate);

            // Fetch all required data (Adjusted for UTC+8)
            var expenses = await _context.Expenses
                .Where(f => f.StoreId == storeId &&
                           (range == "all" || (f.Date >= dateStart.AddHours(-8) && f.Date <= dateEnd.AddHours(-8))))
                .OrderBy(f => f.Date)
                .ToListAsync();

            var transactions = await _context.Transactions
                .Where(t => t.Cashier != null &&
                           t.Cashier.StoreId == storeId &&
                           (range == "all" || (t.TransactionDate >= dateStart.AddHours(-8) && t.TransactionDate <= dateEnd.AddHours(-8))))
                .OrderBy(t => t.TransactionDate)
                .ToListAsync();

            var userName = HttpContext.Session.GetString("UserName") ?? "System";

            // Generate comprehensive PDF report
            var document = _pdfService.CreateStandardDocument(
                title: $"{store?.Name ?? "Store"} - Financial Report",
                subtitle: $"Period: {dateStart:yyyy-MM-dd} to {dateEnd:yyyy-MM-dd}",
                userName: userName,
                contentComposer: c => ComposeContent(c, transactions, expenses, dateStart, dateEnd)
            );

            var pdfBytes = document.GeneratePdf();

            // Log audit record
            await _auditService.LogAsync(
                action: "Create",
                domain: "Export",
                details: $"Exported comprehensive financial PDF report for {range} ({dateStart:yyyy-MM-dd} to {dateEnd:yyyy-MM-dd})"
            );

            string fileName = $"{storeName}_Financial_Report_{range}_{DateTime.Now:yyyyMMddHHmmss}.pdf";
            return File(pdfBytes, "application/pdf", fileName);
        }



        private void ComposeContent(IContainer container, List<Transaction> transactions, List<Expense> expenses, DateTime startDate, DateTime endDate)
        {
            container.PaddingVertical(10).Column(column =>
            {
                // Key Financial Metrics
                column.Item().Element(c => ComposeFinancialMetrics(c, transactions, expenses));

                column.Item().PaddingTop(15).Element(c => ComposeExpenseBreakdown(c, expenses));

                column.Item().PaddingTop(15).Element(c => ComposeSalesSummary(c, transactions));

                column.Item().PaddingTop(15).Element(c => ComposeTaxSummary(c, transactions));

                column.Item().PaddingTop(15).Element(c => ComposeRecentExpenses(c, expenses));
            });
        }

        private void ComposeFinancialMetrics(IContainer container, List<Transaction> transactions, List<Expense> expenses)
        {
            var totalSales = transactions.Sum(t => t.Total);
            var totalExpenses = expenses.Sum(e => e.Amount);
            var netProfit = totalSales - totalExpenses;
            var profitMargin = totalSales > 0 ? (netProfit / totalSales * 100) : 0;
            var incomeTax = (float)((decimal)totalSales * INCOME_TAX_RATE);

            container.Background(Colors.Grey.Lighten3).Padding(10).Column(column =>
            {
                column.Item().Text("KEY FINANCIAL METRICS").Bold().FontSize(12);

                column.Item().PaddingTop(5).Grid(grid =>
                {
                    grid.Columns(2);
                    grid.Spacing(5);

                    // Revenue Metrics
                    grid.Item().Background(Colors.White).Padding(5).Column(col =>
                    {
                        col.Item().Background(Colors.Blue.Lighten4).Padding(2).Text("REVENUE METRICS").Bold().FontSize(9);
                        col.Item().PaddingTop(2).Text($"Total Sales: ₱{totalSales:N2}");
                        col.Item().Text($"Transactions: {transactions.Count}");
                    });

                    // Expense Metrics
                    grid.Item().Background(Colors.White).Padding(5).Column(col =>
                    {
                        col.Item().Background(Colors.Orange.Lighten4).Padding(2).Text("EXPENSE METRICS").Bold().FontSize(9);
                        col.Item().PaddingTop(2).Text($"Total Expenses: ₱{totalExpenses:N2}");
                        col.Item().Text($"Expense Entries: {expenses.Count}");
                        col.Item().Text($"Avg Expense: ₱{(expenses.Count > 0 ? totalExpenses / expenses.Count : 0):N2}");
                    });

                    // Profitability
                    grid.Item().Background(Colors.White).Padding(5).Column(col =>
                    {
                        col.Item().Background(Colors.Green.Lighten4).Padding(2).Text("PROFITABILITY").Bold().FontSize(9);
                        col.Item().PaddingTop(2).Text($"Net Profit: ₱{netProfit:N2}").FontColor(netProfit >= 0 ? Colors.Green.Darken3 : Colors.Red.Darken3);
                        col.Item().Text($"Profit Margin: {profitMargin:N1}%");
                        col.Item().Text($"Net After Tax: ₱{(netProfit - incomeTax):N2}").FontColor((netProfit - incomeTax) >= 0 ? Colors.Green.Darken3 : Colors.Red.Darken3);
                    });

                    // Tax Obligations
                    grid.Item().Background(Colors.White).Padding(5).Column(col =>
                    {
                        col.Item().Background(Colors.Grey.Lighten1).Padding(2).Text("TAX OBLIGATIONS").Bold().FontSize(9);
                        col.Item().Text($"Income Tax: ₱{incomeTax:N2}");
                    });
                });
            });
        }

        private void ComposeExpenseBreakdown(IContainer container, List<Expense> expenses)
        {
            var expenseByCategory = expenses
                .GroupBy(e => e.Category)
                .Select(g => new { Category = g.Key, Total = g.Sum(e => e.Amount) })
                .OrderByDescending(e => e.Total)
                .ToList();

            var totalExpenses = expenses.Sum(e => e.Amount);

            container.PaddingVertical(10).Column(column =>
            {
                column.Item().Text("EXPENSE BREAKDOWN BY CATEGORY").Bold().FontSize(12).FontColor(Colors.Teal.Medium);

                if (expenseByCategory.Any())
                {
                    column.Item().PaddingTop(5).Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.RelativeColumn(3); // Category
                            columns.RelativeColumn(2); // Amount
                            columns.RelativeColumn(2); // Percentage
                        });

                        table.Header(header =>
                        {
                            header.Cell().Element(PdfReportService.StandardHeaderStyle).Text("Category");
                            header.Cell().Element(PdfReportService.StandardHeaderStyle).AlignRight().Text("Amount");
                            header.Cell().Element(PdfReportService.StandardHeaderStyle).AlignRight().Text("Percentage");
                        });

                        foreach (var category in expenseByCategory)
                        {
                            var percentage = totalExpenses > 0 ? (category.Total / totalExpenses * 100) : 0;

                            table.Cell().Element(PdfReportService.StandardCellStyle).Text(category.Category);
                            table.Cell().Element(PdfReportService.StandardCellStyle).AlignRight().Text($"P {category.Total:N2}");
                            table.Cell().Element(PdfReportService.StandardCellStyle).AlignRight().Text($"{percentage:N1}%");
                        }
                    });
                }
                else
                {
                    column.Item().PaddingTop(5).Text("No expenses found for this period").Italic().FontColor(Colors.Grey.Darken1);
                }
            });
        }

        private void ComposeSalesSummary(IContainer container, List<Transaction> transactions)
        {
            container.PaddingVertical(10).Column(column =>
            {
                column.Item().Text("SALES SUMMARY").Bold().FontSize(12).FontColor(Colors.Teal.Medium);

                if (transactions.Any())
                {
                    column.Item().PaddingTop(5).Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.RelativeColumn(3); // Date
                            columns.RelativeColumn(2); // Transactions
                            columns.RelativeColumn(2); // Total Sales
                        });

                        table.Header(header =>
                        {
                            header.Cell().Element(PdfReportService.StandardHeaderStyle).Text("Date");
                            header.Cell().Element(PdfReportService.StandardHeaderStyle).AlignRight().Text("Transactions");
                            header.Cell().Element(PdfReportService.StandardHeaderStyle).AlignRight().Text("Total Sales");
                        });

                        var dailySales = transactions
                            .GroupBy(t => t.TransactionDate.AddHours(8).Date)
                            .Select(g => new
                            {
                                Date = g.Key,
                                Count = g.Count(),
                                Sales = g.Sum(t => t.Total)
                            })
                            .OrderBy(x => x.Date)
                            .ToList();

                        foreach (var day in dailySales.Take(20)) // Limit to first 20 days for readability
                        {
                            table.Cell().Element(PdfReportService.StandardCellStyle).Text(day.Date.ToString("MMM dd"));
                            table.Cell().Element(PdfReportService.StandardCellStyle).AlignRight().Text(day.Count.ToString());
                            table.Cell().Element(PdfReportService.StandardCellStyle).AlignRight().Text($"P {day.Sales:N2}");
                        }

                        if (dailySales.Count > 20)
                        {
                            table.Cell().ColumnSpan(3).Padding(5).Text($"... and {dailySales.Count - 20} more days").Italic().FontColor(Colors.Grey.Darken1);
                        }
                    });
                }
                else
                {
                    column.Item().PaddingTop(5).Text("No sales transactions found for this period").Italic().FontColor(Colors.Grey.Darken1);
                }
            });
        }

        private void ComposeTaxSummary(IContainer container, List<Transaction> transactions)
        {
            container.PaddingVertical(10).Column(column =>
            {
                column.Item().Text("TAX SUMMARY").Bold().FontSize(12).FontColor(Colors.Teal.Medium);

                var monthlyTaxData = transactions
                    .GroupBy(t => new { Year = t.TransactionDate.AddHours(8).Year, Month = t.TransactionDate.AddHours(8).Month })
                    .Select(g => new
                    {
                        Year = g.Key.Year,
                        Month = g.Key.Month,
                        Sales = g.Sum(t => t.Total),
                        IncomeTax = (decimal)g.Sum(t => t.Total) * INCOME_TAX_RATE
                    })
                    .OrderBy(m => m.Year)
                    .ThenBy(m => m.Month)
                    .ToList();

                if (monthlyTaxData.Any())
                {
                    column.Item().PaddingTop(5).Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.RelativeColumn(3); // Month
                            columns.RelativeColumn(2); // Sales
                            columns.RelativeColumn(2); // Income Tax
                        });

                        table.Header(header =>
                        {
                            header.Cell().Element(PdfReportService.StandardHeaderStyle).Text("Month");
                            header.Cell().Element(PdfReportService.StandardHeaderStyle).AlignRight().Text("Sales");
                            header.Cell().Element(PdfReportService.StandardHeaderStyle).AlignRight().Text("Income Tax");
                        });

                        foreach (var month in monthlyTaxData)
                        {
                            var monthName = $"{CultureInfo.CurrentCulture.DateTimeFormat.GetAbbreviatedMonthName(month.Month)} {month.Year}";

                            table.Cell().Element(PdfReportService.StandardCellStyle).Text(monthName);
                            table.Cell().Element(PdfReportService.StandardCellStyle).AlignRight().Text($"P {month.Sales:N2}");
                            table.Cell().Element(PdfReportService.StandardCellStyle).AlignRight().Text($"P {month.IncomeTax:N2}");
                        }
                    });
                }
                else
                {
                    column.Item().PaddingTop(5).Text("No tax data available for this period").Italic().FontColor(Colors.Grey.Darken1);
                }
            });
        }

        private void ComposeRecentExpenses(IContainer container, List<Expense> expenses)
        {
            var recentExpenses = expenses
                .OrderByDescending(e => e.Date)
                .Take(15)
                .ToList();

            container.PaddingVertical(10).Column(column =>
            {
                column.Item().Text("RECENT EXPENSES").Bold().FontSize(12).FontColor(Colors.Teal.Medium);

                if (recentExpenses.Any())
                {
                    column.Item().PaddingTop(5).Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.RelativeColumn(3); // Ref No
                            columns.RelativeColumn(2); // Date
                            columns.RelativeColumn(2); // Category
                            columns.RelativeColumn(2); // Amount
                        });

                        table.Header(header =>
                        {
                            header.Cell().Element(PdfReportService.StandardHeaderStyle).Text("Reference");
                            header.Cell().Element(PdfReportService.StandardHeaderStyle).Text("Date");
                            header.Cell().Element(PdfReportService.StandardHeaderStyle).Text("Category");
                            header.Cell().Element(PdfReportService.StandardHeaderStyle).AlignRight().Text("Amount");
                        });

                        foreach (var expense in recentExpenses)
                        {
                            table.Cell().Element(PdfReportService.StandardCellStyle).Text(expense.RefNo);
                            table.Cell().Element(PdfReportService.StandardCellStyle).Text(expense.Date.AddHours(8).ToString("MMM dd"));
                            table.Cell().Element(PdfReportService.StandardCellStyle).Text(expense.Category);
                            table.Cell().Element(PdfReportService.StandardCellStyle).AlignRight().Text($"P {expense.Amount:N2}");
                        }
                    });
                }
                else
                {
                    column.Item().PaddingTop(5).Text("No expenses found for this period").Italic().FontColor(Colors.Grey.Darken1);
                }
            });
        }
    }
}
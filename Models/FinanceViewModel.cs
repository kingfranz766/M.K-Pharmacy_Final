namespace MK.Pharmacy.Models
{
    public class FinanceViewModel
    {
        // KPI Section
        public float TotalSales { get; set; }
        public float TotalExpenses { get; set; }
        public float NetProfit { get; set; }
        public float NetMargin { get; set; }

        // Tax/VAT Properties (clearer naming)
        public float CurrentMonthEVAT { get; set; }
        public float CurrentMonthTax { get; set; }

        // Chart Data
        public List<RevenueExpensePoint> RevenueExpenseTrend { get; set; } = new();
        public List<ExpenseBreakdownPoint> ExpenseBreakdown { get; set; } = new();

        // Expense Table
        public List<FinanceExpenseDto> RecentExpenses { get; set; } = new();

        // EVAT History (actual EVAT collected from transactions)
        public List<TaxHistoryPoint> MonthlyEVATHistory { get; set; } = new();
        public List<TaxHistoryPoint> YearlyEVATHistory { get; set; } = new();

        // Income Tax History (3% of sales)
        public List<TaxHistoryPoint> MonthlyTaxHistory { get; set; } = new();
        public List<TaxHistoryPoint> YearlyTaxHistory { get; set; } = new();

        // Form Model
        public NewExpenseDto NewExpense { get; set; } = new NewExpenseDto();
    }

    // For line/bar chart (Revenue vs Expenses)
    public class RevenueExpensePoint
    {
        public string Period { get; set; } = string.Empty;
        public float Revenue { get; set; }
        public float Expenses { get; set; }
    }

    // For donut/pie chart breakdown
    public class ExpenseBreakdownPoint
    {
        public string Category { get; set; } = string.Empty;
        public float Amount { get; set; }
        public double Percentage { get; set; }
    }

    // Expense Table DTO
    public class FinanceExpenseDto
    {
        public string Category { get; set; } = string.Empty;
        public float Amount { get; set; }
        public DateTime Date { get; set; }
        public string RefNo { get; set; } = string.Empty;
    }

    // Tax History (monthly/yearly)
    public class TaxHistoryPoint
    {
        public string Label { get; set; } = string.Empty;
        public float Amount { get; set; }
    }

    public class NewExpenseDto
    {
        public string Category { get; set; } = string.Empty;
        public float Amount { get; set; }
        public DateTime Date { get; set; } = DateTime.Today;
    }
}
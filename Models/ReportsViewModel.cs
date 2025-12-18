namespace MK.Pharmacy.Models
{
    public class ReportsViewModel
    {
        public List<Sale> Sales { get; set; } = new();
        public List<Product> Products { get; set; } = new();

        public float TotalSales { get; set; }
        public int UnitsSold { get; set; }
        public float AvgOrderValue { get; set; }
        public float GrossMargin { get; set; }

        public List<string> SalesTrendLabels { get; set; } = new();
        public List<float> SalesTrendData { get; set; } = new();

        public float InventoryTotalCost { get; set; }
        public float InventoryTotalRevenue { get; set; }

        public List<ExpiringBatchDto> ExpiringBatches { get; set; } = new();
        public List<ChartDataDto> PaymentMethodStats { get; set; } = new();

        // DTOs
        public List<TopSellingProductDto> TopSellingProducts { get; set; } = new();
        public List<LowStockProductDto> LowStockProducts { get; set; } = new();
        public List<CategoryMixDto> CategoryMix { get; set; } = new();
    }

    public class ExpiringBatchDto
    {
        public string BatchNumber { get; set; } = "";
        public string ProductName { get; set; } = "";
        public DateOnly ExpirationDate { get; set; }
        public int Quantity { get; set; }
        public int DaysUntilExpiry { get; set; }
    }

    public class ChartDataDto
    {
        public string Label { get; set; } = "";
        public float Value { get; set; }
    }

    public class TopSellingProductDto
    {
        public string ProductName { get; set; } = string.Empty;
        public float TotalSales { get; set; }
        public int UnitsSold { get; set; }
    }

    public class LowStockProductDto
    {
        public string Sku { get; set; } = null!;
        public string ProductName { get; set; } = string.Empty;
        public int Quantity { get; set; }
    }

    public class CategoryMixDto
    {
        public string CategoryName { get; set; } = "";
        public int UnitsSold { get; set; }
    }
}

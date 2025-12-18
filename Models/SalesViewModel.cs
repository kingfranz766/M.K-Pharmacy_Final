namespace MK.Pharmacy.Models
{
    public class SalesViewModel
    {
        public List<Sale> Sales { get; set; } = new();
        public List<Product> Products { get; set; } = new();

        public Product EditedProduct { get; set; } = new();
        public float SalesRevenue { get; set; }
        public List<SalesByBrandDto> SalesByBrand { get; set; } = new();
        public string SelectedRange { get; set; } = "all";
        public int SalesOrders { get; set; }
        public int ProductsPriced { get; set; }

        // New Widgets
        public List<ProductPerformanceDto> FastMovingProducts { get; set; } = new();
        public List<ProductPerformanceDto> SlowMovingProducts { get; set; } = new();

        public List<ChartDataDto> CustomerTypeStats { get; set; } = new();
    }

    public class SalesByBrandDto
    {
        public string BrandName { get; set; } = string.Empty;
        public float TotalRevenue { get; set; }
        public float Percentage { get; set; }
    }

    public class ProductPerformanceDto
    {
        public string ProductName { get; set; } = string.Empty;
        public int UnitsSold { get; set; }
        public float TotalRevenue { get; set; }
    }
}

using MK.Pharmacy.Models;
using System.ComponentModel.DataAnnotations;

public class InventoryViewModel
{
    public List<Category> Categories { get; set; } = new();
    public List<Brand> Brands { get; set; } = new();
    public List<Product> Products { get; set; } = new();

    // For the modals
    public Category NewCategory { get; set; } = new();
    public Brand NewBrand { get; set; } = new();
    public Product NewProduct { get; set; } = new();

    // Edited product
    public Product EditedProduct { get; set; } = new();

    public Dictionary<int, List<ProductBatch>> ProductBatches { get; set; } = new();
    public AddStockModel NewStock { get; set; } = new();

    // NEW: Stock Out model
    public StockOutModel StockOut { get; set; } = new();

    // NEW: Stock Out History
    public List<StockOutHistory> StockOutHistory { get; set; } = new();

    // NEW: Purchase Orders
    public List<PurchaseOrder> ActivePurchaseOrders { get; set; } = new();

    // NEW: Dashboard KPIs
    public decimal TotalInventoryValue { get; set; }
    public int LowStockCount { get; set; }
    public int ExpiringSoonCount { get; set; } // < 30 days
    public int ApproachingExpiryCount { get; set; } // < 90 days
    public int FastMovingCount { get; set; }

    // Dictionaries for status flags (ProductId -> Bool)
    public HashSet<int> FastMovingProductIds { get; set; } = new();
    public HashSet<int> SlowMovingProductIds { get; set; } = new();
    public HashSet<int> ExpiringProductIds { get; set; } = new(); // Any batch < 30 days

    // List of specific expiring batches for drill-down
    public InventoryViewModel()
    {
        Products = new List<Product>();
        Categories = new List<Category>();
        Brands = new List<Brand>();
        ActivePurchaseOrders = new List<PurchaseOrder>();
        FastMovingProductIds = new HashSet<int>();
        SlowMovingProductIds = new HashSet<int>();
        ExpiringProductIds = new HashSet<int>();
        ExpiringBatches = new List<ExpiringBatchViewModel>();
        // KPI defaults
        TotalInventoryValue = 0;
        LowStockCount = 0;
        ExpiringSoonCount = 0;
        ApproachingExpiryCount = 0;
        FastMovingCount = 0;
    }

    public List<ExpiringBatchViewModel> ExpiringBatches { get; set; }
}

public class ExpiringBatchViewModel
{
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string BatchNumber { get; set; } = string.Empty;
    public DateOnly ExpirationDate { get; set; }
    public int Quantity { get; set; }
    public int DaysRemaining { get; set; }
}

public class AddStockModel
{
    [Required]
    public int ProductId { get; set; }

    [Required]
    [Range(1, int.MaxValue)]
    public int Quantity { get; set; }

    [Required]
    public DateOnly ExpirationDate { get; set; }

    public string? PONumber { get; set; }
    public string? DRNumber { get; set; }

    public int? PurchaseOrderId { get; set; } // Link to PO (optional)
}

// NEW: Stock Out Model
public class StockOutModel
{
    [Required]
    public int ProductId { get; set; }

    [Required]
    [Range(1, int.MaxValue)]
    public int Quantity { get; set; }

    [Required]
    [MaxLength(50)]
    public string Reason { get; set; } = string.Empty;

    [MaxLength(500)]
    public string Notes { get; set; } = string.Empty;

    // For display purposes
    public string ProductName { get; set; } = string.Empty;
    public int CurrentQuantity { get; set; }
}

public class BatchStockInModel
{
    public int? PurchaseOrderId { get; set; }
    public string? PONumber { get; set; }
    public string? DRNumber { get; set; }
    public List<StockInItem> Items { get; set; } = new();
}

public class StockInItem
{
    public int ProductId { get; set; }
    public bool IsSelected { get; set; }
    [Range(0, int.MaxValue)]
    public int Quantity { get; set; }
    public DateOnly ExpirationDate { get; set; }
}
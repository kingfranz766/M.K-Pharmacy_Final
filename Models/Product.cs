using System.ComponentModel.DataAnnotations;

namespace MK.Pharmacy.Models
{
    public class Product
    {
        public int Id { get; set; }

        [Required]
        public string Name { get; set; } = null!;

        [Required]
        public string Sku { get; set; } = null!;

        public string Classification { get; set; } = "OTC";

        public bool IsArchived { get; set; }
        public int CategoryId { get; set; }
        public int BrandId { get; set; }
        public int StoreId { get; set; }

        [Required]
        public float CostPrice { get; set; }

        [Required]
        public float SellingPrice { get; set; }

        [Required]
        public int QuantityOnHand { get; set; }

        // Navigation
        public Category? Category { get; set; }
        public Brand? Brand { get; set; }
        public Store? Store { get; set; }
        public List<Sale>? Sales { get; set; }
        public List<ProductBatch> Batches { get; set; } = new();
    }
}

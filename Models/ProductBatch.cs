using System.ComponentModel.DataAnnotations;

namespace MK.Pharmacy.Models
{
    public class ProductBatch
    {
        public int Id { get; set; }
        public int ProductId { get; set; }
        public string BatchNumber { get; set; } = null!;
        public int Quantity { get; set; }
        public string? PONumber { get; set; }
        public string? DRNumber { get; set; }
        public DateOnly ExpirationDate { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // Navigation
        public Product Product { get; set; } = null!;
    }

}

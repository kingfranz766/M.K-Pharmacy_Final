using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MK.Pharmacy.Models
{
    public class PurchaseOrder
    {
        public int Id { get; set; }

        public int StoreId { get; set; }
        public Store? Store { get; set; }

        [Required]
        public string PONumber { get; set; } = string.Empty;

        public string? Supplier { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public string Status { get; set; } = "Pending"; // Pending, Completed, Cancelled

        public List<PurchaseOrderItem> Items { get; set; } = new();
    }
}

using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MK.Pharmacy.Models
{
    public class PurchaseOrderItem
    {
        public int Id { get; set; }

        public int PurchaseOrderId { get; set; }
        public PurchaseOrder? PurchaseOrder { get; set; }

        public int ProductId { get; set; }
        public Product? Product { get; set; }

        [Required]
        public int QuantityOrdered { get; set; }

        public int QuantityReceived { get; set; }

        [NotMapped]
        public int QuantityRemaining => QuantityOrdered - QuantityReceived;
    }
}

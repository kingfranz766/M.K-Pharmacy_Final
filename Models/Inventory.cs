using System.ComponentModel.DataAnnotations.Schema;

namespace MK.Pharmacy.Models
{
    public class Inventory
    {
        public int Id { get; set; }

        public int ProductId { get; set; }
        [ForeignKey("ProductId")]
        public Product Product { get; set; } = null!;

        public int StoreId { get; set; }
        [ForeignKey("StoreId")]

        public int QuantityOnHand { get; set; }

        //Navigation
        public Store Store { get; set; } = null!;
    }
}

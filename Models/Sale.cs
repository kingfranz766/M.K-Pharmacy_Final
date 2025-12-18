using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MK.Pharmacy.Models
{
    public class Sale
    {
        public int Id { get; set; }
        public int TransactionId { get; set; }
        public int ProductId { get; set; }
        public int Quantity { get; set; }
        public float UnitPrice { get; set; }
        public int StoreId { get; set; }

        public float Total { get; set; }

        [DataType(DataType.Date)]
        public DateTime Date { get; set; } = DateTime.UtcNow;

        // Navigation
        public Transaction? Transaction { get; set; }
        public Product? Product { get; set; }
        public Store? Store { get; set; }
    }

}

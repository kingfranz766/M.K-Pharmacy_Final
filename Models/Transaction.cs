namespace MK.Pharmacy.Models
{
    public class Transaction
    {
        public int Id { get; set; }
        public string TransactionNumber { get; set; } = string.Empty;
        public DateTime TransactionDate { get; set; } = DateTime.Now;

        public string CustomerName { get; set; } = string.Empty;
        public string CustomerPhone { get; set; } = string.Empty;
        public string PaymentMethod { get; set; } = string.Empty;
        public string CustomerType { get; set; } = "Regular"; // Added Customer Type
        public string ReferenceNumber { get; set; } = string.Empty;
        public float CashReceived { get; set; }
        public float Change { get; set; }
        public float Subtotal { get; set; }
        public float Discount { get; set; }
        public float DiscountPercentage { get; set; }
        public float Total { get; set; }

        public int UserId { get; set; }

        public User Cashier { get; set; } = null!;

        public ICollection<Sale> Sales { get; set; } = new List<Sale>();
    }
}

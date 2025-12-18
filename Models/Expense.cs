namespace MK.Pharmacy.Models
{
    public class Expense
    {
        public int Id { get; set; }
        public string RefNo { get; set; } = null!;
        public string Category { get; set; } = null!;
        public float Amount { get; set; }
        public DateTime Date { get; set; }
        public int StoreId { get; set; }
    }
}

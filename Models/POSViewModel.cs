namespace MK.Pharmacy.Models
{
    public class POSViewModel
    {
        public List<Product> Products { get; set; } = new List<Product>();
        public List<CartItem> CartItems { get; set; } = new List<CartItem>();
        public List<Category> Categories { get; set; } = new List<Category>();
        public List<Brand> Brands { get; set; } = new List<Brand>();
        public float Subtotal { get; set; }
        public float Tax { get; set; }
        public float Discount { get; set; }
        public float Total { get; set; }
        public string SelectedPaymentMethod { get; set; } = "Cash";
        public string CustomerName { get; set; } = string.Empty;
        public string CustomerPhone { get; set; } = string.Empty;
    }
}

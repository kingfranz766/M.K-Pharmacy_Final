namespace MK.Pharmacy.Models
{
    public class CartItem
    {
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public float Price { get; set; }
        public int Quantity { get; set; }
        public float Subtotal => Price * Quantity;
        public int QuantityOnHand { get; set; }
    }
}

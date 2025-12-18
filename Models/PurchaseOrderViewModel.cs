using MK.Pharmacy.Models;

namespace MK.Pharmacy.Models
{
    public class PurchaseOrderViewModel
    {
        public List<PurchaseOrder> PurchaseOrders { get; set; } = new();
        public List<Product> Products { get; set; } = new();
    }
}

using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MK.Pharmacy.Models
{
    public class Category
    {
        public int Id { get; set; }
        [Required] public string Name { get; set; } = null!;

        public int StoreId { get; set; }
        [ForeignKey("StoreId")]
        public Store Store { get; set; } = null!;

        //Navigation
        public List<Product>? Products { get; set; }
    }
}

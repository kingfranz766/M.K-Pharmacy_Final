using System.ComponentModel.DataAnnotations;

namespace MK.Pharmacy.Models
{
    public class Store
    {
        public int Id { get; set; }
        [Required] public string Name { get; set; } = null!;
        [Required] public string Location { get; set; } = null!;

        [DataType(DataType.Date)]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        //Navigations
        public List<User>? Users { get; set; }
        public List<Product>? Products { get; set; }
        public List<Brand>? Brands { get; set; }
        public List<Category>? Categories { get; set; }
        public List<Sale>? Sales { get; set; }
    }
}

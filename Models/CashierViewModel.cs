using System.ComponentModel.DataAnnotations;
using MK.Pharmacy.Models;

namespace MK.Pharmacy.ViewModels
{
    public class CashierViewModel
    {
        [Required]
        public string Firstname { get; set; } = null!;

        [Required]
        public string Lastname { get; set; } = null!;

        [Required]
        [EmailAddress]
        public string Email { get; set; } = null!;

        [Required]
        [StringLength(11, ErrorMessage = "Contact must be 11 digits")]
        public string Contact { get; set; } = null!;

        [Required]
        [DataType(DataType.Password)]
        public string Password { get; set; } = null!;

        [Required]
        [DataType(DataType.Password)]
        [Compare("Password", ErrorMessage = "Passwords do not match.")]
        public string ConfirmPassword { get; set; } = null!;

        // Existing properties
        public List<User> Users { get; set; } = new();
        public List<Sale> Sales { get; set; } = new();

        // New property: map each cashier to their sales
        public Dictionary<int, List<SaleDto>> SalesByUser { get; set; } = new();
    }

    public class SaleDto
    {
        public DateTime Date { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public int Quantity { get; set; }
        public float Price { get; set; }
        public float Total => Price * Quantity;
    }

}

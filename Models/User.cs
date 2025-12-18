using System.ComponentModel.DataAnnotations;

namespace MK.Pharmacy.Models
{
    public class User
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public string Firstname { get; set; } = null!;

        [Required]
        public string Lastname { get; set; } = null!;

        [Required]
        [EmailAddress]
        public string Email { get; set; } = null!;

        [Required]
        public string Password { get; set; } = null!;

        [Required]
        [StringLength(11)]
        public string Contact { get; set; } = null!;

        public int StoreId { get; set; }

        public Store Store { get; set; } = null!;

        [DataType(DataType.Date)]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public bool IsEmailConfirmed { get; set; } = false;

        [MaxLength(200)]
        public string? EmailConfirmationToken { get; set; }

        public DateTime? EmailConfirmationTokenExpiry { get; set; }

        [MaxLength(200)]
        public string? PasswordResetToken { get; set; }
        public DateTime? PasswordResetExpiry { get; set; }


        //User roles/details
        [Required]
        [StringLength(20)]
        public string Role { get; set; } = "Admin";

        public bool IsAdmin => Role == "Admin";
        public string FullName => $"{Firstname} {Lastname}";

        public int FailedLoginAttempts { get; set; } = 0;
        public DateTime? LockoutEnd { get; set; }

        //2FA
        public string? TwoFactorToken { get; set; }
        public DateTime? TwoFactorExpiry { get; set; }
        public bool TwoFactorConfirmed { get; set; }

        public DateTime? LastLoginAt { get; set; }

    }
}
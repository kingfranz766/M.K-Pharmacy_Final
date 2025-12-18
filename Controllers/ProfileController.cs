using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MK.Pharmacy.Data;
using MK.Pharmacy.Models;
using MK.Pharmacy.Services;

namespace MK.Pharmacy.Controllers
{
    public class ProfileController : Controller
    {
        private readonly CoreLinkContext _context;
        private readonly AuditService _auditService;

        public ProfileController(CoreLinkContext context, AuditService auditService)
        {
            _context = context;
            _auditService = auditService;
        }

        public async Task<IActionResult> Index()
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
            {
                TempData["Error"] = "You must log in to view your profile.";
                return RedirectToAction("Index", "Login");
            }

            var user = await _context.Users
                .Include(u => u.Store)
                .FirstOrDefaultAsync(u => u.Id == userId);

            if (user == null) return NotFound();

            var vm = new ProfileViewModel
            {
                FirstName = user.Firstname,
                LastName = user.Lastname,
                StoreName = user.Store?.Name ?? "No Store",
                Location = user.Store?.Location ?? "Location not specified",
                Email = user.Email,
                Contact = user.Contact
            };

            return View(vm);
        }

        public IActionResult ChangePassword()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(string currentPassword, string newPassword, string confirmPassword)
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null) return RedirectToAction("Index", "Login");

            var user = await _context.Users.FindAsync(userId);
            if (user == null) return NotFound();

            // Validate inputs are not empty or whitespace
            if (string.IsNullOrWhiteSpace(currentPassword))
            {
                TempData["Error"] = "Current password is required.";
                return View();
            }

            if (string.IsNullOrWhiteSpace(newPassword))
            {
                TempData["Error"] = "New password is required.";
                return View();
            }

            if (string.IsNullOrWhiteSpace(confirmPassword))
            {
                TempData["Error"] = "Confirm password is required.";
                return View();
            }

            // Validate password match
            if (newPassword != confirmPassword)
            {
                TempData["Error"] = "New password and confirm password do not match.";
                return View();
            }

            // Validate password is not the same as current
            if (currentPassword == newPassword)
            {
                TempData["Error"] = "New password must be different from current password.";
                return View();
            }

            // Validate password complexity (optional but recommended)
            if (newPassword.Length < 8)
            {
                TempData["Error"] = "New password must be at least 8 characters long.";
                return View();
            }

            // Verify current password
            var passwordHasher = new PasswordHasher<User>();
            var verification = passwordHasher.VerifyHashedPassword(user, user.Password, currentPassword);

            if (verification == PasswordVerificationResult.Failed)
            {
                TempData["Error"] = "Current password is incorrect.";
                return View();
            }

            // Hash and save new password
            user.Password = passwordHasher.HashPassword(user, newPassword);

            try
            {
                await _context.SaveChangesAsync();

                await _auditService.LogAsync(
                    action: "Update",
                    domain: "Authentication",
                    recordId: user.Id,
                    details: "User changed their password."
                );

                TempData["Success"] = "Password changed successfully.";
                return RedirectToAction("Index");
            }
            catch (Exception ex)
            {
                // Log the exception (you should have proper logging here)
                TempData["Error"] = "An error occurred while changing password. Please try again.";
                return View();
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateProfile(ProfileViewModel model)
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null) return RedirectToAction("Index", "Login");

            // Get the user along with their store
            var user = await _context.Users
                .Include(u => u.Store)
                .FirstOrDefaultAsync(u => u.Id == userId);

            if (user == null) return NotFound();

            // Update allowed fields
            user.Firstname = model.FirstName;
            user.Lastname = model.LastName;
            user.Contact = model.Contact;

            // Update the store name directly
            if (user.Store != null)
            {
                user.Store.Name = model.StoreName;
            }

            await _context.SaveChangesAsync();

            await _auditService.LogAsync(
                action: "Update",
                domain: "User",
                recordId: user.Id,
                details: "User updated their profile information."
            );

            TempData["Success"] = "Profile updated successfully!";
            return RedirectToAction("Index");
        }

    }
}

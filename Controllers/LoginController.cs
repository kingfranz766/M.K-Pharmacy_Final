using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MK.Pharmacy.Data;
using MK.Pharmacy.Models;
using MK.Pharmacy.Services;

namespace MK.Pharmacy.Controllers
{
    public class LoginController : Controller
    {
        private readonly CoreLinkContext _context;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly EmailService _emailService;
        private readonly AuditService _auditService;

        public LoginController(CoreLinkContext context, IHttpContextAccessor httpContextAccessor, EmailService emailservice, AuditService auditService)
        {
            _context = context;
            _httpContextAccessor = httpContextAccessor;
            _emailService = emailservice;
            _auditService = auditService;
        }

        [HttpGet]
        public IActionResult Index(string? returnUrl = null)
        {
            // Check if user is already logged in via Session
            if (HttpContext.Session.GetString("IsLoggedIn") == "true")
            {
                var role = HttpContext.Session.GetString("UserRole");
                switch (role)
                {
                    case "Cashier":
                        return RedirectToAction("Index", "POS");
                    case "Inventory Clerk":
                        return RedirectToAction("Index", "InventoryManagement");
                    default: // Admin, SuperAdmin, etc.
                        return RedirectToAction("Index", "Home");
                }
            }

            return View(new LoginViewModel { ReturnUrl = returnUrl });
        }

        [HttpPost]
        public async Task<IActionResult> Index(LoginViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            // ✅ Verify reCAPTCHA
            var captchaToken = Request.Form["g-recaptcha-response"];
            if (!await VerifyCaptcha(captchaToken))
            {
                TempData["Error"] = "Captcha verification failed. Please try again.";
                return View(model);
            }

            // ✅ Find user
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Email == model.Email);
            if (user == null)
            {
                TempData["Error"] = "Invalid email or password.";
                return View(model);
            }

            // ✅ Check for lockout
            if (user.LockoutEnd != null && user.LockoutEnd > DateTime.UtcNow)
            {
                TempData["Error"] = "Account is locked. Please try again later.";
                return View(model);
            }

            // ✅ Password verification
            var passwordCheck = new PasswordHasher<User>().VerifyHashedPassword(user, user.Password, model.Password);
            if (passwordCheck != PasswordVerificationResult.Success)
            {
                user.FailedLoginAttempts++;
                if (user.FailedLoginAttempts >= 3)
                {
                    user.LockoutEnd = DateTime.UtcNow.AddMinutes(15);
                    TempData["Error"] = "Account locked due to 3 failed login attempts. Try again in 15 minutes.";
                }
                else
                {
                    TempData["Error"] = $"Invalid email or password. Attempt {user.FailedLoginAttempts} of 3.";
                }

                await _context.SaveChangesAsync();
                return View(model);
            }

            // ✅ Reset login attempts
            user.FailedLoginAttempts = 0;
            user.LockoutEnd = null;
            user.LastLoginAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            // ✅ Two-Factor Authentication for Admins
            if (user.Role == "Admin")
            {
                var tokenBytes = RandomNumberGenerator.GetBytes(32);
                user.TwoFactorToken = Convert.ToBase64String(tokenBytes);
                user.TwoFactorExpiry = DateTime.UtcNow.AddMinutes(10);
                await _context.SaveChangesAsync();

                var confirmLink = Url.Action("ConfirmLogin", "Login",
                    new { email = user.Email, token = user.TwoFactorToken },
                    Request.Scheme);

                await _emailService.SendEmailAsync(
                    user.Email,
                    "Confirm your login",
                    $@"
            <p>Hi {user.Firstname},</p>
            <p>We detected a login attempt to your <b>MK.Pharmacy</b> Admin account.</p>
            <p>To complete the login, please confirm by clicking the button below:</p>
            <p><a href='{confirmLink}' style='background-color:#007bff;color:#ffffff;padding:10px 20px;text-decoration:none;border-radius:5px;'>Confirm Login</a></p>
            <p>This link will expire in 10 minutes.</p>"
                );

                TempData["Message"] = "A confirmation link has been sent to your email. Please check your inbox.";
                return View(model);
            }

            HttpContext.Session.SetInt32("UserId", user.Id);
            HttpContext.Session.SetString("UserName", user.Firstname);
            HttpContext.Session.SetInt32("StoreId", user.StoreId);
            HttpContext.Session.SetString("IsLoggedIn", "true");
            HttpContext.Session.SetString("UserRole", user.Role);

            await _auditService.LogAsync(
                action: "Login",
                domain: "Authentication",
                details: $"User {user.Firstname} logged in."
            );

            switch (user.Role)
            {
                case "Cashier":
                    return RedirectToAction("Index", "POS");

                case "Inventory Clerk":
                    return RedirectToAction("Index", "InventoryManagement");

                default:
                    return RedirectToAction("Index", "Home");
            }
        }


        [HttpPost]
        public async Task<IActionResult> Logout()
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            var userName = HttpContext.Session.GetString("UserName");

            await _auditService.LogAsync(
                action: "Logout",
                domain: "Authentication",
                details: $"User {userName} logged out."
            );

            HttpContext.Session.Clear();

            return RedirectToAction("Index", "Login");
        }

        [HttpGet]
        public async Task<IActionResult> ConfirmLogin(string email, string token)
        {
            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(token))
            {
                TempData["Error"] = "Invalid login confirmation link.";
                return RedirectToAction("Index");
            }

            var user = await _context.Users.FirstOrDefaultAsync(u => u.Email == email);
            if (user == null || user.TwoFactorToken != token || user.TwoFactorExpiry < DateTime.UtcNow)
            {
                TempData["Error"] = "This login confirmation link is invalid or has expired.";
                return RedirectToAction("Index");
            }

            // Clear token
            user.TwoFactorToken = null;
            user.TwoFactorExpiry = null;
            await _context.SaveChangesAsync();

            // Set session (log user in)
            HttpContext.Session.SetInt32("UserId", user.Id);
            HttpContext.Session.SetString("UserName", user.Firstname);
            HttpContext.Session.SetInt32("StoreId", user.StoreId);
            HttpContext.Session.SetString("IsLoggedIn", "true");
            HttpContext.Session.SetString("UserRole", user.Role);

            await _auditService.LogAsync(
                action: "Login",
                domain: "Authentication",
                details: $"User {user.Firstname} logged in via 2FA."
            );

            return user.Role == "Cashier"
                ? RedirectToAction("Index", "POS")
                : RedirectToAction("Index", "Home");
        }

        [HttpPost]
        public async Task<IActionResult> ResendConfirmation(string email)
        {
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Email == email);
            if (user == null) { TempData["Error"] = "User not found."; return RedirectToAction("Index"); }
            if (user.IsEmailConfirmed) { TempData["Message"] = "Email already confirmed."; return RedirectToAction("Index"); }

            user.EmailConfirmationToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
            user.EmailConfirmationTokenExpiry = DateTime.UtcNow.AddHours(24);
            await _context.SaveChangesAsync();

            var confirmationLink = Url.Action("ConfirmEmail", "Register",
                new { email = user.Email, token = user.EmailConfirmationToken },
                Request.Scheme);

            await _emailService.SendEmailAsync(user.Email, "Confirm your email",
                $"Welcome to MK.Pharmacy, to get started please confirm your email by clicking here: <a href='{confirmationLink}'>Confirm Email</a>");

            TempData["Message"] = "A new confirmation email has been sent!";
            return RedirectToAction("Index");
        }

        private async Task<bool> VerifyCaptcha(string? token)
        {
            if (string.IsNullOrWhiteSpace(token))
                return false;

            using var client = new HttpClient();
            var secretKey = "6Lcq1wksAAAAAH5dJ9IL5c6lSmy7nYTFkcRPSCIn";

            var response = await client.PostAsync(
                $"https://www.google.com/recaptcha/api/siteverify?secret={secretKey}&response={token}",
                null);

            var json = await response.Content.ReadAsStringAsync();
            var result = Newtonsoft.Json.JsonConvert.DeserializeObject<CaptchaResponse>(json);

            return result?.Success == true;
        }

        [HttpGet]
        public IActionResult ForgotPassword()
        {
            return View(new ForgotPasswordViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var user = await _context.Users.FirstOrDefaultAsync(u => u.Email == model.Email);
            if (user != null)
            {
                user.PasswordResetToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
                user.PasswordResetExpiry = DateTime.UtcNow.AddHours(1);
                await _context.SaveChangesAsync();

                var resetLink = Url.Action("ResetPassword", "Login",
                    new { email = user.Email, token = user.PasswordResetToken }, Request.Scheme);

                await _emailService.SendEmailAsync(user.Email, "Reset your password",
                    $@"
                        <p>Hi {user.Firstname},</p>
                        <p>We received a request to reset your password for your <b>MK.Pharmacy</b> account.</p>
                        <p>You can reset your password by clicking the link below:</p>
                        <p>
                            <a href='{resetLink}' 
                               style='background-color:#28a745;color:#ffffff;padding:10px 15px;
                                      text-decoration:none;border-radius:5px;'>
                               Reset Password
                            </a>
                        </p>
                        <p>This link will expire in 1 hour.</p>
                        <p>If you did not request a password reset, please ignore this email. 
                           Your account will remain secure.</p>
                        <p>Best regards,<br/>The MK.Pharmacy Team</p>
                    ");
            }

            TempData["Message"] = "If this email is registered, a reset link has been sent.";
            return RedirectToAction(nameof(ForgotPassword));
        }

        [HttpGet]
        public async Task<IActionResult> ResetPassword(string email, string token)
        {
            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(token))
            {
                TempData["Error"] = "Invalid password reset link.";
                return RedirectToAction(nameof(ForgotPassword));
            }

            var user = await _context.Users.FirstOrDefaultAsync(u => u.Email == email);
            if (user == null || user.PasswordResetToken != token || user.PasswordResetExpiry < DateTime.UtcNow)
            {
                TempData["Error"] = "This password reset link is invalid or has expired.";
                return RedirectToAction(nameof(ForgotPassword));
            }

            var model = new ResetPasswordViewModel
            {
                Email = email,
                Token = token
            };

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            // Validate inputs
            if (string.IsNullOrWhiteSpace(model.Password))
            {
                ModelState.AddModelError("Password", "New password is required.");
                return View(model);
            }

            if (string.IsNullOrWhiteSpace(model.ConfirmPassword))
            {
                ModelState.AddModelError("ConfirmPassword", "Confirm password is required.");
                return View(model);
            }

            // Validate password length
            if (model.Password.Length < 8)
            {
                ModelState.AddModelError("Password", "Password must be at least 8 characters long.");
                return View(model);
            }

            // Validate passwords match
            if (model.Password != model.ConfirmPassword)
            {
                ModelState.AddModelError("ConfirmPassword", "New password and confirm password do not match.");
                return View(model);
            }

            // Validate token and user
            if (string.IsNullOrWhiteSpace(model.Email) || string.IsNullOrWhiteSpace(model.Token))
            {
                TempData["Error"] = "Invalid password reset request.";
                return RedirectToAction(nameof(ForgotPassword));
            }

            var user = await _context.Users.FirstOrDefaultAsync(u => u.Email == model.Email);
            if (user == null)
            {
                TempData["Error"] = "User not found.";
                return RedirectToAction(nameof(ForgotPassword));
            }

            if (user.PasswordResetToken != model.Token)
            {
                TempData["Error"] = "Invalid password reset token.";
                return RedirectToAction(nameof(ForgotPassword));
            }

            if (user.PasswordResetExpiry < DateTime.UtcNow)
            {
                TempData["Error"] = "Password reset link has expired.";
                return RedirectToAction(nameof(ForgotPassword));
            }

            try
            {
                // Update password
                var passwordHasher = new PasswordHasher<User>();
                user.Password = passwordHasher.HashPassword(user, model.Password);

                // Clear token
                user.PasswordResetToken = null;
                user.PasswordResetExpiry = null;

                await _context.SaveChangesAsync();

                TempData["Success"] = "Your password has been successfully changed. You can now log in."; // Changed from "Message" to "Success"
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                // Log the error (you should add proper logging here)
                ModelState.AddModelError("", "An error occurred while resetting password. Please try again.");
                return View(model);
            }
        }

        public class CaptchaResponse
        {
            public bool Success { get; set; }
            public DateTime Challenge_ts { get; set; }
            public string Hostname { get; set; } = null!;
            public List<string> ErrorCodes { get; set; } = null!;
        }
    }
}

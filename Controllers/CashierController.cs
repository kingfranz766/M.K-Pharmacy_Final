using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MK.Pharmacy.Data;
using MK.Pharmacy.Models;
using MK.Pharmacy.Services;
using MK.Pharmacy.ViewModels;

namespace MK.Pharmacy.Controllers
{
    public class CashierController : Controller
    {
        private readonly CoreLinkContext _context;
        private readonly AuditService _auditService;

        public CashierController(CoreLinkContext context, AuditService auditservice)
        {
            _context = context;
            _auditService = auditservice;
        }

        public async Task<IActionResult> Index()
        {
            var storeId = HttpContext.Session.GetInt32("StoreId");
            if (storeId == null)
            {
                TempData["Error"] = "You need to be logged-in to access Corelink.";
                return RedirectToAction("Index", "Login");
            }

            // Get all cashiers
            var cashiers = await _context.Users
                .Where(u => u.StoreId == storeId.Value && u.Role == "Cashier")
                .OrderBy(u => u.Firstname)
                .ThenBy(u => u.Lastname)
                .ToListAsync();

            // Get all sales for these cashiers, include Product only
            var sales = await _context.Sales
                .Include(s => s.Product)
                .Include(s => s.Transaction)
                .Where(s => cashiers.Select(c => c.Id).Contains(s.Transaction.UserId))
                .OrderByDescending(s => s.Date)
                .ToListAsync();

            // Group by cashier and take top 10 per cashier
            var salesByUser = sales
                .GroupBy(s => s.Transaction.UserId)
                .ToDictionary(
                    g => g.Key,
                    g => g
                        .OrderByDescending(s => s.Date)
                        .Take(10)
                        .Select(s => new SaleDto
                        {
                            Date = s.Date,
                            ProductName = s.Product.Name,
                            Quantity = s.Quantity,
                            Price = s.UnitPrice
                        })
                        .ToList()
                );


            var model = new CashierViewModel
            {
                Users = cashiers,
                SalesByUser = salesByUser
            };

            return View(model);
        }


        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateCashier(CashierViewModel model)
        {
            if (!ModelState.IsValid)
            {
                TempData["Error"] = "Please fill in all required fields correctly.";
                return RedirectToAction("Index");
            }

            var storeId = HttpContext.Session.GetInt32("StoreId");
            if (storeId == null)
            {
                TempData["Error"] = "You must log in to add a cashier.";
                return RedirectToAction("Index", "Login");
            }

            if (await _context.Users.AnyAsync(u => u.Email == model.Email))
            {
                TempData["Error"] = "Email already exists.";
                return RedirectToAction("Index");
            }

            var passwordHasher = new PasswordHasher<User>();
            var newUser = new User
            {
                Firstname = model.Firstname,
                Lastname = model.Lastname,
                Email = model.Email,
                Contact = model.Contact,
                Role = "Cashier",
                StoreId = storeId.Value,
                IsEmailConfirmed = true
            };
            newUser.Password = passwordHasher.HashPassword(newUser, model.Password);

            try
            {
                _context.Users.Add(newUser);
                await _context.SaveChangesAsync();

                await _auditService.LogAsync(
                    action: "Create",
                    domain: "Cashier Management",
                    details: $"Created cashier '{newUser.Firstname} {newUser.Lastname}' with email '{newUser.Email}'.",
                    recordId: newUser.Id
                );

                TempData["Success"] = "Cashier account created successfully.";
            }
            catch
            {
                TempData["Error"] = "Something went wrong while saving.";
            }

            return RedirectToAction("Index");
        }
    }
}

using ClosedXML.Excel;
using DocumentFormat.OpenXml.Office2010.PowerPoint;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MK.Pharmacy.Data;
using MK.Pharmacy.Models;
using MK.Pharmacy.Services;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace MK.Pharmacy.Controllers
{
    public class POSController : Controller
    {
        private readonly ILogger<POSController> _logger;
        private readonly CoreLinkContext _context;
        private readonly AuditService _auditService;
        private readonly IConfiguration _configuration;
        private readonly PdfReportService _pdfService;
        public POSController(
            ILogger<POSController> logger,
            CoreLinkContext context,
            AuditService auditService,
            IConfiguration configuration,
            PdfReportService pdfService)
        {
            _logger = logger;
            _context = context;
            _auditService = auditService;
            _configuration = configuration;
            _pdfService = pdfService;
        }

        public async Task<IActionResult> Index()
        {
            var storeId = HttpContext.Session.GetInt32("StoreId");
            if (storeId == null)
            {
                TempData["Error"] = "You need to be logged-in to access Corelink.";
                return RedirectToAction("Index", "Login");
            }

            var products = await _context.Products
                .Include(p => p.Category)
                .Include(p => p.Brand)
                .Include(p => p.Batches)
                .Where(p => !p.IsArchived && p.StoreId == storeId)
                .ToListAsync();

            // Sort by nearest expiration date (Ascending)
            // Products with expiring batches come first.
            // Products with no stock or no expiry date come last (DateOnly.MaxValue).
            products = products
                .OrderBy(p => p.Batches != null && p.Batches.Any(b => b.Quantity > 0)
                    ? p.Batches.Where(b => b.Quantity > 0).Min(b => b.ExpirationDate)
                    : DateOnly.MaxValue)
                .ThenBy(p => p.Name)
                .ToList();

            // Get customer info from session
            var customerName = HttpContext.Session.GetString("CustomerName") ?? "";
            var customerPhone = HttpContext.Session.GetString("CustomerPhone") ?? "";
            var discountPercentage = HttpContext.Session.GetString("DiscountPercentage") ?? "";

            var viewModel = new POSViewModel
            {
                Products = products,
                Categories = await _context.Categories
                    .Where(c => c.StoreId == storeId)
                    .OrderBy(c => c.Name)
                    .ToListAsync(),
                Brands = await _context.Brands
                    .Where(b => b.StoreId == storeId)
                    .OrderBy(b => b.Name)
                    .ToListAsync(),
                CartItems = GetCart(),
            };

            CalculateTotals(viewModel);

            // Pass customer info to view
            ViewBag.CustomerName = customerName;
            ViewBag.CustomerPhone = customerPhone;
            ViewBag.DiscountPercentage = discountPercentage;

            return View(viewModel);
        }

        [HttpGet]
        public async Task<IActionResult> ExportTransactions(string search = "", DateTime? dateFrom = null, DateTime? dateTo = null)
        {
            var storeId = HttpContext.Session.GetInt32("StoreId");
            var store = _context.Stores.FirstOrDefault(s => s.Id == storeId.Value);
            var storeName = store != null ? store.Name.Replace(" ", "_") : "Store";

            if (storeId == null)
            {
                TempData["Error"] = "You need to be logged-in to access Corelink.";
                return RedirectToAction("Index", "Login");
            }

            var transactions = _context.Transactions
                .Include(t => t.Sales).ThenInclude(s => s.Product)
                .Include(t => t.Cashier)
                .Where(t => t.Sales.Any(s => s.StoreId == storeId.Value))
                .OrderByDescending(t => t.TransactionDate)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
                transactions = transactions.Where(t =>
                    t.TransactionNumber.Contains(search) ||
                    (t.CustomerName != null && t.CustomerName.Contains(search))
                );

            if (dateFrom.HasValue)
                transactions = transactions.Where(t => t.TransactionDate >= dateFrom.Value);
            if (dateTo.HasValue)
                transactions = transactions.Where(t => t.TransactionDate < dateTo.Value.AddDays(1));

            var transactionList = await transactions.ToListAsync();
            var userName = HttpContext.Session.GetString("UserName") ?? "System";

            // Filters display string
            var filterString = "";
            var filters = new List<string>();
            if (dateFrom.HasValue) filters.Add($"From: {dateFrom.Value:yyyy-MM-dd}");
            if (dateTo.HasValue) filters.Add($"To: {dateTo.Value:yyyy-MM-dd}");
            if (!string.IsNullOrEmpty(search)) filters.Add($"Search: '{search}'");
            if (filters.Any()) filterString = "Filters: " + string.Join(", ", filters);

            // Generate PDF document
            var document = _pdfService.CreateStandardDocument(
                title: $"{store?.Name ?? "Store"} - Transaction Report",
                subtitle: filterString,
                userName: userName,
                contentComposer: container =>
                {
                    container.PaddingVertical(10).Column(column =>
                    {
                        // Transactions Table
                        column.Item().Table(table =>
                        {
                            table.ColumnsDefinition(columns =>
                            {
                                columns.RelativeColumn(2); // Transaction #
                                columns.RelativeColumn(2); // Date
                                columns.RelativeColumn(2); // Customer
                                columns.RelativeColumn(4); // Items
                                columns.RelativeColumn(1); // Total
                                columns.RelativeColumn(1); // Type
                            });

                            table.Header(header =>
                            {
                                header.Cell().Element(PdfReportService.StandardHeaderStyle).Text("Transaction #");
                                header.Cell().Element(PdfReportService.StandardHeaderStyle).Text("Date & Time");
                                header.Cell().Element(PdfReportService.StandardHeaderStyle).Text("Customer");
                                header.Cell().Element(PdfReportService.StandardHeaderStyle).Text("Items");
                                header.Cell().Element(PdfReportService.StandardHeaderStyle).AlignRight().Text("Total");
                                header.Cell().Element(PdfReportService.StandardHeaderStyle).AlignCenter().Text("Type");
                            });

                            foreach (var t in transactionList)
                            {
                                var itemsText = string.Join("\n", t.Sales
                                    .Where(s => s.Product != null)
                                    .Select(s => $"• {s.Product.Name} x{s.Quantity}"));

                                table.Cell().Element(PdfReportService.StandardCellStyle).Text(t.TransactionNumber ?? "N/A");
                                table.Cell().Element(PdfReportService.StandardCellStyle).Text(t.TransactionDate.ToString("yyyy-MM-dd HH:mm"));
                                table.Cell().Element(PdfReportService.StandardCellStyle).Text(string.IsNullOrEmpty(t.CustomerName) ? "Walk-in" : t.CustomerName);
                                table.Cell().Element(PdfReportService.StandardCellStyle).Text(itemsText);
                                table.Cell().Element(PdfReportService.StandardCellStyle).AlignRight().Text($"P {t.Total:N2}");
                                table.Cell().Element(PdfReportService.StandardCellStyle).AlignCenter().Text(t.PaymentMethod ?? "Cash");
                            }
                        });

                        // Summary Section
                        column.Item().PaddingTop(20).Text("Summary Statistics").Bold().FontSize(12).FontColor(Colors.Teal.Medium);
                        column.Item().PaddingTop(5).Row(row =>
                        {
                            row.Spacing(20);

                            row.AutoItem().Column(c =>
                            {
                                c.Item().Text($"Total Transactions: {transactionList.Count}");
                                c.Item().Text($"Total Revenue: P {transactionList.Sum(t => t.Total):N2}").Bold();
                            });

                            row.AutoItem().Column(c =>
                            {
                                var paymentBreakdown = transactionList
                                    .GroupBy(t => t.PaymentMethod ?? "Cash")
                                    .Select(g => new { Method = g.Key, Count = g.Count(), Total = g.Sum(t => t.Total) });

                                c.Item().Text("Payment Methods:");
                                foreach (var pb in paymentBreakdown)
                                {
                                    c.Item().Text($"  • {pb.Method}: {pb.Count} (P {pb.Total:N2})");
                                }
                            });
                        });
                    });
                }
            );

            var pdfBytes = document.GeneratePdf();

            await _auditService.LogAsync(
                action: "Create",
                domain: "Export",
                details: "Exported all transactions record as PDF."
            );

            var fileName = $"{storeName}_Transactions_{DateTime.Now:yyyyMMddHHmmss}.pdf";
            return File(pdfBytes, "application/pdf", fileName);
        }

        [HttpGet]
        public IActionResult GetCartJson()
        {
            var cart = GetCart();
            return Json(CartResponse(cart));
        }

        [HttpGet]
        public IActionResult GetTransactionHistory(string search = "", DateTime? dateFrom = null, DateTime? dateTo = null)
        {
            var storeId = HttpContext.Session.GetInt32("StoreId");
            if (storeId == null)
            {
                return Json(new { success = false, message = "Not logged in" });
            }

            var query = _context.Transactions
                .Include(t => t.Sales)
                    .ThenInclude(s => s.Product)
                .Where(t => t.Sales.Any(s => s.StoreId == storeId.Value))
                .OrderByDescending(t => t.TransactionDate)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                query = query.Where(t =>
                    t.TransactionNumber.Contains(search) ||
                    (t.CustomerName != null && t.CustomerName.Contains(search)) ||
                    (t.ReferenceNumber != null && t.ReferenceNumber.Contains(search)));
            }

            if (dateFrom.HasValue)
                query = query.Where(t => t.TransactionDate >= dateFrom.Value);
            if (dateTo.HasValue)
            {
                var endDate = dateTo.Value.AddDays(1);
                query = query.Where(t => t.TransactionDate < endDate);
            }

            var transactions = query
                .Select(t => new
                {
                    transactionNumber = t.TransactionNumber,
                    transactionDate = TimeZoneHelper.ConvertToManilaTime(t.TransactionDate),
                    customerName = string.IsNullOrEmpty(t.CustomerName) ? "Walk-in" : t.CustomerName,
                    customerType = t.CustomerType, // Added Customer Type
                    paymentMethod = t.PaymentMethod,
                    subtotal = t.Subtotal,
                    total = t.Total,
                    discount = t.Discount,
                    discountPercentage = t.DiscountPercentage,
                    referenceNumber = t.ReferenceNumber, // ✅ Added referenceNumber
                    cashReceived = t.CashReceived,
                    change = t.Change,
                    cashierName = t.Cashier.Firstname != null ? t.Cashier.Firstname : "Staff",
                    items = t.Sales.Select(s => new
                    {
                        productId = s.ProductId,
                        productName = s.Product.Name,
                        quantity = s.Quantity,
                        unitPrice = s.UnitPrice,
                        subtotal = s.Quantity * s.UnitPrice
                    }).ToList()
                })
                .ToList();

            return Json(transactions);
        }

        [HttpGet]
        public IActionResult GetTransactionDetails(string transactionNumber)
        {
            var storeId = HttpContext.Session.GetInt32("StoreId");
            if (storeId == null)
            {
                return Json(new { success = false, message = "Not logged in" });
            }

            var transaction = _context.Transactions
                .Include(t => t.Sales)
                    .ThenInclude(s => s.Product)
                .Include(t => t.Cashier)
                .Where(t => t.TransactionNumber == transactionNumber)
                .Where(t => t.Sales.Any(s => s.StoreId == storeId.Value))
                .Select(t => new
                {
                    transactionNumber = t.TransactionNumber,
                    transactionDate = TimeZoneHelper.ConvertToManilaTime(t.TransactionDate),
                    customerName = string.IsNullOrEmpty(t.CustomerName) ? "Walk-in" : t.CustomerName,
                    customerType = t.CustomerType, // Added Customer Type
                    customerPhone = t.CustomerPhone,
                    paymentMethod = t.PaymentMethod,
                    subtotal = t.Subtotal,
                    total = t.Total,
                    discount = t.Discount,
                    referenceNumber = t.ReferenceNumber, // ADD THIS LINE
                    cashReceived = t.CashReceived, // ADD THIS LINE
                    change = t.Change, // ADD THIS LINE IF YOU HAVE A CHANGE FIELD
                    cashierName = t.Cashier.Firstname != null ? t.Cashier.Firstname : "Staff",
                    items = t.Sales.Select(s => new
                    {
                        productId = s.ProductId,
                        productName = s.Product.Name,
                        quantity = s.Quantity,
                        unitPrice = s.UnitPrice,
                        subtotal = s.Quantity * s.UnitPrice
                    }).ToList()
                })
                .FirstOrDefault();

            if (transaction == null)
            {
                return Json(new { success = false, message = "Transaction not found" });
            }

            return Json(new { success = true, transaction });
        }

        #region Cart Actions
        [HttpPost]
        public IActionResult AddToCart([FromBody] AddToCartRequest request)
        {
            try
            {
                var cart = GetCart();
                var product = _context.Products.FirstOrDefault(p => p.Id == request.ProductId);
                if (product == null)
                    return Json(new { success = false, message = "Product not found" });

                if (product.QuantityOnHand < request.Quantity)
                    return Json(new { success = false, message = "Insufficient stock" });

                var existing = cart.FirstOrDefault(i => i.ProductId == request.ProductId);
                if (existing != null)
                {
                    existing.Quantity += request.Quantity;
                    existing.QuantityOnHand = product.QuantityOnHand;
                }
                else
                    cart.Add(new CartItem
                    {
                        ProductId = product.Id,
                        ProductName = product.Name,
                        Price = (float)product.SellingPrice,
                        Quantity = request.Quantity,
                        QuantityOnHand = product.QuantityOnHand
                    });

                SaveCart(cart);
                return Json(CartResponse(cart));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error adding item to cart");
                return Json(new { success = false, message = "Error adding item to cart" });
            }
        }

        [HttpPost]
        public IActionResult UpdateCartItem([FromBody] UpdateCartRequest request)
        {
            try
            {
                var cart = GetCart();
                var item = cart.FirstOrDefault(i => i.ProductId == request.ProductId);

                if (item != null)
                {
                    var product = _context.Products.FirstOrDefault(p => p.Id == request.ProductId);
                    if (product != null)
                    {
                        if (request.Quantity > product.QuantityOnHand)
                            request.Quantity = product.QuantityOnHand;
                    }

                    if (request.Quantity <= 0)
                        cart.Remove(item);
                    else
                        item.Quantity = request.Quantity;

                    SaveCart(cart);
                }

                return Json(CartResponse(cart));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating cart item");
                return Json(new { success = false, message = "Error updating cart item" });
            }
        }

        [HttpPost]
        public IActionResult RemoveFromCart([FromBody] RemoveFromCartRequest request)
        {
            try
            {
                var cart = GetCart();
                var item = cart.FirstOrDefault(i => i.ProductId == request.ProductId);
                if (item != null)
                {
                    cart.Remove(item);
                    SaveCart(cart);
                }

                return Json(CartResponse(cart));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error removing item from cart");
                return Json(new { success = false, message = "Error removing item from cart" });
            }
        }

        #region Customer Info Session Management
        [HttpPost]
        public IActionResult SaveCustomerInfo([FromBody] SaveCustomerInfoRequest request)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(request.CustomerName))
                    HttpContext.Session.SetString("CustomerName", request.CustomerName);
                else
                    HttpContext.Session.Remove("CustomerName");

                if (!string.IsNullOrWhiteSpace(request.CustomerPhone))
                    HttpContext.Session.SetString("CustomerPhone", request.CustomerPhone);
                else
                    HttpContext.Session.Remove("CustomerPhone");

                if (!string.IsNullOrWhiteSpace(request.CustomerType))
                    HttpContext.Session.SetString("CustomerType", request.CustomerType);
                else
                    HttpContext.Session.Remove("CustomerType");

                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error saving customer info");
                return Json(new { success = false, message = "Error saving customer info" });
            }
        }

        [HttpPost]
        public IActionResult SaveDiscount([FromBody] SaveDiscountRequest request)
        {
            try
            {
                // Use InvariantCulture to ensure consistent formatting
                HttpContext.Session.SetString("DiscountPercentage",
                    request.DiscountPercentage.ToString(CultureInfo.InvariantCulture));

                return Json(new
                {
                    success = true,
                    savedValue = request.DiscountPercentage
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error saving discount");
                return Json(new { success = false, message = "Error saving discount" });
            }
        }

        [HttpGet]
        public IActionResult GetCustomerInfo()
        {
            var customerName = HttpContext.Session.GetString("CustomerName") ?? "";
            var customerPhone = HttpContext.Session.GetString("CustomerPhone") ?? "";
            var customerType = HttpContext.Session.GetString("CustomerType") ?? "Regular";
            var discountPercentageStr = HttpContext.Session.GetString("DiscountPercentage") ?? "0";

            // Try parsing with InvariantCulture
            if (!float.TryParse(discountPercentageStr,
                NumberStyles.Any,
                CultureInfo.InvariantCulture,
                out var discountPercentage))
            {
                discountPercentage = 0;
            }

            return Json(new
            {
                success = true,
                customerName,
                customerPhone,
                customerType,
                discountPercentage
            });
        }
        #endregion

        [HttpPost]
        public IActionResult ClearCart()
        {
            HttpContext.Session.Remove("Cart");
            HttpContext.Session.Remove("CustomerName");
            HttpContext.Session.Remove("CustomerPhone");
            HttpContext.Session.Remove("CustomerType");
            HttpContext.Session.Remove("DiscountPercentage");

            return Json(new
            {
                success = true,
                cart = new { items = new List<CartItem>(), subtotal = 0f, total = 0f }
            });
        }

        [HttpPost]
        public IActionResult ClearCustomerInfo()
        {
            HttpContext.Session.Remove("CustomerName");
            HttpContext.Session.Remove("CustomerPhone");
            HttpContext.Session.Remove("CustomerType");
            HttpContext.Session.Remove("DiscountPercentage");

            return Json(new { success = true });
        }

        private object CartResponse(List<CartItem> cart)
        {
            var subtotal = cart.Sum(i => i.Subtotal);
            var total = subtotal; // Total equals subtotal (no tax)

            return new
            {
                success = true,
                cart = new
                {
                    items = cart,
                    subtotal,
                    total
                }
            };
        }
        #endregion



        #region Transaction Processing
        [HttpPost]
        public async Task<IActionResult> ProcessTransaction([FromBody] ProcessTransactionRequest request)
        {
            var strategy = _context.Database.CreateExecutionStrategy();

            return await strategy.ExecuteAsync(async () =>
            {
                using var dbTransaction = _context.Database.BeginTransaction();
                try
                {
                    var cart = GetCart();
                    if (!cart.Any())
                        return Json(new { success = false, message = "Cart is empty" });

                    var userId = HttpContext.Session.GetInt32("UserId");
                    if (userId == null)
                        return Json(new { success = false, message = "User not logged in" });

                    var storeId = HttpContext.Session.GetInt32("StoreId");
                    if (storeId == null)
                        return Json(new { success = false, message = "Store not selected" });

                    var user = _context.Users.FirstOrDefault(u => u.Id == userId.Value);
                    var cashierName = user != null ? user.Firstname : "Unknown";

                    var subtotal = cart.Sum(i => i.Subtotal);

                    // ✅ FIX: Calculate total correctly with discount
                    var total = Math.Max(0, subtotal - request.DiscountAmount);

                    var cashReceived = (float)request.CashReceived;
                    var change = (float)request.Change;

                    var transaction = new Transaction
                    {
                        TransactionNumber = GenerateTransactionNumber(),
                        CustomerName = request.CustomerName,
                        CustomerPhone = request.CustomerPhone,
                        CustomerType = request.CustomerType, // Added Customer Type
                        PaymentMethod = request.PaymentMethod,
                        ReferenceNumber = request.ReferenceNumber ?? "", // Added Reference Number
                        TransactionDate = DateTime.UtcNow,
                        UserId = userId.Value,
                        Subtotal = subtotal,
                        Discount = request.DiscountAmount,
                        DiscountPercentage = request.DiscountPercentage,
                        Total = total,
                        CashReceived = cashReceived,
                        Change = change
                    };

                    _context.Transactions.Add(transaction);
                    await _context.SaveChangesAsync();

                    foreach (var item in cart)
                    {
                        // ✅ FIX: Calculate the individual item total after discount
                        var itemSubtotal = item.Subtotal;
                        var itemDiscount = (itemSubtotal / subtotal) * request.DiscountAmount;
                        var itemTotal = itemSubtotal - itemDiscount;

                        var sale = new Sale
                        {
                            TransactionId = transaction.Id,
                            ProductId = item.ProductId,
                            Quantity = item.Quantity,
                            UnitPrice = item.Price,
                            Total = itemTotal, // ✅ Store the discounted total for this sale item
                            StoreId = storeId.Value,
                            Date = DateTime.UtcNow
                        };
                        _context.Sales.Add(sale);

                        var product = _context.Products.FirstOrDefault(p => p.Id == item.ProductId);
                        if (product != null)
                        {
                            product.QuantityOnHand -= item.Quantity;
                            _context.Products.Update(product);
                        }
                    }

                    await _context.SaveChangesAsync();
                    await dbTransaction.CommitAsync();

                    await _auditService.LogAsync(
                        action: "Create",
                        domain: "POS",
                        recordId: transaction.Id,
                        details: $"Processed {request.PaymentMethod} transaction #{transaction.TransactionNumber} with {cart.Count} item(s), subtotal ₱{subtotal:N2}, discount ₱{request.DiscountAmount:N2}, total ₱{transaction.Total:N2}, cash received ₱{cashReceived:N2}, change ₱{change:N2}"
                    );

                    HttpContext.Session.Remove("Cart");

                    return Json(new
                    {
                        success = true,
                        transactionNumber = transaction.TransactionNumber,
                        cashierName = cashierName
                    });
                }
                catch (Exception ex)
                {
                    await dbTransaction.RollbackAsync();
                    _logger.LogError(ex, "Error processing transaction");
                    return Json(new { success = false, message = "Error processing transaction: " + ex.Message });
                }
            });
        }
        #endregion

        #region Helpers
        private List<CartItem> GetCart()
        {
            var json = HttpContext.Session.GetString("Cart");
            if (string.IsNullOrEmpty(json)) return new List<CartItem>();

            try
            {
                return JsonSerializer.Deserialize<List<CartItem>>(json) ?? new List<CartItem>();
            }
            catch
            {
                return new List<CartItem>();
            }
        }

        private void SaveCart(List<CartItem> cart)
        {
            var json = JsonSerializer.Serialize(cart);
            HttpContext.Session.SetString("Cart", json);
        }

        private void CalculateTotals(POSViewModel vm)
        {
            vm.Subtotal = vm.CartItems.Sum(i => i.Subtotal);
            vm.Total = vm.Subtotal; // Total equals subtotal (no tax)
            vm.Discount = 0f;
        }

        private string GenerateTransactionNumber()
        {
            var phTime = TimeZoneHelper.GetManilaTime();
            return $"TXN{phTime:yyyyMMddHHmmss}";
        }
        #endregion
    }

    #region Request Models


    public class AddToCartRequest
    {
        public int ProductId { get; set; }
        public int Quantity { get; set; }
    }

    public class UpdateCartRequest
    {
        public int ProductId { get; set; }
        public int Quantity { get; set; }
    }

    public class SaveCustomerInfoRequest
    {
        public string CustomerName { get; set; } = string.Empty;
        public string CustomerPhone { get; set; } = string.Empty;
        public string CustomerType { get; set; } = "Regular";
    }

    public class SaveDiscountRequest
    {
        public float DiscountPercentage { get; set; }
    }

    public class RemoveFromCartRequest
    {
        public int ProductId { get; set; }
    }

    public class ProcessTransactionRequest
    {
        public string PaymentMethod { get; set; } = string.Empty;
        public string ReferenceNumber { get; set; } = string.Empty;
        public string CustomerName { get; set; } = string.Empty;
        public string CustomerPhone { get; set; } = string.Empty;
        public string CustomerType { get; set; } = "Regular"; // Added Customer Type
        public string Notes { get; set; } = string.Empty;
        public float CashReceived { get; set; }
        public float Change { get; set; }
        public float DiscountPercentage { get; set; }
        public float DiscountAmount { get; set; }
    }
    #endregion
}
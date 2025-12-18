using System.Linq.Expressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using MK.Pharmacy.Data;
using MK.Pharmacy.Models;
using MK.Pharmacy.Services;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace MK.Pharmacy.Controllers
{
    public class InventoryController : Controller
    {
        private readonly CoreLinkContext _context;
        private readonly AuditService _auditService;
        private readonly PdfReportService _pdfService;

        public InventoryController(CoreLinkContext context, AuditService auditService, PdfReportService pdfService)
        {
            _context = context;
            _auditService = auditService;
            _pdfService = pdfService;
        }

        // ... existing actions ...

        // ... (Keep existing code from line 22 to 524) ...

        // REPLACING ExportInventory completely
        [HttpGet]
        public async Task<IActionResult> ExportInventory()
        {
            try
            {
                var storeId = HttpContext.Session.GetInt32("StoreId");
                var store = await _context.Stores.FindAsync(storeId);
                var userName = HttpContext.Session.GetString("UserName") ?? "System";

                if (storeId == null) return Unauthorized();

                var products = await _context.Products
                    .Where(p => p.StoreId == storeId && !p.IsArchived)
                    .Include(p => p.Category)
                    .Include(p => p.Brand)
                    .Include(p => p.Batches)
                    .OrderBy(p => p.Name)
                    .ToListAsync();

                // Generate PDF using Service
                var document = _pdfService.CreateStandardDocument(
                    title: $"{store?.Name ?? "Pharmacy"} - Inventory Report",
                    subtitle: "",
                    userName: userName,
                    contentComposer: c => ComposeContent(c, products)
                );

                var pdfBytes = document.GeneratePdf();

                await _auditService.LogAsync(
                    action: "Create",
                    domain: "Export",
                    details: $"Exported inventory report. Total products: {products.Count}"
                );

                var fileName = $"Inventory_Report_{DateTime.Now:yyyyMMdd_HHmm}.pdf";
                return File(pdfBytes, "application/pdf", fileName);
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = $"Export failed: {ex.Message}";
                return RedirectToAction("Index");
            }
        }

        // Removed ComposeHeader as it is now in Service

        private void ComposeContent(IContainer container, List<Product> products)
        {
            var totalValue = products.Sum(p => p.QuantityOnHand * p.CostPrice);
            var lowStock = products.Where(p => p.QuantityOnHand <= 10).OrderBy(p => p.QuantityOnHand).Take(5).ToList();
            var expiring = products.SelectMany(p => p.Batches)
                .Where(b => b.ExpirationDate > DateOnly.FromDateTime(DateTime.Now) && b.ExpirationDate <= DateOnly.FromDateTime(DateTime.Now.AddDays(90)))
                .OrderBy(b => b.ExpirationDate)
                .Take(5)
                .ToList();

            var categoryValuation = products
                .GroupBy(p => p.Category?.Name ?? "Uncategorized")
                .Select(g => new { Category = g.Key, TotalValue = g.Sum(p => p.QuantityOnHand * p.CostPrice) })
                .OrderByDescending(x => x.TotalValue)
                .Take(5)
                .ToList();

            container.PaddingVertical(20).Column(column =>
            {
                // Executive Summary
                column.Item().Text("Executive Summary").Bold().FontSize(14).FontColor(Colors.Teal.Medium);
                column.Item().PaddingTop(5).Row(row =>
                {
                    row.Spacing(10);

                    row.RelativeItem().Border(1).BorderColor(Colors.Grey.Lighten2).Padding(10).Column(c =>
                    {
                        c.Item().Text("Total Inventory Value").FontSize(10).FontColor(Colors.Grey.Darken1);
                        c.Item().Text($"P {totalValue:N2}").Bold().FontSize(14).FontColor(Colors.Teal.Darken1);
                    });
                    row.RelativeItem().Border(1).BorderColor(Colors.Grey.Lighten2).Padding(10).Column(c =>
                    {
                        c.Item().Text("Total SKU Count").FontSize(10).FontColor(Colors.Grey.Darken1);
                        c.Item().Text($"{products.Count}").Bold().FontSize(14).FontColor(Colors.Teal.Darken1);
                    });
                    row.RelativeItem().Border(1).BorderColor(Colors.Grey.Lighten2).Padding(10).Column(c =>
                    {
                        c.Item().Text("Low Stock Items").FontSize(10).FontColor(Colors.Grey.Darken1);
                        c.Item().Text($"{products.Count(p => p.QuantityOnHand <= 10)}").Bold().FontSize(14).FontColor(Colors.Orange.Darken2);
                    });
                });

                // Alerts Section
                column.Item().PaddingTop(20).Row(row =>
                {
                    row.Spacing(20);

                    // Low Stock Alert
                    row.RelativeItem().Column(c =>
                    {
                        c.Item().Text("Top Low Stock Alerts").Bold().FontSize(12).FontColor(Colors.Orange.Darken2);
                        c.Item().PaddingTop(5).Table(table =>
                        {
                            table.ColumnsDefinition(cols =>
                            {
                                cols.RelativeColumn(3);
                                cols.RelativeColumn(1);
                            });

                            foreach (var item in lowStock)
                            {
                                table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(2).Text(item.Name).FontSize(9);
                                table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(2).Text(item.QuantityOnHand.ToString()).FontSize(9).Bold();
                            }
                        });
                    });

                    // Expiring Alert
                    row.RelativeItem().Column(c =>
                    {
                        c.Item().Text("Expiring Soon (90 Days)").Bold().FontSize(12).FontColor(Colors.Red.Darken2);
                        c.Item().PaddingTop(5).Table(table =>
                       {
                           table.ColumnsDefinition(cols =>
                           {
                               cols.RelativeColumn(3);
                               cols.RelativeColumn(2);
                           });

                           foreach (var batch in expiring)
                           {
                               var product = products.FirstOrDefault(p => p.Id == batch.ProductId);
                               table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(2).Text(product?.Name ?? "Unknown").FontSize(9);
                               table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(2).Text(batch.ExpirationDate.ToString("MMM dd")).FontSize(9).Bold();
                           }
                       });
                    });
                });

                // Category Valuation
                column.Item().PaddingTop(20).Column(c =>
                {
                    c.Item().Text("Category Valuation (Top 5)").Bold().FontSize(12).FontColor(Colors.Teal.Medium);
                    c.Item().PaddingTop(5).Table(table =>
                    {
                        table.ColumnsDefinition(cols =>
                        {
                            cols.RelativeColumn(3);
                            cols.RelativeColumn(1);
                        });

                        foreach (var cat in categoryValuation)
                        {
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(2).Text(cat.Category).FontSize(9);
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(2).AlignRight().Text($"P {cat.TotalValue:N2}").FontSize(9);
                        }
                    });
                });

                // Detailed Table
                column.Item().PaddingTop(25).Text("Detailed Inventory List").Bold().FontSize(14).FontColor(Colors.Teal.Medium);
                column.Item().PaddingTop(10).Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.ConstantColumn(80); // SKU
                        columns.RelativeColumn(3); // Product
                        columns.RelativeColumn(1); // Category
                        columns.RelativeColumn(1); // Brand
                        columns.ConstantColumn(40); // Qty
                        columns.ConstantColumn(60); // Cost
                        columns.ConstantColumn(70); // Total
                    });

                    table.Header(header =>
                    {
                        header.Cell().Element(PdfReportService.StandardHeaderStyle).Text("SKU");
                        header.Cell().Element(PdfReportService.StandardHeaderStyle).Text("Product Name");
                        header.Cell().Element(PdfReportService.StandardHeaderStyle).Text("Category");
                        header.Cell().Element(PdfReportService.StandardHeaderStyle).Text("Brand");
                        header.Cell().Element(PdfReportService.StandardHeaderStyle).AlignRight().Text("Qty");
                        header.Cell().Element(PdfReportService.StandardHeaderStyle).AlignRight().Text("Cost");
                        header.Cell().Element(PdfReportService.StandardHeaderStyle).AlignRight().Text("Total Value");
                    });

                    foreach (var product in products)
                    {
                        var total = product.QuantityOnHand * product.CostPrice;
                        table.Cell().Element(PdfReportService.StandardCellStyle).Text(product.Sku);
                        table.Cell().Element(PdfReportService.StandardCellStyle).Text(product.Name);
                        table.Cell().Element(PdfReportService.StandardCellStyle).Text(product.Category?.Name ?? "-");
                        table.Cell().Element(PdfReportService.StandardCellStyle).Text(product.Brand?.Name ?? "-");
                        table.Cell().Element(PdfReportService.StandardCellStyle).AlignRight().Text(product.QuantityOnHand.ToString());
                        table.Cell().Element(PdfReportService.StandardCellStyle).AlignRight().Text($"{product.CostPrice:N2}");
                        table.Cell().Element(PdfReportService.StandardCellStyle).AlignRight().Text($"{total:N2}");
                    }
                });
            });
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
            .Where(p => p.StoreId == storeId)
            .Include(p => p.Category)
            .Include(p => p.Brand)
            .Include(p => p.Batches)
            .ToListAsync();

            // Sort in memory to handle complex expiration logic
            products = products
                .OrderBy(p => p.IsArchived) // Active first
                .ThenBy(p =>
                {
                    // Find the earliest expiration date among active batches (qty > 0)
                    var earliestBatch = p.Batches
                        .Where(b => b.Quantity > 0)
                        .OrderBy(b => b.ExpirationDate)
                        .FirstOrDefault();

                    // If no active batches, push to bottom (use MaxValue)
                    return earliestBatch != null ? earliestBatch.ExpirationDate : DateOnly.MaxValue;
                })
                .ThenBy(p => p.Name)
                .ToList();

            // Calculate KPIs
            var totalValue = (decimal)products.Sum(p => p.QuantityOnHand * p.CostPrice);
            var lowStockCount = products.Count(p => p.QuantityOnHand <= 10 && !p.IsArchived); // Default low stock threshold 10

            // Expiration Analysis
            // FIX: Use Philippine Time (UTC+8)
            var phTime = DateTime.UtcNow.AddHours(8);
            var today = DateOnly.FromDateTime(phTime);

            var thirtyDaysFromNow = today.AddDays(30);
            var ninetyDaysFromNow = today.AddDays(90);

            var allBatches = products.SelectMany(p => p.Batches).Where(b => b.Quantity > 0).ToList();

            // Only count items that are NOT yet expired but are expiring soon
            var expiringSoonCount = allBatches.Count(b => b.ExpirationDate >= today && b.ExpirationDate <= thirtyDaysFromNow);
            var approachingExpiryCount = allBatches.Count(b => b.ExpirationDate >= today && b.ExpirationDate <= ninetyDaysFromNow);

            var expiringProductIds = allBatches
                .Where(b => b.ExpirationDate >= today && b.ExpirationDate <= thirtyDaysFromNow)
                .Select(b => b.ProductId)
                .ToHashSet();

            // Detailed list for modal (Approaching < 90 days, excluding already expired)
            var expiringBatchesList = allBatches
                .Where(b => b.ExpirationDate >= today && b.ExpirationDate <= ninetyDaysFromNow)
                .OrderBy(b => b.ExpirationDate)
                .Select(b => new ExpiringBatchViewModel
                {
                    ProductId = b.ProductId,
                    ProductName = products.First(p => p.Id == b.ProductId).Name,
                    BatchNumber = b.BatchNumber,
                    ExpirationDate = b.ExpirationDate,
                    Quantity = b.Quantity,
                    DaysRemaining = b.ExpirationDate.DayNumber - today.DayNumber
                })
                .ToList();

            // Velocity Analysis (Fast/Slow Moving)
            // Rule: Fast = > 30 units sold in last 30 days
            // Rule: Slow = 0 units sold in last 30 days AND Stock > 0

            var thirtyDaysAgo = DateTime.UtcNow.AddDays(-30);

            // Get sales for the last 30 days for this store's products
            var salesData = await _context.Sales
                .Where(s => s.StoreId == storeId && s.Date >= thirtyDaysAgo)
                .GroupBy(s => s.ProductId)
                .Select(g => new { ProductId = g.Key, UnitsSold = g.Sum(s => s.Quantity) })
                .ToListAsync();

            var productSalesMap = salesData.ToDictionary(x => x.ProductId, x => x.UnitsSold);

            // Fast Moving: Top 5 by Units Sold
            var fastMovingIds = salesData
                .OrderByDescending(x => x.UnitsSold)
                .Take(5)
                .Select(x => x.ProductId)
                .ToHashSet();

            var slowMovingIds = new HashSet<int>();

            foreach (var p in products)
            {
                if (p.IsArchived) continue;

                int sold = productSalesMap.ContainsKey(p.Id) ? productSalesMap[p.Id] : 0;

                // Slow Moving: No sales in 30 days and has stock
                if (sold == 0 && p.QuantityOnHand > 0)
                {
                    slowMovingIds.Add(p.Id);
                }
            }

            var model = new InventoryViewModel
            {
                Products = products,
                Categories = _context.Categories
                    .Where(c => c.StoreId == storeId)
                    .OrderBy(c => c.Name)
                    .ToList(),
                Brands = _context.Brands
                    .Where(b => b.StoreId == storeId)
                    .OrderBy(b => b.Name)
                    .ToList(),
                ActivePurchaseOrders = await _context.PurchaseOrders
                    .Include(po => po.Items)
                    .Where(po => po.StoreId == storeId && po.Status != "Completed")
                    .OrderByDescending(po => po.CreatedAt)
                    .ToListAsync(),

                // KPIs
                TotalInventoryValue = totalValue,
                LowStockCount = lowStockCount,
                ExpiringSoonCount = expiringSoonCount,
                ApproachingExpiryCount = approachingExpiryCount,
                FastMovingCount = fastMovingIds.Count,

                // Status Flags
                FastMovingProductIds = fastMovingIds,
                SlowMovingProductIds = slowMovingIds,
                ExpiringProductIds = expiringProductIds,
                ExpiringBatches = expiringBatchesList
            };

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddProduct(InventoryViewModel model)
        {
            try
            {
                var storeId = HttpContext.Session.GetInt32("StoreId");
                if (storeId == null) return RedirectToAction("Index", "Login");

                // Trim SKU
                var newSku = model.NewProduct.Sku?.Trim();
                if (string.IsNullOrWhiteSpace(newSku))
                {
                    TempData["ErrorMessage"] = "SKU is required.";
                    return RedirectToAction("Index");
                }

                // Check if SKU already exists
                var skuExists = await _context.Products
                    .AnyAsync(p => p.StoreId == storeId.Value && p.Sku.ToLower() == newSku.ToLower());

                if (skuExists)
                {
                    TempData["ErrorMessage"] = $"A product with SKU \"{newSku}\" already exists in this store.";
                    return RedirectToAction("Index");
                }

                // Handle new Category
                if (!string.IsNullOrWhiteSpace(model.NewCategory?.Name))
                {
                    var categoryName = model.NewCategory!.Name.Trim();
                    var category = await _context.Categories
                        .FirstOrDefaultAsync(c => c.StoreId == storeId && c.Name.ToLower() == categoryName.ToLower());

                    if (category == null)
                    {
                        category = new Category { Name = categoryName, StoreId = storeId.Value };
                        _context.Categories.Add(category);
                        await _context.SaveChangesAsync();

                        await _auditService.LogAsync(
                            action: "Create",
                            domain: "Inventory",
                            recordId: category.Id,
                            details: $"Created new category: {categoryName}"
                        );
                    }

                    model.NewProduct.CategoryId = category.Id;
                }

                // Handle new Brand
                if (!string.IsNullOrWhiteSpace(model.NewBrand?.Name))
                {
                    var brandName = model.NewBrand!.Name.Trim();
                    var brand = await _context.Brands
                        .FirstOrDefaultAsync(b => b.StoreId == storeId && b.Name.ToLower() == brandName.ToLower());

                    if (brand == null)
                    {
                        brand = new Brand { Name = brandName, StoreId = storeId.Value };
                        _context.Brands.Add(brand);
                        await _context.SaveChangesAsync();

                        await _auditService.LogAsync(
                            action: "Create",
                            domain: "Inventory",
                            recordId: brand.Id,
                            details: $"Created new brand: {brandName})"
                        );
                    }

                    model.NewProduct.BrandId = brand.Id;
                }

                // Add product
                model.NewProduct.StoreId = storeId.Value;
                model.NewProduct.Sku = newSku;
                _context.Products.Add(model.NewProduct);
                await _context.SaveChangesAsync();

                // Now add initial batch (optional if Quantity > 0)
                if (model.NewProduct.QuantityOnHand > 0)
                {
                    var batch = new ProductBatch
                    {
                        ProductId = model.NewProduct.Id,
                        BatchNumber = GenerateBatchNumber(model.NewProduct.Id),
                        Quantity = model.NewProduct.QuantityOnHand,
                        ExpirationDate = model.NewStock.ExpirationDate,
                        CreatedAt = DateTime.UtcNow
                    };

                    _context.ProductBatches.Add(batch);
                    await _context.SaveChangesAsync();

                    await _auditService.LogAsync(
                        action: "Create",
                        domain: "Inventory",
                        recordId: batch.Id,
                        details: $"Created batch {batch.BatchNumber} for product {model.NewProduct.Name} with {batch.Quantity} qty."
                    );
                }

                await _auditService.LogAsync(
                    action: "Create",
                    domain: "Inventory",
                    recordId: model.NewProduct.Id,
                    details: $"Created new product: {model.NewProduct.Name} (SKU: {model.NewProduct.Sku})"
                );

                TempData["SuccessMessage"] = "Product added successfully.";
                return RedirectToAction("Index");
            }
            catch
            {
                TempData["ErrorMessage"] = "Something went wrong, try again later.";
                return RedirectToAction("Index");
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditProduct([Bind("Id,Name,Classification,Sku,CostPrice,SellingPrice,CategoryId,BrandId,StoreId")] Product editedProduct)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    TempData["ErrorMessage"] = "There was an error in the updating process, try again later.";
                    return RedirectToAction("Index");
                }

                // Fetch the product from DB first
                var productInDb = await _context.Products.FindAsync(editedProduct.Id);
                if (productInDb == null)
                {
                    TempData["ErrorMessage"] = "There was an error in the updating process, try again later.";
                    return NotFound();
                }

                // Update only the editable fields
                productInDb.Name = editedProduct.Name;
                productInDb.Classification = editedProduct.Classification;
                productInDb.Sku = editedProduct.Sku;
                productInDb.CostPrice = editedProduct.CostPrice;
                productInDb.SellingPrice = editedProduct.SellingPrice;
                productInDb.CategoryId = editedProduct.CategoryId;
                productInDb.BrandId = editedProduct.BrandId;
                productInDb.StoreId = editedProduct.StoreId;

                // StoreId is preserved automatically

                await _context.SaveChangesAsync();

                await _auditService.LogAsync(
                   action: "Update",
                   domain: "Inventory",
                   recordId: productInDb.Id,
                   details: $"Updated product: {productInDb.Name} (SKU: {productInDb.Sku})"
               );

                TempData["SuccessMessage"] = "Product updated successfully.";
                return RedirectToAction("Index");
            }
            catch
            {
                TempData["ErrorMessage"] = "There was an error in the updating process, try again later.";
                return RedirectToAction("Index");
            }
        }

        [HttpPost]
        public async Task<IActionResult> ToggleArchive(int id)
        {
            var product = await _context.Products.FindAsync(id);
            if (product == null)
            {
                TempData["ErrorMessage"] = "There was an error in archiving process, try again later.";
                return RedirectToAction("Index");
            }

            product.IsArchived = !product.IsArchived;
            _context.Update(product);
            await _context.SaveChangesAsync();

            string state = product.IsArchived ? "archived" : "unarchived";
            await _auditService.LogAsync(
                action: "Update",
                domain: "Inventory",
                recordId: product.Id,
                details: $"Product {product.Name} (SKU: {product.Sku}) was {state}."
            );

            TempData["SuccessMessage"] = "Changes applied.";
            return RedirectToAction("Index");
        }

        private string GenerateBatchNumber(int productId)
        {
            // Count existing batches for this product
            int batchCount = _context.ProductBatches
                .Count(b => b.ProductId == productId);

            // Increment for the new batch
            int nextBatchNumber = batchCount + 1;

            // Format: B-{ProductId}-{Sequence}-{Date}
            return $"B{productId:D4}-{nextBatchNumber:D3}";
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddStock(InventoryViewModel model)
        {
            // Keep only NewStock validation, remove others
            foreach (var key in ModelState.Keys.ToList())
            {
                if (!key.StartsWith("NewStock"))
                {
                    ModelState.Remove(key);
                }
            }

            var stock = model.NewStock;

            if (!ModelState.IsValid)
            {
                // Collect errors for debugging
                var errors = ModelState
                    .Where(x => x.Value.Errors.Any())
                    .Select(x => new
                    {
                        Field = x.Key,
                        Messages = x.Value.Errors.Select(e => e.ErrorMessage).ToList()
                    })
                    .ToList();

                var detailedErrors = string.Join("; ", errors.Select(e =>
                    $"{e.Field}: {string.Join(", ", e.Messages)}"));

                TempData["ErrorMessage"] = $"Validation failed. Details: {detailedErrors}";
                return RedirectToAction("Index");
            }

            // Ensure product exists
            var product = await _context.Products.FindAsync(stock.ProductId);
            if (product == null)
            {
                TempData["ErrorMessage"] = "Product not found.";
                return RedirectToAction("Index");
            }

            // Create a new batch entry
            var batch = new ProductBatch
            {
                ProductId = stock.ProductId,
                BatchNumber = GenerateBatchNumber(stock.ProductId),
                Quantity = stock.Quantity,
                PONumber = stock.PONumber,
                DRNumber = stock.DRNumber,
                ExpirationDate = stock.ExpirationDate,
                CreatedAt = DateTime.UtcNow
            };

            _context.ProductBatches.Add(batch);

            // If linked to a PO, verify and update
            if (model.NewStock.PurchaseOrderId.HasValue)
            {
                var poItem = await _context.PurchaseOrderItems
                    .Include(i => i.PurchaseOrder)
                    .FirstOrDefaultAsync(i =>
                        i.PurchaseOrderId == model.NewStock.PurchaseOrderId &&
                        i.ProductId == model.NewStock.ProductId);

                if (poItem == null)
                {
                    TempData["ErrorMessage"] = "The selected product is not part of this Purchase Order.";
                    return RedirectToAction("Index");
                }

                if (stock.Quantity > (poItem.QuantityOrdered - poItem.QuantityReceived))
                {
                    TempData["ErrorMessage"] = $"Cannot add {stock.Quantity}. Only {poItem.QuantityOrdered - poItem.QuantityReceived} remaining in this PO.";
                    return RedirectToAction("Index");
                }

                // Update PO Item
                poItem.QuantityReceived += stock.Quantity;

                // Auto-fill PO Number if not provided
                if (string.IsNullOrWhiteSpace(batch.PONumber))
                {
                    batch.PONumber = poItem.PurchaseOrder?.PONumber;
                }

                // Check if PO is fully received
                var po = poItem.PurchaseOrder;
                if (po != null)
                {
                    var allItems = await _context.PurchaseOrderItems
                        .Where(i => i.PurchaseOrderId == po.Id)
                        .ToListAsync();

                    if (allItems.All(i => i.QuantityReceived >= i.QuantityOrdered))
                    {
                        po.Status = "Completed";
                    }
                    else
                    {
                        po.Status = "PartiallyReceived";
                    }
                }
            }

            // ✅ Just update existing product’s quantity
            product.QuantityOnHand += stock.Quantity;

            await _context.SaveChangesAsync();

            await _auditService.LogAsync(
                action: "Create",
                domain: "Inventory",
                recordId: batch.Id,
                details: $"Added {stock.Quantity} units to {product.Name} (Batch: {batch.BatchNumber})"
            );

            TempData["SuccessMessage"] = $"Successfully added {stock.Quantity} units to {product.Name}.";
            return RedirectToAction("Index");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BatchAddStock(BatchStockInModel model)
        {
            var storeId = HttpContext.Session.GetInt32("StoreId");
            if (storeId == null) return RedirectToAction("Index", "Login");

            if (model.Items == null || !model.Items.Any(i => i.IsSelected))
            {
                TempData["ErrorMessage"] = "No items selected.";
                return RedirectToAction("Index");
            }

            int successCount = 0;
            var poId = model.PurchaseOrderId;

            PurchaseOrder po = null;
            if (poId.HasValue)
            {
                po = await _context.PurchaseOrders
                    .Include(p => p.Items)
                    .FirstOrDefaultAsync(p => p.Id == poId && p.StoreId == storeId);

                if (po == null)
                {
                    TempData["ErrorMessage"] = "Purchase Order not found.";
                    return RedirectToAction("Index");
                }
            }

            foreach (var item in model.Items.Where(i => i.IsSelected && i.Quantity > 0))
            {
                var product = await _context.Products.FindAsync(item.ProductId);
                if (product == null || product.StoreId != storeId) continue;

                var batch = new ProductBatch
                {
                    ProductId = item.ProductId,
                    BatchNumber = GenerateBatchNumber(item.ProductId),
                    Quantity = item.Quantity,
                    PONumber = model.PONumber,
                    DRNumber = model.DRNumber,
                    ExpirationDate = item.ExpirationDate,
                    CreatedAt = DateTime.UtcNow
                };
                _context.ProductBatches.Add(batch);

                if (po != null)
                {
                    var poItem = po.Items.FirstOrDefault(i => i.ProductId == item.ProductId);
                    if (poItem != null)
                    {
                        poItem.QuantityReceived += item.Quantity;

                        if (string.IsNullOrWhiteSpace(batch.PONumber))
                        {
                            batch.PONumber = po.PONumber;
                        }
                    }
                }

                product.QuantityOnHand += item.Quantity;
                successCount++;
            }

            if (po != null)
            {
                if (po.Items.All(i => i.QuantityReceived >= i.QuantityOrdered))
                    po.Status = "Completed";
                else
                    po.Status = "PartiallyReceived";
            }

            await _context.SaveChangesAsync();

            string poInfo = po != null ? $" (PO: {po.PONumber})" : "";
            string details = $"Batch stocked in {successCount} items{poInfo}. DR#: {model.DRNumber}";

            await _auditService.LogAsync(
                action: "Create",
                domain: "Inventory",
                details: details
            );

            TempData["SuccessMessage"] = $"Successfully added stock for {successCount} items.";
            return RedirectToAction("Index");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> StockOut(InventoryViewModel model)
        {
            try
            {
                var storeId = HttpContext.Session.GetInt32("StoreId");
                if (storeId == null) return RedirectToAction("Index", "Login");

                var stockOut = model.StockOut;

                // Get product
                var product = await _context.Products
                    .Include(p => p.Batches)
                    .FirstOrDefaultAsync(p => p.Id == stockOut.ProductId && p.StoreId == storeId);

                if (product == null)
                {
                    TempData["ErrorMessage"] = "Product not found.";
                    return RedirectToAction("Index");
                }

                // Validate quantity
                if (stockOut.Quantity <= 0)
                {
                    TempData["ErrorMessage"] = "Quantity must be greater than 0.";
                    return RedirectToAction("Index");
                }

                if (stockOut.Quantity > product.QuantityOnHand)
                {
                    TempData["ErrorMessage"] = $"Cannot remove {stockOut.Quantity} items. Only {product.QuantityOnHand} available.";
                    return RedirectToAction("Index");
                }

                // Find batch(es) to remove from (FIFO - oldest first)
                var batchesToDeduct = product.Batches
                    .Where(b => b.Quantity > 0)
                    .OrderBy(b => b.CreatedAt)
                    .ToList();

                int remainingQuantity = stockOut.Quantity;
                string batchNumber = "";

                foreach (var batch in batchesToDeduct)
                {
                    if (remainingQuantity <= 0) break;

                    int deduction = Math.Min(batch.Quantity, remainingQuantity);
                    batch.Quantity -= deduction;
                    remainingQuantity -= deduction;

                    if (string.IsNullOrEmpty(batchNumber))
                        batchNumber = batch.BatchNumber;
                    else
                        batchNumber += $", {batch.BatchNumber}";
                }

                // Update product quantity
                product.QuantityOnHand -= stockOut.Quantity;

                // Create stock out history record
                var stockOutHistory = new StockOutHistory
                {
                    ProductId = stockOut.ProductId,
                    StoreId = storeId.Value,
                    Quantity = stockOut.Quantity,
                    Reason = stockOut.Reason,
                    Notes = string.IsNullOrWhiteSpace(stockOut.Notes) ? "-" : stockOut.Notes, // Default to "-" if empty
                    CreatedAt = DateTime.UtcNow
                };

                _context.StockOutHistories.Add(stockOutHistory);
                await _context.SaveChangesAsync();

                // Log audit
                await _auditService.LogAsync(
                    action: "Update",
                    domain: "Inventory",
                    recordId: product.Id,
                    details: $"Stock out {stockOut.Quantity} units of {product.Name}. Reason: {stockOut.Reason}"
                );

                TempData["SuccessMessage"] = $"Successfully removed {stockOut.Quantity} units from {product.Name}.";
                return RedirectToAction("Index");
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = $"Error: {ex.Message}";
                return RedirectToAction("Index");
            }
        }

        [HttpGet]
        public async Task<IActionResult> GetProductStockOutHistory(int productId, int page = 1, int pageSize = 10)
        {
            var storeId = HttpContext.Session.GetInt32("StoreId");
            if (storeId == null) return Json(new { success = false, message = "Not logged in" });

            // Validate product belongs to store
            var product = await _context.Products
                .FirstOrDefaultAsync(p => p.Id == productId && p.StoreId == storeId);

            if (product == null)
            {
                return Json(new { success = false, message = "Product not found" });
            }

            var query = _context.StockOutHistories
                .Include(s => s.Product)
                .Where(s => s.ProductId == productId && s.StoreId == storeId)
                .OrderByDescending(s => s.CreatedAt);

            var totalCount = await query.CountAsync();
            var items = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(s => new
                {
                    id = s.Id,
                    productName = s.Product.Name,
                    sku = s.Product.Sku,
                    quantity = s.Quantity,
                    reason = s.Reason,
                    notes = s.Notes,
                    date = s.CreatedAt.ToString("yyyy-MM-dd HH:mm"),
                    formattedDate = s.CreatedAt.ToString("MMM dd, yyyy")
                })
                .ToListAsync();

            return Json(new
            {
                success = true,
                items,
                totalCount,
                totalPages = (int)Math.Ceiling((double)totalCount / pageSize),
                currentPage = page,
                productName = product.Name,
                productSku = product.Sku
            });
        }

    }
}

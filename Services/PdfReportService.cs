using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using MK.Pharmacy.Models;

namespace MK.Pharmacy.Services
{
    public class PdfReportService
    {
        public PdfReportService()
        {
            // License is set in Program.cs, but good to ensure
            // QuestPDF.Settings.License = LicenseType.Community;
        }


        public byte[] GenerateDashboardReport(ReportsViewModel model, string rangeDisplay, string userName, string storeName = "MK Pharmacy")
        {
            var document = CreateStandardDocument($"Comprehensive Reports", $"Period: {rangeDisplay}", userName, container =>
            {
                container.PaddingVertical(10)
                         .Column(column =>
                         {
                             // 1. Executive Summary (KPIs)
                             column.Item().Text("Executive Summary").FontSize(14).SemiBold().FontColor(Colors.Teal.Darken2);
                             column.Item().PaddingTop(5).Row(row =>
                             {
                                 row.RelativeItem().Component(new KpiCard("Total Sales", $"P{model.TotalSales:N2}"));
                                 row.RelativeItem().Component(new KpiCard("Units Sold", $"{model.UnitsSold:N0}"));
                                 row.RelativeItem().Component(new KpiCard("Avg Order Value", $"P{model.AvgOrderValue:N2}"));
                                 row.RelativeItem().Component(new KpiCard("Gross Margin", $"{model.GrossMargin:F1}%"));
                             });

                             column.Item().PaddingTop(20).Text("Inventory Overview").FontSize(14).SemiBold().FontColor(Colors.Teal.Darken2);
                             column.Item().PaddingTop(5).Row(row =>
                             {
                                 row.RelativeItem().Component(new KpiCard("Inventory Value (Cost)", $"P{model.InventoryTotalCost:N2}"));
                                 row.RelativeItem().Component(new KpiCard("Potential Revenue", $"P{model.InventoryTotalRevenue:N2}"));
                                 row.RelativeItem().Component(new KpiCard("Expiring (90 Days)", $"{model.ExpiringBatches.Count:N0} Batches"));
                             });

                             column.Item().PaddingVertical(15).LineHorizontal(1).LineColor(Colors.Grey.Lighten2);

                             // 2. Performance Tables
                             column.Item().Row(row =>
                             {
                                 // Top Selling Products
                                 row.RelativeItem().PaddingRight(10).Column(col =>
                                 {
                                     col.Item().Text("Top Selling Products").FontSize(12).SemiBold();
                                     col.Item().PaddingTop(5).Table(table =>
                                     {
                                         table.ColumnsDefinition(columns =>
                                         {
                                             columns.RelativeColumn(3); // Name
                                             columns.RelativeColumn(1); // Units
                                             columns.RelativeColumn(2); // Sales
                                         });

                                         table.Header(header =>
                                         {
                                             header.Cell().Element(StandardHeaderStyle).Text("Product");
                                             header.Cell().Element(StandardHeaderStyle).AlignRight().Text("Units");
                                             header.Cell().Element(StandardHeaderStyle).AlignRight().Text("Sales");
                                         });

                                         foreach (var item in model.TopSellingProducts)
                                         {
                                             table.Cell().Element(StandardCellStyle).Text(item.ProductName);
                                             table.Cell().Element(StandardCellStyle).AlignRight().Text(item.UnitsSold.ToString());
                                             table.Cell().Element(StandardCellStyle).AlignRight().Text($"P{item.TotalSales:N2}");
                                         }
                                     });
                                 });

                                 // Category Mix
                                 row.RelativeItem().PaddingLeft(10).Column(col =>
                                 {
                                     col.Item().Text("Category Performance").FontSize(12).SemiBold();
                                     col.Item().PaddingTop(5).Table(table =>
                                     {
                                         table.ColumnsDefinition(columns =>
                                         {
                                             columns.RelativeColumn(3); // Name
                                             columns.RelativeColumn(1); // Units
                                         });

                                         table.Header(header =>
                                         {
                                             header.Cell().Element(StandardHeaderStyle).Text("Category");
                                             header.Cell().Element(StandardHeaderStyle).AlignRight().Text("Units Sold");
                                         });

                                         foreach (var item in model.CategoryMix.Take(5))
                                         {
                                             table.Cell().Element(StandardCellStyle).Text(item.CategoryName);
                                             table.Cell().Element(StandardCellStyle).AlignRight().Text(item.UnitsSold.ToString());
                                         }
                                     });
                                 });
                             });

                             column.Item().PaddingVertical(15).LineHorizontal(1).LineColor(Colors.Grey.Lighten2);

                             // 3. Customer & Payment Insights
                             column.Item().Text("Transaction Insights").FontSize(14).SemiBold().FontColor(Colors.Teal.Darken2);
                             column.Item().PaddingTop(10).Row(row =>
                             {
                                 // Payment Methods
                                 row.RelativeItem().Column(col =>
                                 {
                                     col.Item().Text("Payment Methods").FontSize(12).SemiBold();
                                     col.Item().PaddingTop(5).Table(table =>
                                     {
                                         table.ColumnsDefinition(columns =>
                                         {
                                             columns.RelativeColumn(2);
                                             columns.RelativeColumn(2);
                                         });

                                         table.Header(header =>
                                         {
                                             header.Cell().Element(StandardHeaderStyle).Text("Method");
                                             header.Cell().Element(StandardHeaderStyle).AlignRight().Text("Total Volume");
                                         });

                                         foreach (var item in model.PaymentMethodStats)
                                         {
                                             table.Cell().Element(StandardCellStyle).Text(item.Label);
                                             table.Cell().Element(StandardCellStyle).AlignRight().Text($"P{item.Value:N2}");
                                         }
                                     });
                                 });
                             });

                             // 4. Alerts Section (Low Stock & Expiry)
                             if (model.ExpiringBatches.Any() || model.LowStockProducts.Any())
                             {
                                 column.Item().PageBreak(); // Start alerts on new page if needed, or just push down

                                 if (model.ExpiringBatches.Any())
                                 {
                                     column.Item().PaddingTop(10).Text("Expiring Batches (Next 90 Days)").FontSize(14).SemiBold().FontColor(Colors.Red.Darken2);
                                     column.Item().PaddingTop(5).Table(table =>
                                     {
                                         table.ColumnsDefinition(columns =>
                                         {
                                             columns.RelativeColumn(2); // Product
                                             columns.RelativeColumn(1); // Batch
                                             columns.RelativeColumn(1); // Expiry
                                             columns.RelativeColumn(1); // Qty
                                             columns.RelativeColumn(1); // Days
                                         });

                                         table.Header(header =>
                                         {
                                             header.Cell().Element(StandardHeaderStyle).Text("Product");
                                             header.Cell().Element(StandardHeaderStyle).Text("Batch #");
                                             header.Cell().Element(StandardHeaderStyle).Text("Expiry Date");
                                             header.Cell().Element(StandardHeaderStyle).AlignRight().Text("Qty");
                                             header.Cell().Element(StandardHeaderStyle).AlignRight().Text("Days Left");
                                         });

                                         foreach (var item in model.ExpiringBatches.Take(15)) // Limit to 15 rows to save space
                                         {
                                             table.Cell().Element(StandardCellStyle).Text(item.ProductName);
                                             table.Cell().Element(StandardCellStyle).Text(item.BatchNumber);
                                             table.Cell().Element(StandardCellStyle).Text(item.ExpirationDate.ToString("yyyy-MM-dd"));
                                             table.Cell().Element(StandardCellStyle).AlignRight().Text(item.Quantity.ToString());
                                             table.Cell().Element(StandardCellStyle).AlignRight().Text(item.DaysUntilExpiry.ToString()).FontColor(Colors.Red.Medium);
                                         }
                                     });
                                 }
                             }

                         });
            }).GeneratePdf();

            return document;
        }

        public byte[] GenerateSalesReport(SalesViewModel model, string rangeDisplay, string userName)
        {
            var document = CreateStandardDocument("Sales Report", $"Period: {rangeDisplay}", userName, container =>
            {
                container.PaddingVertical(10).Column(column =>
                {
                    // 1. KPI Summary
                    column.Item().Text("Sales Summary").FontSize(14).SemiBold().FontColor(Colors.Teal.Darken2);
                    column.Item().PaddingTop(5).Row(row =>
                    {
                        row.RelativeItem().Component(new KpiCard("Sales Orders", $"{model.SalesOrders:N0}"));
                        row.RelativeItem().Component(new KpiCard("Products Priced", $"{model.ProductsPriced:N0}"));
                        row.RelativeItem().Component(new KpiCard("Total Revenue", $"P{model.SalesRevenue:N2}"));
                    });

                    column.Item().PaddingVertical(15).LineHorizontal(1).LineColor(Colors.Grey.Lighten2);

                    // 2. Sales Table
                    column.Item().Text("Sales Orders").FontSize(14).SemiBold().FontColor(Colors.Teal.Darken2);
                    column.Item().PaddingTop(5).Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.RelativeColumn(3); // Transaction # (Increased width)
                            columns.RelativeColumn(3); // Product
                            columns.RelativeColumn(1); // Qty
                            columns.RelativeColumn(2); // Unit Price
                            columns.RelativeColumn(2); // Date
                            columns.RelativeColumn(2); // Total
                        });

                        table.Header(header =>
                        {
                            header.Cell().Element(StandardHeaderStyle).Text("Transaction #");
                            header.Cell().Element(StandardHeaderStyle).Text("Product");
                            header.Cell().Element(StandardHeaderStyle).AlignRight().Text("Qty");
                            header.Cell().Element(StandardHeaderStyle).AlignRight().Text("Unit Price");
                            header.Cell().Element(StandardHeaderStyle).Text("Date");
                            header.Cell().Element(StandardHeaderStyle).AlignRight().Text("Total");
                        });

                        foreach (var sale in model.Sales)
                        {
                            table.Cell().Element(StandardCellStyle).Text(sale.Transaction?.TransactionNumber ?? $"#{sale.Id}");
                            table.Cell().Element(StandardCellStyle).Text(sale.Product?.Name ?? sale.Product?.Sku ?? "Unknown");
                            table.Cell().Element(StandardCellStyle).AlignRight().Text(sale.Quantity.ToString());
                            table.Cell().Element(StandardCellStyle).AlignRight().Text($"P{sale.UnitPrice:N2}");
                            table.Cell().Element(StandardCellStyle).Text(sale.Date.ToString("MM-dd-yyyy"));
                            table.Cell().Element(StandardCellStyle).AlignRight().Text($"P{sale.Total:N2}");
                        }
                    });

                    // 3. Customer Demographics
                    column.Item().PaddingTop(15).Text("Customer Demographics").FontSize(14).SemiBold().FontColor(Colors.Teal.Darken2);
                    column.Item().PaddingTop(5).Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.RelativeColumn(2);
                            columns.RelativeColumn(2);
                        });

                        table.Header(header =>
                        {
                            header.Cell().Element(StandardHeaderStyle).Text("Type");
                            header.Cell().Element(StandardHeaderStyle).AlignRight().Text("Count");
                        });

                        foreach (var item in model.CustomerTypeStats)
                        {
                            table.Cell().Element(StandardCellStyle).Text(item.Label);
                            table.Cell().Element(StandardCellStyle).AlignRight().Text(item.Value.ToString());
                        }
                    });
                });
            }).GeneratePdf();

            return document;
        }

        public Document CreateStandardDocument(string title, string subtitle, string userName, Action<IContainer> contentComposer)
        {
            return Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4);
                    page.Margin(2, Unit.Centimetre);
                    page.PageColor(Colors.White);
                    page.DefaultTextStyle(x => x.FontSize(10));

                    page.Header().Element(c => ComposeHeader(c, title, subtitle, userName));
                    page.Content().Element(contentComposer);
                    page.Footer().Element(ComposeFooter);
                });
            });
        }

        private void ComposeHeader(IContainer container, string title, string subtitle, string userName)
        {
            container.Row(row =>
            {
                row.RelativeItem().Column(column =>
                {
                    column.Item().Text(title).SemiBold().FontSize(16).FontColor(Colors.Teal.Medium);
                    if (!string.IsNullOrWhiteSpace(subtitle))
                    {
                        column.Item().Text(subtitle).FontSize(12).FontColor(Colors.Grey.Darken1);
                    }
                    column.Item().Text($"Generated on: {DateTime.Now:MMM dd, yyyy HH:mm}").FontSize(10);
                    if (!string.IsNullOrWhiteSpace(userName))
                    {
                        column.Item().Text($"Generated by: {userName}").FontSize(10);
                    }
                });
            });
        }

        private void ComposeFooter(IContainer container)
        {
            container.AlignCenter().Text(x =>
            {
                x.Span("Page ");
                x.CurrentPageNumber();
                x.Span(" of ");
                x.TotalPages();
            });
        }

        public static IContainer StandardCellStyle(IContainer container)
        {
            return container.BorderBottom(1).BorderColor(Colors.Grey.Lighten3).PaddingVertical(3).PaddingHorizontal(2).DefaultTextStyle(x => x.FontSize(9));
        }

        public static IContainer StandardHeaderStyle(IContainer container)
        {
            return container.DefaultTextStyle(x => x.SemiBold()).PaddingVertical(5).BorderBottom(1).BorderColor(Colors.Grey.Darken1);
        }

        private class KpiCard : IComponent
        {
            private string Title { get; }
            private string Value { get; }

            public KpiCard(string title, string value)
            {
                Title = title;
                Value = value;
            }

            public void Compose(IContainer container)
            {
                container
                    .Padding(5)
                    .Background(Colors.Grey.Lighten4)
                    .Padding(10)
                    .Column(column =>
                    {
                        column.Item().Text(Title).FontSize(10).FontColor(Colors.Grey.Darken2);
                        column.Item().Text(Value).FontSize(14).SemiBold().FontColor(Colors.Teal.Darken2);
                    });
            }
        }
    }
}

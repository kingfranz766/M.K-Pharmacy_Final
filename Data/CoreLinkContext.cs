using Microsoft.EntityFrameworkCore;
using MK.Pharmacy.Models;

namespace MK.Pharmacy.Data
{
    public class CoreLinkContext : DbContext
    {
        public CoreLinkContext(DbContextOptions<CoreLinkContext> options) : base(options) { }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Product → Store
            modelBuilder.Entity<Product>()
                .HasOne(p => p.Store)
                .WithMany(s => s.Products)
                .HasForeignKey(p => p.StoreId)
                .OnDelete(DeleteBehavior.Restrict);

            // User → Store
            modelBuilder.Entity<User>()
                .HasOne(u => u.Store)
                .WithMany(s => s.Users)
                .HasForeignKey(u => u.StoreId)
                .OnDelete(DeleteBehavior.Restrict);

            // Brand ↔ Store
            modelBuilder.Entity<Brand>()
                .HasOne(b => b.Store)
                .WithMany(s => s.Brands)
                .HasForeignKey(b => b.StoreId)
                .OnDelete(DeleteBehavior.Restrict);

            // Category ↔ Store
            modelBuilder.Entity<Category>()
                .HasOne(c => c.Store)
                .WithMany(s => s.Categories)
                .HasForeignKey(c => c.StoreId)
                .OnDelete(DeleteBehavior.Restrict);
        }

        //DB Tables
        public DbSet<Store> Stores { get; set; } = default!;
        public DbSet<Brand> Brands { get; set; } = default!;
        public DbSet<Category> Categories { get; set; } = default!;
        public DbSet<User> Users { get; set; } = default!;
        public DbSet<Product> Products { get; set; } = default!;
        public DbSet<Sale> Sales { get; set; } = default!;
        public DbSet<Transaction> Transactions { get; set; } = default!;
        public DbSet<Expense> Expenses { get; set; } = default!;
        public DbSet<AuditLog> AuditLogs { get; set; } = default!;
        public DbSet<ProductBatch> ProductBatches { get; set; } = default!;
        public DbSet<StockOutHistory> StockOutHistories { get; set; } = default!;
        public DbSet<PurchaseOrder> PurchaseOrders { get; set; } = default!;
        public DbSet<PurchaseOrderItem> PurchaseOrderItems { get; set; } = default!;

    }
}

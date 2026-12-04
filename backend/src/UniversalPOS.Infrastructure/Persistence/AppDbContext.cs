using Microsoft.EntityFrameworkCore;
using UniversalPOS.Application.Abstractions;
using UniversalPOS.Domain.Audit;
using UniversalPOS.Domain.Common;
using UniversalPOS.Domain.Catalog;
using UniversalPOS.Domain.Identity;
using UniversalPOS.Domain.Inventory;
using UniversalPOS.Domain.Organization;
using UniversalPOS.Domain.Sales;
using UniversalPOS.Domain.Tenancy;

namespace UniversalPOS.Infrastructure.Persistence;

public sealed class AppDbContext : DbContext
{
    private readonly ITenantContext _tenant;

    public AppDbContext(DbContextOptions<AppDbContext> options, ITenantContext tenant) : base(options)
    {
        _tenant = tenant;
    }

    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<Subscription> Subscriptions => Set<Subscription>();
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Business> Businesses => Set<Business>();
    public DbSet<Branch> Branches => Set<Branch>();
    public DbSet<Warehouse> Warehouses => Set<Warehouse>();
    public DbSet<Register> Registers => Set<Register>();
    public DbSet<CashSession> CashSessions => Set<CashSession>();
    public DbSet<CashMovement> CashMovements => Set<CashMovement>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductBarcode> ProductBarcodes => Set<ProductBarcode>();
    public DbSet<StockBalance> StockBalances => Set<StockBalance>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<Sale> Sales => Set<Sale>();
    public DbSet<SaleLine> SaleLines => Set<SaleLine>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<DocumentSequence> DocumentSequences => Set<DocumentSequence>();
    public DbSet<SaleReturn> SaleReturns => Set<SaleReturn>();
    public DbSet<SaleReturnLine> SaleReturnLines => Set<SaleReturnLine>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    public Guid CurrentTenantId => _tenant.TenantId ?? Guid.Empty;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        foreach (var property in modelBuilder.Model.GetEntityTypes().SelectMany(entity => entity.GetProperties()))
        {
            if (property.ClrType == typeof(decimal) || property.ClrType == typeof(decimal?))
            {
                property.SetPrecision(18);
                property.SetScale(4);
            }

            if (property.ClrType == typeof(string) && property.GetMaxLength() is null)
                property.SetMaxLength(256);
        }

        modelBuilder.Entity<Tenant>().Property(entity => entity.Status).HasConversion<string>().HasMaxLength(32);
        modelBuilder.Entity<Subscription>().Property(entity => entity.Status).HasConversion<string>().HasMaxLength(32);
        modelBuilder.Entity<AppUser>().Property(entity => entity.Status).HasConversion<string>().HasMaxLength(32);
        modelBuilder.Entity<AppUser>().Property(entity => entity.PasswordHash).HasMaxLength(500);
        modelBuilder.Entity<AppUser>().HasIndex(entity => entity.NormalizedEmail).IsUnique();
        modelBuilder.Entity<Permission>().HasIndex(entity => entity.Code).IsUnique();
        modelBuilder.Entity<Role>().HasIndex(entity => new { entity.TenantId, entity.Name }).IsUnique();
        modelBuilder.Entity<UserRole>().HasKey(entity => new { entity.UserId, entity.RoleId });
        modelBuilder.Entity<RolePermission>().HasKey(entity => new { entity.RoleId, entity.PermissionId });
        modelBuilder.Entity<RefreshToken>().HasIndex(entity => entity.TokenHash).IsUnique();

        modelBuilder.Entity<Business>().HasIndex(entity => entity.TenantId).IsUnique();
        modelBuilder.Entity<Branch>().HasIndex(entity => new { entity.TenantId, entity.Code }).IsUnique();
        modelBuilder.Entity<Warehouse>().HasIndex(entity => new { entity.TenantId, entity.Code }).IsUnique();
        modelBuilder.Entity<Register>().HasIndex(entity => new { entity.TenantId, entity.Code }).IsUnique();
        modelBuilder.Entity<Category>().HasIndex(entity => new { entity.TenantId, entity.Name }).IsUnique();
        modelBuilder.Entity<Product>().HasIndex(entity => new { entity.TenantId, entity.Sku }).IsUnique();
        modelBuilder.Entity<Product>().Property(entity => entity.Status).HasConversion<string>().HasMaxLength(32);
        modelBuilder.Entity<Product>().Property(entity => entity.Description).HasMaxLength(2000);
        modelBuilder.Entity<ProductBarcode>().HasIndex(entity => new { entity.TenantId, entity.Value }).IsUnique();
        modelBuilder.Entity<ProductBarcode>().Property(entity => entity.Symbology).HasConversion<string>().HasMaxLength(32);

        modelBuilder.Entity<StockBalance>().HasIndex(entity => new { entity.TenantId, entity.ProductId, entity.WarehouseId }).IsUnique();
        modelBuilder.Entity<StockBalance>().Property(entity => entity.Version).IsConcurrencyToken();
        modelBuilder.Entity<StockMovement>().Property(entity => entity.SourceType).HasConversion<string>().HasMaxLength(32);
        modelBuilder.Entity<StockMovement>().Property(entity => entity.Reason).HasMaxLength(500);

        modelBuilder.Entity<Sale>().HasIndex(entity => new { entity.TenantId, entity.IdempotencyKey }).IsUnique();
        modelBuilder.Entity<Sale>().HasIndex(entity => new { entity.TenantId, entity.TransactionNumber }).IsUnique();
        modelBuilder.Entity<Sale>().Property(entity => entity.Status).HasConversion<string>().HasMaxLength(32);
        modelBuilder.Entity<SaleLine>().Property(entity => entity.ProductName).HasMaxLength(200);
        modelBuilder.Entity<Payment>().Property(entity => entity.Method).HasConversion<string>().HasMaxLength(32);
        modelBuilder.Entity<Payment>().Property(entity => entity.Status).HasConversion<string>().HasMaxLength(32);
        modelBuilder.Entity<Invoice>().HasIndex(entity => new { entity.TenantId, entity.InvoiceNumber }).IsUnique();
        modelBuilder.Entity<DocumentSequence>().HasIndex(entity => new { entity.TenantId, entity.BranchId, entity.DocumentType, entity.Year }).IsUnique();
        modelBuilder.Entity<DocumentSequence>().Property(entity => entity.Version).IsConcurrencyToken();
        modelBuilder.Entity<SaleReturn>().HasIndex(entity => new { entity.TenantId, entity.IdempotencyKey }).IsUnique();
        modelBuilder.Entity<SaleReturn>().HasIndex(entity => new { entity.TenantId, entity.ReturnNumber }).IsUnique();
        modelBuilder.Entity<SaleReturn>().Property(entity => entity.RefundMethod).HasConversion<string>().HasMaxLength(32);
        modelBuilder.Entity<SaleReturnLine>().Property(entity => entity.Disposition).HasConversion<string>().HasMaxLength(32);
        modelBuilder.Entity<CashSession>().Property(entity => entity.Status).HasConversion<string>().HasMaxLength(32);
        modelBuilder.Entity<CashMovement>().Property(entity => entity.Type).HasConversion<string>().HasMaxLength(32);
        modelBuilder.Entity<AuditLog>().Property(entity => entity.Detail).HasMaxLength(2000);

        TenantFilter<Subscription>(modelBuilder);
        TenantFilter<AppUser>(modelBuilder);
        TenantFilter<Role>(modelBuilder);
        TenantFilter<RefreshToken>(modelBuilder);
        TenantFilter<Business>(modelBuilder);
        TenantFilter<Branch>(modelBuilder);
        TenantFilter<Warehouse>(modelBuilder);
        TenantFilter<Register>(modelBuilder);
        TenantFilter<CashSession>(modelBuilder);
        TenantFilter<CashMovement>(modelBuilder);
        TenantFilter<Category>(modelBuilder);
        TenantFilter<Product>(modelBuilder);
        TenantFilter<ProductBarcode>(modelBuilder);
        TenantFilter<StockBalance>(modelBuilder);
        TenantFilter<StockMovement>(modelBuilder);
        TenantFilter<Sale>(modelBuilder);
        TenantFilter<SaleLine>(modelBuilder);
        TenantFilter<Payment>(modelBuilder);
        TenantFilter<Invoice>(modelBuilder);
        TenantFilter<DocumentSequence>(modelBuilder);
        TenantFilter<SaleReturn>(modelBuilder);
        TenantFilter<SaleReturnLine>(modelBuilder);
        TenantFilter<AuditLog>(modelBuilder);

        foreach (var foreignKey in modelBuilder.Model.GetEntityTypes().SelectMany(entity => entity.GetForeignKeys()))
            foreignKey.DeleteBehavior = DeleteBehavior.Restrict;
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var entry in ChangeTracker.Entries<ITenantOwned>())
        {
            if (entry.State == EntityState.Added)
            {
                if (entry.Entity.TenantId == Guid.Empty)
                {
                    if (CurrentTenantId == Guid.Empty)
                        throw new InvalidOperationException("Tenant is required.");
                    entry.Entity.TenantId = CurrentTenantId;
                }
                else if (CurrentTenantId != Guid.Empty && entry.Entity.TenantId != CurrentTenantId)
                    throw new InvalidOperationException("Cross-tenant write was rejected.");
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Property(entity => entity.TenantId).IsModified = false;
            }
        }

        foreach (var entry in ChangeTracker.Entries<AuditableEntity>())
        {
            if (entry.State == EntityState.Added)
                entry.Entity.CreatedAt = now;
            else if (entry.State == EntityState.Modified)
                entry.Entity.UpdatedAt = now;
        }

        return base.SaveChangesAsync(cancellationToken);
    }

    private void TenantFilter<TEntity>(ModelBuilder modelBuilder) where TEntity : class, ITenantOwned
    {
        modelBuilder.Entity<TEntity>().HasQueryFilter(entity => entity.TenantId == CurrentTenantId);
    }
}

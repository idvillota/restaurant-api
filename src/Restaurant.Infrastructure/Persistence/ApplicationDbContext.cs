using Microsoft.EntityFrameworkCore;
using Restaurant.Application.Common.Interfaces;
using Restaurant.Domain.Common;
using Restaurant.Domain.Entities;

namespace Restaurant.Infrastructure.Persistence;

public sealed class ApplicationDbContext : DbContext
{
    private readonly ICurrentTenantContext _currentTenant;

    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options, ICurrentTenantContext currentTenant)
        : base(options)
    {
        _currentTenant = currentTenant;
    }

    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<User> Users => Set<User>();
    public DbSet<PasswordResetToken> PasswordResetTokens => Set<PasswordResetToken>();
    public DbSet<TenantUser> TenantUsers => Set<TenantUser>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<Feature> Features => Set<Feature>();
    public DbSet<RoleFeature> RoleFeatures => Set<RoleFeature>();
    public DbSet<TenantUserRole> TenantUserRoles => Set<TenantUserRole>();
    public DbSet<TenantUserProductFavorite> TenantUserProductFavorites => Set<TenantUserProductFavorite>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<ProductType> ProductTypes => Set<ProductType>();
    public DbSet<PrinterStation> PrinterStations => Set<PrinterStation>();
    public DbSet<ProductTypePrinterMapping> ProductTypePrinterMappings => Set<ProductTypePrinterMapping>();
    public DbSet<IngredientCategory> IngredientCategories => Set<IngredientCategory>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Ingredient> Ingredients => Set<Ingredient>();
    public DbSet<IngredientMovementType> IngredientMovementTypes => Set<IngredientMovementType>();
    public DbSet<IngredientMovementDocument> IngredientMovementDocuments => Set<IngredientMovementDocument>();
    public DbSet<IngredientMovement> IngredientMovements => Set<IngredientMovement>();
    public DbSet<ProductProductionDocument> ProductProductionDocuments => Set<ProductProductionDocument>();
    public DbSet<ProductProductionLine> ProductProductionLines => Set<ProductProductionLine>();
    public DbSet<IngredientProductionDocument> IngredientProductionDocuments => Set<IngredientProductionDocument>();
    public DbSet<IngredientProductionLine> IngredientProductionLines => Set<IngredientProductionLine>();
    public DbSet<ProductMovementType> ProductMovementTypes => Set<ProductMovementType>();
    public DbSet<ProductMovementDocument> ProductMovementDocuments => Set<ProductMovementDocument>();
    public DbSet<ProductMovement> ProductMovements => Set<ProductMovement>();
    public DbSet<ProductIngredient> ProductIngredients => Set<ProductIngredient>();
    public DbSet<ProductBundleLine> ProductBundleLines => Set<ProductBundleLine>();
    public DbSet<ComboGroup> ComboGroups => Set<ComboGroup>();
    public DbSet<ComboGroupOption> ComboGroupOptions => Set<ComboGroupOption>();
    public DbSet<SalesOrderLineChoice> SalesOrderLineChoices => Set<SalesOrderLineChoice>();
    public DbSet<Provider> Providers => Set<Provider>();
    public DbSet<Purchase> Purchases => Set<Purchase>();
    public DbSet<PurchaseLine> PurchaseLines => Set<PurchaseLine>();
    public DbSet<DiningTable> DiningTables => Set<DiningTable>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<LunchTicketBooklet> LunchTicketBooklets => Set<LunchTicketBooklet>();
    public DbSet<Reservation> Reservations => Set<Reservation>();
    public DbSet<ReservationTable> ReservationTables => Set<ReservationTable>();
    public DbSet<SalesOrder> SalesOrders => Set<SalesOrder>();
    public DbSet<SalesOrderLine> SalesOrderLines => Set<SalesOrderLine>();
    public DbSet<SalesOrderLineExcludedIngredient> SalesOrderLineExcludedIngredients =>
        Set<SalesOrderLineExcludedIngredient>();
    public DbSet<MobileSyncReceipt> MobileSyncReceipts => Set<MobileSyncReceipt>();
    public DbSet<PrintJob> PrintJobs => Set<PrintJob>();
    public DbSet<TenantSettings> TenantSettings => Set<TenantSettings>();
    public DbSet<Bill> Bills => Set<Bill>();
    public DbSet<BillLine> BillLines => Set<BillLine>();
    public DbSet<BillSalesOrder> BillSalesOrders => Set<BillSalesOrder>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<CashierShift> CashierShifts => Set<CashierShift>();
    public DbSet<DailyClosure> DailyClosures => Set<DailyClosure>();
    public DbSet<CashMovement> CashMovements => Set<CashMovement>();
    public DbSet<StrategicAiReportCache> StrategicAiReportCaches => Set<StrategicAiReportCache>();
    public DbSet<HostSubscriptionInvoice> HostSubscriptionInvoices => Set<HostSubscriptionInvoice>();
    public DbSet<PlatformHostBillingSettings> PlatformHostBillingSettings => Set<PlatformHostBillingSettings>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(e =>
        {
            e.HasIndex(x => x.NormalizedEmail).IsUnique();
            e.Property(x => x.Email).HasMaxLength(320);
            e.Property(x => x.NormalizedEmail).HasMaxLength(320);
        });

        modelBuilder.Entity<PasswordResetToken>(e =>
        {
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.TokenHash).HasMaxLength(64).IsRequired();
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.HasIndex(x => new { x.UserId, x.ExpiresAtUtc });
        });

        modelBuilder.Entity<Tenant>(e =>
        {
            e.HasIndex(x => x.Slug).IsUnique();
            e.Property(x => x.Name).HasMaxLength(200);
            e.Property(x => x.Slug).HasMaxLength(120);
            e.Property(x => x.CurrencyCode).HasMaxLength(8);
            e.Property(x => x.MonthlyHostFee).HasPrecision(18, 2);
        });

        modelBuilder.Entity<TenantUser>(e =>
        {
            e.HasOne(x => x.Tenant).WithMany(x => x.TenantUsers).HasForeignKey(x => x.TenantId);
            e.HasOne(x => x.User).WithMany(x => x.TenantUsers).HasForeignKey(x => x.UserId);
            e.HasIndex(x => new { x.TenantId, x.UserId }).IsUnique();
            e.Property(x => x.BrandTheme).HasMaxLength(32);
            e.Property(x => x.ColorScheme).HasMaxLength(16);
        });

        modelBuilder.Entity<Role>(e =>
        {
            e.HasOne(x => x.Tenant).WithMany().HasForeignKey(x => x.TenantId);
            e.HasIndex(x => new { x.TenantId, x.NormalizedName }).IsUnique();
            e.Property(x => x.Name).HasMaxLength(120);
            e.Property(x => x.NormalizedName).HasMaxLength(120);
        });

        modelBuilder.Entity<TenantUserRole>(e =>
        {
            e.HasOne(x => x.TenantUser).WithMany(x => x.TenantUserRoles).HasForeignKey(x => x.TenantUserId);
            e.HasOne(x => x.Role).WithMany(x => x.TenantUserRoles).HasForeignKey(x => x.RoleId);
            e.HasIndex(x => new { x.TenantUserId, x.RoleId }).IsUnique();
        });

        modelBuilder.Entity<TenantUserProductFavorite>(e =>
        {
            e.HasOne(x => x.TenantUser).WithMany().HasForeignKey(x => x.TenantUserId);
            e.HasOne(x => x.Product).WithMany().HasForeignKey(x => x.ProductId);
            e.HasIndex(x => new { x.TenantUserId, x.ProductId }).IsUnique();
            e.HasIndex(x => new { x.TenantId, x.TenantUserId, x.SortOrder });
        });

        modelBuilder.Entity<Feature>(e =>
        {
            e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.Code).HasMaxLength(80);
            e.Property(x => x.Name).HasMaxLength(200);
            e.Property(x => x.Module).HasMaxLength(80);
        });

        modelBuilder.Entity<RoleFeature>(e =>
        {
            e.HasOne(x => x.Role).WithMany(x => x.RoleFeatures).HasForeignKey(x => x.RoleId);
            e.HasOne(x => x.Feature).WithMany(x => x.RoleFeatures).HasForeignKey(x => x.FeatureId);
            e.HasIndex(x => new { x.RoleId, x.FeatureId }).IsUnique();
        });

        modelBuilder.Entity<Employee>(e =>
        {
            e.HasOne(x => x.TenantUser).WithOne(x => x.Employee).HasForeignKey<Employee>(x => x.TenantUserId);
        });

        modelBuilder.Entity<ProductType>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(200);
        });

        modelBuilder.Entity<PrinterStation>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(120);
            e.Property(x => x.Code).HasMaxLength(32);
            e.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
        });

        modelBuilder.Entity<ProductTypePrinterMapping>(e =>
        {
            e.HasOne(x => x.ProductType).WithMany().HasForeignKey(x => x.ProductTypeId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.PrinterStation).WithMany(x => x.ProductTypeMappings).HasForeignKey(x => x.PrinterStationId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.TenantId, x.ProductTypeId }).IsUnique();
        });

        modelBuilder.Entity<IngredientCategory>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(200);
        });

        modelBuilder.Entity<Product>(e =>
        {
            e.HasOne(x => x.ProductType).WithMany(x => x.Products).HasForeignKey(x => x.ProductTypeId);
            e.Property(x => x.UnitPrice).HasPrecision(18, 2);
            e.Property(x => x.ManualCostPrice).HasPrecision(18, 2);
            e.Property(x => x.StockQuantity).HasPrecision(18, 4);
            e.Property(x => x.MinimumStockQuantity).HasPrecision(18, 4);
            e.Property(x => x.TracksStock).HasDefaultValue(false);
            e.Property(x => x.Name).HasMaxLength(200);
            e.Property(x => x.Barcode).HasMaxLength(64);
            e.Property(x => x.ImagePath).HasMaxLength(260);
            e.HasIndex(x => new { x.TenantId, x.Barcode })
                .IsUnique()
                .HasFilter("\"Barcode\" IS NOT NULL");
        });

        modelBuilder.Entity<Ingredient>(e =>
        {
            e.HasOne(x => x.IngredientCategory)
                .WithMany(x => x.Ingredients)
                .HasForeignKey(x => x.IngredientCategoryId)
                .OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.Name).HasMaxLength(200);
            e.Property(x => x.UnitCost).HasPrecision(18, 4);
            e.Property(x => x.StockQuantity).HasPrecision(18, 4);
            e.Property(x => x.ReorderLevel).HasPrecision(18, 4);
            e.Property(x => x.StockIntake).HasConversion<int>();
            e.Property(x => x.TracksStock).HasDefaultValue(true);
        });

        modelBuilder.Entity<IngredientMovementType>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(200);
            e.Property(x => x.Description).HasMaxLength(2000);
            e.HasIndex(x => new { x.TenantId, x.Name });
        });

        modelBuilder.Entity<IngredientMovementDocument>(e =>
        {
            e.HasOne(x => x.MovementType)
                .WithMany(x => x.Documents)
                .HasForeignKey(x => x.IngredientMovementTypeId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.CreatedByUser)
                .WithMany()
                .HasForeignKey(x => x.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.DocumentNumber).HasMaxLength(100);
            e.Property(x => x.Notes).HasMaxLength(2000);
            e.HasIndex(x => new { x.TenantId, x.OccurredAtUtc });
            e.HasIndex(x => new { x.TenantId, x.DocumentNumber });
        });

        modelBuilder.Entity<IngredientMovement>(e =>
        {
            e.HasOne(x => x.Document)
                .WithMany(x => x.Lines)
                .HasForeignKey(x => x.IngredientMovementDocumentId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Ingredient)
                .WithMany()
                .HasForeignKey(x => x.IngredientId)
                .OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.Quantity).HasPrecision(18, 4);
            e.Property(x => x.StockQuantitySnapshot).HasPrecision(18, 4);
            e.Property(x => x.UnitCostSnapshot).HasPrecision(18, 4);
            e.HasIndex(x => new { x.TenantId, x.IngredientId });
            e.HasIndex(x => new { x.IngredientMovementDocumentId, x.IngredientId }).IsUnique();
        });

        modelBuilder.Entity<ProductProductionDocument>(e =>
        {
            e.HasOne(x => x.CreatedByUser)
                .WithMany()
                .HasForeignKey(x => x.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.DocumentNumber).HasMaxLength(100);
            e.Property(x => x.Notes).HasMaxLength(2000);
            e.HasIndex(x => new { x.TenantId, x.OccurredAtUtc });
            e.HasIndex(x => new { x.TenantId, x.DocumentNumber });
        });

        modelBuilder.Entity<ProductProductionLine>(e =>
        {
            e.HasOne(x => x.Document)
                .WithMany(x => x.Lines)
                .HasForeignKey(x => x.ProductProductionDocumentId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Product)
                .WithMany()
                .HasForeignKey(x => x.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.Quantity).HasPrecision(18, 4);
            e.Property(x => x.StockQuantitySnapshot).HasPrecision(18, 4);
            e.HasIndex(x => new { x.TenantId, x.ProductId });
            e.HasIndex(x => new { x.ProductProductionDocumentId, x.ProductId }).IsUnique();
        });

        modelBuilder.Entity<IngredientProductionDocument>(e =>
        {
            e.HasOne(x => x.CreatedByUser)
                .WithMany()
                .HasForeignKey(x => x.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.DocumentNumber).HasMaxLength(100);
            e.Property(x => x.Notes).HasMaxLength(2000);
            e.HasIndex(x => new { x.TenantId, x.OccurredAtUtc });
            e.HasIndex(x => new { x.TenantId, x.DocumentNumber });
        });

        modelBuilder.Entity<IngredientProductionLine>(e =>
        {
            e.HasOne(x => x.Document)
                .WithMany(x => x.Lines)
                .HasForeignKey(x => x.IngredientProductionDocumentId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Ingredient)
                .WithMany()
                .HasForeignKey(x => x.IngredientId)
                .OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.Quantity).HasPrecision(18, 4);
            e.Property(x => x.StockQuantitySnapshot).HasPrecision(18, 4);
            e.HasIndex(x => new { x.TenantId, x.IngredientId });
            e.HasIndex(x => new { x.IngredientProductionDocumentId, x.IngredientId }).IsUnique();
        });

        modelBuilder.Entity<ProductMovementType>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(200);
            e.Property(x => x.Description).HasMaxLength(2000);
            e.HasIndex(x => new { x.TenantId, x.Name });
        });

        modelBuilder.Entity<ProductMovementDocument>(e =>
        {
            e.HasOne(x => x.MovementType)
                .WithMany(x => x.Documents)
                .HasForeignKey(x => x.ProductMovementTypeId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.CreatedByUser)
                .WithMany()
                .HasForeignKey(x => x.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.DocumentNumber).HasMaxLength(100);
            e.Property(x => x.Notes).HasMaxLength(2000);
            e.HasIndex(x => new { x.TenantId, x.OccurredAtUtc });
            e.HasIndex(x => new { x.TenantId, x.DocumentNumber });
        });

        modelBuilder.Entity<ProductMovement>(e =>
        {
            e.HasOne(x => x.Document)
                .WithMany(x => x.Lines)
                .HasForeignKey(x => x.ProductMovementDocumentId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Product)
                .WithMany()
                .HasForeignKey(x => x.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.Quantity).HasPrecision(18, 4);
            e.Property(x => x.StockQuantitySnapshot).HasPrecision(18, 4);
            e.Property(x => x.UnitCostSnapshot).HasPrecision(18, 4);
            e.HasIndex(x => new { x.TenantId, x.ProductId });
            e.HasIndex(x => new { x.ProductMovementDocumentId, x.ProductId }).IsUnique();
        });

        modelBuilder.Entity<ProductIngredient>(e =>
        {
            e.HasOne(x => x.Product).WithMany(x => x.ProductIngredients).HasForeignKey(x => x.ProductId);
            e.HasOne(x => x.Ingredient).WithMany(x => x.ProductIngredients).HasForeignKey(x => x.IngredientId);
            e.HasIndex(x => new { x.ProductId, x.IngredientId }).IsUnique();
            e.Property(x => x.Quantity).HasPrecision(18, 4);
        });

        modelBuilder.Entity<ProductBundleLine>(e =>
        {
            e.HasOne(x => x.Product)
                .WithMany(x => x.BundleComponents)
                .HasForeignKey(x => x.ProductId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.ComponentProduct)
                .WithMany()
                .HasForeignKey(x => x.ComponentProductId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.ProductId, x.ComponentProductId }).IsUnique();
            e.Property(x => x.Quantity).HasPrecision(18, 4);
        });

        modelBuilder.Entity<Provider>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(200);
            e.Property(x => x.ContactName).HasMaxLength(200);
            e.Property(x => x.Address).HasMaxLength(500);
        });

        modelBuilder.Entity<Purchase>(e =>
        {
            e.HasOne(x => x.Provider).WithMany().HasForeignKey(x => x.ProviderId);
            e.Property(x => x.BillNumber).HasMaxLength(80);
            e.Property(x => x.Notes).HasMaxLength(2000);
            e.Property(x => x.Subtotal).HasPrecision(18, 2);
            e.Property(x => x.TaxAmount).HasPrecision(18, 2);
            e.Property(x => x.Total).HasPrecision(18, 2);
            e.HasIndex(x => new { x.TenantId, x.BillNumber });
            e.HasIndex(x => new { x.TenantId, x.PurchasedAtUtc });
            e.HasIndex(x => new { x.TenantId, x.PaymentDateUtc });
        });

        modelBuilder.Entity<PurchaseLine>(e =>
        {
            e.HasOne(x => x.Purchase).WithMany(x => x.Lines).HasForeignKey(x => x.PurchaseId);
            e.HasOne(x => x.Ingredient).WithMany().HasForeignKey(x => x.IngredientId);
            e.Property(x => x.Quantity).HasPrecision(18, 4);
            e.Property(x => x.UnitPrice).HasPrecision(18, 4);
            e.Property(x => x.LineTotal).HasPrecision(18, 2);
            e.HasIndex(x => new { x.PurchaseId, x.IngredientId }).IsUnique();
        });

        modelBuilder.Entity<DiningTable>(e =>
        {
            e.Property(x => x.Code).HasMaxLength(40);
            e.Property(x => x.Zone).HasMaxLength(80);
            e.Property(x => x.IsDeliverySlot).HasDefaultValue(false);
        });

        modelBuilder.Entity<Reservation>(e =>
        {
            e.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId);
            e.Property(x => x.ContactName).HasMaxLength(200);
        });

        modelBuilder.Entity<ReservationTable>(e =>
        {
            e.HasOne(x => x.Reservation).WithMany(x => x.ReservationTables).HasForeignKey(x => x.ReservationId);
            e.HasOne(x => x.DiningTable).WithMany(x => x.ReservationTables).HasForeignKey(x => x.DiningTableId);
            e.HasIndex(x => new { x.ReservationId, x.DiningTableId }).IsUnique();
        });

        modelBuilder.Entity<SalesOrder>(e =>
        {
            e.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId);
            e.HasOne(x => x.DiningTable).WithMany().HasForeignKey(x => x.DiningTableId);
            e.Property(x => x.Number).HasMaxLength(40);
            e.Property(x => x.Subtotal).HasPrecision(18, 2);
            e.Property(x => x.TaxAmount).HasPrecision(18, 2);
            e.Property(x => x.Total).HasPrecision(18, 2);
            e.Property(x => x.VoidReason).HasMaxLength(300);
            e.Property(x => x.DeliveryCustomerName).HasMaxLength(200);
            e.Property(x => x.DeliveryPhone).HasMaxLength(40);
            e.Property(x => x.DeliveryAddress).HasMaxLength(300);
            e.Property(x => x.IsDelivery).HasDefaultValue(false);
            e.Property(x => x.IsCounterPickup).HasDefaultValue(false);
            e.Property(x => x.CounterCustomerName).HasMaxLength(200);
            e.Property(x => x.CounterPhone).HasMaxLength(20);
            e.Property(x => x.CounterUsesPager).HasDefaultValue(false);
            e.Property(x => x.CounterPagerNumber).HasMaxLength(4);
            e.Property(x => x.CounterNotificationError).HasMaxLength(300);
            e.HasIndex(x => new { x.TenantId, x.DiningTableId, x.Status });
            e.HasIndex(x => new { x.TenantId, x.DiningTableId })
                .IsUnique()
                .HasDatabaseName("UX_SalesOrders_OpenDiningTable")
                .HasFilter("\"DiningTableId\" IS NOT NULL AND \"Status\" IN (0, 1)");
            e.HasIndex(x => new { x.TenantId, x.Status });
            e.HasIndex(x => new { x.TenantId, x.ClosedAtUtc });
        });

        modelBuilder.Entity<SalesOrderLine>(e =>
        {
            e.HasOne(x => x.SalesOrder).WithMany(x => x.Lines).HasForeignKey(x => x.SalesOrderId);
            e.HasOne(x => x.Product).WithMany(x => x.SalesOrderLines).HasForeignKey(x => x.ProductId);
            e.Property(x => x.UnitPrice).HasPrecision(18, 2);
            e.Property(x => x.LineTotal).HasPrecision(18, 2);
            e.Property(x => x.UnitCostPrice).HasPrecision(18, 2);
            e.Property(x => x.Quantity).HasPrecision(18, 4);
            e.Property(x => x.CancelledQuantity).HasPrecision(18, 4);
            e.Property(x => x.CancelReason).HasMaxLength(300);
            e.Property(x => x.Notes).HasMaxLength(500);
            e.HasIndex(x => new { x.TenantId, x.CreatedAtUtc });
            e.HasIndex(x => new { x.SalesOrderId, x.SentToKitchenAtUtc });
        });

        modelBuilder.Entity<ComboGroup>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(80);
            e.HasOne(x => x.Product)
                .WithMany()
                .HasForeignKey(x => x.ProductId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.ProductId, x.SortOrder });
        });

        modelBuilder.Entity<ComboGroupOption>(e =>
        {
            e.HasOne(x => x.ComboGroup)
                .WithMany(x => x.Options)
                .HasForeignKey(x => x.ComboGroupId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Product)
                .WithMany()
                .HasForeignKey(x => x.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.ComboGroupId, x.ProductId }).IsUnique();
        });

        modelBuilder.Entity<SalesOrderLineChoice>(e =>
        {
            e.HasOne(x => x.SalesOrderLine)
                .WithMany(x => x.Choices)
                .HasForeignKey(x => x.SalesOrderLineId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Group)
                .WithMany()
                .HasForeignKey(x => x.ComboGroupId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Product)
                .WithMany()
                .HasForeignKey(x => x.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.SalesOrderLineId, x.ComboGroupId }).IsUnique();
        });

        modelBuilder.Entity<SalesOrderLineExcludedIngredient>(e =>
        {
            e.HasOne(x => x.SalesOrderLine)
                .WithMany(x => x.ExcludedIngredients)
                .HasForeignKey(x => x.SalesOrderLineId);
            e.HasOne(x => x.Ingredient).WithMany().HasForeignKey(x => x.IngredientId);
            e.HasIndex(x => new { x.SalesOrderLineId, x.IngredientId }).IsUnique();
        });

        modelBuilder.Entity<TenantSettings>(e =>
        {
            e.HasKey(x => x.TenantId);
            e.HasOne(x => x.Tenant).WithOne().HasForeignKey<TenantSettings>(x => x.TenantId);
            e.Property(x => x.MaxDiscountPercent).HasPrecision(5, 2);
            e.Property(x => x.ImpoconsumoPercent).HasPrecision(5, 2);
            e.Property(x => x.TradeName).HasMaxLength(200);
            e.Property(x => x.LegalName).HasMaxLength(200);
            e.Property(x => x.LogoPath).HasMaxLength(260);
            e.Property(x => x.TaxRegime).HasMaxLength(80);
            e.Property(x => x.TaxId).HasMaxLength(40);
            e.Property(x => x.LegalRepresentative).HasMaxLength(200);
            e.Property(x => x.AddressLine).HasMaxLength(300);
            e.Property(x => x.City).HasMaxLength(120);
            e.Property(x => x.Country).HasMaxLength(80);
            e.Property(x => x.PostalCode).HasMaxLength(20);
            e.Property(x => x.Phone).HasMaxLength(40);
            e.Property(x => x.BreBKey).HasMaxLength(40);
            e.Property(x => x.PrinterMac).HasMaxLength(17);
            e.Property(x => x.DianResolutionNumber).HasMaxLength(80);
            e.Property(x => x.InvoiceNumberPrefix).HasMaxLength(20);
            e.Property(x => x.DashboardLayoutJson);
        });

        modelBuilder.Entity<LunchTicketBooklet>(e =>
        {
            e.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.PurchaseBill).WithMany().HasForeignKey(x => x.PurchaseBillId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(x => x.PackProduct).WithMany().HasForeignKey(x => x.PackProductId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.PackUnitPrice).HasPrecision(18, 2);
            e.HasIndex(x => new { x.TenantId, x.CustomerId, x.RemainingTickets });
        });

        modelBuilder.Entity<CashierShift>(e =>
        {
            e.HasOne(x => x.CashierUser).WithMany().HasForeignKey(x => x.CashierUserId);
            e.HasOne(x => x.ClosedByUser).WithMany().HasForeignKey(x => x.ClosedByUserId);
            e.Property(x => x.OpeningFloat).HasPrecision(18, 2);
            e.Property(x => x.CashierDisplayName).HasMaxLength(120);
            e.Property(x => x.ExpectedCash).HasPrecision(18, 2);
            e.Property(x => x.CountedCash).HasPrecision(18, 2);
            e.Property(x => x.ClosingNotes).HasMaxLength(500);
            e.Property(x => x.ClosurePdfRelativePath).HasMaxLength(500);
            e.Property(x => x.IsForceClosed).HasDefaultValue(false);
            e.HasIndex(x => new { x.TenantId, x.CashierUserId, x.Status });
            e.HasIndex(x => new { x.TenantId, x.CashierUserId })
                .IsUnique()
                .HasDatabaseName("UX_CashierShifts_OpenCashier")
                .HasFilter("\"Status\" = 0");
            e.HasIndex(x => new { x.TenantId, x.BusinessDate });
        });

        modelBuilder.Entity<DailyClosure>(e =>
        {
            e.HasOne(x => x.ClosedByUser).WithMany().HasForeignKey(x => x.ClosedByUserId);
            e.Property(x => x.Notes).HasMaxLength(500);
            e.Property(x => x.PlanillaPdfRelativePath).HasMaxLength(500);
            e.Property(x => x.PlanillaTotalSales).HasPrecision(18, 2);
            e.Property(x => x.PlanillaTotalEgresos).HasPrecision(18, 2);
            e.Property(x => x.PlanillaOverShort).HasPrecision(18, 2);
            e.HasIndex(x => new { x.TenantId, x.BusinessDate }).IsUnique();
        });

        modelBuilder.Entity<HostSubscriptionInvoice>(e =>
        {
            e.HasOne(x => x.Tenant).WithMany().HasForeignKey(x => x.TenantId);
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.PaymentReference).HasMaxLength(18).IsRequired();
            e.Property(x => x.QrPayload).HasMaxLength(800);
            e.Property(x => x.ReviewNote).HasMaxLength(500);
            e.HasIndex(x => new { x.TenantId, x.PeriodYear, x.PeriodMonth }).IsUnique();
            e.HasIndex(x => x.PaymentReference).IsUnique();
        });

        modelBuilder.Entity<PlatformHostBillingSettings>(e =>
        {
            e.Property(x => x.BreBKey).HasMaxLength(40);
            e.Property(x => x.MerchantName).HasMaxLength(25).IsRequired();
            e.Property(x => x.City).HasMaxLength(15).IsRequired();
            e.Property(x => x.PostalCode).HasMaxLength(10);
            e.Property(x => x.ReviewNotifyEmail).HasMaxLength(256);
        });

        modelBuilder.Entity<CashMovement>(e =>
        {
            e.HasOne(x => x.CashierShift).WithMany(x => x.CashMovements).HasForeignKey(x => x.CashierShiftId);
            e.HasOne(x => x.Purchase).WithMany().HasForeignKey(x => x.PurchaseId);
            e.HasOne(x => x.Provider).WithMany().HasForeignKey(x => x.ProviderId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.CreatedByUser).WithMany().HasForeignKey(x => x.CreatedByUserId);
            e.HasOne(x => x.VoidedByUser).WithMany().HasForeignKey(x => x.VoidedByUserId);
            e.Ignore(x => x.IsVoided);
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.Description).HasMaxLength(300);
            e.Property(x => x.VoidReason).HasMaxLength(500);
            e.Property(x => x.IsCashDrawerPayment).HasDefaultValue(true);
            e.HasIndex(x => new { x.TenantId, x.BusinessDate });
        });

        modelBuilder.Entity<MobileSyncReceipt>(e =>
        {
            e.Property(x => x.DeviceId).HasMaxLength(128);
            e.Property(x => x.LocalOrderId).HasMaxLength(64);
            e.HasIndex(x => new { x.TenantId, x.DeviceId, x.LocalOrderId }).IsUnique();
        });

        modelBuilder.Entity<StrategicAiReportCache>(e =>
        {
            e.Property(x => x.ReportType).HasMaxLength(64);
            e.Property(x => x.HtmlContent).HasColumnType("text");
            e.HasIndex(x => new { x.TenantId, x.ReportType, x.SalesStartDate, x.SalesEndDate, x.ForecastDays, x.CacheDate }).IsUnique();
        });

        modelBuilder.Entity<PrintJob>(e =>
        {
            e.Property(x => x.Kind).HasMaxLength(32).IsRequired();
            e.Property(x => x.PayloadFormat).HasMaxLength(40).IsRequired();
            e.Property(x => x.Payload).HasColumnType("text").IsRequired();
            e.Property(x => x.Status).HasMaxLength(16).IsRequired();
            e.Property(x => x.ErrorMessage).HasMaxLength(500);
            e.HasIndex(x => new { x.TenantId, x.Status, x.CreatedAtUtc });
        });

        modelBuilder.Entity<Bill>(e =>
        {
            e.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId);
            e.HasOne(x => x.CashierShift).WithMany().HasForeignKey(x => x.CashierShiftId);
            e.HasOne(x => x.VoidedByUser).WithMany().HasForeignKey(x => x.VoidedByUserId);
            e.Property(x => x.Number).HasMaxLength(40);
            e.Property(x => x.ProcessedByDisplayName).HasMaxLength(200);
            e.Property(x => x.TableCodesSnapshot).HasMaxLength(200);
            e.Property(x => x.OrderNumbersSnapshot).HasMaxLength(500);
            e.Property(x => x.ReceiptPdfRelativePath).HasMaxLength(500);
            e.Property(x => x.ReceiptXmlRelativePath).HasMaxLength(500);
            e.Property(x => x.VoidReason).HasMaxLength(500);
            e.Property(x => x.Subtotal).HasPrecision(18, 2);
            e.Property(x => x.DiscountAmount).HasPrecision(18, 2);
            e.Property(x => x.DiscountPercent).HasPrecision(5, 2);
            e.Property(x => x.TipAmount).HasPrecision(18, 2);
            e.Property(x => x.TaxAmount).HasPrecision(18, 2);
            e.Property(x => x.Total).HasPrecision(18, 2);
            e.HasIndex(x => new { x.TenantId, x.Number }).IsUnique();
            e.HasIndex(x => new { x.TenantId, x.DianConsecutiveNumber })
                .IsUnique()
                .HasFilter("\"DianConsecutiveNumber\" > 0");
            e.HasIndex(x => new { x.TenantId, x.PaidAtUtc });
            e.HasIndex(x => x.VoidedByUserId);
        });

        modelBuilder.Entity<BillLine>(e =>
        {
            e.HasOne(x => x.Bill).WithMany(x => x.Lines).HasForeignKey(x => x.BillId);
            e.Property(x => x.ProductName).HasMaxLength(200);
            e.Property(x => x.ProductTypeName).HasMaxLength(120);
            e.Property(x => x.Notes).HasMaxLength(500);
            e.Property(x => x.Quantity).HasPrecision(18, 4);
            e.Property(x => x.UnitPrice).HasPrecision(18, 2);
            e.Property(x => x.LineTotal).HasPrecision(18, 2);
            e.Property(x => x.UnitCostPrice).HasPrecision(18, 2);
            e.Property(x => x.ImpoconsumoAmount).HasPrecision(18, 2);
            e.HasIndex(x => x.BillId);
        });

        modelBuilder.Entity<BillSalesOrder>(e =>
        {
            e.HasKey(x => new { x.BillId, x.SalesOrderId });
            e.HasOne(x => x.Bill).WithMany(x => x.BillOrders).HasForeignKey(x => x.BillId);
            e.HasOne(x => x.SalesOrder).WithMany().HasForeignKey(x => x.SalesOrderId);
            e.HasIndex(x => x.SalesOrderId).IsUnique();
        });

        modelBuilder.Entity<Invoice>(e =>
        {
            e.HasOne(x => x.Bill).WithOne(x => x.Invoice).HasForeignKey<Invoice>(x => x.BillId);
            e.HasOne(x => x.SalesOrder).WithMany(x => x.Invoices).HasForeignKey(x => x.SalesOrderId);
            e.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId);
            e.Property(x => x.Number).HasMaxLength(40);
            e.Property(x => x.Subtotal).HasPrecision(18, 2);
            e.Property(x => x.TaxAmount).HasPrecision(18, 2);
            e.Property(x => x.Total).HasPrecision(18, 2);
            e.HasIndex(x => x.BillId).IsUnique();
        });

        modelBuilder.Entity<Customer>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(200);
            e.Property(x => x.Email).HasMaxLength(320);
            e.Property(x => x.Phone).HasMaxLength(40);
            e.Property(x => x.TaxId).HasMaxLength(80);
            e.Property(x => x.Address).HasMaxLength(300);
            e.HasIndex(x => new { x.TenantId, x.TaxId });
        });

        modelBuilder.Entity<Payment>(e =>
        {
            e.HasOne(x => x.Bill).WithMany(x => x.Payments).HasForeignKey(x => x.BillId);
            e.HasOne(x => x.SalesOrder).WithMany(x => x.Payments).HasForeignKey(x => x.SalesOrderId);
            e.HasOne(x => x.Invoice).WithMany(x => x.Payments).HasForeignKey(x => x.InvoiceId);
            e.HasOne(x => x.CashierShift).WithMany(x => x.Payments).HasForeignKey(x => x.CashierShiftId);
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.HasIndex(x => new { x.CashierShiftId, x.Status });
        });

        ApplyTenantFilters(modelBuilder);
        base.OnModelCreating(modelBuilder);
    }

    private void ApplyTenantFilters(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<TenantUser>().HasQueryFilter(e =>
            e.TenantId == _currentTenant.TenantId);

        modelBuilder.Entity<Role>().HasQueryFilter(e =>
            e.TenantId == _currentTenant.TenantId);

        modelBuilder.Entity<RoleFeature>().HasQueryFilter(e =>
            e.TenantId == _currentTenant.TenantId);

        modelBuilder.Entity<TenantUserRole>().HasQueryFilter(e =>
            e.TenantId == _currentTenant.TenantId);

        modelBuilder.Entity<TenantUserProductFavorite>().HasQueryFilter(e =>
            e.TenantId == _currentTenant.TenantId);

        modelBuilder.Entity<Employee>().HasQueryFilter(e =>
            e.TenantId == _currentTenant.TenantId);

        modelBuilder.Entity<ProductType>().HasQueryFilter(e =>
            e.TenantId == _currentTenant.TenantId);

        modelBuilder.Entity<PrinterStation>().HasQueryFilter(e =>
            e.TenantId == _currentTenant.TenantId);

        modelBuilder.Entity<ProductTypePrinterMapping>().HasQueryFilter(e =>
            e.TenantId == _currentTenant.TenantId);

        modelBuilder.Entity<Product>().HasQueryFilter(e =>
            e.TenantId == _currentTenant.TenantId);

        modelBuilder.Entity<IngredientCategory>().HasQueryFilter(e =>
            e.TenantId == _currentTenant.TenantId);

        modelBuilder.Entity<Ingredient>().HasQueryFilter(e =>
            e.TenantId == _currentTenant.TenantId);

        modelBuilder.Entity<IngredientMovementType>().HasQueryFilter(e =>
            e.TenantId == _currentTenant.TenantId);

        modelBuilder.Entity<IngredientMovementDocument>().HasQueryFilter(e =>
            e.TenantId == _currentTenant.TenantId);

        modelBuilder.Entity<IngredientMovement>().HasQueryFilter(e =>
            e.TenantId == _currentTenant.TenantId);

        modelBuilder.Entity<ProductProductionDocument>().HasQueryFilter(e =>
            e.TenantId == _currentTenant.TenantId);

        modelBuilder.Entity<ProductProductionLine>().HasQueryFilter(e =>
            e.TenantId == _currentTenant.TenantId);

        modelBuilder.Entity<IngredientProductionDocument>().HasQueryFilter(e =>
            e.TenantId == _currentTenant.TenantId);

        modelBuilder.Entity<IngredientProductionLine>().HasQueryFilter(e =>
            e.TenantId == _currentTenant.TenantId);

        modelBuilder.Entity<ProductMovementType>().HasQueryFilter(e =>
            e.TenantId == _currentTenant.TenantId);

        modelBuilder.Entity<ProductMovementDocument>().HasQueryFilter(e =>
            e.TenantId == _currentTenant.TenantId);

        modelBuilder.Entity<ProductMovement>().HasQueryFilter(e =>
            e.TenantId == _currentTenant.TenantId);

        modelBuilder.Entity<ProductIngredient>().HasQueryFilter(e =>
            e.TenantId == _currentTenant.TenantId);

        modelBuilder.Entity<ProductBundleLine>().HasQueryFilter(e =>
            e.TenantId == _currentTenant.TenantId);

        modelBuilder.Entity<ComboGroup>().HasQueryFilter(e =>
            e.TenantId == _currentTenant.TenantId);

        modelBuilder.Entity<ComboGroupOption>().HasQueryFilter(e =>
            e.TenantId == _currentTenant.TenantId);

        modelBuilder.Entity<Provider>().HasQueryFilter(e =>
            e.TenantId == _currentTenant.TenantId);

        modelBuilder.Entity<Purchase>().HasQueryFilter(e =>
            e.TenantId == _currentTenant.TenantId);

        modelBuilder.Entity<PurchaseLine>().HasQueryFilter(e =>
            e.TenantId == _currentTenant.TenantId);

        modelBuilder.Entity<DiningTable>().HasQueryFilter(e =>
            e.TenantId == _currentTenant.TenantId);

        modelBuilder.Entity<Customer>().HasQueryFilter(e =>
            e.TenantId == _currentTenant.TenantId);

        modelBuilder.Entity<LunchTicketBooklet>().HasQueryFilter(e =>
            e.TenantId == _currentTenant.TenantId);

        modelBuilder.Entity<Reservation>().HasQueryFilter(e =>
            e.TenantId == _currentTenant.TenantId);

        modelBuilder.Entity<ReservationTable>().HasQueryFilter(e =>
            e.TenantId == _currentTenant.TenantId);

        modelBuilder.Entity<SalesOrder>().HasQueryFilter(e =>
            e.TenantId == _currentTenant.TenantId);

        modelBuilder.Entity<SalesOrderLine>().HasQueryFilter(e =>
            e.TenantId == _currentTenant.TenantId);

        modelBuilder.Entity<SalesOrderLineExcludedIngredient>().HasQueryFilter(e =>
            e.TenantId == _currentTenant.TenantId);

        modelBuilder.Entity<SalesOrderLineChoice>().HasQueryFilter(e =>
            e.TenantId == _currentTenant.TenantId);

        modelBuilder.Entity<TenantSettings>().HasQueryFilter(e =>
            e.TenantId == _currentTenant.TenantId);

        modelBuilder.Entity<Bill>().HasQueryFilter(e =>
            e.TenantId == _currentTenant.TenantId);

        modelBuilder.Entity<PrintJob>().HasQueryFilter(e =>
            e.TenantId == _currentTenant.TenantId);

        modelBuilder.Entity<BillLine>().HasQueryFilter(e =>
            e.TenantId == _currentTenant.TenantId);

        modelBuilder.Entity<BillSalesOrder>().HasQueryFilter(e =>
            e.TenantId == _currentTenant.TenantId);

        modelBuilder.Entity<Invoice>().HasQueryFilter(e =>
            e.TenantId == _currentTenant.TenantId);

        modelBuilder.Entity<Payment>().HasQueryFilter(e =>
            e.TenantId == _currentTenant.TenantId);

        modelBuilder.Entity<CashierShift>().HasQueryFilter(e =>
            e.TenantId == _currentTenant.TenantId);

        modelBuilder.Entity<DailyClosure>().HasQueryFilter(e =>
            e.TenantId == _currentTenant.TenantId);

        modelBuilder.Entity<CashMovement>().HasQueryFilter(e =>
            e.TenantId == _currentTenant.TenantId);

        modelBuilder.Entity<StrategicAiReportCache>().HasQueryFilter(e =>
            e.TenantId == _currentTenant.TenantId);

        modelBuilder.Entity<MobileSyncReceipt>().HasQueryFilter(e =>
            e.TenantId == _currentTenant.TenantId);

        modelBuilder.Entity<HostSubscriptionInvoice>().HasQueryFilter(e =>
            e.TenantId == _currentTenant.TenantId);
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var utc = DateTime.UtcNow;
        foreach (var entry in ChangeTracker.Entries<EntityBase>())
        {
            switch (entry.State)
            {
                case EntityState.Added:
                    entry.Entity.CreatedAtUtc = utc;
                    break;
                case EntityState.Modified:
                    entry.Entity.UpdatedAtUtc = utc;
                    break;
            }
        }

        foreach (var entry in ChangeTracker.Entries<ITenantScoped>())
        {
            if (entry.State == EntityState.Added && _currentTenant.TenantId.HasValue)
            {
                entry.Entity.TenantId = _currentTenant.TenantId.Value;
            }
        }

        return base.SaveChangesAsync(cancellationToken);
    }
}

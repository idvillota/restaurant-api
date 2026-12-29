using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
// Azure OpenAI integration uses HttpClient; avoid direct dependency on Azure SDK in DI file.
using Restaurant.Application.Common.Interfaces;
using Restaurant.Application.Features.MobileSync;
using Restaurant.Infrastructure.Common;
using Restaurant.Infrastructure.Identity;
using Restaurant.Infrastructure.Persistence;
using Restaurant.Application.Common.Options;
using Restaurant.Infrastructure.Services;
using Restaurant.Infrastructure.Storage;

namespace Restaurant.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<JwtSettings>(configuration.GetSection(JwtSettings.SectionName));
        services.Configure<PlatformOptions>(configuration.GetSection(PlatformOptions.SectionName));
        services.Configure<EmailOptions>(configuration.GetSection(EmailOptions.SectionName));
        services.AddSingleton<IPasswordHasher, BcryptPasswordHasher>();
        services.AddScoped<ICurrentTenantContext, CurrentTenantContext>();
        services.AddScoped<IJwtTokenService, JwtTokenService>();

        var emailProvider = configuration.GetSection(EmailOptions.SectionName)["Provider"];
        if (string.Equals(emailProvider, "Smtp", StringComparison.OrdinalIgnoreCase))
            services.AddSingleton<IEmailSender, SmtpEmailSender>();
        else
            services.AddSingleton<IEmailSender, LoggingEmailSender>();

        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'ConnectionStrings:DefaultConnection' is not configured.");

        services.AddDbContext<ApplicationDbContext>(options =>
            options.UseNpgsql(connectionString, npgsql =>
                npgsql.EnableRetryOnFailure(maxRetryCount: 3)));

        services.AddScoped(typeof(IRepository<>), typeof(Repository<>));
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        services.AddScoped<IUserPreferencesService, UserPreferencesService>();
        services.AddScoped<IProductFavoriteService, ProductFavoriteService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<ITenantUserInviteService, TenantUserInviteService>();
        services.Configure<ProductImageOptions>(configuration.GetSection(ProductImageOptions.SectionName));
        services.Configure<GeneratedFileStorageOptions>(configuration.GetSection(GeneratedFileStorageOptions.SectionName));
        services.Configure<HostPrintAgentOptions>(configuration.GetSection(HostPrintAgentOptions.SectionName));

        var storageProvider = configuration
            .GetSection(GeneratedFileStorageOptions.SectionName)["Provider"];
        if (string.Equals(storageProvider, "AzureBlob", StringComparison.OrdinalIgnoreCase))
            services.AddSingleton<IGeneratedFileStorage, AzureBlobGeneratedFileStorage>();
        else
            services.AddSingleton<IGeneratedFileStorage, LocalGeneratedFileStorage>();
        services.Configure<AzureOpenAiOptions>(configuration.GetSection(AzureOpenAiOptions.SectionName));

        // Configure a named HttpClient for Azure OpenAI interaction. BaseAddress and api-key header are set from configuration at runtime.
        services.AddHttpClient("AzureOpenAiClient", client =>
        {
            var azureSectionLocal = configuration.GetSection(AzureOpenAiOptions.SectionName);
            var endpointLocal = azureSectionLocal.GetValue<string>(nameof(AzureOpenAiOptions.Endpoint));
            var apiKeyLocal = azureSectionLocal.GetValue<string>(nameof(AzureOpenAiOptions.ApiKey));

            if (!string.IsNullOrWhiteSpace(endpointLocal))
            {
                // Use the endpoint as provided. Some environments (Foundry/Azure) include a path
                // like "/openai/v1" and require it as part of the base address. Do not strip the path.
                var trimmed = endpointLocal.TrimEnd('/');
                client.BaseAddress = new Uri(trimmed);
            }

            if (!string.IsNullOrWhiteSpace(apiKeyLocal))
            {
                // Azure OpenAI expects the header 'api-key' for key-based auth
                if (!client.DefaultRequestHeaders.Contains("api-key"))
                    client.DefaultRequestHeaders.Add("api-key", apiKeyLocal);
            }

            client.Timeout = TimeSpan.FromMinutes(3);
        });
        var productImageProvider = configuration
            .GetSection(ProductImageOptions.SectionName)["Provider"];
        if (string.Equals(productImageProvider, "AzureBlob", StringComparison.OrdinalIgnoreCase))
            services.AddSingleton<IProductImageStorage, AzureBlobProductImageStorage>();
        else
            services.AddScoped<IProductImageStorage, LocalProductImageStorage>();
        services.AddScoped<IKitchenPrinterService, KitchenPrinterService>();
        services.AddSingleton<IHostPrintInstallTicketStore, HostPrintInstallTicketStore>();
        services.AddSingleton<IHostPrintAgentArtifactStore, HostPrintAgentBlobArtifactStore>();
        services.AddScoped<IHostPrintAgentPackageService, HostPrintAgentPackageService>();
        services.AddScoped<IKitchenTicketService, KitchenTicketService>();
        services.AddScoped<ISalesReceiptService, SalesReceiptService>();
        services.AddScoped<IProductService, ProductService>();
        services.AddScoped<IProductTypeService, ProductTypeService>();
        services.AddScoped<IProviderService, ProviderService>();
        services.AddScoped<IEmployeeService, EmployeeService>();
        services.AddScoped<IDiningTableService, DiningTableService>();
        services.AddScoped<ICustomerService, CustomerService>();
        services.AddScoped<IReservationService, ReservationService>();
        services.AddScoped<IIngredientCategoryService, IngredientCategoryService>();
        services.AddScoped<IIngredientService, IngredientService>();
        services.AddScoped<IIngredientMovementTypeService, IngredientMovementTypeService>();
        services.AddScoped<IIngredientMovementDocumentService, IngredientMovementDocumentService>();
        services.AddScoped<IProductMovementTypeService, ProductMovementTypeService>();
        services.AddScoped<IProductMovementDocumentService, ProductMovementDocumentService>();
        services.AddScoped<IProductProductionDocumentService, ProductProductionDocumentService>();
        services.AddScoped<IIngredientProductionDocumentService, IngredientProductionDocumentService>();
        services.AddScoped<IPurchaseService, PurchaseService>();
        services.AddScoped<ISalesOrderService, SalesOrderService>();
        services.AddScoped<IMobileSyncService, MobileSyncService>();
        services.AddScoped<IBillService, BillService>();
        services.AddScoped<ILunchTicketBookletService, LunchTicketBookletService>();
        services.AddScoped<ITiqueteraConfigService, TiqueteraConfigService>();
        services.AddScoped<ITiqueteraSalesService, TiqueteraSalesService>();
        services.AddScoped<IBreBQrService, BreBQrService>();
        services.AddScoped<IPrintJobQueue, PrintJobQueue>();
        services.AddScoped<ITenantSettingsService, TenantSettingsService>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<IOperationalBusinessDayService, OperationalBusinessDayService>();
        services.AddScoped<ICashierShiftService, CashierShiftService>();
        services.AddScoped<IDailyClosureService, DailyClosureService>();
        services.AddScoped<IPlanillaPdfService, PlanillaPdfService>();
        services.AddScoped<IInventoryAvailabilityService, InventoryAvailabilityService>();
        services.AddScoped<IRolePermissionService, RolePermissionService>();
        // Print service centraliza la lógica de resolución y lectura de documentos generados.
        services.AddScoped<IPrintService, PrintService>();
        services.AddScoped<IStrategicAnalyticsService, StrategicAnalyticsService>();
        services.AddScoped<IStrategicAiInsightService, StrategicAiInsightService>();
        services.AddScoped<IOperationalReportsService, OperationalReportsService>();
        services.AddScoped<IPublicMenuService, PublicMenuService>();
        services.AddScoped<ITenantInitialDataImportService, TenantInitialDataImportService>();
        services.AddSingleton<IHostBillingClock, HostBillingClock>();
        services.AddScoped<IHostBillingService, HostBillingService>();
        services.AddHostedService<HostBillingWorker>();

        return services;
    }
}

namespace Restaurant.Application.Authorization;

public static class FeatureCodes
{
    public const string DashboardView = "dashboard.view";
    public const string DashboardConfigure = "dashboard.configure";
    public const string ServiceSalon = "service.salon";
    /// <summary>Transfer or merge an open table order to another table.</summary>
    public const string ServiceRelocateTable = "service.relocate_table";
    /// <summary>Logically cancel sent order lines or void an unpaid order (admin/manager).</summary>
    public const string ServiceCancelOrder = "service.cancel_order";
    public const string PaymentsCheckout = "payments.checkout";
    public const string ReservationsManage = "reservations.manage";
    public const string CustomersManage = "customers.manage";
    public const string TablesManage = "tables.manage";
    public const string CatalogProducts = "catalog.products";
    public const string CatalogProductTypes = "catalog.product-types";
    public const string CatalogIngredientCategories = "catalog.ingredient-categories";
    public const string CatalogIngredients = "catalog.ingredients";
    public const string InventoryIngredientMovementTypes = "inventory.ingredient-movement-types";
    public const string InventoryIngredientMovements = "inventory.ingredient-movements";
    public const string InventoryProductProductions = "inventory.product-productions";
    public const string InventoryProductMovementTypes = "inventory.product-movement-types";
    public const string InventoryProductMovements = "inventory.product-movements";
    public const string CatalogPublicMenuQr = "catalog.public_menu_qr";
    public const string SettingsTenant = "settings.tenant";
    public const string BillingHostPay = "billing.host_pay";
    public const string ProcurementPurchases = "procurement.purchases";
    public const string ProcurementProviders = "procurement.providers";
    public const string OrganizationEmployees = "organization.employees";
    public const string OrganizationTeam = "organization.team";
    public const string OrganizationRoles = "organization.roles";
    public const string CashierShifts = "cashier.shifts";
    public const string ReportsDailyClosure = "reports.daily_closure";
    public const string ReportsStrategicAi = "reports.strategic_ai";
    public const string ReportsSales = "reports.sales";
    public const string ReportsIngredients = "reports.ingredients";
    public const string ReportsPurchases = "reports.purchases";
    public const string ReportsEgresos = "reports.egresos";
    public const string ReportsSalesByDate = "reports.sales_by_date";

    public static IReadOnlyList<string> All { get; } =
    [
        DashboardView,
        DashboardConfigure,
        ServiceSalon,
        ServiceRelocateTable,
        ServiceCancelOrder,
        PaymentsCheckout,
        ReservationsManage,
        CustomersManage,
        TablesManage,
        CatalogProducts,
        CatalogProductTypes,
        CatalogIngredientCategories,
        CatalogIngredients,
        InventoryIngredientMovementTypes,
        InventoryIngredientMovements,
        InventoryProductProductions,
        InventoryProductMovementTypes,
        InventoryProductMovements,
        CatalogPublicMenuQr,
        SettingsTenant,
        BillingHostPay,
        ProcurementPurchases,
        ProcurementProviders,
        OrganizationEmployees,
        OrganizationTeam,
        OrganizationRoles,
        CashierShifts,
        ReportsDailyClosure,
        ReportsStrategicAi,
        ReportsSales,
        ReportsIngredients,
        ReportsPurchases,
        ReportsEgresos,
        ReportsSalesByDate,
    ];
}

using Restaurant.Domain.Common;
using Restaurant.Domain.Enums;

namespace Restaurant.Domain.Entities;

public class TenantSettings : ITenantScoped
{
    public Guid TenantId { get; set; }
    public decimal MaxDiscountPercent { get; set; } = 10m;
    /// <summary>Hour (0-23) in tenant local time when the operational day rolls over (e.g. 4 = sales until 03:59 belong to previous day).</summary>
    public int OperationalDayCutoffHour { get; set; } = 4;

    /// <summary>When set and ahead of the clock-based operational date, operations use this date (e.g. after daily closure advances to the next day).</summary>
    public DateOnly? ActiveOperationalBusinessDate { get; set; }

    public string TradeName { get; set; } = string.Empty;
    public string LegalName { get; set; } = string.Empty;

    /// <summary>
    /// Relative media path for this tenant’s logo (e.g. logos/{tenantId}/logo.png).
    /// Null when no logo is uploaded.
    /// </summary>
    public string? LogoPath { get; set; }
    public string TaxRegime { get; set; } = "Régimen Simplificado";
    public string TaxId { get; set; } = string.Empty;
    public string? LegalRepresentative { get; set; }
    public string AddressLine { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string Country { get; set; } = "Colombia";
    public string? PostalCode { get; set; }
    public string? Phone { get; set; }

    /// <summary>Bre-B key shown as a QR when a checkout line is a transfer. Empty keeps the current transfer flow.</summary>
    public string? BreBKey { get; set; }

    public BreBKeyType? BreBKeyType { get; set; }

    /// <summary>Bluetooth MAC of the thermal printer used by the service tablet.</summary>
    public string? PrinterMac { get; set; }
    public string? DianResolutionNumber { get; set; }
    public int DianResolutionFrom { get; set; }
    public int DianResolutionTo { get; set; }
    public int DianNextConsecutive { get; set; }
    public string? InvoiceNumberPrefix { get; set; }
    public decimal ImpoconsumoPercent { get; set; } = 8m;

    /// <summary>JSON layout for tenant dashboard panels (react-grid-layout).</summary>
    public string? DashboardLayoutJson { get; set; }

    /// <summary>
    /// When true, the dashboard may show the operational sales detail panel
    /// (bills for today / current shift). Default true for new tenants.
    /// </summary>
    public bool ShowOperationalSalesPanel { get; set; } = true;

    /// <summary>
    /// When true, Resale/Prepared products use ingredients for stock and cost.
    /// When false, catalog is sell-only (recipes optional). Default true for existing tenants.
    /// Synced from <see cref="StockControlMode"/>: true only when mode is Ingredients.
    /// </summary>
    public bool InventoryEnabled { get; set; } = true;

    /// <summary>
    /// Transversal stock strategy: Ingredients, None, or ProductUnits.
    /// </summary>
    public StockControlMode StockControlMode { get; set; } = StockControlMode.Ingredients;

    /// <summary>
    /// Legacy flag. Purchase create always suggests COMPRA-yyyyMMdd-0001 and accepts a blank
    /// number (the API then assigns the next consecutive). Kept so existing tenant rows stay valid.
    /// </summary>
    public bool AutoGeneratePurchaseBillNumbers { get; set; }

    /// <summary>
    /// When Always (default), kitchen sends generate PDF/XML and a print job.
    /// Never skips files and jobs. Ask uses the client printKitchen flag.
    /// </summary>
    public KitchenTicketPrintMode KitchenTicketPrintMode { get; set; }

    /// <summary>
    /// Thermal paper width for comandas and receipts (PDF + print XML). Default 58 mm.
    /// </summary>
    public ThermalPaperWidthMm ThermalPaperWidthMm { get; set; } = ThermalPaperWidthMm.Mm58;

    /// <summary>
    /// Relative font size for kitchen comanda PDFs. Default Normal.
    /// </summary>
    public KitchenTicketFontSize KitchenTicketFontSize { get; set; } = KitchenTicketFontSize.Normal;

    /// <summary>
    /// When true, cierre lists Vitrina Café apart from general ventas.
    /// Default false; enable per tenant (Nuestro Café).
    /// </summary>
    public bool SeparateVitrinaCafeSales { get; set; }

    /// <summary>
    /// When true, opening a cashier shift on a new operational day requires every prior
    /// date that had cashier activity to be Closed. Default false (manual close only).
    /// </summary>
    public bool RequirePriorDayCloseBeforeNewShift { get; set; }

    /// <summary>
    /// When true, the tenant may sell lunch-ticket packs and redeem lunches with payment method Tiquetera.
    /// Default false.
    /// </summary>
    public bool TiqueterasEnabled { get; set; }

    /// <summary>
    /// When true, checkout can use payment method Rappi (marketplace delivery, not drawer cash).
    /// Default false.
    /// </summary>
    public bool RappiPaymentsEnabled { get; set; }

    /// <summary>
    /// When true, product barcodes/QR are available in catalog, sales, and production.
    /// Default true.
    /// </summary>
    public bool BarcodesEnabled { get; set; } = true;

    /// <summary>
    /// Food-plaza counter. Off by default so table and delivery tenants are unchanged.
    /// When on, this tenant takes named pickup orders, charges before the kitchen, and does not assign tables.
    /// </summary>
    public bool CounterServiceEnabled { get; set; }

    /// <summary>
    /// When counter service is on, call the guest with a numbered puck instead of WhatsApp.
    /// Off keeps the WhatsApp notice. The choice is copied onto each new order.
    /// </summary>
    public bool CounterUsesPager { get; set; }

    /// <summary>
    /// When true, shift/payment views can show the typed cashier name captured at shift open.
    /// Off keeps the logged-in email display.
    /// </summary>
    public bool CashierNameOnShiftEnabled { get; set; }

    public Tenant Tenant { get; set; } = null!;
}

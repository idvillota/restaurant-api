using System.ComponentModel.DataAnnotations;
using Restaurant.Domain.Enums;

namespace Restaurant.Application.Features.Sales.Bills;

public sealed class TenantSettingsDto
{
    public Guid TenantId { get; set; }
    public decimal MaxDiscountPercent { get; set; }
    public int OperationalDayCutoffHour { get; set; }
    public string TradeName { get; set; } = string.Empty;
    public string LegalName { get; set; } = string.Empty;

    /// <summary>Public URL of the tenant logo, when uploaded.</summary>
    public string? LogoUrl { get; set; }

    public string TaxRegime { get; set; } = string.Empty;
    public string TaxId { get; set; } = string.Empty;
    public string? LegalRepresentative { get; set; }
    public string AddressLine { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string Country { get; set; } = string.Empty;
    public string? PostalCode { get; set; }
    public string? Phone { get; set; }
    public string? PrinterMac { get; set; }
    public string? DianResolutionNumber { get; set; }
    public int DianResolutionFrom { get; set; }
    public int DianResolutionTo { get; set; }
    public int DianNextConsecutive { get; set; }
    public string? InvoiceNumberPrefix { get; set; }
    public decimal ImpoconsumoPercent { get; set; }
    /// <summary>Show dashboard panel with bill-level sales for today / current shift.</summary>
    public bool ShowOperationalSalesPanel { get; set; } = true;

    /// <summary>When true, products use ingredients for inventory/cost. Default true. Synced from StockControlMode.</summary>
    public bool InventoryEnabled { get; set; } = true;

    /// <summary>0 Ingredients, 1 None, 2 ProductUnits.</summary>
    public int StockControlMode { get; set; }

    /// <summary>When true, blank purchase bill numbers are auto-assigned. Default false.</summary>
    public bool AutoGeneratePurchaseBillNumbers { get; set; }

    /// <summary>0 Always (default), 1 Never, 2 Ask.</summary>
    public int KitchenTicketPrintMode { get; set; }

    /// <summary>Thermal paper width in mm: 58 (narrow) or 80.</summary>
    public int ThermalPaperWidthMm { get; set; } = 58;

    /// <summary>0 Normal (default), 1 Large — kitchen comanda PDF type size.</summary>
    public int KitchenTicketFontSize { get; set; }

    /// <summary>When true, cierre splits Vitrina Café out of general ventas.</summary>
    public bool SeparateVitrinaCafeSales { get; set; }

    /// <summary>
    /// When true, a cashier cannot open a shift on a new operational day until prior days with activity are closed.
    /// Default false.
    /// </summary>
    public bool RequirePriorDayCloseBeforeNewShift { get; set; }

    /// <summary>When true, tenant can sell/redeem lunch ticket packs (tiqueteras).</summary>
    public bool TiqueterasEnabled { get; set; }

    /// <summary>When true, checkout can use Rappi as a payment method.</summary>
    public bool RappiPaymentsEnabled { get; set; }

    /// <summary>When true, barcode/QR capture and product labels are available.</summary>
    public bool BarcodesEnabled { get; set; } = true;

    /// <summary>When true, this tenant sells at the counter: pay before kitchen, no tables.</summary>
    public bool CounterServiceEnabled { get; set; }

    /// <summary>When true, a counter tenant calls the guest with a puck instead of WhatsApp.</summary>
    public bool CounterUsesPager { get; set; }

    /// <summary>
    /// When true, cashier views can show the typed shift name instead of the login email.
    /// </summary>
    public bool CashierNameOnShiftEnabled { get; set; }

    /// <summary>
    /// Populated after settings update when barcodes were enabled and missing product codes were filled.
    /// </summary>
    public int ProductBarcodesAssigned { get; set; }

    public string? BreBKey { get; set; }

    public int? BreBKeyType { get; set; }

    /// <summary>
    /// Operating flags and display fields for roles that cannot read full tenant settings.
    /// Tax, DIAN, Bre-B, printer, address, and phone are omitted.
    /// </summary>
    public TenantSettingsDto ToOperatingRead() =>
        new()
        {
            TenantId = TenantId,
            OperationalDayCutoffHour = OperationalDayCutoffHour,
            TradeName = TradeName,
            LegalName = LegalName,
            LogoUrl = LogoUrl,
            ShowOperationalSalesPanel = ShowOperationalSalesPanel,
            InventoryEnabled = InventoryEnabled,
            StockControlMode = StockControlMode,
            KitchenTicketPrintMode = KitchenTicketPrintMode,
            ThermalPaperWidthMm = ThermalPaperWidthMm,
            KitchenTicketFontSize = KitchenTicketFontSize,
            SeparateVitrinaCafeSales = SeparateVitrinaCafeSales,
            RequirePriorDayCloseBeforeNewShift = RequirePriorDayCloseBeforeNewShift,
            TiqueterasEnabled = TiqueterasEnabled,
            RappiPaymentsEnabled = RappiPaymentsEnabled,
            BarcodesEnabled = BarcodesEnabled,
            CounterServiceEnabled = CounterServiceEnabled,
            CounterUsesPager = CounterUsesPager,
            CashierNameOnShiftEnabled = CashierNameOnShiftEnabled,
        };
}

public sealed class UpdateTenantSettingsDto
{
    [Range(0, 100)]
    public decimal MaxDiscountPercent { get; set; }

    [Range(0, 23)]
    public int OperationalDayCutoffHour { get; set; } = 4;

    [MaxLength(200)]
    public string TradeName { get; set; } = string.Empty;

    [MaxLength(200)]
    public string LegalName { get; set; } = string.Empty;

    [MaxLength(80)]
    public string TaxRegime { get; set; } = "Régimen Simplificado";

    [MaxLength(40)]
    public string TaxId { get; set; } = string.Empty;

    [MaxLength(200)]
    public string? LegalRepresentative { get; set; }

    [MaxLength(300)]
    public string AddressLine { get; set; } = string.Empty;

    [MaxLength(120)]
    public string City { get; set; } = string.Empty;

    [MaxLength(80)]
    public string Country { get; set; } = "Colombia";

    [MaxLength(20)]
    public string? PostalCode { get; set; }

    [MaxLength(40)]
    public string? Phone { get; set; }

    [MaxLength(17)]
    public string? PrinterMac { get; set; }

    [MaxLength(80)]
    public string? DianResolutionNumber { get; set; }

    [Range(1, int.MaxValue)]
    public int DianResolutionFrom { get; set; } = 1;

    [Range(1, int.MaxValue)]
    public int DianResolutionTo { get; set; } = 1;

    [MaxLength(20)]
    public string? InvoiceNumberPrefix { get; set; }

    [Range(0, 100)]
    public decimal ImpoconsumoPercent { get; set; } = 8m;

    public bool ShowOperationalSalesPanel { get; set; } = true;

    public bool InventoryEnabled { get; set; } = true;

    /// <summary>0 Ingredients, 1 None, 2 ProductUnits. When null, InventoryEnabled drives mode (legacy clients).</summary>
    [Range(0, 2)]
    public int? StockControlMode { get; set; }

    public bool AutoGeneratePurchaseBillNumbers { get; set; }

    [Range(0, 2)]
    public int KitchenTicketPrintMode { get; set; }

    /// <summary>58 or 80. Other values normalize to 58.</summary>
    public int ThermalPaperWidthMm { get; set; } = 58;

    /// <summary>0 Normal, 1 Large. Other values normalize to Normal.</summary>
    [Range(0, 1)]
    public int KitchenTicketFontSize { get; set; }

    public bool SeparateVitrinaCafeSales { get; set; }

    public bool RequirePriorDayCloseBeforeNewShift { get; set; }

    public bool TiqueterasEnabled { get; set; }

    public bool RappiPaymentsEnabled { get; set; }

    public bool BarcodesEnabled { get; set; } = true;

    public bool CounterServiceEnabled { get; set; }

    public bool CounterUsesPager { get; set; }

    public bool CashierNameOnShiftEnabled { get; set; }

    [MaxLength(40)]
    public string? BreBKey { get; set; }

    public int? BreBKeyType { get; set; }
}

public sealed class PayableTableGroupDto
{
    public Guid TableId { get; set; }
    public string TableCode { get; set; } = string.Empty;
    public string? Zone { get; set; }
    public bool IsDelivery { get; set; }
    public bool IsCounterPickup { get; set; }
    public Guid? CustomerId { get; set; }
    public string? CustomerName { get; set; }
    public string? DeliveryAddress { get; set; }
    public IReadOnlyList<PayableOrderDto> Orders { get; set; } = [];
}

public sealed class PayableOrderDto
{
    public Guid OrderId { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public decimal Total { get; set; }
    public IReadOnlyList<PayableOrderLineDto> Lines { get; set; } = [];
}

public sealed class PayableOrderLineDto
{
    public Guid LineId { get; set; }
    public Guid OrderId { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public string? TableCode { get; set; }
    public Guid ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string ProductTypeName { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal LineTotal { get; set; }
    public string? Notes { get; set; }

    /// <summary>Ingredient exclusions for display grouping (same product + notes + exclusions).</summary>
    public List<Guid> ExcludedIngredientIds { get; set; } = [];

    public bool IsLunchTicketRedeemable { get; set; }
    public int? LunchTicketPackSize { get; set; }
}

public sealed class CheckoutCategoryTotalDto
{
    public string CategoryName { get; set; } = string.Empty;
    public decimal Total { get; set; }
}

public sealed class CheckoutPaymentLineDto
{
    /// <summary>Must be &gt; 0 for cash/card/transfer/other. Must be 0 for Tiquetera redemptions.</summary>
    [Range(0, double.MaxValue)]
    public decimal Amount { get; set; }

    public PaymentMethod Method { get; set; }

    [MaxLength(120)]
    public string? ExternalReference { get; set; }
}

public class CheckoutPreviewDto
{
    [MinLength(1)]
    public List<Guid> SalesOrderIds { get; set; } = [];

    [Range(0, 100)]
    public decimal? DiscountPercent { get; set; }

    [Range(0, double.MaxValue)]
    public decimal? DiscountAmount { get; set; }

    [Range(0, double.MaxValue)]
    public decimal TipAmount { get; set; }
}

public sealed class CheckoutTotalsDto
{
    public decimal Subtotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal? DiscountPercent { get; set; }
    public decimal MaxDiscountPercent { get; set; }
    public decimal TipAmount { get; set; }
    public decimal ImpoconsumoPercent { get; set; }
    /// <summary>Tax base (net) when prices are tax-included.</summary>
    public decimal ImpoconsumoBase { get; set; }
    public decimal ImpoconsumoAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalDue { get; set; }
    public IReadOnlyList<PayableOrderLineDto> Lines { get; set; } = [];
    public IReadOnlyList<CheckoutCategoryTotalDto> CategoryTotals { get; set; } = [];
}

public sealed class FinalizeCheckoutDto : CheckoutPreviewDto
{
    public Guid? CustomerId { get; set; }

    [MinLength(1)]
    public List<CheckoutPaymentLineDto> Payments { get; set; } = [];

    /// <summary>
    /// Web checkout omits this and still prints. Mobile "charge without invoice" sends false.
    /// </summary>
    public bool PrintReceipt { get; set; } = true;
}

public sealed class BillDto
{
    public Guid Id { get; set; }
    public string Number { get; set; } = string.Empty;
    public BillStatus Status { get; set; }
    public Guid CustomerId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public decimal Subtotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal? DiscountPercent { get; set; }
    public decimal TipAmount { get; set; }
    public decimal ImpoconsumoPercent { get; set; }
    public decimal ImpoconsumoAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal Total { get; set; }
    public DateTime PaidAtUtc { get; set; }
    public Guid InvoiceId { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public int DianConsecutiveNumber { get; set; }
    public string? ReceiptPdfRelativePath { get; set; }
    public string? ReceiptXmlRelativePath { get; set; }
    public IReadOnlyList<Guid> SalesOrderIds { get; set; } = [];
}

/// <summary>One paid (or voided) bill for reprint / archive lists.</summary>
public sealed class PaidBillListItemDto
{
    public Guid Id { get; set; }
    public string Number { get; set; } = string.Empty;
    public string InvoiceNumber { get; set; } = string.Empty;
    public int DianConsecutiveNumber { get; set; }
    public DateTime PaidAtUtc { get; set; }
    public decimal Total { get; set; }
    public string PaymentMethodsLabel { get; set; } = string.Empty;
    public string? TableCodes { get; set; }
    public bool HasReceiptPdf { get; set; }
    public BillStatus Status { get; set; }
    public string? VoidReason { get; set; }
}

public sealed class VoidPaidBillDto
{
    [MaxLength(500)]
    public string? Reason { get; set; }
}

public sealed class BreBQrRequestDto
{
    [Range(0.01, 9999999999.99)]
    public decimal Amount { get; set; }
}

public sealed class BreBQrDto
{
    public string Payload { get; set; } = string.Empty;
}

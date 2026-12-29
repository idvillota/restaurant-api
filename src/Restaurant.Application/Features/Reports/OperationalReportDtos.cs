using Restaurant.Domain.Enums;

namespace Restaurant.Application.Features.Reports;

public sealed class SalesReportRowDto
{
    public string ProductName { get; set; } = string.Empty;
    public decimal UnitPrice { get; set; }
    public decimal Quantity { get; set; }
    public DateTime SoldAtUtc { get; set; }
    public DateOnly OperationalDate { get; set; }
}

public sealed class SalesReportDto
{
    public string TenantName { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public string? ProductName { get; set; }
    public int TotalCount { get; set; }
    public bool IsTruncated { get; set; }
    public IReadOnlyList<SalesReportRowDto> Rows { get; set; } = [];
}

public sealed class IngredientsReportRowDto
{
    public string IngredientName { get; set; } = string.Empty;
    public decimal? UnitCost { get; set; }
    public string Unit { get; set; } = string.Empty;
    public decimal? StockQuantity { get; set; }
    public decimal? ReorderLevel { get; set; }
}

public sealed class IngredientsReportDto
{
    public string TenantName { get; set; } = string.Empty;
    public string? NameFilter { get; set; }
    public int TotalCount { get; set; }
    public bool IsTruncated { get; set; }
    public IReadOnlyList<IngredientsReportRowDto> Rows { get; set; } = [];
}

public sealed class PurchasesReportRowDto
{
    public Guid PurchaseId { get; set; }
    public DateTime PurchasedAtUtc { get; set; }
    public string BillNumber { get; set; } = string.Empty;
    public string ProviderName { get; set; } = string.Empty;
    public string IngredientName { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal LineTotal { get; set; }
}

public sealed class PurchasesReportDto
{
    public string TenantName { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public string? IngredientName { get; set; }
    public string? ProviderName { get; set; }
    public int TotalCount { get; set; }
    public bool IsTruncated { get; set; }
    public IReadOnlyList<PurchasesReportRowDto> Rows { get; set; } = [];
}

public sealed class CashOutflowsReportRowDto
{
    public Guid Id { get; set; }
    public DateOnly BusinessDate { get; set; }
    public DateTime OccurredAtUtc { get; set; }
    public CashMovementType MovementType { get; set; }
    public decimal Amount { get; set; }
    public string Description { get; set; } = string.Empty;
    public string? ProviderName { get; set; }
    public bool IsCashDrawerPayment { get; set; }
    public bool IsVoided { get; set; }
    public string CashierEmail { get; set; } = string.Empty;
}

public sealed class CashOutflowsReportDto
{
    public string TenantName { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public string? MovementTypeName { get; set; }
    public string? ProviderName { get; set; }
    public bool? IsCashDrawerPayment { get; set; }
    public int TotalCount { get; set; }
    public bool IsTruncated { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal TotalCashDrawerAmount { get; set; }
    public IReadOnlyList<CashOutflowsReportRowDto> Rows { get; set; } = [];
}

public sealed class DailySummaryReportRowDto
{
    public DateOnly Date { get; set; }
    public decimal TotalSales { get; set; }
    public decimal TotalPurchases { get; set; }
    public decimal TotalCashOutflows { get; set; }
    public decimal TotalCashInflows { get; set; }
    public decimal NetResult { get; set; }
    public int SalesOrderCount { get; set; }
    public int PurchaseCount { get; set; }
    public int CashOutflowCount { get; set; }
    public int CashInflowCount { get; set; }
    public decimal ItemsSold { get; set; }
}

public sealed class DailySummaryReportDto
{
    public string TenantName { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public decimal GrandTotalSales { get; set; }
    public decimal GrandTotalPurchases { get; set; }
    public decimal GrandTotalCashOutflows { get; set; }
    public decimal GrandTotalCashInflows { get; set; }
    public decimal GrandNetResult { get; set; }
    public IReadOnlyList<DailySummaryReportRowDto> Rows { get; set; } = [];
}

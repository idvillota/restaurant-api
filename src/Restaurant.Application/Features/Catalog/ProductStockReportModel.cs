namespace Restaurant.Application.Features.Catalog;

public sealed class ProductStockReportModel
{
    public string TenantName { get; init; } = string.Empty;
    public DateTime GeneratedAtUtc { get; init; }
    public bool IncludeInactive { get; init; }
    public bool IncludeBarcode { get; init; }
    public IReadOnlyList<ProductStockReportLine> Lines { get; init; } = [];
}

public sealed class ProductStockReportLine
{
    public string Name { get; init; } = string.Empty;
    public string Category { get; init; } = string.Empty;
    public string TypeLabel { get; init; } = string.Empty;
    public string? Barcode { get; init; }
    public decimal StockQuantity { get; init; }
    public decimal? MinimumStockQuantity { get; init; }
    public bool IsLow { get; init; }
    public bool IsActive { get; init; }
}

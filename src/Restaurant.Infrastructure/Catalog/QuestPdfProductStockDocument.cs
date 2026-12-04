using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using Restaurant.Application.Common;
using Restaurant.Application.Features.Catalog;

namespace Restaurant.Infrastructure.Catalog;

internal static class QuestPdfProductStockDocument
{
    private static readonly CultureInfo EsCo = CultureInfo.GetCultureInfo("es-CO");

    public static byte[] BuildPdf(ProductStockReportModel model)
    {
        QuestPDF.Settings.License = LicenseType.Community;
        var columnCount = model.IncludeBarcode ? 8 : 7;
        var lowCount = model.Lines.Count(line => line.IsLow);

        return Document.Create(document =>
        {
            document.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(14, Unit.Millimetre);
                page.DefaultTextStyle(style => style.FontSize(9));

                page.Header().Column(col =>
                {
                    if (!string.IsNullOrWhiteSpace(model.TenantName))
                        col.Item().Text(model.TenantName).FontSize(11);
                    col.Item().Text("Stock actual de productos").Bold().FontSize(16);
                    col.Item().Text(ColombiaTime.Stamp(model.GeneratedAtUtc, "dd/MM/yyyy HH:mm")).FontSize(10);
                    col.Item().Text(
                        model.IncludeInactive
                            ? "Incluye productos inactivos."
                            : "Solo productos activos.");
                    col.Item().Text($"Productos: {model.Lines.Count.ToString(EsCo)}");
                    col.Item().Text($"Stock bajo: {lowCount.ToString(EsCo)}");
                    col.Item().PaddingBottom(6).LineHorizontal(0.5f);
                });

                page.Content().Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        if (model.IncludeBarcode)
                            columns.RelativeColumn(1.3f);
                        columns.RelativeColumn(2.6f);
                        columns.RelativeColumn(1.5f);
                        columns.RelativeColumn(1.6f);
                        columns.RelativeColumn(0.9f);
                        columns.RelativeColumn(0.9f);
                        columns.RelativeColumn(1.1f);
                        columns.RelativeColumn(0.7f);
                    });

                    table.Header(header =>
                    {
                        if (model.IncludeBarcode)
                            HeaderCell(header, "Código");
                        HeaderCell(header, "Nombre");
                        HeaderCell(header, "Categoría");
                        HeaderCell(header, "Tipo");
                        HeaderCell(header, "Stock", right: true);
                        HeaderCell(header, "Mínimo", right: true);
                        HeaderCell(header, "Estado");
                        HeaderCell(header, "Activo");
                    });

                    if (model.Lines.Count == 0)
                    {
                        table.Cell().ColumnSpan((uint)columnCount).Element(Body).Text("Sin productos.");
                        return;
                    }

                    foreach (var line in model.Lines)
                    {
                        if (model.IncludeBarcode)
                            table.Cell().Element(Body).Text(line.Barcode ?? string.Empty).FontSize(8);
                        table.Cell().Element(Body).Text(line.Name).FontSize(8);
                        table.Cell().Element(Body).Text(line.Category).FontSize(8);
                        table.Cell().Element(Body).Text(line.TypeLabel).FontSize(8);
                        table.Cell().Element(Body).AlignRight().Text(Qty(line.StockQuantity)).FontSize(8);
                        table.Cell().Element(Body).AlignRight().Text(QtyOrBlank(line.MinimumStockQuantity)).FontSize(8);
                        var status = table.Cell().Element(Body).Text(line.IsLow ? "Stock bajo" : string.Empty).FontSize(8);
                        if (line.IsLow)
                            status.FontColor(Colors.Orange.Darken2);
                        table.Cell().Element(Body).Text(line.IsActive ? "Sí" : "No").FontSize(8);
                    }
                });

                page.Footer().AlignRight().Text(text =>
                {
                    text.Span("Página ");
                    text.CurrentPageNumber();
                    text.Span(" / ");
                    text.TotalPages();
                });
            });
        }).GeneratePdf();
    }

    private static void HeaderCell(TableCellDescriptor header, string text, bool right = false)
    {
        var cell = header.Cell().Element(Header);
        if (right)
            cell.AlignRight().Text(text).Bold().FontSize(8);
        else
            cell.Text(text).Bold().FontSize(8);
    }

    private static IContainer Header(IContainer container) =>
        container.BorderBottom(0.6f).PaddingVertical(3).PaddingHorizontal(2);

    private static IContainer Body(IContainer container) =>
        container.BorderBottom(0.2f).PaddingVertical(2).PaddingHorizontal(2);

    private static string Qty(decimal value)
    {
        var rounded = decimal.Round(value, 4, MidpointRounding.AwayFromZero);
        return rounded == decimal.Truncate(rounded)
            ? rounded.ToString("N0", EsCo)
            : rounded.ToString("#,0.####", EsCo);
    }

    private static string QtyOrBlank(decimal? value) =>
        value is null ? string.Empty : Qty(value.Value);
}

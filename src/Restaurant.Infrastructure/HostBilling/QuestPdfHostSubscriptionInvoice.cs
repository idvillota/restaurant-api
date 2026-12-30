using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using Restaurant.Application.Common;
using Restaurant.Application.Features.HostBilling;

namespace Restaurant.Infrastructure.HostBilling;

internal static class QuestPdfHostSubscriptionInvoice
{
    private static readonly CultureInfo EsCo = CultureInfo.GetCultureInfo("es-CO");

    public static byte[] BuildPdf(HostSubscriptionInvoicePdfModel model)
    {
        QuestPDF.Settings.License = LicenseType.Community;
        var period = $"{model.PeriodMonth:00}/{model.PeriodYear}";
        var status = model.Status switch
        {
            "Paid" => "Pagada",
            "InReview" => "En revisión",
            _ => "Pendiente",
        };
        var amount = model.Amount.ToString("C0", EsCo);
        var buyerName = string.IsNullOrWhiteSpace(model.LegalName) ? model.TenantName : model.LegalName;

        return Document.Create(document =>
            {
                document.Page(page =>
                {
                    page.Size(PageSizes.A4);
                    page.Margin(36);
                    page.DefaultTextStyle(x => x.FontSize(10).FontColor(Colors.Grey.Darken3));

                    page.Header().Column(h =>
                    {
                        h.Item().Text(HostProductBranding.ProductName).Bold().FontSize(20).FontColor(Colors.Blue.Darken3);
                        h.Item().Text("Cuenta de cobro — membresía HOST").FontSize(12);
                        h.Item().Text(HostProductBranding.VendorName).FontSize(9);
                    });

                    page.Content().PaddingTop(12).Column(column =>
                    {
                        column.Spacing(8);

                        column.Item().Row(row =>
                        {
                            row.RelativeItem().Column(c =>
                            {
                                c.Item().Text("Prestador").Bold();
                                c.Item().Text(HostProductBranding.VendorName);
                                c.Item().Text("Software HOST en la nube para restaurantes.");
                            });
                            row.RelativeItem().Column(c =>
                            {
                                c.Item().Text("Cliente").Bold();
                                c.Item().Text(buyerName);
                                if (!string.Equals(buyerName, model.TenantName, StringComparison.OrdinalIgnoreCase))
                                    c.Item().Text($"Local: {model.TenantName}");
                                if (!string.IsNullOrWhiteSpace(model.TaxId))
                                    c.Item().Text($"NIT / documento: {model.TaxId}");
                                if (!string.IsNullOrWhiteSpace(model.AddressLine))
                                    c.Item().Text(model.AddressLine);
                                var cityLine = string.Join(
                                    ", ",
                                    new[] { model.City, model.Country }.Where(x => !string.IsNullOrWhiteSpace(x)));
                                if (cityLine.Length > 0)
                                    c.Item().Text(cityLine);
                                if (!string.IsNullOrWhiteSpace(model.Phone))
                                    c.Item().Text($"Tel: {model.Phone}");
                            });
                        });

                        column.Item().LineHorizontal(0.6f);

                        column.Item().Text($"Documento: {model.PaymentReference}");
                        column.Item().Text($"Período de servicio: {period}");
                        column.Item().Text($"Estado: {status}");

                        column.Item().PaddingTop(8).Table(table =>
                        {
                            table.ColumnsDefinition(cols =>
                            {
                                cols.RelativeColumn(4);
                                cols.ConstantColumn(50);
                                cols.ConstantColumn(90);
                                cols.ConstantColumn(90);
                            });
                            table.Header(header =>
                            {
                                header.Cell().Background(Colors.Grey.Lighten3).Padding(4).Text("Concepto").Bold().FontSize(9);
                                header.Cell().Background(Colors.Grey.Lighten3).Padding(4).AlignRight().Text("Cant.").Bold().FontSize(9);
                                header.Cell().Background(Colors.Grey.Lighten3).Padding(4).AlignRight().Text("Valor").Bold().FontSize(9);
                                header.Cell().Background(Colors.Grey.Lighten3).Padding(4).AlignRight().Text("Total").Bold().FontSize(9);
                            });
                            table.Cell().BorderBottom(0.4f).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(
                                "Membresía mensual HOST — sistema ERP en la nube (1 local). Incluye uso del software, mesas, caja, inventario según el plan del local y soporte de la mensualidad.");
                            table.Cell().BorderBottom(0.4f).BorderColor(Colors.Grey.Lighten2).Padding(4).AlignRight().Text("1");
                            table.Cell().BorderBottom(0.4f).BorderColor(Colors.Grey.Lighten2).Padding(4).AlignRight().Text(amount);
                            table.Cell().BorderBottom(0.4f).BorderColor(Colors.Grey.Lighten2).Padding(4).AlignRight().Text(amount);
                        });

                        column.Item().AlignRight().Text($"Total a pagar: {amount}").Bold().FontSize(13);
                        column.Item().Text("El valor corresponde a la cuota mensual pactada. No incluye hardware ni folios DIAN de facturación electrónica del restaurante.")
                            .FontSize(8).Italic();

                        column.Item().PaddingTop(12).Text("Este documento es una cuenta de cobro de la membresía HOST. No es factura electrónica DIAN del restaurante.")
                            .FontSize(8);
                    });

                    page.Footer().AlignCenter().Column(f =>
                    {
                        f.Item().Text(HostProductBranding.ProductName).Bold().FontSize(9);
                        f.Item().Text(HostProductBranding.ImplementedBy).FontSize(8);
                    });
                });
            })
            .GeneratePdf();
    }
}

internal sealed class HostSubscriptionInvoicePdfModel
{
    public required string TenantName { get; init; }
    public string? LegalName { get; init; }
    public string? TaxId { get; init; }
    public string? AddressLine { get; init; }
    public string? City { get; init; }
    public string? Country { get; init; }
    public string? Phone { get; init; }
    public required int PeriodYear { get; init; }
    public required int PeriodMonth { get; init; }
    public required decimal Amount { get; init; }
    public required string PaymentReference { get; init; }
    public required string Status { get; init; }
}

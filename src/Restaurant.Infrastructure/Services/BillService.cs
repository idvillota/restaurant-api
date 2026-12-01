using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Restaurant.Application.Common;
using Restaurant.Application.Common.Interfaces;
using Restaurant.Application.Features.Sales.Bills;
using Restaurant.Application.Features.Sales.LunchTickets;
using Restaurant.Application.Features.Sales.SalesReceipts;
using Restaurant.Domain.Entities;
using Restaurant.Domain.Enums;
using Restaurant.Infrastructure.Common;
using System.Text;
using Restaurant.Infrastructure.Persistence;
using Restaurant.Infrastructure.SalesReceipts;

namespace Restaurant.Infrastructure.Services;

public sealed class BillService : IBillService
{
    public const string DefaultCustomerTaxId = "2222222";
    public const string DefaultCustomerName = "Consumidor final";

    private readonly ApplicationDbContext _db;
    private readonly ICurrentTenantContext _tenantContext;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IInventoryAvailabilityService _inventory;
    private readonly ICashierShiftService _cashierShifts;
    private readonly ISalesReceiptService _salesReceipts;
    private readonly ILunchTicketBookletService _lunchTickets;
    private readonly IOperationalBusinessDayService _operationalDay;
    private readonly IMobileSalePublisher? _salePublisher;
    private readonly IPrintJobQueue? _printJobs;
    private readonly ILogger<BillService>? _logger;
    private readonly ISalesOrderService? _salesOrders;

    public BillService(
        ApplicationDbContext db,
        ICurrentTenantContext tenantContext,
        IUnitOfWork unitOfWork,
        IInventoryAvailabilityService inventory,
        ICashierShiftService cashierShifts,
        ISalesReceiptService salesReceipts,
        ILunchTicketBookletService lunchTickets,
        IOperationalBusinessDayService operationalDay,
        IMobileSalePublisher? salePublisher = null,
        IPrintJobQueue? printJobs = null,
        ILogger<BillService>? logger = null,
        ISalesOrderService? salesOrders = null)
    {
        _db = db;
        _tenantContext = tenantContext;
        _unitOfWork = unitOfWork;
        _inventory = inventory;
        _cashierShifts = cashierShifts;
        _salesReceipts = salesReceipts;
        _lunchTickets = lunchTickets;
        _operationalDay = operationalDay;
        _salePublisher = salePublisher;
        _printJobs = printJobs;
        _logger = logger;
        _salesOrders = salesOrders;
    }

    public async Task<IReadOnlyList<PayableTableGroupDto>> ListPayableByTableSearchAsync(
        string? tableSearch,
        CancellationToken cancellationToken = default)
    {
        var search = tableSearch?.Trim();
        var orderRows = await LoadOpenOrdersReadQuery()
            .Where(o =>
                search == null ||
                search.Length == 0 ||
                (o.DiningTable != null && EF.Functions.ILike(o.DiningTable.Code, $"%{search}%")) ||
                (o.DeliveryCustomerName != null && EF.Functions.ILike(o.DeliveryCustomerName, $"%{search}%")) ||
                (o.DeliveryAddress != null && EF.Functions.ILike(o.DeliveryAddress, $"%{search}%")) ||
                (o.CounterCustomerName != null && EF.Functions.ILike(o.CounterCustomerName, $"%{search}%")) ||
                (o.CounterPhone != null && EF.Functions.ILike(o.CounterPhone, $"%{search}%")) ||
                EF.Functions.ILike(o.Number, $"%{search}%"))
            .Select(o => new
            {
                o.Id,
                o.Number,
                o.DiningTableId,
                TableCode = o.IsCounterPickup
                    ? "Mostrador"
                    : o.IsDelivery ? "Domicilio" : (o.DiningTable != null ? o.DiningTable.Code : "—"),
                Zone = o.DiningTable != null ? o.DiningTable.Zone : null,
                o.IsDelivery,
                o.IsCounterPickup,
                o.CustomerId,
                CustomerName = o.IsCounterPickup ? o.CounterCustomerName : o.DeliveryCustomerName,
                o.DeliveryAddress,
                Lines = o.Lines.Where(l => l.Quantity > 0).Select(l => new
                {
                    l.Id,
                    l.ProductId,
                    ProductName = l.Product.Name,
                    ProductTypeName = l.Product.ProductType != null ? l.Product.ProductType.Name : "Otros",
                    l.Quantity,
                    l.UnitPrice,
                    l.LineTotal,
                    l.Notes,
                    ExcludedIngredientIds = l.ExcludedIngredients
                        .Select(e => e.IngredientId)
                        .ToList(),
                    l.Product.IsLunchTicketRedeemable,
                    l.Product.LunchTicketPackSize,
                }).ToList(),
            })
            .ToListAsync(cancellationToken);

        return orderRows
            .GroupBy(o => o.IsCounterPickup || o.DiningTableId is null ? o.Id : o.DiningTableId.Value)
            .Select(g =>
            {
                var first = g.First();
                return new PayableTableGroupDto
                {
                    TableId = first.IsCounterPickup ? first.Id : first.DiningTableId ?? Guid.Empty,
                    TableCode = first.TableCode,
                    Zone = first.Zone,
                    IsDelivery = first.IsDelivery,
                    IsCounterPickup = first.IsCounterPickup,
                    CustomerId = first.CustomerId,
                    CustomerName = first.CustomerName,
                    DeliveryAddress = first.DeliveryAddress,
                    Orders = g.Select(o => new PayableOrderDto
                    {
                        OrderId = o.Id,
                        OrderNumber = o.Number,
                        Total = o.Lines.Sum(l => l.LineTotal),
                        Lines = o.Lines.Select(l => new PayableOrderLineDto
                        {
                            LineId = l.Id,
                            OrderId = o.Id,
                            OrderNumber = o.Number,
                            TableCode = first.TableCode,
                            ProductId = l.ProductId,
                            ProductName = l.ProductName,
                            ProductTypeName = l.ProductTypeName,
                            Quantity = l.Quantity,
                            UnitPrice = l.UnitPrice,
                            LineTotal = l.LineTotal,
                            Notes = l.Notes,
                            ExcludedIngredientIds = l.ExcludedIngredientIds,
                            IsLunchTicketRedeemable = l.IsLunchTicketRedeemable,
                            LunchTicketPackSize = l.LunchTicketPackSize,
                        }).ToList(),
                    }).ToList(),
                };
            })
            .OrderBy(t => t.TableCode)
            .ToList();
    }

    public Task<CheckoutTotalsDto> PreviewCheckoutAsync(
        CheckoutPreviewDto dto,
        CancellationToken cancellationToken = default) =>
        BuildCheckoutTotalsAsync(dto, cancellationToken);

    public async Task<BillDto> FinalizeCheckoutAsync(
        FinalizeCheckoutDto dto,
        CancellationToken cancellationToken = default)
    {
        if (dto.Payments.Count == 0)
            throw new InvalidOperationException("Add at least one payment.");

        var (totals, orders) = await LoadCheckoutContextAsync(dto, cancellationToken);
        var settings = await GetOrCreateSettingsAsync(cancellationToken);

        if (!settings.RappiPaymentsEnabled && dto.Payments.Any(p => p.Method == PaymentMethod.Rappi))
            throw new InvalidOperationException("Este local no tiene pagos Rappi habilitados.");

        var checkoutCustomerId = dto.CustomerId;
        var deliveryCustomerIds = orders
            .Where(o => o.IsDelivery && o.CustomerId is not null)
            .Select(o => o.CustomerId!.Value)
            .Distinct()
            .ToList();
        if (checkoutCustomerId is null && deliveryCustomerIds.Count == 1)
            checkoutCustomerId = deliveryCustomerIds[0];

        var productFlags = await LoadProductLunchTicketFlagsAsync(totals.Lines.Select(l => l.ProductId), cancellationToken);
        var isTiqueteraCheckout = LunchTicketCheckoutRules.UsesTiquetera(
            dto.Payments.Select(p => new LunchTicketCheckoutRules.PaymentLine(p.Method, p.Amount)));

        var remainingTickets = 0;
        if (isTiqueteraCheckout && checkoutCustomerId is { } ticketCustomerId)
            remainingTickets = await _lunchTickets.GetRemainingTicketsAsync(ticketCustomerId, cancellationToken);

        LunchTicketCheckoutRules.ValidatePayments(
            settings.TiqueterasEnabled,
            dto.Payments.Select(p => new LunchTicketCheckoutRules.PaymentLine(p.Method, p.Amount)).ToList(),
            totals.Lines.Select(l => new LunchTicketCheckoutRules.CheckoutLine(
                l.ProductId,
                l.ProductName,
                l.Quantity,
                productFlags.GetValueOrDefault(l.ProductId)?.IsLunchTicketRedeemable ?? false)).ToList(),
            checkoutCustomerId,
            remainingTickets);

        if (isTiqueteraCheckout)
        {
            // Revenue already recognized when the pack was sold — bill lunch lines at $0.
            totals = ZeroTotalsForTiqueteraRedemption(totals);
        }

        var paymentSum = dto.Payments.Sum(p => p.Amount);
        var roundedPaymentSum = decimal.Round(paymentSum, 2, MidpointRounding.AwayFromZero);
        var roundedTotalDue = decimal.Round(totals.TotalDue, 2, MidpointRounding.AwayFromZero);
        if (roundedPaymentSum < roundedTotalDue)
            throw new InvalidOperationException(
                $"Payments ({paymentSum:N2}) do not cover the total due ({totals.TotalDue:N2}).");
        if (roundedPaymentSum > roundedTotalDue)
            throw new InvalidOperationException(
                $"Payments ({paymentSum:N2}) exceed the total due ({totals.TotalDue:N2}). Adjust amounts or add a tip instead.");

        var (shiftId, processedByUserId) = await _cashierShifts.RequireOpenShiftAsync(cancellationToken);
        var cashierName = await ResolveCashierDisplayNameAsync(processedByUserId, cancellationToken);

        var customer = await ResolveCustomerAsync(checkoutCustomerId, cancellationToken);
        EnsureCustomerForLunchTicketPackSale(customer, totals.Lines, productFlags);

        if (isTiqueteraCheckout)
        {
            var ticketsNeeded = LunchTicketCheckoutRules.TicketsRequired(
                totals.Lines.Select(l => new LunchTicketCheckoutRules.CheckoutLine(
                    l.ProductId,
                    l.ProductName,
                    l.Quantity,
                    true)));
            await _lunchTickets.RedeemAsync(customer.Id, ticketsNeeded, cancellationToken);
        }

        var now = DateTime.UtcNow;
        var billId = Guid.NewGuid();
        var invoiceId = Guid.NewGuid();
        var billNumber = await GenerateBillNumberAsync(cancellationToken);
        var dianConsecutive = await AllocateDianConsecutiveAsync(settings, cancellationToken);
        var invoiceNumber = BillCheckoutCalculator.FormatInvoiceDisplayNumber(
            settings.InvoiceNumberPrefix,
            dianConsecutive);

        var tableCodes = await ResolveTableCodesSnapshotAsync(orders, cancellationToken);
        var orderNumbers = string.Join(", ", orders.Select(o => o.Number).Distinct());

        var bill = new Bill
        {
            Id = billId,
            CustomerId = customer.Id,
            Number = billNumber,
            Status = BillStatus.Paid,
            Subtotal = totals.Subtotal,
            DiscountAmount = totals.DiscountAmount,
            DiscountPercent = totals.DiscountPercent,
            TipAmount = totals.TipAmount,
            TaxAmount = totals.ImpoconsumoAmount,
            Total = totals.TotalDue,
            IssuedAtUtc = now,
            PaidAtUtc = now,
            CashierShiftId = shiftId,
            ProcessedByUserId = processedByUserId,
            DianConsecutiveNumber = dianConsecutive,
            ProcessedByDisplayName = cashierName,
            TableCodesSnapshot = tableCodes,
            OrderNumbersSnapshot = orderNumbers,
        };

        await _db.Bills.AddAsync(bill, cancellationToken);

        var lineUnitCosts = await SalesOrderLineCostSnapshot.ApplyToOrdersAsync(_db, orders, cancellationToken);

        foreach (var line in totals.Lines)
        {
            decimal? unitCostPrice = lineUnitCosts.TryGetValue(line.LineId, out var cost) ? cost : null;
            await _db.BillLines.AddAsync(
                new BillLine
                {
                    Id = Guid.NewGuid(),
                    BillId = billId,
                    SalesOrderLineId = line.LineId,
                    ProductId = line.ProductId,
                    ProductName = line.ProductName,
                    ProductTypeName = line.ProductTypeName,
                    Quantity = line.Quantity,
                    UnitPrice = line.UnitPrice,
                    LineTotal = line.LineTotal,
                    UnitCostPrice = unitCostPrice,
                    ImpoconsumoAmount = BillCheckoutCalculator.AllocateLineImpoconsumo(
                        line.LineTotal,
                        totals.Subtotal,
                        totals.ImpoconsumoAmount),
                    Notes = line.Notes,
                },
                cancellationToken);
        }

        foreach (var line in totals.Lines)
        {
            var flags = productFlags.GetValueOrDefault(line.ProductId);
            if (flags?.LunchTicketPackSize is not { } packSize || packSize <= 0)
                continue;
            if (!settings.TiqueterasEnabled)
                throw new InvalidOperationException("Este local no tiene tiqueteras habilitadas.");

            await _lunchTickets.CreateFromPackSaleAsync(
                customer.Id,
                billId,
                line.ProductId,
                packSize,
                line.Quantity,
                line.UnitPrice,
                cancellationToken);
        }

        foreach (var order in orders)
        {
            await _db.BillSalesOrders.AddAsync(
                new BillSalesOrder { BillId = billId, SalesOrderId = order.Id },
                cancellationToken);

            order.Status = SalesOrderStatus.Paid;
            order.ClosedAtUtc = now;
            _db.SalesOrders.Update(order);

            await DeductInventoryForOrderAsync(order, cancellationToken);
            await ReleaseTableIfIdleAsync(order.DiningTableId, order.Id, cancellationToken);
        }

        var invoice = new Invoice
        {
            Id = invoiceId,
            BillId = billId,
            CustomerId = customer.Id,
            Number = invoiceNumber,
            Status = InvoiceStatus.Paid,
            Subtotal = totals.Subtotal,
            TaxAmount = totals.TaxAmount,
            Total = totals.TotalDue,
            IssuedAtUtc = now,
        };
        await _db.Invoices.AddAsync(invoice, cancellationToken);

        foreach (var paymentDto in dto.Payments)
        {
            await _db.Payments.AddAsync(
                new Payment
                {
                    Id = Guid.NewGuid(),
                    BillId = billId,
                    InvoiceId = invoiceId,
                    Amount = paymentDto.Amount,
                    Method = paymentDto.Method,
                    Status = PaymentStatus.Completed,
                    ExternalReference = paymentDto.ExternalReference?.Trim(),
                    PaidAtUtc = now,
                    CashierShiftId = shiftId,
                    ProcessedByUserId = processedByUserId,
                },
                cancellationToken);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await NotifyFreedTablesAsync(orders, cancellationToken);
        await DispatchPaidCounterOrdersToKitchenAsync(orders, cancellationToken);

        // Checkout is already committed. Receipt PDF/XML must not roll back payment if generation fails.
        SalesReceiptModel? receiptModel = null;
        string? receiptPdfPath = null;
        string? receiptXmlPath = null;
        try
        {
            receiptModel = await _salesReceipts.BuildModelAsync(bill, settings, cancellationToken);
            var receiptFiles = await _salesReceipts.GenerateFilesAsync(receiptModel, cancellationToken);
            receiptPdfPath = receiptFiles.PdfRelativePath;
            receiptXmlPath = receiptFiles.XmlRelativePath;
            bill.ReceiptPdfRelativePath = receiptPdfPath;
            bill.ReceiptXmlRelativePath = receiptXmlPath;
            _db.Bills.Update(bill);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            if (dto.PrintReceipt)
                await EnqueueReceiptPrintAsync(receiptModel, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger?.LogError(
                ex,
                "Receipt generation failed after checkout for bill {BillId} (paper {PaperWidthMm}mm). Payment kept.",
                billId,
                (int)ThermalPaperWidth.Normalize((int)settings.ThermalPaperWidthMm));
        }

        return new BillDto
        {
            Id = billId,
            Number = billNumber,
            Status = BillStatus.Paid,
            CustomerId = customer.Id,
            CustomerName = customer.Name,
            Subtotal = totals.Subtotal,
            DiscountAmount = totals.DiscountAmount,
            DiscountPercent = totals.DiscountPercent,
            TipAmount = totals.TipAmount,
            ImpoconsumoPercent = settings.ImpoconsumoPercent,
            ImpoconsumoAmount = totals.ImpoconsumoAmount,
            TaxAmount = totals.ImpoconsumoAmount,
            Total = totals.TotalDue,
            PaidAtUtc = now,
            InvoiceId = invoiceId,
            InvoiceNumber = invoiceNumber,
            DianConsecutiveNumber = dianConsecutive,
            ReceiptPdfRelativePath = receiptPdfPath,
            ReceiptXmlRelativePath = receiptXmlPath,
            SalesOrderIds = orders.Select(o => o.Id).ToList(),
        };
    }

    public async Task<IReadOnlyList<PaidBillListItemDto>> ListPaidBillsAsync(
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken cancellationToken = default)
    {
        if (endDate < startDate)
            throw new InvalidOperationException("La fecha inicial es posterior a la fecha final.");

        var (startUtc, endExclusiveUtc) = ColombiaTime.ToUtcRange(startDate, endDate);
        var tenantId = ResolveTenantId();

        var rows = await _db.Bills.AsNoTracking()
            .Where(b =>
                b.TenantId == tenantId &&
                (b.Status == BillStatus.Paid || b.Status == BillStatus.Voided) &&
                b.PaidAtUtc != null &&
                b.PaidAtUtc >= startUtc &&
                b.PaidAtUtc < endExclusiveUtc)
            .OrderByDescending(b => b.PaidAtUtc)
            .Select(b => new
            {
                b.Id,
                b.Number,
                InvoiceNumber = b.Invoice != null ? b.Invoice.Number : b.Number,
                b.DianConsecutiveNumber,
                PaidAtUtc = b.PaidAtUtc!.Value,
                b.Total,
                b.TableCodesSnapshot,
                HasReceiptPdf = b.ReceiptPdfRelativePath != null && b.ReceiptPdfRelativePath != "",
                b.Status,
                b.VoidReason,
                Methods = b.Payments
                    .Where(p =>
                        p.Status == PaymentStatus.Completed || p.Status == PaymentStatus.Refunded)
                    .Select(p => p.Method)
                    .ToList(),
            })
            .ToListAsync(cancellationToken);

        return rows
            .Select(r => new PaidBillListItemDto
            {
                Id = r.Id,
                Number = r.Number,
                InvoiceNumber = r.InvoiceNumber,
                DianConsecutiveNumber = r.DianConsecutiveNumber,
                PaidAtUtc = r.PaidAtUtc,
                Total = r.Total,
                TableCodes = r.TableCodesSnapshot,
                HasReceiptPdf = r.HasReceiptPdf,
                Status = r.Status,
                VoidReason = r.VoidReason,
                PaymentMethodsLabel = FormatPaymentMethods(r.Methods),
            })
            .ToList();
    }

    public async Task<PaidBillListItemDto> VoidPaidBillAsync(
        Guid billId,
        VoidPaidBillDto dto,
        CancellationToken cancellationToken = default)
    {
        var tenantId = ResolveTenantId();
        var userId = ResolveUserId();
        var day = await _operationalDay.ResolveAsync(cancellationToken);

        if (day.ClosureStatus == DailyClosureStatus.Closed)
            throw new InvalidOperationException(
                "No se puede anular: el día operativo actual está cerrado.");

        var bill = await _db.Bills
            .Include(b => b.Invoice)
            .Include(b => b.Payments)
            .Include(b => b.CashierShift)
            .Include(b => b.BillOrders)
            .FirstOrDefaultAsync(b => b.Id == billId && b.TenantId == tenantId, cancellationToken)
            ?? throw new InvalidOperationException("Factura no encontrada.");

        if (bill.Status == BillStatus.Voided)
            throw new InvalidOperationException("Esta factura ya está anulada.");

        if (bill.Status != BillStatus.Paid)
            throw new InvalidOperationException("Solo se pueden anular facturas pagadas.");

        var billBusinessDate = await ResolveBillBusinessDateAsync(bill, cancellationToken);
        if (billBusinessDate != day.BusinessDate)
            throw new InvalidOperationException(
                "Solo se pueden anular facturas del día operativo actual.");

        var dayClosed = await _db.DailyClosures.AnyAsync(
            c =>
                c.TenantId == tenantId
                && c.BusinessDate == billBusinessDate
                && c.Status == DailyClosureStatus.Closed,
            cancellationToken);
        if (dayClosed)
            throw new InvalidOperationException(
                "No se puede anular una factura de un día operativo cerrado.");

        var reason = dto.Reason?.Trim();
        if (string.IsNullOrEmpty(reason))
            reason = "Factura anulada por error de cobro.";
        if (reason.Length > 500)
            reason = reason[..500];

        await _lunchTickets.VoidUnusedPackBookletsForBillAsync(bill.Id, cancellationToken);

        if (bill.Payments.Any(p => p.Status == PaymentStatus.Completed && p.Method == PaymentMethod.Tiquetera))
        {
            var ticketsUsed = await CountRedeemableTicketsOnBillAsync(bill.Id, cancellationToken);
            if (ticketsUsed > 0)
                await _lunchTickets.RestoreRedeemedTicketsAsync(bill.CustomerId, ticketsUsed, cancellationToken);
        }

        var orderIds = bill.BillOrders.Select(bo => bo.SalesOrderId).ToList();
        var orders = await _db.SalesOrders
            .Include(o => o.Lines)
            .ThenInclude(l => l.ExcludedIngredients)
            .Where(o => orderIds.Contains(o.Id))
            .ToListAsync(cancellationToken);

        foreach (var order in orders)
        {
            await RestockInventoryForOrderAsync(order, cancellationToken);
            order.Status = SalesOrderStatus.Voided;
            order.VoidedByUserId = userId;
            order.VoidReason = reason;
            _db.SalesOrders.Update(order);
        }

        foreach (var payment in bill.Payments.Where(p => p.Status == PaymentStatus.Completed))
        {
            payment.Status = PaymentStatus.Refunded;
            _db.Payments.Update(payment);
        }

        if (bill.Invoice is not null)
        {
            bill.Invoice.Status = InvoiceStatus.Voided;
            _db.Invoices.Update(bill.Invoice);
        }

        var now = DateTime.UtcNow;
        bill.Status = BillStatus.Voided;
        bill.VoidedAtUtc = now;
        bill.VoidedByUserId = userId;
        bill.VoidReason = reason;
        _db.Bills.Update(bill);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        if (bill.CashierShiftId is { } shiftId)
            await _cashierShifts.RefreshClosedShiftExpectedCashAsync(shiftId, cancellationToken);

        return new PaidBillListItemDto
        {
            Id = bill.Id,
            Number = bill.Number,
            InvoiceNumber = bill.Invoice?.Number ?? bill.Number,
            DianConsecutiveNumber = bill.DianConsecutiveNumber,
            PaidAtUtc = bill.PaidAtUtc ?? bill.IssuedAtUtc,
            Total = bill.Total,
            TableCodes = bill.TableCodesSnapshot,
            HasReceiptPdf = !string.IsNullOrEmpty(bill.ReceiptPdfRelativePath),
            Status = bill.Status,
            VoidReason = bill.VoidReason,
            PaymentMethodsLabel = FormatPaymentMethods(
                bill.Payments.Select(p => p.Method).ToList()),
        };
    }

    private static string FormatPaymentMethods(IReadOnlyList<PaymentMethod> methods)
    {
        if (methods.Count == 0)
            return "—";

        var labels = methods
            .Distinct()
            .OrderBy(m => (int)m)
            .Select(m => m switch
            {
                PaymentMethod.Cash => "Efectivo",
                PaymentMethod.Card => "Tarjeta",
                PaymentMethod.Transfer => "Transferencia",
                PaymentMethod.Tiquetera => "Tiquetera",
                PaymentMethod.Rappi => "Rappi",
                _ => "Otro",
            });
        return string.Join(" + ", labels);
    }

    private async Task<CheckoutTotalsDto> BuildCheckoutTotalsAsync(
        CheckoutPreviewDto dto,
        CancellationToken cancellationToken)
    {
        var (totals, _) = await LoadCheckoutContextAsync(dto, cancellationToken);
        return totals;
    }

    private async Task<(CheckoutTotalsDto Totals, List<SalesOrder> Orders)> LoadCheckoutContextAsync(
        CheckoutPreviewDto dto,
        CancellationToken cancellationToken)
    {
        if (dto.SalesOrderIds.Count == 0)
            throw new InvalidOperationException("Select at least one order.");

        var settings = await GetOrCreateSettingsAsync(cancellationToken);
        var orders = await LoadOpenOrdersQuery()
            .Where(o => dto.SalesOrderIds.Contains(o.Id))
            .ToListAsync(cancellationToken);

        if (orders.Count != dto.SalesOrderIds.Distinct().Count())
            throw new InvalidOperationException("One or more orders are not open or were not found.");

        var stockCheck = await _inventory.CheckOrdersForPaymentFromEntitiesAsync(orders, cancellationToken);
        _inventory.EnsureAvailable(stockCheck);

        var lines = orders.SelectMany(MapOrderLines).ToList();
        var subtotal = lines.Sum(l => l.LineTotal);
        var (discountAmount, discountPercent) = ComputeDiscount(
            subtotal,
            settings.MaxDiscountPercent,
            dto.DiscountPercent,
            dto.DiscountAmount);
        var tip = Math.Max(0, dto.TipAmount);
        var (impoconsumo, totalDue) = BillCheckoutCalculator.ComputeTotals(
            subtotal,
            discountAmount,
            tip,
            settings.ImpoconsumoPercent);
        var discountedGross = Math.Max(0, subtotal - discountAmount);
        var impoconsumoBase =
            settings.ImpoconsumoPercent > 0 && discountedGross > 0
                ? decimal.Round(
                    discountedGross / (1m + (settings.ImpoconsumoPercent / 100m)),
                    2,
                    MidpointRounding.AwayFromZero)
                : discountedGross;

        var totals = new CheckoutTotalsDto
        {
            Subtotal = subtotal,
            DiscountAmount = discountAmount,
            DiscountPercent = discountPercent,
            MaxDiscountPercent = settings.MaxDiscountPercent,
            TipAmount = tip,
            ImpoconsumoPercent = settings.ImpoconsumoPercent,
            ImpoconsumoBase = impoconsumoBase,
            ImpoconsumoAmount = impoconsumo,
            TaxAmount = impoconsumo,
            TotalDue = totalDue,
            Lines = lines,
            CategoryTotals = BillCheckoutCalculator.BuildCategoryTotals(lines),
        };

        return (totals, orders);
    }

    private async Task<int> AllocateDianConsecutiveAsync(
        TenantSettings settings,
        CancellationToken cancellationToken)
    {
        if (settings.DianResolutionFrom <= 0 || settings.DianResolutionTo < settings.DianResolutionFrom)
            throw new InvalidOperationException(
                "Configure el rango de numeración DIAN en Configuración del local (desde / hasta).");

        var maxUsed = await _db.Bills
            .Where(b => b.DianConsecutiveNumber > 0)
            .MaxAsync(b => (int?)b.DianConsecutiveNumber, cancellationToken) ?? 0;

        var next = settings.DianNextConsecutive;
        if (next < settings.DianResolutionFrom)
            next = settings.DianResolutionFrom;
        if (next <= maxUsed)
            next = maxUsed + 1;

        if (next > settings.DianResolutionTo)
            throw new InvalidOperationException(
                $"Se agotó el rango autorizado por la DIAN ({settings.DianResolutionFrom}–{settings.DianResolutionTo}). Actualice la resolución en configuración.");

        settings.DianNextConsecutive = next + 1;
        _db.TenantSettings.Update(settings);
        return next;
    }

    private async Task<string?> ResolveCashierDisplayNameAsync(
        Guid? userId,
        CancellationToken cancellationToken)
    {
        if (userId is null)
            return null;

        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null)
            return null;

        return string.IsNullOrWhiteSpace(user.DisplayName) ? user.Email : user.DisplayName.Trim();
    }

    internal static (decimal Amount, decimal? Percent) ComputeDiscount(
        decimal subtotal,
        decimal maxDiscountPercent,
        decimal? requestedPercent,
        decimal? requestedAmount)
    {
        if (subtotal <= 0)
            return (0, null);

        var maxAllowed = decimal.Round(
            subtotal * (maxDiscountPercent / 100m),
            2,
            MidpointRounding.AwayFromZero);

        if (requestedPercent is > 0)
        {
            if (requestedPercent > maxDiscountPercent)
                throw new InvalidOperationException(
                    $"Discount percent cannot exceed {maxDiscountPercent:N2}%.");

            var amount = decimal.Round(
                subtotal * (requestedPercent.Value / 100m),
                2,
                MidpointRounding.AwayFromZero);
            return (amount, requestedPercent);
        }

        if (requestedAmount is > 0)
        {
            if (requestedAmount > maxAllowed)
                throw new InvalidOperationException(
                    $"Discount cannot exceed {maxAllowed:N2} ({maxDiscountPercent:N2}% of subtotal).");

            var impliedPercent = decimal.Round(requestedAmount.Value / subtotal * 100m, 2, MidpointRounding.AwayFromZero);
            return (requestedAmount.Value, impliedPercent);
        }

        return (0, null);
    }

    private async Task DeductInventoryForOrderAsync(SalesOrder order, CancellationToken cancellationToken)
    {
        await ApplyInventoryDeltaForOrderAsync(order, restock: false, cancellationToken);
    }

    private async Task RestockInventoryForOrderAsync(SalesOrder order, CancellationToken cancellationToken)
    {
        await ApplyInventoryDeltaForOrderAsync(order, restock: true, cancellationToken);
    }

    private async Task ApplyInventoryDeltaForOrderAsync(
        SalesOrder order,
        bool restock,
        CancellationToken cancellationToken)
    {
        var mode = await StockControlHelper.GetModeAsync(_db, cancellationToken);
        if (mode == StockControlMode.None)
            return;

        var distinctLines = order.Lines
            .GroupBy(l => l.Id)
            .Select(g => g.First())
            .Where(l => l.Quantity > 0)
            .ToList();

        if (mode == StockControlMode.ProductUnits)
        {
            await ApplyProductUnitsDeltaAsync(distinctLines, restock, cancellationToken);
            return;
        }

        var requirements = new Dictionary<Guid, decimal>();
        var specs = await ExpandChoiceSpecsAsync(
            distinctLines
                .Select(l => (l.Id, l.ProductId, l.Quantity, l.ExcludedIngredients.Select(e => e.IngredientId).ToHashSet()))
                .ToList(),
            cancellationToken);

        await ProductInventoryExpansion.AddIngredientDemandAsync(_db, requirements, specs, cancellationToken);

        if (requirements.Count == 0)
            return;

        var ingredientIds = requirements.Keys.ToList();
        var ingredients = await _db.Ingredients
            .Where(i => ingredientIds.Contains(i.Id) && i.IsActive)
            .ToDictionaryAsync(i => i.Id, cancellationToken);

        foreach (var (ingredientId, qty) in requirements)
        {
            if (!ingredients.TryGetValue(ingredientId, out var ingredient))
                continue;

            ingredient.StockQuantity = restock
                ? InventoryCosting.AddStock(ingredient.StockQuantity, qty)
                : InventoryCosting.SubtractStock(ingredient.StockQuantity, qty);
            _db.Ingredients.Update(ingredient);
        }
    }

    private async Task ApplyProductUnitsDeltaAsync(
        IReadOnlyList<SalesOrderLine> distinctLines,
        bool restock,
        CancellationToken cancellationToken)
    {
        var requirements = new Dictionary<Guid, decimal>();
        var expanded = await ExpandChoiceSpecsAsync(
            distinctLines
                .Select(l => (l.Id, l.ProductId, l.Quantity, new HashSet<Guid>()))
                .ToList(),
            cancellationToken);
        var specs = expanded.Select(l => (l.ProductId, l.Quantity)).ToList();
        await ProductInventoryExpansion.AddProductUnitDemandAsync(_db, requirements, specs, cancellationToken);

        if (requirements.Count == 0)
            return;

        var productIds = requirements.Keys.ToList();
        var products = await _db.Products
            .Where(p => productIds.Contains(p.Id) && p.IsActive)
            .ToDictionaryAsync(p => p.Id, cancellationToken);

        foreach (var (productId, qty) in requirements)
        {
            if (!products.TryGetValue(productId, out var product))
                continue;

            product.StockQuantity = restock
                ? InventoryCosting.AddStock(product.StockQuantity, qty)
                : InventoryCosting.SubtractStock(product.StockQuantity, qty);
            _db.Products.Update(product);
        }
    }

    private async Task<DateOnly> ResolveBillBusinessDateAsync(Bill bill, CancellationToken cancellationToken)
    {
        if (bill.CashierShift is not null)
            return bill.CashierShift.BusinessDate;

        if (bill.CashierShiftId is { } shiftId)
        {
            var shiftDate = await _db.CashierShifts.AsNoTracking()
                .Where(s => s.Id == shiftId)
                .Select(s => (DateOnly?)s.BusinessDate)
                .FirstOrDefaultAsync(cancellationToken);
            if (shiftDate is not null)
                return shiftDate.Value;
        }

        if (bill.PaidAtUtc is { } paidAt)
            return ColombiaTime.CalendarDate(paidAt);

        throw new InvalidOperationException("La factura no tiene fecha de pago ni turno asociado.");
    }

    private async Task<int> CountRedeemableTicketsOnBillAsync(Guid billId, CancellationToken cancellationToken)
    {
        var lines = await _db.BillLines.AsNoTracking()
            .Where(l => l.BillId == billId)
            .Select(l => new { l.ProductId, l.Quantity })
            .ToListAsync(cancellationToken);
        if (lines.Count == 0)
            return 0;

        var productIds = lines.Select(l => l.ProductId).Distinct().ToList();
        var redeemable = await _db.Products.AsNoTracking()
            .Where(p => productIds.Contains(p.Id) && p.IsLunchTicketRedeemable)
            .Select(p => p.Id)
            .ToListAsync(cancellationToken);
        var redeemableSet = redeemable.ToHashSet();

        return (int)Math.Round(
            lines.Where(l => redeemableSet.Contains(l.ProductId)).Sum(l => l.Quantity),
            MidpointRounding.AwayFromZero);
    }

    private async Task<List<(Guid ProductId, decimal Quantity, HashSet<Guid> Excluded)>> ExpandChoiceSpecsAsync(
        IReadOnlyList<(Guid LineId, Guid ProductId, decimal Quantity, HashSet<Guid> Excluded)> lines,
        CancellationToken cancellationToken)
    {
        if (lines.Count == 0)
            return [];

        var lineIds = lines.Select(l => l.LineId).ToList();
        var picks = await _db.SalesOrderLineChoices.AsNoTracking()
            .Where(c => lineIds.Contains(c.SalesOrderLineId))
            .Select(c => new { c.SalesOrderLineId, c.ProductId })
            .ToListAsync(cancellationToken);
        var byLine = picks
            .GroupBy(c => c.SalesOrderLineId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.ProductId).ToList());

        var specs = new List<(Guid ProductId, decimal Quantity, HashSet<Guid> Excluded)>();
        foreach (var line in lines)
        {
            if (byLine.TryGetValue(line.LineId, out var chosen) && chosen.Count > 0)
            {
                foreach (var productId in chosen)
                    specs.Add((productId, line.Quantity, []));
                continue;
            }

            specs.Add((line.ProductId, line.Quantity, line.Excluded));
        }

        return specs;
    }

    private async Task EnqueueReceiptPrintAsync(
        SalesReceiptModel receipt,
        CancellationToken cancellationToken)
    {
        if (_printJobs is null)
            return;

        try
        {
            var xml = Encoding.UTF8.GetString(SalesReceiptXmlBuilder.BuildXml(receipt));
            await _printJobs.EnqueueAsync(
                PrintJobKinds.Receipt,
                PrintJobFormats.SalesReceiptXml,
                xml,
                cancellationToken);
        }
        catch (Exception)
        {
            // The bill is already stored. A print queue failure must not undo it.
        }
    }

    private async Task DispatchPaidCounterOrdersToKitchenAsync(
        IReadOnlyList<SalesOrder> orders,
        CancellationToken cancellationToken)
    {
        if (_salesOrders is null)
            return;

        var counterOrderIds = orders
            .Where(order => order.IsCounterPickup)
            .Select(order => order.Id)
            .ToList();
        if (counterOrderIds.Count == 0)
            return;

        try
        {
            await _salesOrders.DispatchPaidCounterOrdersToKitchenAsync(counterOrderIds, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Counter orders stayed paid, but the kitchen send failed.");
        }
    }

    private async Task NotifyFreedTablesAsync(
        IReadOnlyList<SalesOrder> orders,
        CancellationToken cancellationToken)
    {
        if (_salePublisher is null || _tenantContext.TenantId is not Guid tenantId)
            return;

        var tableIds = orders
            .Where(order => order.DiningTableId.HasValue)
            .Select(order => order.DiningTableId!.Value)
            .Distinct()
            .ToList();
        if (tableIds.Count == 0)
            return;

        var stillOpen = await _db.SalesOrders.AsNoTracking()
            .Where(order =>
                order.DiningTableId != null &&
                tableIds.Contains(order.DiningTableId.Value) &&
                (order.Status == SalesOrderStatus.Draft || order.Status == SalesOrderStatus.Open))
            .Select(order => order.DiningTableId!.Value)
            .Distinct()
            .ToListAsync(cancellationToken);
        var freed = tableIds.Where(id => !stillOpen.Contains(id)).ToList();
        if (freed.Count == 0)
            return;

        try
        {
            await _salePublisher.PublishTablesAvailableAsync(tenantId, freed, cancellationToken);
        }
        catch (Exception)
        {
            // The bill is already stored. Notifying a tablet must not fail the checkout.
        }
    }

    private async Task ReleaseTableIfIdleAsync(
        Guid? diningTableId,
        Guid paidOrderId,
        CancellationToken cancellationToken)
    {
        if (diningTableId is null)
            return;

        var hasOtherActive = await _db.SalesOrders.AnyAsync(
            o =>
                o.DiningTableId == diningTableId &&
                o.Id != paidOrderId &&
                (o.Status == SalesOrderStatus.Draft || o.Status == SalesOrderStatus.Open),
            cancellationToken);

        if (hasOtherActive)
            return;

        var table = await _db.DiningTables.FirstOrDefaultAsync(t => t.Id == diningTableId, cancellationToken);
        if (table is null || !table.IsActive)
            return;

        if (table.Status == ETableStatus.Busy)
        {
            TableStatusTransitions.EnsureCanTransition(table.Status, ETableStatus.Available);
            table.Status = ETableStatus.Available;
            _db.DiningTables.Update(table);
        }
    }

    private async Task<Customer> ResolveCustomerAsync(Guid? customerId, CancellationToken cancellationToken)
    {
        if (customerId is { } id)
        {
            var customer = await _db.Customers.FirstOrDefaultAsync(
                c => c.Id == id && c.IsActive,
                cancellationToken);
            if (customer is null)
                throw new InvalidOperationException("Customer was not found or is inactive.");
            return customer;
        }

        return await GetOrCreateDefaultCustomerAsync(cancellationToken);
    }

    private async Task<Customer> GetOrCreateDefaultCustomerAsync(CancellationToken cancellationToken)
    {
        var existing = await _db.Customers.FirstOrDefaultAsync(
            c => c.TaxId == DefaultCustomerTaxId && c.IsActive,
            cancellationToken);

        if (existing is not null)
            return existing;

        var customer = new Customer
        {
            Id = Guid.NewGuid(),
            Name = DefaultCustomerName,
            TaxId = DefaultCustomerTaxId,
            IsActive = true,
        };
        await _db.Customers.AddAsync(customer, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        return customer;
    }

    private async Task<TenantSettings> GetOrCreateSettingsAsync(CancellationToken cancellationToken)
    {
        var tenantId = ResolveTenantId();
        var settings = await _db.TenantSettings.FirstOrDefaultAsync(s => s.TenantId == tenantId, cancellationToken);
        if (settings is not null)
            return settings;

        settings = new TenantSettings
        {
            TenantId = tenantId,
            MaxDiscountPercent = 10m,
            OperationalDayCutoffHour = 4,
        };
        await _db.TenantSettings.AddAsync(settings, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        return settings;
    }

    private async Task<string?> ResolveTableCodesSnapshotAsync(
        IReadOnlyList<SalesOrder> orders,
        CancellationToken cancellationToken)
    {
        var fromNav = orders
            .Select(o => o.IsCounterPickup ? "Mostrador" : o.IsDelivery ? "Domicilio" : o.DiningTable?.Code)
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (fromNav.Count > 0)
            return string.Join(", ", fromNav);

        var tableIds = orders
            .Select(o => o.DiningTableId)
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .Distinct()
            .ToList();

        if (tableIds.Count == 0)
            return null;

        var codes = await _db.DiningTables.AsNoTracking()
            .Where(t => tableIds.Contains(t.Id))
            .Select(t => t.Code)
            .Where(c => c != null && c != "")
            .Distinct()
            .ToListAsync(cancellationToken);

        return codes.Count == 0 ? null : string.Join(", ", codes);
    }

    private IQueryable<SalesOrder> LoadOpenOrdersReadQuery() =>
        _db.SalesOrders
            .AsNoTracking()
            .AsSplitQuery()
            .Include(o => o.DiningTable)
            .Include(o => o.Lines)
            .ThenInclude(l => l.Product)
            .ThenInclude(p => p.ProductType)
            .Where(o =>
                o.Lines.Any(l => l.Quantity > 0) &&
                (o.Status == SalesOrderStatus.Open ||
                 (o.IsCounterPickup && o.Status == SalesOrderStatus.Draft)));

    private IQueryable<SalesOrder> LoadOpenOrdersQuery() =>
        _db.SalesOrders
            .AsSplitQuery()
            .Include(o => o.DiningTable)
            .Include(o => o.Lines)
            .ThenInclude(l => l.Product)
            .ThenInclude(p => p.ProductType)
            .Include(o => o.Lines)
            .ThenInclude(l => l.ExcludedIngredients)
            .Where(o =>
                o.Lines.Any(l => l.Quantity > 0) &&
                (o.Status == SalesOrderStatus.Open ||
                 (o.IsCounterPickup && o.Status == SalesOrderStatus.Draft)));

    private static PayableOrderDto MapPayableOrder(SalesOrder order)
    {
        var lines = order.Lines.GroupBy(l => l.Id).Select(g => g.First()).Where(l => l.Quantity > 0).ToList();
        return new PayableOrderDto
        {
            OrderId = order.Id,
            OrderNumber = order.Number,
            Total = lines.Sum(l => l.LineTotal),
            Lines = lines.Select(l => new PayableOrderLineDto
            {
                LineId = l.Id,
                OrderId = order.Id,
                OrderNumber = order.Number,
                TableCode = order.IsCounterPickup ? "Mostrador" : order.DiningTable?.Code,
                ProductId = l.ProductId,
                ProductName = l.Product.Name,
                ProductTypeName = l.Product.ProductType?.Name ?? "Otros",
                Quantity = l.Quantity,
                UnitPrice = l.UnitPrice,
                LineTotal = l.LineTotal,
                Notes = l.Notes,
                ExcludedIngredientIds = l.ExcludedIngredients.Select(e => e.IngredientId).ToList(),
                IsLunchTicketRedeemable = l.Product.IsLunchTicketRedeemable,
                LunchTicketPackSize = l.Product.LunchTicketPackSize,
            }).ToList(),
        };
    }

    private static IEnumerable<PayableOrderLineDto> MapOrderLines(SalesOrder order) =>
        order.Lines
            .GroupBy(l => l.Id)
            .Select(g => g.First())
            .Where(l => l.Quantity > 0)
            .Select(l => new PayableOrderLineDto
            {
                LineId = l.Id,
                OrderId = order.Id,
                OrderNumber = order.Number,
                TableCode = order.IsCounterPickup ? "Mostrador" : order.DiningTable?.Code,
                ProductId = l.ProductId,
                ProductName = l.Product.Name,
                ProductTypeName = l.Product.ProductType?.Name ?? "Otros",
                Quantity = l.Quantity,
                UnitPrice = l.UnitPrice,
                LineTotal = l.LineTotal,
                Notes = l.Notes,
                ExcludedIngredientIds = l.ExcludedIngredients.Select(e => e.IngredientId).ToList(),
                IsLunchTicketRedeemable = l.Product.IsLunchTicketRedeemable,
                LunchTicketPackSize = l.Product.LunchTicketPackSize,
            });

    private async Task<Dictionary<Guid, ProductLunchTicketFlags>> LoadProductLunchTicketFlagsAsync(
        IEnumerable<Guid> productIds,
        CancellationToken cancellationToken)
    {
        var ids = productIds.Distinct().ToList();
        if (ids.Count == 0)
            return new Dictionary<Guid, ProductLunchTicketFlags>();

        return await _db.Products.AsNoTracking()
            .Where(p => ids.Contains(p.Id))
            .ToDictionaryAsync(
                p => p.Id,
                p => new ProductLunchTicketFlags(p.LunchTicketPackSize, p.IsLunchTicketRedeemable),
                cancellationToken);
    }

    private static CheckoutTotalsDto ZeroTotalsForTiqueteraRedemption(CheckoutTotalsDto totals)
    {
        var zeroLines = totals.Lines
            .Select(l => new PayableOrderLineDto
            {
                LineId = l.LineId,
                OrderId = l.OrderId,
                OrderNumber = l.OrderNumber,
                TableCode = l.TableCode,
                ProductId = l.ProductId,
                ProductName = l.ProductName,
                ProductTypeName = l.ProductTypeName,
                Quantity = l.Quantity,
                UnitPrice = 0m,
                LineTotal = 0m,
                Notes = l.Notes,
                ExcludedIngredientIds = l.ExcludedIngredientIds,
                IsLunchTicketRedeemable = l.IsLunchTicketRedeemable,
                LunchTicketPackSize = l.LunchTicketPackSize,
            })
            .ToList();

        return new CheckoutTotalsDto
        {
            Subtotal = 0m,
            DiscountAmount = 0m,
            DiscountPercent = null,
            MaxDiscountPercent = totals.MaxDiscountPercent,
            TipAmount = 0m,
            ImpoconsumoPercent = totals.ImpoconsumoPercent,
            ImpoconsumoBase = 0m,
            ImpoconsumoAmount = 0m,
            TaxAmount = 0m,
            TotalDue = 0m,
            Lines = zeroLines,
            CategoryTotals = BillCheckoutCalculator.BuildCategoryTotals(zeroLines),
        };
    }

    private static void EnsureCustomerForLunchTicketPackSale(
        Customer customer,
        IReadOnlyList<PayableOrderLineDto> lines,
        IReadOnlyDictionary<Guid, ProductLunchTicketFlags> productFlags)
    {
        var sellsPack = lines.Any(l => productFlags.GetValueOrDefault(l.ProductId)?.LunchTicketPackSize > 0);
        if (!sellsPack)
            return;

        if (string.Equals(customer.TaxId, DefaultCustomerTaxId, StringComparison.Ordinal)
            || string.Equals(customer.Name, DefaultCustomerName, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Para vender una tiquetera debes seleccionar el cliente dueño del paquete.");
        }
    }

    private sealed record ProductLunchTicketFlags(int? LunchTicketPackSize, bool IsLunchTicketRedeemable);

    private async Task<string> GenerateBillNumberAsync(CancellationToken cancellationToken)
    {
        var tenantId = ResolveTenantId();
        var dayPrefix = $"BILL-{ColombiaTime.NowStamp("yyyyMMdd")}-";
        var latestNumber = await _db.Bills
            .AsNoTracking()
            .Where(b => b.TenantId == tenantId && b.Number.StartsWith(dayPrefix))
            .OrderByDescending(b => b.Number)
            .Select(b => b.Number)
            .FirstOrDefaultAsync(cancellationToken);

        var next = 1;
        if (latestNumber is not null
            && latestNumber.Length > dayPrefix.Length
            && int.TryParse(latestNumber[dayPrefix.Length..], out var parsed))
        {
            next = parsed + 1;
        }

        return $"{dayPrefix}{next:D4}";
    }

    private Guid ResolveTenantId()
    {
        if (_tenantContext.TenantId is { } tenantId && tenantId != Guid.Empty)
            return tenantId;
        throw new InvalidOperationException("Tenant context is not available.");
    }

    private Guid ResolveUserId()
    {
        if (_tenantContext.UserId is { } userId && userId != Guid.Empty)
            return userId;
        throw new InvalidOperationException("User context is not available.");
    }
}

using AutoMapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using Restaurant.Application.Common;
using Restaurant.Application.Common.Interfaces;
using Restaurant.Application.Features.Crm.Customers;
using Restaurant.Application.Features.Sales.SalesOrders;
using Restaurant.Domain.Entities;
using Restaurant.Domain.Enums;
using Restaurant.Application.Features.Sales.KitchenTickets;
using Restaurant.Infrastructure.Common;
using Restaurant.Infrastructure.KitchenTickets;
using Restaurant.Infrastructure.Persistence;

namespace Restaurant.Infrastructure.Services;

public sealed class SalesOrderService : ISalesOrderService
{
    private readonly IRepository<SalesOrder> _orders;
    private readonly IRepository<SalesOrderLine> _lines;
    private readonly IRepository<SalesOrderLineExcludedIngredient> _excluded;
    private readonly IRepository<DiningTable> _tables;
    private readonly IRepository<Product> _products;
    private readonly IRepository<ProductIngredient> _productIngredients;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;
    private readonly IInventoryAvailabilityService _inventory;
    private readonly IKitchenTicketService _kitchenTickets;
    private readonly IKitchenPrinterService _kitchenPrinters;
    private readonly IOperationalBusinessDayService _operationalDay;
    private readonly ICurrentTenantContext _tenantContext;
    private readonly ApplicationDbContext _db;
    private readonly ICustomerService _customers;
    private readonly IMobileSalePublisher? _salePublisher;
    private readonly IPrintJobQueue? _printJobs;
    private readonly ICounterReadyNotifier? _counterNotifier;
    private readonly ILogger<SalesOrderService>? _logger;

    public SalesOrderService(
        IRepository<SalesOrder> orders,
        IRepository<SalesOrderLine> lines,
        IRepository<SalesOrderLineExcludedIngredient> excluded,
        IRepository<DiningTable> tables,
        IRepository<Product> products,
        IRepository<ProductIngredient> productIngredients,
        IUnitOfWork unitOfWork,
        IMapper mapper,
        IInventoryAvailabilityService inventory,
        IKitchenTicketService kitchenTickets,
        IKitchenPrinterService kitchenPrinters,
        IOperationalBusinessDayService operationalDay,
        ICurrentTenantContext tenantContext,
        ApplicationDbContext db,
        ICustomerService customers,
        IMobileSalePublisher? salePublisher = null,
        IPrintJobQueue? printJobs = null,
        ICounterReadyNotifier? counterNotifier = null,
        ILogger<SalesOrderService>? logger = null)
    {
        _orders = orders;
        _lines = lines;
        _excluded = excluded;
        _tables = tables;
        _products = products;
        _productIngredients = productIngredients;
        _unitOfWork = unitOfWork;
        _mapper = mapper;
        _inventory = inventory;
        _kitchenTickets = kitchenTickets;
        _kitchenPrinters = kitchenPrinters;
        _operationalDay = operationalDay;
        _tenantContext = tenantContext;
        _db = db;
        _customers = customers;
        _salePublisher = salePublisher;
        _printJobs = printJobs;
        _counterNotifier = counterNotifier;
        _logger = logger;
    }

    public async Task<IReadOnlyList<TableServiceSummaryDto>> ListTableSummariesAsync(
        CancellationToken cancellationToken = default)
    {
        var tables = await _tables.Query()
            .AsNoTracking()
            .Where(t => t.IsActive)
            .OrderBy(t => t.Zone)
            .ThenBy(t => t.Code)
            .ToListAsync(cancellationToken);

        var openOrders = await _orders.Query()
            .AsNoTracking()
            .Where(o => o.DiningTableId != null &&
                        (o.Status == SalesOrderStatus.Draft || o.Status == SalesOrderStatus.Open))
            .Select(o => new
            {
                o.Id,
                o.DiningTableId,
                o.Number,
                o.Status,
                o.OpenedAtUtc,
                o.Total,
                o.OpenedAtUtc,
                o.IsDelivery,
                o.DeliveryCustomerName,
                o.DeliveryAddress,
            })
            .ToListAsync(cancellationToken);

        var orderIds = openOrders.Select(o => o.Id).ToList();
        var pendingCountByOrder = orderIds.Count == 0
            ? new Dictionary<Guid, int>()
            : await _lines.Query()
                .AsNoTracking()
                .Where(l => orderIds.Contains(l.SalesOrderId) &&
                            l.SentToKitchenAtUtc == null &&
                            l.Quantity > 0)
                .GroupBy(l => l.SalesOrderId)
                .Select(g => new { OrderId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.OrderId, x => x.Count, cancellationToken);

        var orderByTable = openOrders
            .Where(o => o.DiningTableId.HasValue)
            .GroupBy(o => o.DiningTableId!.Value)
            .ToDictionary(
                g => g.Key,
                g => g.OrderByDescending(o => o.Status)
                    .ThenByDescending(o => o.OpenedAtUtc)
                    .First());
                g =>
                {
                    var ordered = g.OrderBy(o => o.OpenedAtUtc).ThenBy(o => o.Id).ToList();
                    if (ordered.Count > 1)
                    {
                        _logger?.LogWarning(
                            "Table {TableId} has {OpenOrderCount} open orders ({OrderIds}). Using {KeptOrderId} for the floor summary.",
                            g.Key,
                            ordered.Count,
                            string.Join(", ", ordered.Select(o => o.Id)),
                            ordered[0].Id);
                    }

                    return ordered[0];
                });

        return tables
            .Select(t =>
            {
                orderByTable.TryGetValue(t.Id, out var order);
                var pendingKitchen = order is not null && pendingCountByOrder.TryGetValue(order.Id, out var c)
                    ? c
                    : 0;
                return new TableServiceSummaryDto
                {
                    TableId = t.Id,
                    Code = t.Code,
                    Zone = t.Zone,
                    Status = t.Status,
                    Capacity = t.Capacity,
                    LayoutX = t.LayoutX,
                    LayoutY = t.LayoutY,
                    OpenOrderId = order?.Id,
                    OpenOrderNumber = order?.Number,
                    OpenOrderTotal = order?.Total,
                    OpenOrderPendingKitchenLineCount = pendingKitchen,
                    IsDeliverySlot = t.IsDeliverySlot,
                    IsDeliveryOrder = order?.IsDelivery ?? false,
                    DeliveryCustomerName = order?.DeliveryCustomerName,
                    DeliveryAddress = order?.DeliveryAddress,
                };
            })
            .ToList();
    }

    public async Task<SalesOrderDto?> GetOpenByTableIdAsync(Guid tableId, CancellationToken cancellationToken = default)
    {
        var openOrderId = await FindOpenOrderIdForTableAsync(tableId, cancellationToken);
        return openOrderId is { } id
            ? await GetByIdAsync(id, cancellationToken)
            : null;
    }

    public Task<SalesOrderDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        LoadOrderDtoAsync(o => o.Id == id, cancellationToken);

    public async Task<SalesOrderDto> StartOrderForTableAsync(Guid tableId, CancellationToken cancellationToken = default)
    {
        await EnsureSalonOperationsAllowedAsync(cancellationToken);
        await EnsureTableServiceTenantAsync(cancellationToken);

        try
        {
            return await ExecuteInTransactionAsync(
                ct => StartOrderForTableCoreAsync(tableId, ct),
                cancellationToken);
        }
        catch (DbUpdateException ex) when (IsOpenDiningTableUniqueViolation(ex))
        {
            // PostgreSQL aborts the transaction on unique violation, so the
            // existing open order is loaded only after the rollback.
            _db.ChangeTracker.Clear();
            var racedOrderId = await FindOpenOrderIdForTableAsync(tableId, cancellationToken);
            if (racedOrderId is { } existingId)
                return (await GetByIdAsync(existingId, cancellationToken))!;
            throw;
        }
    }

    public async Task<SalesOrderDto> StartDeliveryOrderAsync(
        StartDeliveryCustomerDto dto,
        CancellationToken cancellationToken = default)
    {
        await EnsureSalonOperationsAllowedAsync(cancellationToken);
        await EnsureTableServiceTenantAsync(cancellationToken);

        var customer = await _customers.UpsertDeliveryProfileAsync(dto, cancellationToken);

        try
        {
            return await ExecuteInTransactionAsync(async ct =>
            {
                var slot = await AllocateDeliverySlotAsync(ct);
                await LockDiningTableAsync(slot.Id, ct);

                var existingActive = await FindOpenOrderIdForTableAsync(slot.Id, ct);
                if (existingActive is not null)
                    throw new InvalidOperationException("No hay cupos de domicilio disponibles. Intente de nuevo.");

                var orderId = Guid.NewGuid();
                var order = new SalesOrder
                {
                    Id = orderId,
                    DiningTableId = slot.Id,
                    CustomerId = customer.Id,
                    IsDelivery = true,
                    DeliveryCustomerName = customer.Name,
                    DeliveryPhone = customer.Phone,
                    DeliveryAddress = dto.Address.Trim(),
                    Number = await GenerateOrderNumberAsync(ct),
                    Status = SalesOrderStatus.Draft,
                    OpenedAtUtc = DateTime.UtcNow,
                    Subtotal = 0,
                    TaxAmount = 0,
                    Total = 0,
                };

                await _orders.AddAsync(order, ct);
                await _unitOfWork.SaveChangesAsync(ct);
                return (await GetByIdAsync(orderId, ct))!;
            }, cancellationToken);
        }
        catch (DbUpdateException ex) when (IsOpenDiningTableUniqueViolation(ex))
        {
            throw new InvalidOperationException("No hay cupos de domicilio disponibles. Intente de nuevo.");
        }
    }

    public async Task<SalesOrderDto> StartCounterOrderAsync(
        StartCounterOrderDto dto,
        CancellationToken cancellationToken = default)
    {
        await EnsureSalonOperationsAllowedAsync(cancellationToken);
        var counterMode = await LoadCounterModeAsync(cancellationToken);
        if (!counterMode.Enabled)
            throw new InvalidOperationException("Este local no tiene servicio de mostrador.");

        var name = NormalizeCounterName(dto.CustomerName);
        string? phone = null;
        string? pager = null;
        if (counterMode.UsesPager)
        {
            pager = NormalizePagerNumber(dto.PagerNumber);
            await EnsurePagerAvailableAsync(pager, cancellationToken);
        }
        else
        {
            phone = NormalizeCounterPhone(dto.Phone);
        }

        var orderId = Guid.NewGuid();
        var order = new SalesOrder
        {
            Id = orderId,
            DiningTableId = null,
            IsCounterPickup = true,
            CounterCustomerName = name,
            CounterPhone = phone,
            CounterUsesPager = counterMode.UsesPager,
            CounterPagerNumber = pager,
            Number = await GenerateOrderNumberAsync(cancellationToken),
            Status = SalesOrderStatus.Draft,
            OpenedAtUtc = DateTime.UtcNow,
            Subtotal = 0,
            TaxAmount = 0,
            Total = 0,
        };

        await _orders.AddAsync(order, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return (await GetByIdAsync(orderId, cancellationToken))!;
    }

    public async Task<IReadOnlyList<CounterOrderSummaryDto>> ListCounterOrdersAsync(
        CancellationToken cancellationToken = default)
    {
        var orders = await _orders.Query()
            .AsNoTracking()
            .Where(o =>
                o.IsCounterPickup &&
                o.CounterHandedOverAtUtc == null &&
                o.CounterAbandonedAtUtc == null &&
                o.Status != SalesOrderStatus.Voided)
            .OrderBy(o => o.CounterReadyAtUtc == null)
            .ThenBy(o => o.OpenedAtUtc)
            .Select(o => new
            {
                o.Id,
                o.Number,
                o.CounterCustomerName,
                o.CounterPhone,
                o.CounterUsesPager,
                o.CounterPagerNumber,
                o.Status,
                o.Total,
                o.CounterReadyAtUtc,
                o.CounterNotifiedAtUtc,
                o.CounterNotificationError,
            })
            .ToListAsync(cancellationToken);

        if (orders.Count == 0)
            return [];

        var ids = orders.Select(o => o.Id).ToList();
        var lineStats = await _lines.Query()
            .AsNoTracking()
            .Where(l => ids.Contains(l.SalesOrderId) && l.Quantity > 0)
            .GroupBy(l => l.SalesOrderId)
            .Select(g => new
            {
                OrderId = g.Key,
                Total = g.Count(),
                Sent = g.Count(l => l.SentToKitchenAtUtc != null),
                SentAtUtc = g.Min(l => l.SentToKitchenAtUtc),
            })
            .ToListAsync(cancellationToken);
        var sentByOrder = lineStats.ToDictionary(x => x.OrderId);

        return orders
            .Select(o =>
            {
                sentByOrder.TryGetValue(o.Id, out var stats);
                var sent = stats is not null && stats.Total > 0 && stats.Sent == stats.Total;
                return new CounterOrderSummaryDto
                {
                    Id = o.Id,
                    Number = o.Number,
                    CustomerName = o.CounterCustomerName ?? string.Empty,
                    Phone = o.CounterPhone ?? string.Empty,
                    UsesPager = o.CounterUsesPager,
                    PagerNumber = o.CounterPagerNumber,
                    Status = o.Status,
                    Total = o.Total,
                    Paid = o.Status == SalesOrderStatus.Paid,
                    SentToKitchen = sent,
                    SentToKitchenAtUtc = sent ? stats?.SentAtUtc : null,
                    ReadyAtUtc = o.CounterReadyAtUtc,
                    NotifiedAtUtc = o.CounterNotifiedAtUtc,
                    NotificationError = o.CounterNotificationError,
                };
            })
            .ToList();
    }

    public async Task DispatchPaidCounterOrdersToKitchenAsync(
        IReadOnlyList<Guid> orderIds,
        CancellationToken cancellationToken = default)
    {
        foreach (var orderId in orderIds.Distinct())
        {
            var order = await _orders.Query()
                .AsNoTracking()
                .Where(o => o.Id == orderId)
                .Select(o => new
                {
                    o.IsCounterPickup,
                    o.Status,
                    o.CounterHandedOverAtUtc,
                    o.CounterAbandonedAtUtc,
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (order is null ||
                !order.IsCounterPickup ||
                order.Status != SalesOrderStatus.Paid ||
                order.CounterHandedOverAtUtc is not null ||
                order.CounterAbandonedAtUtc is not null)
                continue;

            var pendingLineIds = await _lines.Query()
                .AsNoTracking()
                .Where(l => l.SalesOrderId == orderId && l.SentToKitchenAtUtc == null && l.Quantity > 0)
                .Select(l => l.Id)
                .ToListAsync(cancellationToken);
            if (pendingLineIds.Count == 0)
                continue;

            try
            {
                await ConfirmOrderAsync(orderId, new ConfirmSalesOrderDto { PrintKitchen = true }, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger?.LogError(
                    ex,
                    "Paid counter order {OrderId} stayed charged, but the kitchen ticket was not sent.",
                    orderId);
                await RevertCounterKitchenSendAsync(pendingLineIds, cancellationToken);
            }
        }
    }

    public async Task<SalesOrderDto?> MarkCounterReadyAsync(
        Guid orderId,
        CancellationToken cancellationToken = default)
    {
        await EnsureSalonOperationsAllowedAsync(cancellationToken);
        var order = await _orders.Query().FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken);
        if (order is null)
            return null;

        EnsureCounterStillOpen(order);
        if (order.Status != SalesOrderStatus.Paid)
            throw new InvalidOperationException("Cobre el pedido antes de marcarlo listo.");

        var pending = await _lines.Query()
            .AnyAsync(
                l => l.SalesOrderId == orderId && l.Quantity > 0 && l.SentToKitchenAtUtc == null,
                cancellationToken);
        var hasLines = await _lines.Query()
            .AnyAsync(l => l.SalesOrderId == orderId && l.Quantity > 0, cancellationToken);
        if (!hasLines || pending)
            throw new InvalidOperationException("Envíe todo el pedido a cocina antes de marcarlo listo.");

        if (order.CounterReadyAtUtc is null)
            order.CounterReadyAtUtc = DateTime.UtcNow;

        if (!order.CounterUsesPager && order.CounterNotifiedAtUtc is null)
            await TryNotifyCounterReadyAsync(order, cancellationToken);

        _orders.Update(order);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return await GetByIdAsync(orderId, cancellationToken);
    }

    public async Task<SalesOrderDto?> HandOverCounterOrderAsync(
        Guid orderId,
        CancellationToken cancellationToken = default)
    {
        await EnsureSalonOperationsAllowedAsync(cancellationToken);
        var order = await _orders.Query().FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken);
        if (order is null)
            return null;

        EnsureCounterStillOpen(order);
        if (order.CounterReadyAtUtc is null)
            throw new InvalidOperationException("Marque el pedido como listo antes de entregarlo.");

        order.CounterHandedOverAtUtc = DateTime.UtcNow;
        _orders.Update(order);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return await GetByIdAsync(orderId, cancellationToken);
    }

    public async Task<SalesOrderDto?> AbandonCounterOrderAsync(
        Guid orderId,
        CancellationToken cancellationToken = default)
    {
        await EnsureSalonOperationsAllowedAsync(cancellationToken);
        var order = await _orders.Query().FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken);
        if (order is null)
            return null;

        EnsureCounterStillOpen(order);
        if (order.Status != SalesOrderStatus.Paid)
            throw new InvalidOperationException("Solo se archiva un pedido de mostrador ya cobrado.");

        order.CounterAbandonedAtUtc = DateTime.UtcNow;
        _orders.Update(order);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return await GetByIdAsync(orderId, cancellationToken);
    }

    public async Task<SalesOrderDto?> AddLineAsync(
        Guid orderId,
        AddSalesOrderLineDto dto,
        CancellationToken cancellationToken = default)
    {
        await EnsureSalonOperationsAllowedAsync(cancellationToken);

        var order = await OrderWithLinesQuery(tracked: true)
            .FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken);

        if (order is null)
            return null;

        if (order.Status is not (SalesOrderStatus.Draft or SalesOrderStatus.Open))
            throw new InvalidOperationException("Only active table orders can receive lines.");

        await ApplyLineToOrderAsync(order, dto, cancellationToken);
        RecalculateOrderTotals(order);
        _orders.Update(order);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(orderId, cancellationToken);
    }

    public async Task<SalesOrderDto?> RemovePendingLineAsync(
        Guid orderId,
        Guid lineId,
        CancellationToken cancellationToken = default)
    {
        await EnsureSalonOperationsAllowedAsync(cancellationToken);

        var order = await OrderWithLinesQuery(tracked: true)
            .FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken);

        if (order is null)
            return null;

        if (order.Status is not (SalesOrderStatus.Draft or SalesOrderStatus.Open))
            throw new InvalidOperationException("Only active table orders can be modified.");

        var line = DistinctLines(order.Lines).FirstOrDefault(l => l.Id == lineId);
        if (line is null)
            throw new InvalidOperationException("Line was not found on this order.");

        if (line.SentToKitchenAtUtc is not null)
            throw new InvalidOperationException("Lines already sent to the kitchen cannot be removed.");

        order.Lines.Remove(line);
        _lines.Remove(line);
        RecalculateOrderTotals(order);
        _orders.Update(order);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(orderId, cancellationToken);
    }

    public async Task<SalesOrderDto?> UpdatePendingLineQuantityAsync(
        Guid orderId,
        Guid lineId,
        decimal quantity,
        CancellationToken cancellationToken = default)
    {
        await EnsureSalonOperationsAllowedAsync(cancellationToken);

        if (quantity <= 0)
            throw new InvalidOperationException("Quantity must be greater than zero.");

        var order = await OrderWithLinesQuery(tracked: true)
            .FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken);

        if (order is null)
            return null;

        if (order.Status is not (SalesOrderStatus.Draft or SalesOrderStatus.Open))
            throw new InvalidOperationException("Only active table orders can be modified.");

        var line = DistinctLines(order.Lines).FirstOrDefault(l => l.Id == lineId);
        if (line is null)
            throw new InvalidOperationException("Line was not found on this order.");

        if (line.SentToKitchenAtUtc is not null)
            throw new InvalidOperationException("Lines already sent to the kitchen cannot be changed.");

        line.Quantity = quantity;
        line.LineTotal = decimal.Round(quantity * line.UnitPrice, 2, MidpointRounding.AwayFromZero);
        _lines.Update(line);
        RecalculateOrderTotals(order);
        _orders.Update(order);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(orderId, cancellationToken);
    }

    public async Task<ConfirmSalesOrderResultDto?> ConfirmOrderAsync(
        Guid orderId,
        ConfirmSalesOrderDto dto,
        CancellationToken cancellationToken = default)
    {
        await EnsureSalonOperationsAllowedAsync(cancellationToken);

        var order = await OrderWithLinesQuery(tracked: true)
            .FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken);

        if (order is null)
            return null;

        // Counter orders are paid before the kitchen. Table and delivery orders stay blocked once paid.
        var counterKitchen = order.IsCounterPickup && order.Status == SalesOrderStatus.Paid;
        if (order.IsCounterPickup)
        {
            if (order.Status == SalesOrderStatus.Voided ||
                order.CounterHandedOverAtUtc is not null ||
                order.CounterAbandonedAtUtc is not null)
                throw new InvalidOperationException("Este pedido de mostrador ya se cerró.");

            if (!counterKitchen)
                throw new InvalidOperationException("Cobre el pedido de mostrador antes de enviarlo a cocina.");
        }
        else if (order.Status == SalesOrderStatus.Paid || order.Status == SalesOrderStatus.Voided)
        {
            throw new InvalidOperationException("Paid or voided orders cannot be modified.");
        }
        else if (order.Status != SalesOrderStatus.Draft && order.Status != SalesOrderStatus.Open)
        {
            throw new InvalidOperationException("Only active table orders can be sent to the kitchen.");
        }

        var pendingLines = DistinctLines(order.Lines)
            .Where(l => l.SentToKitchenAtUtc is null && l.Quantity > 0)
            .ToList();

        if (pendingLines.Count == 0)
            throw new InvalidOperationException("No hay productos pendientes de envío a cocina.");

        var batchDtos = pendingLines.Select(l => ToKitchenLineDto(l, l.Quantity)).ToList();
        var stockBatch = ExpandChoicesForStock(batchDtos);
        batchDtos = await ExpandChoiceCombosForKitchenAsync(batchDtos, cancellationToken);
        if (!counterKitchen)
        {
            // Payment already deducted stock for a counter order. Checking again would demand it twice.
            var stockCheck = await _inventory.CheckKitchenBatchAsync(orderId, stockBatch, cancellationToken);
            _inventory.EnsureAvailable(stockCheck);
        }

        var sentAt = DateTime.UtcNow;
        foreach (var line in pendingLines)
        {
            line.SentToKitchenAtUtc = sentAt;
            _lines.Update(line);
        }

        if (order.Status == SalesOrderStatus.Draft)
            order.Status = SalesOrderStatus.Open;
        RecalculateOrderTotals(order);
        _orders.Update(order);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var kitchenTickets = await GenerateConfirmKitchenTicketsAsync(
            order,
            batchDtos,
            dto.PrintKitchen,
            cancellationToken);

        var orderDto = await GetByIdAsync(orderId, cancellationToken);
        if (orderDto is null)
            return null;

        await PublishConfirmedSaleAsync(order, pendingLines, cancellationToken);

        return new ConfirmSalesOrderResultDto
        {
            Order = orderDto,
            KitchenTickets = kitchenTickets,
        };
    }

    public async Task<RelocateOrderResultDto?> RelocateOrderAsync(
        Guid sourceOrderId,
        RelocateOrderDto dto,
        CancellationToken cancellationToken = default)
    {
        await EnsureSalonOperationsAllowedAsync(cancellationToken);

        if (dto.TargetTableId == Guid.Empty)
            throw new InvalidOperationException("Debe indicar la mesa de destino.");

        var sourceOrder = await OrderWithLinesQuery(tracked: false)
            .FirstOrDefaultAsync(o => o.Id == sourceOrderId, cancellationToken);

        if (sourceOrder is null)
            return null;

        if (sourceOrder.IsCounterPickup)
            throw new InvalidOperationException("Un pedido de mostrador no se asigna a una mesa.");

        if (sourceOrder.Status is not (SalesOrderStatus.Draft or SalesOrderStatus.Open))
            throw new InvalidOperationException("Solo se pueden mover pedidos activos (borrador o abiertos).");

        if (sourceOrder.DiningTableId is not { } sourceTableId)
            throw new InvalidOperationException("El pedido no está asociado a una mesa.");

        if (sourceTableId == dto.TargetTableId)
            throw new InvalidOperationException("La mesa de destino debe ser distinta a la mesa actual.");

        return await ExecuteInTransactionAsync(
            ct => RelocateOrderCoreAsync(sourceOrderId, sourceTableId, dto, ct),
            cancellationToken);
    }

    private async Task<RelocateOrderResultDto?> RelocateOrderCoreAsync(
        Guid sourceOrderId,
        Guid sourceTableId,
        RelocateOrderDto dto,
        CancellationToken cancellationToken)
    {
        var firstLock = sourceTableId.CompareTo(dto.TargetTableId) < 0 ? sourceTableId : dto.TargetTableId;
        var secondLock = firstLock == sourceTableId ? dto.TargetTableId : sourceTableId;
        await LockDiningTableAsync(firstLock, cancellationToken);
        await LockDiningTableAsync(secondLock, cancellationToken);

        var sourceOrder = await OrderWithLinesQuery(tracked: true)
            .FirstOrDefaultAsync(o => o.Id == sourceOrderId, cancellationToken);
        if (sourceOrder is null)
            return null;
        if (sourceOrder.Status is not (SalesOrderStatus.Draft or SalesOrderStatus.Open))
            throw new InvalidOperationException("Solo se pueden mover pedidos activos (borrador o abiertos).");
        if (sourceOrder.DiningTableId != sourceTableId)
            throw new InvalidOperationException("El pedido ya no está en la mesa de origen.");

        var sourceTable = await _tables.GetByIdAsync(sourceTableId, cancellationToken)
            ?? throw new InvalidOperationException("No se encontró la mesa de origen.");

        var targetTable = await _tables.GetByIdAsync(dto.TargetTableId, cancellationToken);
        if (targetTable is null || !targetTable.IsActive)
            throw new InvalidOperationException("La mesa de destino no existe o está inactiva.");
        if (sourceTable.IsDeliverySlot != targetTable.IsDeliverySlot)
            throw new InvalidOperationException(
                "No se puede mover un domicilio a una mesa de salón, ni al revés.");

        await EnsureNoOpenBillForOrderAsync(sourceOrder.Id, cancellationToken);

        var targetOrder = await OrderWithLinesQuery(tracked: true)
            .Where(
                o => o.DiningTableId == dto.TargetTableId &&
                     (o.Status == SalesOrderStatus.Draft || o.Status == SalesOrderStatus.Open))
            .OrderBy(o => o.OpenedAtUtc)
            .ThenBy(o => o.Id)
            .FirstOrDefaultAsync(cancellationToken);

        var targetBusy = targetOrder is not null
            || targetTable.Status is ETableStatus.Busy or ETableStatus.Reserved;

        if (targetBusy)
        {
            if (targetOrder is null)
                throw new InvalidOperationException(
                    "La mesa de destino está ocupada o reservada pero no tiene un pedido activo. Libere la mesa o inicie el pedido antes de fusionar.");

            await EnsureNoOpenBillForOrderAsync(targetOrder.Id, cancellationToken);

            if (dto.MergeIfTargetBusy is null)
            {
                return new RelocateOrderResultDto
                {
                    Action = RelocateOrderActions.MergeRequired,
                    SourceTableId = sourceTableId,
                    TargetTableId = targetTable.Id,
                    TargetTableCode = targetTable.Code,
                    TargetOrderId = targetOrder.Id,
                    Message =
                        $"La mesa {targetTable.Code} tiene un pedido abierto. ¿Desea fusionar los pedidos?",
                };
            }

            if (dto.MergeIfTargetBusy == false)
            {
                return new RelocateOrderResultDto
                {
                    Action = RelocateOrderActions.Cancelled,
                    SourceTableId = sourceTableId,
                    TargetTableId = targetTable.Id,
                    TargetTableCode = targetTable.Code,
                    TargetOrderId = targetOrder.Id,
                    Message = "Cambio de mesa cancelado.",
                };
            }

            var sourceLines = DistinctLines(sourceOrder.Lines).ToList();
            foreach (var line in sourceLines)
            {
                sourceOrder.Lines.Remove(line);
                line.SalesOrderId = targetOrder.Id;
                targetOrder.Lines.Add(line);
                _lines.Update(line);
            }

            RecalculateOrderTotals(targetOrder);
            if (targetOrder.Status == SalesOrderStatus.Draft && sourceOrder.Status == SalesOrderStatus.Open)
                targetOrder.Status = SalesOrderStatus.Open;

            sourceOrder.Status = SalesOrderStatus.Voided;
            sourceOrder.ClosedAtUtc = DateTime.UtcNow;
            sourceOrder.DiningTableId = null;
            RecalculateOrderTotals(sourceOrder);

            _orders.Update(targetOrder);
            _orders.Update(sourceOrder);

            SetTableAvailable(sourceTable);
            if (targetTable.Status != ETableStatus.Busy)
            {
                TableStatusTransitions.EnsureCanTransition(targetTable.Status, ETableStatus.Busy);
                targetTable.Status = ETableStatus.Busy;
                _tables.Update(targetTable);
            }

            await SaveRelocateChangesAsync(cancellationToken);

            return new RelocateOrderResultDto
            {
                Action = RelocateOrderActions.Merged,
                Order = await GetByIdAsync(targetOrder.Id, cancellationToken),
                SourceTableId = sourceTableId,
                TargetTableId = targetTable.Id,
                TargetTableCode = targetTable.Code,
                TargetOrderId = targetOrder.Id,
                Message = $"Pedidos fusionados en la mesa {targetTable.Code}.",
            };
        }

        sourceOrder.DiningTableId = targetTable.Id;
        _orders.Update(sourceOrder);

        SetTableAvailable(sourceTable);
        if (targetTable.Status != ETableStatus.Busy)
        {
            TableStatusTransitions.EnsureCanTransition(targetTable.Status, ETableStatus.Busy);
            targetTable.Status = ETableStatus.Busy;
            _tables.Update(targetTable);
        }

        await SaveRelocateChangesAsync(cancellationToken);

        return new RelocateOrderResultDto
        {
            Action = RelocateOrderActions.Transferred,
            Order = await GetByIdAsync(sourceOrder.Id, cancellationToken),
            SourceTableId = sourceTableId,
            TargetTableId = targetTable.Id,
            TargetTableCode = targetTable.Code,
            TargetOrderId = sourceOrder.Id,
            Message = $"Pedido trasladado a la mesa {targetTable.Code}.",
        };
    }

    public async Task<CancelSalesOrderResultDto?> CancelLinesAsync(
        Guid orderId,
        CancelSalesOrderLinesDto dto,
        CancellationToken cancellationToken = default)
    {
        await EnsureSalonOperationsAllowedAsync(cancellationToken);

        var reasonLabel = NormalizeCancelReason(dto.Reason, dto.ReasonDetail);
        if (dto.Lines.Count == 0)
            throw new InvalidOperationException("Debe indicar al menos un producto a anular.");

        var order = await OrderWithLinesQuery(tracked: true)
            .FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken);

        if (order is null)
            return null;

        EnsureOrderCancellable(order);
        await EnsureNoOpenBillForOrderAsync(order.Id, cancellationToken);

        var cancelledAt = DateTime.UtcNow;
        var userId = _tenantContext.UserId;
        var kitchenBatch = new List<AddSalesOrderLineDto>();

        foreach (var item in dto.Lines)
        {
            if (item.Quantity <= 0)
                throw new InvalidOperationException("La cantidad a anular debe ser mayor que cero.");

            var line = DistinctLines(order.Lines).FirstOrDefault(l => l.Id == item.LineId);
            if (line is null)
                throw new InvalidOperationException("Uno de los productos no pertenece a este pedido.");

            if (line.Quantity <= 0)
                throw new InvalidOperationException($"El producto ya está anulado: línea {item.LineId}.");

            if (item.Quantity > line.Quantity)
                throw new InvalidOperationException(
                    $"No se puede anular {item.Quantity} de '{line.Product?.Name ?? "producto"}' (disponible: {line.Quantity}).");

            var cancelQty = item.Quantity;
            var wasSent = line.SentToKitchenAtUtc is not null;

            line.Quantity -= cancelQty;
            line.CancelledQuantity += cancelQty;
            line.CancelReason = reasonLabel;
            line.CancelledByUserId = userId;
            line.LineTotal = decimal.Round(line.Quantity * line.UnitPrice, 2, MidpointRounding.AwayFromZero);

            if (line.Quantity == 0)
                line.CancelledAtUtc = cancelledAt;

            _lines.Update(line);

            if (wasSent)
                kitchenBatch.Add(ToKitchenLineDto(line, cancelQty));
        }

        RecalculateOrderTotals(order);

        var hasActiveLines = DistinctLines(order.Lines).Any(l => l.Quantity > 0);
        var voidOrder = !hasActiveLines && dto.VoidOrderIfEmpty;
        if (!hasActiveLines && dto.VoidOrderIfEmpty)
            ApplyOrderVoid(order, reasonLabel, cancelledAt, userId);

        _orders.Update(order);

        DiningTable? freedTable = null;
        if (voidOrder && order.DiningTableId is { } tableId)
        {
            freedTable = order.DiningTable ?? await _tables.GetByIdAsync(tableId, cancellationToken);
            if (freedTable is not null)
                await ReleaseTableIfIdleAsync(freedTable, order.Id, cancellationToken);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        kitchenBatch = await ExpandChoiceCombosForKitchenAsync(kitchenBatch, cancellationToken);
        var kitchenTickets = await GenerateCancellationTicketsAsync(
            order,
            kitchenBatch,
            reasonLabel,
            dto.PrintKitchen,
            cancellationToken);
        var orderDto = await GetByIdAsync(orderId, cancellationToken);
        if (orderDto is null)
            return null;

        return new CancelSalesOrderResultDto
        {
            Order = orderDto,
            KitchenTickets = kitchenTickets,
            OrderVoided = voidOrder,
            Message = voidOrder
                ? "Pedido anulado y mesa liberada."
                : hasActiveLines
                    ? "Productos anulados."
                    : "Todos los productos fueron anulados. El pedido vacío sigue abierto.",
        };
    }

    public async Task<CancelSalesOrderResultDto?> VoidOrderAsync(
        Guid orderId,
        VoidSalesOrderDto dto,
        CancellationToken cancellationToken = default)
    {
        await EnsureSalonOperationsAllowedAsync(cancellationToken);

        var reasonLabel = NormalizeCancelReason(dto.Reason, dto.ReasonDetail);

        var order = await OrderWithLinesQuery(tracked: true)
            .FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken);

        if (order is null)
            return null;

        EnsureOrderCancellable(order);
        await EnsureNoOpenBillForOrderAsync(order.Id, cancellationToken);

        var cancelledAt = DateTime.UtcNow;
        var userId = _tenantContext.UserId;
        var kitchenBatch = new List<AddSalesOrderLineDto>();

        foreach (var line in DistinctLines(order.Lines).Where(l => l.Quantity > 0).ToList())
        {
            var cancelQty = line.Quantity;
            var wasSent = line.SentToKitchenAtUtc is not null;

            if (wasSent)
                kitchenBatch.Add(ToKitchenLineDto(line, cancelQty));

            line.CancelledQuantity += cancelQty;
            line.Quantity = 0;
            line.LineTotal = 0;
            line.CancelledAtUtc = cancelledAt;
            line.CancelledByUserId = userId;
            line.CancelReason = reasonLabel;
            _lines.Update(line);
        }

        ApplyOrderVoid(order, reasonLabel, cancelledAt, userId);
        RecalculateOrderTotals(order);
        _orders.Update(order);

        if (order.DiningTableId is { } tableId)
        {
            var table = order.DiningTable ?? await _tables.GetByIdAsync(tableId, cancellationToken);
            if (table is not null)
                await ReleaseTableIfIdleAsync(table, order.Id, cancellationToken);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        kitchenBatch = await ExpandChoiceCombosForKitchenAsync(kitchenBatch, cancellationToken);
        var kitchenTickets = await GenerateCancellationTicketsAsync(
            order,
            kitchenBatch,
            reasonLabel,
            dto.PrintKitchen,
            cancellationToken);
        var orderDto = await GetByIdAsync(orderId, cancellationToken);
        if (orderDto is null)
            return null;

        return new CancelSalesOrderResultDto
        {
            Order = orderDto,
            KitchenTickets = kitchenTickets,
            OrderVoided = true,
            Message = order.IsCounterPickup
                ? "Pedido de mostrador anulado."
                : "Pedido anulado y mesa liberada.",
        };
    }

    private async Task ApplyLineToOrderAsync(
        SalesOrder order,
        AddSalesOrderLineDto dto,
        CancellationToken cancellationToken)
    {
        if (dto.Quantity <= 0)
            throw new InvalidOperationException("Quantity must be greater than zero.");

        var product = await _products.Query()
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == dto.ProductId && p.IsActive, cancellationToken);

        if (product is null)
            throw new InvalidOperationException("Product was not found or is inactive.");

        if (product.ComboOnly)
            throw new InvalidOperationException("Este producto solo se vende dentro de un combo.");

        var notes = NormalizeNotes(dto.Notes);
        var choices = await NormalizeChoicesAsync(product, dto.Choices ?? [], cancellationToken);
        var excludedIds = await NormalizeExcludedIngredientsAsync(
            product.Id,
            product.CompositionType,
            dto.ExcludedIngredientIds,
            cancellationToken);

        if (!HasCustomization(notes, excludedIds))
        {
            var match = FindMergeablePendingLine(order.Lines, product.Id, notes, excludedIds, choices);
            if (match is not null)
            {
                match.Quantity += dto.Quantity;
                match.LineTotal = decimal.Round(match.Quantity * match.UnitPrice, 2, MidpointRounding.AwayFromZero);
                _lines.Update(match);
                return;
            }
        }

        var lineId = Guid.NewGuid();
        var unitPrice = product.UnitPrice;
        var lineTotal = decimal.Round(dto.Quantity * unitPrice, 2, MidpointRounding.AwayFromZero);

        var line = new SalesOrderLine
        {
            Id = lineId,
            SalesOrderId = order.Id,
            ProductId = product.Id,
            Quantity = dto.Quantity,
            UnitPrice = unitPrice,
            LineTotal = lineTotal,
            Notes = notes,
        };

        foreach (var ingredientId in excludedIds)
        {
            line.ExcludedIngredients.Add(
                new SalesOrderLineExcludedIngredient
                {
                    Id = Guid.NewGuid(),
                    SalesOrderLineId = lineId,
                    IngredientId = ingredientId,
                });
        }

        for (var i = 0; i < choices.Count; i++)
        {
            line.Choices.Add(
                new SalesOrderLineChoice
                {
                    Id = Guid.NewGuid(),
                    SalesOrderLineId = lineId,
                    ComboGroupId = choices[i].GroupId,
                    ProductId = choices[i].ProductId,
                    SortOrder = i,
                });
        }

        await _lines.AddAsync(line, cancellationToken);
        order.Lines.Add(line);
    }

    public async Task<SalesOrderDto?> CompleteAsync(Guid orderId, CancellationToken cancellationToken = default)
    {
        var order = await _orders.Query()
            .Include(o => o.DiningTable)
            .Include(o => o.Lines)
            .ThenInclude(l => l.ExcludedIngredients)
            .FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken);

        if (order is null)
            return null;

        if (order.Status != SalesOrderStatus.Open)
            throw new InvalidOperationException("Only open orders can be completed.");

        if (!DistinctLines(order.Lines).Any(l => l.Quantity > 0))
            throw new InvalidOperationException("Add at least one item before completing the order.");

        await SalesOrderLineCostSnapshot.ApplyToOrdersAsync(_db, [order], cancellationToken);

        order.Status = SalesOrderStatus.Paid;
        order.ClosedAtUtc = DateTime.UtcNow;
        _orders.Update(order);

        if (order.DiningTableId is { } tableId)
        {
            var table = order.DiningTable ?? await _tables.GetByIdAsync(tableId, cancellationToken);
            if (table is not null && table.Status == ETableStatus.Busy)
            {
                TableStatusTransitions.EnsureCanTransition(table.Status, ETableStatus.Available);
                table.Status = ETableStatus.Available;
                _tables.Update(table);
            }
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return await GetByIdAsync(orderId, cancellationToken);
    }

    private async Task<SalesOrderDto?> LoadOrderDtoAsync(
        System.Linq.Expressions.Expression<Func<SalesOrder, bool>> predicate,
        CancellationToken cancellationToken)
    {
        var entity = await OrderWithLinesQuery(tracked: false)
            .Where(predicate)
            .OrderByDescending(o => o.Status)
            .ThenByDescending(o => o.OpenedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

        if (entity is null)
            return null;

        NormalizeOrderLinesAndTotals(entity);
        return _mapper.Map<SalesOrderDto>(entity);
    }

    private IQueryable<SalesOrder> OrderWithLinesQuery(bool tracked)
    {
        var query = tracked ? _orders.Query() : _orders.Query().AsNoTracking();
        return query
            .AsSplitQuery()
            .Include(o => o.DiningTable)
            .Include(o => o.Lines)
            .ThenInclude(l => l.Product)
            .Include(o => o.Lines)
            .ThenInclude(l => l.ExcludedIngredients)
            .ThenInclude(e => e.Ingredient)
            .Include(o => o.Lines)
            .ThenInclude(l => l.Choices)
            .ThenInclude(c => c.Group)
            .Include(o => o.Lines)
            .ThenInclude(l => l.Choices)
            .ThenInclude(c => c.Product);
    }

    /// <summary>
    /// EF can duplicate line rows when multiple Include paths touch Lines; dedupe before summing.
    /// </summary>
    private static void NormalizeOrderLinesAndTotals(SalesOrder order)
    {
        order.Lines = DistinctLines(order.Lines).ToList();
        order.Subtotal = order.Lines.Where(l => l.Quantity > 0).Sum(l => l.LineTotal);
        order.TaxAmount = 0;
        order.Total = order.Subtotal;
    }

    private async Task<DiningTable> AllocateDeliverySlotAsync(CancellationToken cancellationToken)
    {
        var slots = await _tables.Query()
            .Where(t => t.IsDeliverySlot && t.IsActive)
            .OrderBy(t => t.Code)
            .ToListAsync(cancellationToken);

        var busySlotIds = await _orders.Query()
            .Where(o =>
                o.DiningTableId != null
                && (o.Status == SalesOrderStatus.Draft || o.Status == SalesOrderStatus.Open))
            .Select(o => o.DiningTableId!.Value)
            .ToListAsync(cancellationToken);

        var free = slots.FirstOrDefault(s =>
            s.Status == ETableStatus.Available && !busySlotIds.Contains(s.Id));
        if (free is not null)
        {
            TableStatusTransitions.EnsureCanTransition(free.Status, ETableStatus.Busy);
            free.Status = ETableStatus.Busy;
            _tables.Update(free);
            return free;
        }

        var next = 1;
        string code;
        do
        {
            code = $"D-{next:00}";
            next++;
        }
        while (await _tables.Query().AnyAsync(t => t.IsActive && t.Code == code, cancellationToken));

        var slot = new DiningTable
        {
            Id = Guid.NewGuid(),
            Code = code,
            Capacity = 1,
            Zone = "Domicilios",
            Status = ETableStatus.Busy,
            IsActive = true,
            IsDeliverySlot = true,
        };
        await _tables.AddAsync(slot, cancellationToken);
        return slot;
    }

    private async Task<string> GenerateOrderNumberAsync(CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var suffix = Random.Shared.Next(1000, 9999);
            var number = $"T-{ColombiaTime.NowStamp("yyyyMMdd")}-{suffix}";
            if (!await _orders.Query().AnyAsync(o => o.Number == number, cancellationToken))
                return number;
        }

        return $"T-{Guid.NewGuid():N}"[..12].ToUpperInvariant();
    }

    private async Task<List<Guid>> NormalizeExcludedIngredientsAsync(
        Guid productId,
        EProductType compositionType,
        List<Guid> requested,
        CancellationToken cancellationToken)
    {
        if (compositionType != EProductType.Prepared || requested.Count == 0)
            return [];

        var recipeIds = await _productIngredients.Query()
            .AsNoTracking()
            .Where(pi => pi.ProductId == productId)
            .Select(pi => pi.IngredientId)
            .ToListAsync(cancellationToken);

        var recipeSet = recipeIds.ToHashSet();
        var distinct = requested.Distinct().ToList();
        if (distinct.Any(id => !recipeSet.Contains(id)))
            throw new InvalidOperationException("Excluded ingredients must belong to the product recipe.");

        return distinct.OrderBy(id => id).ToList();
    }

    private static string? NormalizeNotes(string? notes)
    {
        if (string.IsNullOrWhiteSpace(notes))
            return null;
        return notes.Trim();
    }

    private static bool HasCustomization(string? notes, IReadOnlyList<Guid> excludedIds) =>
        !string.IsNullOrEmpty(notes) || excludedIds.Count > 0;

    private static IEnumerable<SalesOrderLine> DistinctLines(IEnumerable<SalesOrderLine> lines) =>
        lines.GroupBy(l => l.Id).Select(g => g.First());

    private static SalesOrderLine? FindMergeablePendingLine(
        IEnumerable<SalesOrderLine> lines,
        Guid productId,
        string? notes,
        IReadOnlyList<Guid> excludedIds,
        IReadOnlyList<AddSalesOrderChoiceDto> choices)
    {
        foreach (var line in DistinctLines(lines).Where(l => l.SentToKitchenAtUtc is null && l.Quantity > 0))
        {
            if (line.ProductId != productId)
                continue;

            if (!string.Equals(line.Notes, notes, StringComparison.Ordinal))
                continue;

            var lineExcluded = line.ExcludedIngredients.Select(e => e.IngredientId).OrderBy(id => id).ToList();
            if (lineExcluded.Count != excludedIds.Count)
                continue;

            if (!lineExcluded.Zip(excludedIds).All(pair => pair.First == pair.Second))
                continue;

            if (!SameChoices(line.Choices, choices))
                continue;

            return line;
        }

        return null;
    }

    private static bool SameChoices(
        IEnumerable<SalesOrderLineChoice> left,
        IReadOnlyList<AddSalesOrderChoiceDto> right)
    {
        var a = left.OrderBy(c => c.ComboGroupId).Select(c => (c.ComboGroupId, c.ProductId)).ToList();
        var b = right.OrderBy(c => c.GroupId).Select(c => (c.GroupId, c.ProductId)).ToList();
        return a.Count == b.Count && a.Zip(b).All(pair => pair.First == pair.Second);
    }

    private static AddSalesOrderLineDto ToKitchenLineDto(SalesOrderLine line, decimal quantity) =>
        new()
        {
            ProductId = line.ProductId,
            Quantity = quantity,
            Notes = line.Notes,
            ExcludedIngredientIds = line.ExcludedIngredients
                .Select(e => e.IngredientId)
                .OrderBy(id => id)
                .ToList(),
            Choices = line.Choices
                .OrderBy(c => c.SortOrder)
                .Select(c => new AddSalesOrderChoiceDto
                {
                    GroupId = c.ComboGroupId,
                    ProductId = c.ProductId,
                })
                .ToList(),
        };

    private async Task<List<AddSalesOrderChoiceDto>> NormalizeChoicesAsync(
        Product product,
        List<AddSalesOrderChoiceDto> requested,
        CancellationToken cancellationToken)
    {
        if (product.CompositionType != EProductType.ChoiceCombo)
        {
            if (requested.Count > 0)
                throw new InvalidOperationException("Solo un combo con opciones lleva elecciones.");
            return [];
        }

        var groups = await _db.ComboGroups
            .AsNoTracking()
            .Where(g => g.ProductId == product.Id && !g.IsRetired)
            .Include(g => g.Options)
            .OrderBy(g => g.SortOrder)
            .ToListAsync(cancellationToken);

        if (groups.Count == 0)
            throw new InvalidOperationException("Este combo no tiene temas configurados.");

        if (requested.Count != groups.Count)
            throw new InvalidOperationException("Elija una opción en cada tema del combo.");

        var picks = new List<AddSalesOrderChoiceDto>();
        foreach (var group in groups)
        {
            var matches = requested.Where(c => c.GroupId == group.Id).ToList();
            if (matches.Count != 1)
                throw new InvalidOperationException($"Elija una sola opción para {group.Name}.");

            var optionIds = group.Options.Select(o => o.ProductId).ToHashSet();
            if (!optionIds.Contains(matches[0].ProductId))
                throw new InvalidOperationException($"La opción de {group.Name} no pertenece a ese tema.");

            picks.Add(matches[0]);
        }

        var productIds = picks.Select(p => p.ProductId).Distinct().ToList();
        var products = await _products.Query()
            .AsNoTracking()
            .Where(p => productIds.Contains(p.Id))
            .Select(p => new { p.Id, p.IsActive, p.CompositionType })
            .ToListAsync(cancellationToken);
        if (products.Count != productIds.Count || products.Any(p => !p.IsActive))
            throw new InvalidOperationException("Una opción del combo no existe o está inactiva.");
        if (products.Any(p => p.CompositionType is EProductType.Bundle or EProductType.ChoiceCombo))
            throw new InvalidOperationException("Una opción del combo no puede ser otro combo.");

        return picks;
    }

    private async Task<List<AddSalesOrderLineDto>> ExpandChoiceCombosForKitchenAsync(
        List<AddSalesOrderLineDto> batch,
        CancellationToken cancellationToken)
    {
        if (batch.All(l => l.Choices is not { Count: > 0 }))
            return batch;

        var comboIds = batch.Where(l => l.Choices is { Count: > 0 }).Select(l => l.ProductId).Distinct().ToList();
        var optionIds = batch.SelectMany(l => l.Choices ?? []).Select(c => c.ProductId).Distinct().ToList();
        var ids = comboIds.Concat(optionIds).Distinct().ToList();
        var products = await _products.Query()
            .AsNoTracking()
            .Where(p => ids.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, cancellationToken);

        var expanded = new List<AddSalesOrderLineDto>();
        foreach (var line in batch)
        {
            if (line.Choices is not { Count: > 0 } || !products.TryGetValue(line.ProductId, out var combo))
            {
                expanded.Add(line);
                continue;
            }

            var prepared = line.Choices
                .Select(c => products.GetValueOrDefault(c.ProductId))
                .Where(p => p is { CompositionType: EProductType.Prepared })
                .ToList();

            if (prepared.Count == 0)
            {
                expanded.Add(line);
                continue;
            }

            foreach (var option in prepared)
            {
                expanded.Add(new AddSalesOrderLineDto
                {
                    ProductId = option!.Id,
                    Quantity = line.Quantity,
                    Notes = line.Notes,
                    TicketNamePrefix = combo.Name,
                });
            }
        }

        return expanded;
    }

    /// <summary>
    /// Stock follows every chosen product. Kitchen tickets only print prepared picks.
    /// </summary>
    private static List<AddSalesOrderLineDto> ExpandChoicesForStock(List<AddSalesOrderLineDto> batch)
    {
        var expanded = new List<AddSalesOrderLineDto>();
        foreach (var line in batch)
        {
            if (line.Choices is not { Count: > 0 })
            {
                expanded.Add(line);
                continue;
            }

            foreach (var choice in line.Choices)
            {
                expanded.Add(new AddSalesOrderLineDto
                {
                    ProductId = choice.ProductId,
                    Quantity = line.Quantity,
                });
            }
        }

        return expanded;
    }

    private static void RecalculateOrderTotals(SalesOrder order)
    {
        order.Lines = DistinctLines(order.Lines).ToList();
        order.Subtotal = order.Lines.Where(l => l.Quantity > 0).Sum(l => l.LineTotal);
        order.TaxAmount = 0;
        order.Total = order.Subtotal;
    }

    private static string NormalizeCancelReason(string reason, string? detail)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new InvalidOperationException("Debe indicar el motivo de la anulación.");

        var code = reason.Trim();
        if (!SalesOrderCancelReasons.IsKnown(code))
            throw new InvalidOperationException("Motivo de anulación no válido.");

        if (code.Equals(SalesOrderCancelReasons.Other, StringComparison.OrdinalIgnoreCase) &&
            string.IsNullOrWhiteSpace(detail))
            throw new InvalidOperationException("Indique el detalle del motivo «Otro».");

        var label = SalesOrderCancelReasons.ToDisplayLabel(code, detail);
        if (label.Length > 300)
            label = label[..300];
        return label;
    }

    private static void EnsureOrderCancellable(SalesOrder order)
    {
        if (order.Status == SalesOrderStatus.Paid)
            throw new InvalidOperationException("No se puede anular un pedido ya cobrado.");

        if (order.Status == SalesOrderStatus.Voided)
            throw new InvalidOperationException("El pedido ya está anulado.");

        if (order.Status is not (SalesOrderStatus.Draft or SalesOrderStatus.Open))
            throw new InvalidOperationException("Solo se pueden anular pedidos activos (borrador o abiertos).");
    }

    private static void ApplyOrderVoid(SalesOrder order, string reasonLabel, DateTime cancelledAt, Guid? userId)
    {
        order.Status = SalesOrderStatus.Voided;
        order.ClosedAtUtc = cancelledAt;
        order.VoidedByUserId = userId;
        order.VoidReason = reasonLabel;
    }

    private async Task ReleaseTableIfIdleAsync(
        DiningTable table,
        Guid excludingOrderId,
        CancellationToken cancellationToken)
    {
        var otherOpen = await _orders.Query()
            .AsNoTracking()
            .AnyAsync(
                o => o.DiningTableId == table.Id &&
                     o.Id != excludingOrderId &&
                     (o.Status == SalesOrderStatus.Draft || o.Status == SalesOrderStatus.Open),
                cancellationToken);

        if (!otherOpen)
            SetTableAvailable(table);
    }

    private async Task<List<KitchenTicketFileDto>> GenerateConfirmKitchenTicketsAsync(
        SalesOrder order,
        List<AddSalesOrderLineDto> batchDtos,
        bool? printKitchen,
        CancellationToken cancellationToken)
    {
        if (!await ShouldGenerateKitchenTicketsAsync(printKitchen, cancellationToken))
            return [];

        var groups = await _kitchenPrinters.GroupBatchByStationAsync(batchDtos, cancellationToken);
        var kitchenTickets = new List<KitchenTicketFileDto>();

        foreach (var (stationCode, group) in groups.OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            var ticketModel = await _kitchenTickets.BuildTicketModelAsync(order, group.Lines, cancellationToken);
            ticketModel.PrinterStationCode = stationCode;
            ticketModel.PrinterStationName = group.StationName;

            var pdfTicketPath = await _kitchenTickets.GeneratePdfAsync(
                ticketModel,
                order.Id,
                stationCode,
                cancellationToken);
            _ = await _kitchenTickets.GenerateXmlAsync(
                ticketModel,
                order.Id,
                stationCode,
                cancellationToken);

            if (pdfTicketPath is not null)
            {
                kitchenTickets.Add(
                    new KitchenTicketFileDto
                    {
                        PrinterStationCode = stationCode,
                        PrinterStationName = group.StationName,
                        RelativePath = pdfTicketPath,
                    });
            }
        }

        var printModel = await _kitchenTickets.BuildTicketModelAsync(order, batchDtos, cancellationToken);
        await EnqueueKitchenPrintAsync(printModel, cancellationToken);
        return kitchenTickets;
    }

    private async Task<List<KitchenTicketFileDto>> GenerateCancellationTicketsAsync(
        SalesOrder order,
        IReadOnlyList<AddSalesOrderLineDto> kitchenBatch,
        string reasonLabel,
        bool? printKitchen,
        CancellationToken cancellationToken)
    {
        if (kitchenBatch.Count == 0)
            return [];

        if (!await ShouldGenerateKitchenTicketsAsync(printKitchen, cancellationToken))
            return [];

        var groups = await _kitchenPrinters.GroupBatchByStationAsync(kitchenBatch, cancellationToken);
        var kitchenTickets = new List<KitchenTicketFileDto>();

        foreach (var (stationCode, group) in groups.OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            var ticketModel = await _kitchenTickets.BuildTicketModelAsync(order, group.Lines, cancellationToken);
            ticketModel.IsCancellation = true;
            ticketModel.CancelReason = reasonLabel;
            ticketModel.PrinterStationCode = stationCode;
            ticketModel.PrinterStationName = group.StationName;

            var ticketPath = await _kitchenTickets.GeneratePdfAsync(
                ticketModel,
                order.Id,
                stationCode,
                cancellationToken);

            if (ticketPath is not null)
            {
                kitchenTickets.Add(
                    new KitchenTicketFileDto
                    {
                        PrinterStationCode = stationCode,
                        PrinterStationName = group.StationName,
                        RelativePath = ticketPath,
                    });
            }
        }

        return kitchenTickets;
    }

    private async Task RevertCounterKitchenSendAsync(
        IReadOnlyList<Guid> lineIds,
        CancellationToken cancellationToken)
    {
        var lines = await _lines.Query()
            .Where(l => lineIds.Contains(l.Id) && l.SentToKitchenAtUtc != null)
            .ToListAsync(cancellationToken);
        if (lines.Count == 0)
            return;

        foreach (var line in lines)
        {
            line.SentToKitchenAtUtc = null;
            _lines.Update(line);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private async Task EnsureTableServiceTenantAsync(CancellationToken cancellationToken)
    {
        if (await IsCounterServiceEnabledAsync(cancellationToken))
            throw new InvalidOperationException("Este local atiende en mostrador y no usa mesas ni domicilios.");
    }

    private async Task<bool> IsCounterServiceEnabledAsync(CancellationToken cancellationToken)
    {
        var enabled = await _db.TenantSettings.AsNoTracking()
            .Select(s => (bool?)s.CounterServiceEnabled)
            .FirstOrDefaultAsync(cancellationToken);
        return enabled == true;
    }

    private static void EnsureCounterStillOpen(SalesOrder order)
    {
        if (!order.IsCounterPickup)
            throw new InvalidOperationException("Este pedido no es de mostrador.");

        if (order.CounterHandedOverAtUtc is not null || order.CounterAbandonedAtUtc is not null)
            throw new InvalidOperationException("Este pedido de mostrador ya se cerró.");
    }

    private static string NormalizeCounterName(string? name)
    {
        var trimmed = name?.Trim() ?? string.Empty;
        if (trimmed.Length < 2)
            throw new InvalidOperationException("Indique el nombre de quien recoge el pedido.");
        if (trimmed.Length > 200)
            throw new InvalidOperationException("El nombre es demasiado largo.");
        return trimmed;
    }

    private async Task<(bool Enabled, bool UsesPager)> LoadCounterModeAsync(CancellationToken cancellationToken)
    {
        var row = await _db.TenantSettings.AsNoTracking()
            .Select(s => new { s.CounterServiceEnabled, s.CounterUsesPager })
            .FirstOrDefaultAsync(cancellationToken);
        return (row?.CounterServiceEnabled == true, row?.CounterUsesPager == true);
    }

    private async Task EnsurePagerAvailableAsync(string pager, CancellationToken cancellationToken)
    {
        var taken = await _orders.Query()
            .AnyAsync(
                o => o.IsCounterPickup &&
                     o.CounterUsesPager &&
                     o.CounterPagerNumber == pager &&
                     o.CounterHandedOverAtUtc == null &&
                     o.CounterAbandonedAtUtc == null &&
                     o.Status != SalesOrderStatus.Voided,
                cancellationToken);
        if (taken)
            throw new InvalidOperationException($"El localizador {pager} ya está en un pedido abierto.");
    }

    private static string NormalizePagerNumber(string? raw)
    {
        var digits = CounterPhoneNumbers.Digits(raw).TrimStart('0');
        if (digits.Length is < 1 or > 4)
            throw new InvalidOperationException("Indique el número del localizador.");
        return digits;
    }

    private static string NormalizeCounterPhone(string? phone)
    {
        var digits = CounterPhoneNumbers.Digits(phone);
        if (digits.Length is < 7 or > 15)
            throw new InvalidOperationException("Indique un celular válido para avisar cuando el pedido esté listo.");
        return digits;
    }

    private async Task TryNotifyCounterReadyAsync(SalesOrder order, CancellationToken cancellationToken)
    {
        var tradeName = await _db.TenantSettings.AsNoTracking()
            .Select(s => s.TradeName)
            .FirstOrDefaultAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(tradeName))
            tradeName = "el local";

        CounterReadyNotificationResult result;
        try
        {
            result = _counterNotifier is null
                ? new CounterReadyNotificationResult(false, "WhatsApp no está configurado.")
                : await _counterNotifier.NotifyReadyAsync(order, tradeName, cancellationToken);
        }
        catch (Exception)
        {
            result = new CounterReadyNotificationResult(false, "No se pudo enviar el aviso.");
        }

        if (result.Sent)
        {
            order.CounterNotifiedAtUtc = DateTime.UtcNow;
            order.CounterNotificationError = null;
            return;
        }

        var error = result.Error ?? "No se pudo enviar el aviso.";
        order.CounterNotificationError = error.Length <= 300 ? error : error[..300];
    }

    private async Task<SalesOrderDto> StartOrderForTableCoreAsync(
        Guid tableId,
        CancellationToken cancellationToken)
    {
        await LockDiningTableAsync(tableId, cancellationToken);

        var table = await _tables.GetByIdAsync(tableId, cancellationToken);
        if (table is null || !table.IsActive)
            throw new InvalidOperationException("Table was not found or is inactive.");
        if (table.IsDeliverySlot)
            throw new InvalidOperationException("Use el flujo de domicilio para este pedido.");

        var existingOrderId = await FindOpenOrderIdForTableAsync(tableId, cancellationToken);
        if (existingOrderId is { } openOrderId)
            return (await GetByIdAsync(openOrderId, cancellationToken))!;

        if (table.Status != ETableStatus.Busy)
        {
            TableStatusTransitions.EnsureCanTransition(table.Status, ETableStatus.Busy);
            table.Status = ETableStatus.Busy;
            _tables.Update(table);
        }

        var orderId = Guid.NewGuid();
        var order = new SalesOrder
        {
            Id = orderId,
            DiningTableId = tableId,
            Number = await GenerateOrderNumberAsync(cancellationToken),
            Status = SalesOrderStatus.Draft,
            OpenedAtUtc = DateTime.UtcNow,
            Subtotal = 0,
            TaxAmount = 0,
            Total = 0,
        };

        await _orders.AddAsync(order, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return (await GetByIdAsync(orderId, cancellationToken))!;
    }

    private async Task<T> ExecuteInTransactionAsync<T>(
        Func<CancellationToken, Task<T>> action,
        CancellationToken cancellationToken)
    {
        if (!_db.Database.IsRelational())
            return await action(cancellationToken);

        var strategy = _db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await _db.Database.BeginTransactionAsync(cancellationToken);
            try
            {
                var result = await action(cancellationToken);
                await tx.CommitAsync(cancellationToken);
                return result;
            }
            catch
            {
                await tx.RollbackAsync(cancellationToken);
                throw;
            }
        });
    }

    private async Task LockDiningTableAsync(Guid tableId, CancellationToken cancellationToken)
    {
        if (!_db.Database.IsRelational())
            return;

        await _db.Database.ExecuteSqlInterpolatedAsync(
            $@"SELECT 1 FROM ""DiningTables"" WHERE ""Id"" = {tableId} FOR UPDATE",
            cancellationToken);
    }

    private Task<Guid?> FindOpenOrderIdForTableAsync(Guid tableId, CancellationToken cancellationToken) =>
        _orders.Query()
            .AsNoTracking()
            .Where(o => o.DiningTableId == tableId &&
                        (o.Status == SalesOrderStatus.Draft || o.Status == SalesOrderStatus.Open))
            .OrderBy(o => o.OpenedAtUtc)
            .ThenBy(o => o.Id)
            .Select(o => (Guid?)o.Id)
            .FirstOrDefaultAsync(cancellationToken);

    private async Task SaveRelocateChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsOpenDiningTableUniqueViolation(ex))
        {
            throw new InvalidOperationException(
                "La mesa de destino ya tiene un pedido abierto. Intente de nuevo.");
        }
    }

    private static bool IsOpenDiningTableUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is PostgresException pg &&
        pg.SqlState == PostgresErrorCodes.UniqueViolation &&
        string.Equals(pg.ConstraintName, "UX_SalesOrders_OpenDiningTable", StringComparison.Ordinal);

    private async Task EnsureSalonOperationsAllowedAsync(CancellationToken cancellationToken)
    {
        var day = await _operationalDay.ResolveAsync(cancellationToken);
        if (day.ClosureStatus == DailyClosureStatus.Closed)
            throw new InvalidOperationException(
                "El día operativo está cerrado. Tras el cierre diario, el sistema pasa al siguiente día operativo: abra un turno de caja antes de tomar pedidos o cobrar.");
    }

    private void SetTableAvailable(DiningTable table)
    {
        if (table.Status is ETableStatus.Busy or ETableStatus.Reserved)
        {
            TableStatusTransitions.EnsureCanTransition(table.Status, ETableStatus.Available);
            table.Status = ETableStatus.Available;
            _tables.Update(table);
        }
        else if (table.Status != ETableStatus.Available)
        {
            table.Status = ETableStatus.Available;
            _tables.Update(table);
        }
    }

    private async Task EnsureNoOpenBillForOrderAsync(Guid salesOrderId, CancellationToken cancellationToken)
    {
        var hasOpenBill = await (
            from link in _db.Set<BillSalesOrder>().AsNoTracking()
            join bill in _db.Set<Bill>().AsNoTracking() on link.BillId equals bill.Id
            where link.SalesOrderId == salesOrderId && bill.Status == BillStatus.Issued
            select link.BillId).AnyAsync(cancellationToken);

        if (hasOpenBill)
            throw new InvalidOperationException(
                "No se puede cambiar de mesa mientras exista una cuenta abierta. Cierre o anule la cuenta primero.");
    }

    private async Task<bool> ShouldGenerateKitchenTicketsAsync(
        bool? printKitchen,
        CancellationToken cancellationToken)
    {
        var raw = await _db.TenantSettings.AsNoTracking()
            .Select(s => (int?)s.KitchenTicketPrintMode)
            .FirstOrDefaultAsync(cancellationToken) ?? (int)KitchenTicketPrintMode.Always;

        var mode = Enum.IsDefined(typeof(KitchenTicketPrintMode), raw)
            ? (KitchenTicketPrintMode)raw
            : KitchenTicketPrintMode.Always;

        return KitchenTicketPrintDecision.ShouldGenerateTickets(mode, printKitchen);
    }

    private async Task EnqueueKitchenPrintAsync(
        KitchenTicketModel model,
        CancellationToken cancellationToken)
    {
        if (_printJobs is null || model.Lines.Count == 0)
            return;

        try
        {
            await _printJobs.EnqueueAsync(
                PrintJobKinds.Kitchen,
                PrintJobFormats.KitchenTicketXml,
                KitchenTicketPrintXml.Write(model),
                cancellationToken);
        }
        catch (Exception)
        {
            // The comanda is already stored. A print queue failure must not undo it.
        }
    }

    private async Task PublishConfirmedSaleAsync(
        SalesOrder order,
        IReadOnlyList<SalesOrderLine> lines,
        CancellationToken cancellationToken)
    {
        if (_salePublisher is null || _tenantContext.TenantId is not Guid tenantId || lines.Count == 0)
            return;

        try
        {
            await _salePublisher.PublishAsync(
                tenantId,
                new MobileSaleNotice(
                    order.Id,
                    order.DiningTableId,
                    order.DiningTable?.Code ?? string.Empty,
                    "HOST",
                    (order.UpdatedAtUtc ?? DateTime.UtcNow).ToString("O"),
                    lines.Select(line => new MobileSaleLineNotice(
                        line.Id,
                        line.ProductId,
                        line.Product?.Name ?? "Producto",
                        line.Quantity,
                        line.UnitPrice,
                        line.Notes)).ToList()),
                null,
                cancellationToken);
        }
        catch (Exception)
        {
            // The browser sale is already stored. Notifying a tablet must not fail that request.
        }
    }
}

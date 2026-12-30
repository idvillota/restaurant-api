using Microsoft.EntityFrameworkCore;
using Restaurant.Application.Common.Interfaces;
using Restaurant.Application.Features.Inventory;
using Restaurant.Application.Features.Sales.SalesOrders;
using Restaurant.Domain.Entities;
using Restaurant.Domain.Enums;
using Restaurant.Infrastructure.Common;
using Restaurant.Infrastructure.Persistence;

namespace Restaurant.Infrastructure.Services;

public sealed class InventoryAvailabilityService : IInventoryAvailabilityService
{
    private readonly ApplicationDbContext _db;

    public InventoryAvailabilityService(ApplicationDbContext db) => _db = db;

    public async Task<StockAvailabilityResultDto> CheckLinesAsync(
        StockAvailabilityCheckDto dto,
        CancellationToken cancellationToken = default)
    {
        var mode = await StockControlHelper.GetModeAsync(_db, cancellationToken);
        if (!StockControlHelper.IsInventoryOn(mode))
            return new StockAvailabilityResultDto { IsAvailable = true };

        var demand = new ProductInventoryExpansion.HybridStockDemand();
        await AddDemandFromOpenOrdersAsync(demand, dto.SalesOrderId, mode, cancellationToken);
        await AddDemandFromLineDtosAsync(demand, dto.Lines, mode, cancellationToken);
        return await BuildHybridResultAsync(demand, cancellationToken);
    }

    public Task<StockAvailabilityResultDto> CheckKitchenBatchAsync(
        Guid salesOrderId,
        IReadOnlyList<AddSalesOrderLineDto> newLines,
        CancellationToken cancellationToken = default) =>
        CheckLinesAsync(
            new StockAvailabilityCheckDto
            {
                SalesOrderId = salesOrderId,
                Lines = newLines.Select(l => new StockCheckLineDto
                {
                    ProductId = l.ProductId,
                    Quantity = l.Quantity,
                    ExcludedIngredientIds = l.ExcludedIngredientIds,
                }).ToList(),
            },
            cancellationToken);

    public async Task<StockAvailabilityResultDto> CheckOrdersForPaymentAsync(
        IReadOnlyList<Guid> salesOrderIds,
        CancellationToken cancellationToken = default)
    {
        var orders = await LoadOrdersWithLinesAsync(salesOrderIds, cancellationToken);
        return await CheckOrdersForPaymentFromEntitiesAsync(orders, cancellationToken);
    }

    public async Task<StockAvailabilityResultDto> CheckOrdersForPaymentFromEntitiesAsync(
        IReadOnlyList<SalesOrder> orders,
        CancellationToken cancellationToken = default)
    {
        var mode = await StockControlHelper.GetModeAsync(_db, cancellationToken);
        if (!StockControlHelper.IsInventoryOn(mode))
            return new StockAvailabilityResultDto { IsAvailable = true };

        var demand = new ProductInventoryExpansion.HybridStockDemand();
        await AddDemandFromOrderEntitiesAsync(demand, orders, mode, cancellationToken);
        return await BuildHybridResultAsync(demand, cancellationToken);
    }

    public void EnsureAvailable(StockAvailabilityResultDto result)
    {
        if (result.IsAvailable)
            return;

        var details = string.Join(
            "; ",
            result.Shortages.Select(s =>
                $"{s.IngredientName}: faltan {s.Missing:N2} (disponible {s.Available:N2}, requiere {s.Required:N2})"));

        throw new InvalidOperationException(
            $"No hay inventario suficiente para completar la operación. {details}");
    }

    private async Task AddDemandFromOpenOrdersAsync(
        ProductInventoryExpansion.HybridStockDemand demand,
        Guid? excludeSalesOrderId,
        StockControlMode mode,
        CancellationToken cancellationToken)
    {
        var openOrderIds = await _db.SalesOrders
            .AsNoTracking()
            .Where(o => o.Status == SalesOrderStatus.Open)
            .Select(o => o.Id)
            .ToListAsync(cancellationToken);

        if (excludeSalesOrderId.HasValue)
            openOrderIds.Remove(excludeSalesOrderId.Value);

        if (openOrderIds.Count == 0)
            return;

        var lineSpecs = await _db.SalesOrderLines
            .AsNoTracking()
            .Where(l => openOrderIds.Contains(l.SalesOrderId) && l.SentToKitchenAtUtc != null)
            .Select(l => new
            {
                l.ProductId,
                l.Quantity,
                ExcludedIngredientIds = l.ExcludedIngredients.Select(e => e.IngredientId).ToList(),
            })
            .ToListAsync(cancellationToken);

        var specs = lineSpecs
            .Select(l => (l.ProductId, l.Quantity, l.ExcludedIngredientIds.ToHashSet()))
            .ToList();

        await AddDemandFromSpecsAsync(demand, specs, mode, cancellationToken);
    }

    private async Task<List<SalesOrder>> LoadOrdersWithLinesAsync(
        IReadOnlyList<Guid> salesOrderIds,
        CancellationToken cancellationToken) =>
        await _db.SalesOrders
            .AsNoTracking()
            .AsSplitQuery()
            .Where(o => salesOrderIds.Contains(o.Id))
            .Include(o => o.Lines)
            .ThenInclude(l => l.ExcludedIngredients)
            .ToListAsync(cancellationToken);

    private async Task AddDemandFromOrderEntitiesAsync(
        ProductInventoryExpansion.HybridStockDemand demand,
        IReadOnlyList<SalesOrder> orders,
        StockControlMode mode,
        CancellationToken cancellationToken)
    {
        var sentLines = orders
            .SelectMany(o => o.Lines.GroupBy(l => l.Id).Select(g => g.First()))
            .Where(l => l.SentToKitchenAtUtc is not null)
            .ToList();
        var lineIds = sentLines.Select(l => l.Id).ToList();
        var picks = lineIds.Count == 0
            ? []
            : await _db.SalesOrderLineChoices.AsNoTracking()
                .Where(c => lineIds.Contains(c.SalesOrderLineId))
                .Select(c => new { c.SalesOrderLineId, c.ProductId })
                .ToListAsync(cancellationToken);
        var byLine = picks
            .GroupBy(c => c.SalesOrderLineId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.ProductId).ToList());

        var lineSpecs = new List<(Guid ProductId, decimal Quantity, HashSet<Guid> Excluded)>();
        foreach (var line in sentLines)
        {
            if (byLine.TryGetValue(line.Id, out var chosen) && chosen.Count > 0)
            {
                foreach (var productId in chosen)
                    lineSpecs.Add((productId, line.Quantity, []));
                continue;
            }

            lineSpecs.Add((line.ProductId, line.Quantity, line.ExcludedIngredients.Select(e => e.IngredientId).ToHashSet()));
        }

        await AddDemandFromSpecsAsync(demand, lineSpecs, mode, cancellationToken);
    }

    private async Task AddDemandFromLineDtosAsync(
        ProductInventoryExpansion.HybridStockDemand demand,
        IReadOnlyList<StockCheckLineDto> lines,
        StockControlMode mode,
        CancellationToken cancellationToken)
    {
        var specs = lines.Select(l => (l.ProductId, l.Quantity, l.ExcludedIngredientIds.ToHashSet())).ToList();
        await AddDemandFromSpecsAsync(demand, specs, mode, cancellationToken);
    }

    private async Task AddDemandFromSpecsAsync(
        ProductInventoryExpansion.HybridStockDemand demand,
        IReadOnlyList<(Guid ProductId, decimal Quantity, HashSet<Guid> Excluded)> specs,
        StockControlMode mode,
        CancellationToken cancellationToken)
    {
        if (specs.Count == 0)
            return;

        var expansionSpecs = specs
            .Select(s => (s.ProductId, s.Quantity, s.Excluded))
            .ToList();

        await ProductInventoryExpansion.AddHybridDemandAsync(_db, demand, expansionSpecs, mode, cancellationToken);
    }

    private async Task<StockAvailabilityResultDto> BuildHybridResultAsync(
        ProductInventoryExpansion.HybridStockDemand demand,
        CancellationToken cancellationToken)
    {
        var ingredientResult = await BuildIngredientResultAsync(demand.Ingredients, cancellationToken);
        var unitResult = await BuildProductUnitResultAsync(demand.ProductUnits, cancellationToken);
        var shortages = ingredientResult.Shortages.Concat(unitResult.Shortages).ToList();
        return new StockAvailabilityResultDto
        {
            IsAvailable = shortages.Count == 0,
            Shortages = shortages,
        };
    }

    private async Task<StockAvailabilityResultDto> BuildIngredientResultAsync(
        Dictionary<Guid, decimal> requirements,
        CancellationToken cancellationToken)
    {
        if (requirements.Count == 0)
            return new StockAvailabilityResultDto { IsAvailable = true };

        var ingredientIds = requirements.Keys.ToList();
        var ingredients = await _db.Ingredients
            .AsNoTracking()
            .Where(i => ingredientIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, cancellationToken);

        var shortages = new List<IngredientShortageDto>();
        foreach (var (ingredientId, required) in requirements)
        {
            if (!ingredients.TryGetValue(ingredientId, out var ingredient))
                continue;

            var available = ingredient.StockQuantity ?? 0m;
            if (required <= available)
                continue;

            shortages.Add(
                new IngredientShortageDto
                {
                    IngredientId = ingredientId,
                    IngredientName = ingredient.Name,
                    Required = decimal.Round(required, 4),
                    Available = decimal.Round(available, 4),
                    Missing = decimal.Round(required - available, 4),
                });
        }

        return new StockAvailabilityResultDto
        {
            IsAvailable = shortages.Count == 0,
            Shortages = shortages,
        };
    }

    private async Task<StockAvailabilityResultDto> BuildProductUnitResultAsync(
        Dictionary<Guid, decimal> requirements,
        CancellationToken cancellationToken)
    {
        if (requirements.Count == 0)
            return new StockAvailabilityResultDto { IsAvailable = true };

        var productIds = requirements.Keys.ToList();
        var products = await _db.Products
            .AsNoTracking()
            .Where(p => productIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, cancellationToken);

        var shortages = new List<IngredientShortageDto>();
        foreach (var (productId, required) in requirements)
        {
            if (!products.TryGetValue(productId, out var product))
                continue;

            var available = product.StockQuantity;
            if (required <= available)
                continue;

            shortages.Add(
                new IngredientShortageDto
                {
                    IngredientId = productId,
                    IngredientName = product.Name,
                    Required = decimal.Round(required, 4),
                    Available = decimal.Round(available, 4),
                    Missing = decimal.Round(required - available, 4),
                });
        }

        return new StockAvailabilityResultDto
        {
            IsAvailable = shortages.Count == 0,
            Shortages = shortages,
        };
    }
}

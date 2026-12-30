using Microsoft.EntityFrameworkCore;
using Restaurant.Domain.Enums;
using Restaurant.Infrastructure.Persistence;

namespace Restaurant.Infrastructure.Common;

internal static class ProductInventoryExpansion
{
    internal sealed class ProductCompositionSnapshot
    {
        public required EProductType CompositionType { get; init; }
        public required bool TracksStock { get; init; }
        public required IReadOnlyList<(Guid IngredientId, decimal Quantity)> Recipe { get; init; }
        public required IReadOnlyList<(Guid ComponentProductId, decimal Quantity)> BundleLines { get; init; }
    }

    internal sealed class HybridStockDemand
    {
        public Dictionary<Guid, decimal> Ingredients { get; } = new();
        public Dictionary<Guid, decimal> ProductUnits { get; } = new();
    }

    internal static async Task AddIngredientDemandAsync(
        ApplicationDbContext db,
        Dictionary<Guid, decimal> requirements,
        IReadOnlyList<(Guid ProductId, decimal LineQuantity, HashSet<Guid> ExcludedIngredientIds)> specs,
        CancellationToken cancellationToken)
    {
        if (specs.Count == 0)
            return;

        var rootProductIds = specs.Select(s => s.ProductId).Distinct().ToList();
        var snapshots = await LoadCompositionSnapshotsAsync(db, rootProductIds, cancellationToken);

        foreach (var (productId, lineQuantity, excluded) in specs)
        {
            ExpandProductDemand(
                requirements,
                productId,
                lineQuantity,
                excluded,
                snapshots,
                []);
        }
    }

    /// <summary>
    /// Builds finished-goods demand for ProductUnits mode.
    /// Prepared/Resale consume their own units; bundles expand to component products.
    /// </summary>
    internal static async Task AddProductUnitDemandAsync(
        ApplicationDbContext db,
        Dictionary<Guid, decimal> requirements,
        IReadOnlyList<(Guid ProductId, decimal LineQuantity)> specs,
        CancellationToken cancellationToken)
    {
        if (specs.Count == 0)
            return;

        var rootProductIds = specs.Select(s => s.ProductId).Distinct().ToList();
        var snapshots = await LoadCompositionSnapshotsAsync(db, rootProductIds, cancellationToken);

        foreach (var (productId, lineQuantity) in specs)
        {
            ExpandProductUnitDemand(requirements, productId, lineQuantity, snapshots, []);
        }
    }

    /// <summary>
    /// Recipes deduct tracking ingredients. Products without a tracking recipe deduct units
    /// when <see cref="Product.TracksStock"/> is set, or when the tenant is legacy ProductUnits.
    /// </summary>
    internal static async Task AddHybridDemandAsync(
        ApplicationDbContext db,
        HybridStockDemand demand,
        IReadOnlyList<(Guid ProductId, decimal LineQuantity, HashSet<Guid> ExcludedIngredientIds)> specs,
        StockControlMode mode,
        CancellationToken cancellationToken)
    {
        if (specs.Count == 0)
            return;

        var rootProductIds = specs.Select(s => s.ProductId).Distinct().ToList();
        var snapshots = await LoadCompositionSnapshotsAsync(db, rootProductIds, cancellationToken);
        var ingredientTrack = await LoadIngredientTrackFlagsAsync(
            db,
            snapshots.Values.SelectMany(s => s.Recipe.Select(r => r.IngredientId)),
            cancellationToken);

        foreach (var (productId, lineQuantity, excluded) in specs)
        {
            ExpandHybridDemand(
                demand,
                productId,
                lineQuantity,
                excluded,
                snapshots,
                ingredientTrack,
                mode,
                []);
        }
    }

    private static void ExpandHybridDemand(
        HybridStockDemand demand,
        Guid productId,
        decimal multiplier,
        HashSet<Guid> excludedIngredientIds,
        IReadOnlyDictionary<Guid, ProductCompositionSnapshot> snapshots,
        IReadOnlyDictionary<Guid, bool> ingredientTracksStock,
        StockControlMode mode,
        HashSet<Guid> visitedProducts)
    {
        if (!visitedProducts.Add(productId))
            return;

        if (!snapshots.TryGetValue(productId, out var snapshot))
            return;

        if (snapshot.CompositionType == EProductType.Bundle)
        {
            foreach (var (componentProductId, componentQuantity) in snapshot.BundleLines)
            {
                ExpandHybridDemand(
                    demand,
                    componentProductId,
                    multiplier * componentQuantity,
                    [],
                    snapshots,
                    ingredientTracksStock,
                    mode,
                    visitedProducts);
            }

            return;
        }

        var trackingRecipe = snapshot.Recipe
            .Where(r => !excludedIngredientIds.Contains(r.IngredientId)
                && ingredientTracksStock.GetValueOrDefault(r.IngredientId, true))
            .ToList();

        if (trackingRecipe.Count > 0)
        {
            foreach (var (ingredientId, quantity) in trackingRecipe)
            {
                var needed = quantity * multiplier;
                demand.Ingredients[ingredientId] = demand.Ingredients.GetValueOrDefault(ingredientId) + needed;
            }

            return;
        }

        var deductUnits = snapshot.TracksStock || mode == StockControlMode.ProductUnits;
        if (!deductUnits)
            return;

        demand.ProductUnits[productId] = demand.ProductUnits.GetValueOrDefault(productId) + multiplier;
    }

    private static async Task<Dictionary<Guid, bool>> LoadIngredientTrackFlagsAsync(
        ApplicationDbContext db,
        IEnumerable<Guid> ingredientIds,
        CancellationToken cancellationToken)
    {
        var ids = ingredientIds.Distinct().ToList();
        if (ids.Count == 0)
            return [];

        return await db.Ingredients
            .AsNoTracking()
            .Where(i => ids.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, i => i.TracksStock, cancellationToken);
    }

    private static void ExpandProductUnitDemand(
        Dictionary<Guid, decimal> requirements,
        Guid productId,
        decimal multiplier,
        IReadOnlyDictionary<Guid, ProductCompositionSnapshot> snapshots,
        HashSet<Guid> visitedProducts)
    {
        if (!visitedProducts.Add(productId))
            return;

        if (!snapshots.TryGetValue(productId, out var snapshot))
            return;

        switch (snapshot.CompositionType)
        {
            case EProductType.Prepared:
            case EProductType.Resale:
                requirements[productId] = requirements.GetValueOrDefault(productId) + multiplier;
                break;

            case EProductType.Bundle:
                foreach (var (componentProductId, componentQuantity) in snapshot.BundleLines)
                {
                    ExpandProductUnitDemand(
                        requirements,
                        componentProductId,
                        multiplier * componentQuantity,
                        snapshots,
                        visitedProducts);
                }

                break;
        }
    }

    private static void ExpandProductDemand(
        Dictionary<Guid, decimal> requirements,
        Guid productId,
        decimal multiplier,
        HashSet<Guid> excludedIngredientIds,
        IReadOnlyDictionary<Guid, ProductCompositionSnapshot> snapshots,
        HashSet<Guid> visitedProducts)
    {
        if (!visitedProducts.Add(productId))
            return;

        if (!snapshots.TryGetValue(productId, out var snapshot))
            return;

        switch (snapshot.CompositionType)
        {
            case EProductType.Prepared:
            case EProductType.Resale:
                foreach (var (ingredientId, quantity) in snapshot.Recipe)
                {
                    if (excludedIngredientIds.Contains(ingredientId))
                        continue;

                    var needed = quantity * multiplier;
                    requirements[ingredientId] = requirements.GetValueOrDefault(ingredientId) + needed;
                }

                break;

            case EProductType.Bundle:
                foreach (var (componentProductId, componentQuantity) in snapshot.BundleLines)
                {
                    ExpandProductDemand(
                        requirements,
                        componentProductId,
                        multiplier * componentQuantity,
                        [],
                        snapshots,
                        visitedProducts);
                }

                break;
        }
    }

    internal static async Task<Dictionary<Guid, ProductCompositionSnapshot>> LoadCompositionSnapshotsAsync(
        ApplicationDbContext db,
        IReadOnlyList<Guid> rootProductIds,
        CancellationToken cancellationToken)
    {
        var pending = new Queue<Guid>(rootProductIds);
        var seen = new HashSet<Guid>();
        var products = new Dictionary<Guid, (EProductType CompositionType, bool TracksStock, List<(Guid, decimal)> Recipe, List<(Guid, decimal)> Bundle)>();

        while (pending.Count > 0)
        {
            var batch = new List<Guid>();
            while (pending.Count > 0 && batch.Count < 50)
            {
                var id = pending.Dequeue();
                if (seen.Add(id))
                    batch.Add(id);
            }

            if (batch.Count == 0)
                continue;

            var productRows = await db.Products
                .AsNoTracking()
                .Where(p => batch.Contains(p.Id))
                .Select(p => new { p.Id, p.CompositionType, p.TracksStock })
                .ToListAsync(cancellationToken);

            foreach (var row in productRows)
            {
                products[row.Id] = (row.CompositionType, row.TracksStock, [], []);
            }

            var recipeRows = await db.ProductIngredients
                .AsNoTracking()
                .Where(pi => batch.Contains(pi.ProductId))
                .Select(pi => new { pi.ProductId, pi.IngredientId, pi.Quantity })
                .ToListAsync(cancellationToken);

            foreach (var row in recipeRows)
            {
                if (products.TryGetValue(row.ProductId, out var entry))
                    entry.Recipe.Add((row.IngredientId, row.Quantity));
            }

            var bundleRows = await db.ProductBundleLines
                .AsNoTracking()
                .Where(bl => batch.Contains(bl.ProductId))
                .Select(bl => new { bl.ProductId, bl.ComponentProductId, bl.Quantity })
                .ToListAsync(cancellationToken);

            foreach (var row in bundleRows)
            {
                if (products.TryGetValue(row.ProductId, out var entry))
                {
                    entry.Bundle.Add((row.ComponentProductId, row.Quantity));
                    if (seen.Add(row.ComponentProductId))
                        pending.Enqueue(row.ComponentProductId);
                }
            }
        }

        return products.ToDictionary(
            kvp => kvp.Key,
            kvp => new ProductCompositionSnapshot
            {
                CompositionType = kvp.Value.CompositionType,
                TracksStock = kvp.Value.TracksStock,
                Recipe = kvp.Value.Recipe,
                BundleLines = kvp.Value.Bundle,
            });
    }
}

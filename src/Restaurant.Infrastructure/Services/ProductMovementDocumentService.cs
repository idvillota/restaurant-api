using AutoMapper;
using Microsoft.EntityFrameworkCore;
using Restaurant.Application.Common;
using Restaurant.Application.Common.Interfaces;
using Restaurant.Application.Common.Models;
using Restaurant.Application.Features.Inventory.ProductMovements;
using Restaurant.Domain.Entities;
using Restaurant.Domain.Enums;
using Restaurant.Infrastructure.Common;

namespace Restaurant.Infrastructure.Services;

public sealed class ProductMovementDocumentService : IProductMovementDocumentService
{
    private readonly IRepository<ProductMovementDocument> _documents;
    private readonly IRepository<ProductMovement> _lines;
    private readonly IRepository<Product> _products;
    private readonly IRepository<ProductMovementType> _movementTypes;
    private readonly ICurrentTenantContext _tenant;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;
    private readonly Persistence.ApplicationDbContext _db;

    public ProductMovementDocumentService(
        IRepository<ProductMovementDocument> documents,
        IRepository<ProductMovement> lines,
        IRepository<Product> products,
        IRepository<ProductMovementType> movementTypes,
        ICurrentTenantContext tenant,
        IUnitOfWork unitOfWork,
        IMapper mapper,
        Persistence.ApplicationDbContext db)
    {
        _documents = documents;
        _lines = lines;
        _products = products;
        _movementTypes = movementTypes;
        _tenant = tenant;
        _unitOfWork = unitOfWork;
        _mapper = mapper;
        _db = db;
    }

    public Task<PagedResult<ProductMovementDocumentListItemDto>> ListAsync(
        ListQuery query,
        CancellationToken cancellationToken = default) =>
        ListQueryHelpers.ToPagedResultAsync(
            _documents.Query().AsNoTracking(),
            query,
            q => PagedEntityQueries.ShapeProductMovementDocuments(q, query),
            entities => Task.FromResult<IReadOnlyList<ProductMovementDocumentListItemDto>>(
                _mapper.Map<IReadOnlyList<ProductMovementDocumentListItemDto>>(entities.ToList())),
            cancellationToken);

    public async Task<ProductMovementDocumentDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var entity = await _documents.Query()
            .AsNoTracking()
            .Include(d => d.MovementType)
            .Include(d => d.CreatedByUser)
            .Include(d => d.Lines)
            .ThenInclude(l => l.Product)
            .FirstOrDefaultAsync(d => d.Id == id, cancellationToken);

        return entity is null ? null : _mapper.Map<ProductMovementDocumentDto>(entity);
    }

    public async Task<ProductMovementDocumentDto> CreateAsync(
        CreateProductMovementDocumentDto dto,
        CancellationToken cancellationToken = default)
    {
        var mode = await StockControlHelper.GetModeAsync(_db, cancellationToken);
        if (mode != StockControlMode.ProductUnits)
            throw new InvalidOperationException(
                "Los movimientos de producto solo están disponibles cuando el control de stock es por unidades de producto.");

        if (dto.Lines.Count == 0)
            throw new InvalidOperationException("El documento debe incluir al menos un producto.");

        if (dto.Lines.Select(l => l.ProductId).Distinct().Count() != dto.Lines.Count)
            throw new InvalidOperationException("Cada producto solo puede aparecer una vez en el documento.");

        foreach (var line in dto.Lines)
        {
            if (line.Quantity <= 0)
                throw new InvalidOperationException("La cantidad de cada línea debe ser mayor que cero.");
        }

        var userId = _tenant.UserId;
        if (userId is null || userId == Guid.Empty)
            throw new InvalidOperationException("No se pudo determinar el usuario activo.");

        var documentNumber = await ResolveDocumentNumberAsync(dto.DocumentNumber, cancellationToken);

        var movementType = await _movementTypes.GetByIdAsync(dto.ProductMovementTypeId, cancellationToken);
        if (movementType is null || !movementType.IsActive)
            throw new InvalidOperationException("El tipo de movimiento no existe o está inactivo.");

        var productIds = dto.Lines.Select(l => l.ProductId).ToList();
        var products = await _products.Query()
            .Where(p => productIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, cancellationToken);

        foreach (var line in dto.Lines)
        {
            if (!products.TryGetValue(line.ProductId, out var product) || !product.IsActive)
                throw new InvalidOperationException("Uno de los productos no existe o está inactivo.");

            if (product.CompositionType is EProductType.Bundle or EProductType.ChoiceCombo)
                throw new InvalidOperationException(
                    $"No se puede mover el combo «{product.Name}». Use sus componentes por separado.");
        }

        if (!movementType.IsInput)
        {
            foreach (var line in dto.Lines)
            {
                var product = products[line.ProductId];
                if (product.StockQuantity < line.Quantity)
                    throw new InvalidOperationException($"Stock insuficiente para {product.Name}.");
            }
        }

        var occurredAtUtc = DateTime.UtcNow;
        var document = new ProductMovementDocument
        {
            Id = Guid.NewGuid(),
            ProductMovementTypeId = movementType.Id,
            DocumentNumber = documentNumber,
            Notes = dto.Notes?.Trim(),
            CreatedByUserId = userId.Value,
            OccurredAtUtc = occurredAtUtc,
        };

        await _documents.AddAsync(document, cancellationToken);

        foreach (var lineDto in dto.Lines)
        {
            var product = products[lineDto.ProductId];
            var stockBefore = product.StockQuantity;

            product.StockQuantity = movementType.IsInput
                ? InventoryCosting.AddStock(product.StockQuantity, lineDto.Quantity)
                : InventoryCosting.SubtractStock(product.StockQuantity, lineDto.Quantity);

            _products.Update(product);

            await _lines.AddAsync(
                new ProductMovement
                {
                    Id = Guid.NewGuid(),
                    ProductMovementDocumentId = document.Id,
                    ProductId = product.Id,
                    Quantity = lineDto.Quantity,
                    StockQuantitySnapshot = stockBefore,
                    UnitCostSnapshot = product.ManualCostPrice,
                },
                cancellationToken);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return (await GetByIdAsync(document.Id, cancellationToken))!;
    }

    public Task<string> SuggestNextDocumentNumberAsync(CancellationToken cancellationToken = default) =>
        GenerateMovementDocumentNumberAsync(DateTime.UtcNow, cancellationToken);

    private async Task<string> ResolveDocumentNumberAsync(
        string? raw,
        CancellationToken cancellationToken)
    {
        var trimmed = raw?.Trim() ?? string.Empty;
        if (trimmed.Length > 0)
            return trimmed;

        return await GenerateMovementDocumentNumberAsync(DateTime.UtcNow, cancellationToken);
    }

    /// <summary>PMOV-yyyyMMdd-0001 style, consecutive per tenant and Colombia calendar day.</summary>
    private async Task<string> GenerateMovementDocumentNumberAsync(
        DateTime atUtc,
        CancellationToken cancellationToken)
    {
        var dayPrefix = $"PMOV-{ColombiaTime.Stamp(atUtc, "yyyyMMdd")}-";
        var latestNumber = await _documents.Query()
            .AsNoTracking()
            .Where(d => d.DocumentNumber.StartsWith(dayPrefix))
            .OrderByDescending(d => d.DocumentNumber)
            .Select(d => d.DocumentNumber)
            .FirstOrDefaultAsync(cancellationToken);

        var next = 1;
        if (latestNumber is not null
            && latestNumber.Length > dayPrefix.Length
            && int.TryParse(latestNumber[dayPrefix.Length..], out var parsed)
            && parsed >= 1)
        {
            next = parsed + 1;
        }

        string candidate;
        do
        {
            candidate = $"{dayPrefix}{next:D4}";
            next++;
        }
        while (await _documents.Query().AnyAsync(d => d.DocumentNumber == candidate, cancellationToken));

        return candidate;
    }
}

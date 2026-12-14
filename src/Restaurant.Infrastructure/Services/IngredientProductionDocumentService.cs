using AutoMapper;
using Microsoft.EntityFrameworkCore;
using Restaurant.Application.Common;
using Restaurant.Application.Common.Interfaces;
using Restaurant.Application.Common.Models;
using Restaurant.Application.Features.Inventory.IngredientProductions;
using Restaurant.Domain.Entities;
using Restaurant.Domain.Enums;
using Restaurant.Infrastructure.Common;
using Restaurant.Infrastructure.Persistence;

namespace Restaurant.Infrastructure.Services;

public sealed class IngredientProductionDocumentService : IIngredientProductionDocumentService
{
    private readonly IRepository<IngredientProductionDocument> _documents;
    private readonly IRepository<IngredientProductionLine> _lines;
    private readonly IRepository<Ingredient> _ingredients;
    private readonly ICurrentTenantContext _tenant;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;
    private readonly ApplicationDbContext _db;

    public IngredientProductionDocumentService(
        IRepository<IngredientProductionDocument> documents,
        IRepository<IngredientProductionLine> lines,
        IRepository<Ingredient> ingredients,
        ICurrentTenantContext tenant,
        IUnitOfWork unitOfWork,
        IMapper mapper,
        ApplicationDbContext db)
    {
        _documents = documents;
        _lines = lines;
        _ingredients = ingredients;
        _tenant = tenant;
        _unitOfWork = unitOfWork;
        _mapper = mapper;
        _db = db;
    }

    public Task<PagedResult<IngredientProductionDocumentListItemDto>> ListAsync(
        ListQuery query,
        CancellationToken cancellationToken = default) =>
        ListQueryHelpers.ToPagedResultAsync(
            _documents.Query().AsNoTracking(),
            query,
            q => PagedEntityQueries.ShapeIngredientProductionDocuments(q, query),
            entities => Task.FromResult<IReadOnlyList<IngredientProductionDocumentListItemDto>>(
                _mapper.Map<IReadOnlyList<IngredientProductionDocumentListItemDto>>(entities.ToList())),
            cancellationToken);

    public async Task<IngredientProductionDocumentDto?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var entity = await _documents.Query()
            .AsNoTracking()
            .Include(d => d.CreatedByUser)
            .Include(d => d.Lines)
            .ThenInclude(l => l.Ingredient)
            .FirstOrDefaultAsync(d => d.Id == id, cancellationToken);

        return entity is null ? null : _mapper.Map<IngredientProductionDocumentDto>(entity);
    }

    public async Task<IngredientProductionDocumentDto> CreateAsync(
        CreateIngredientProductionDocumentDto dto,
        CancellationToken cancellationToken = default)
    {
        var mode = await StockControlHelper.GetModeAsync(_db, cancellationToken);
        if (mode != StockControlMode.Ingredients)
            throw new InvalidOperationException(
                "La producción de ingredientes solo está disponible con control por ingredientes.");

        if (dto.Lines.Count == 0)
            throw new InvalidOperationException("El documento debe incluir al menos un ingrediente.");

        if (dto.Lines.Select(l => l.IngredientId).Distinct().Count() != dto.Lines.Count)
            throw new InvalidOperationException("Cada ingrediente solo puede aparecer una vez.");

        foreach (var line in dto.Lines)
        {
            if (line.Quantity <= 0)
                throw new InvalidOperationException("La cantidad de cada línea debe ser mayor que cero.");
        }

        var userId = _tenant.UserId;
        if (userId is null || userId == Guid.Empty)
            throw new InvalidOperationException("No se pudo determinar el usuario activo.");

        var documentNumber = await ResolveDocumentNumberAsync(dto.DocumentNumber, cancellationToken);
        var ingredientIds = dto.Lines.Select(l => l.IngredientId).ToList();
        var ingredients = await _ingredients.Query()
            .Where(i => ingredientIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, cancellationToken);

        foreach (var line in dto.Lines)
        {
            if (!ingredients.TryGetValue(line.IngredientId, out var ingredient) || !ingredient.IsActive)
                throw new InvalidOperationException("Uno de los ingredientes no existe o está inactivo.");
        }

        var document = new IngredientProductionDocument
        {
            Id = Guid.NewGuid(),
            DocumentNumber = documentNumber,
            Notes = dto.Notes?.Trim(),
            CreatedByUserId = userId.Value,
            OccurredAtUtc = DateTime.UtcNow,
        };

        await _documents.AddAsync(document, cancellationToken);

        foreach (var lineDto in dto.Lines)
        {
            var ingredient = ingredients[lineDto.IngredientId];
            var stockBefore = ingredient.StockQuantity;
            ingredient.StockQuantity = InventoryCosting.AddStock(ingredient.StockQuantity, lineDto.Quantity);
            _ingredients.Update(ingredient);

            await _lines.AddAsync(
                new IngredientProductionLine
                {
                    Id = Guid.NewGuid(),
                    IngredientProductionDocumentId = document.Id,
                    IngredientId = ingredient.Id,
                    Quantity = lineDto.Quantity,
                    StockQuantitySnapshot = stockBefore ?? 0,
                },
                cancellationToken);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return (await GetByIdAsync(document.Id, cancellationToken))!;
    }

    public Task<string> SuggestNextDocumentNumberAsync(CancellationToken cancellationToken = default) =>
        GenerateDocumentNumberAsync(DateTime.UtcNow, cancellationToken);

    private async Task<string> ResolveDocumentNumberAsync(string? raw, CancellationToken cancellationToken)
    {
        var trimmed = raw?.Trim() ?? string.Empty;
        if (trimmed.Length > 0)
            return trimmed;

        return await GenerateDocumentNumberAsync(DateTime.UtcNow, cancellationToken);
    }

    /// <summary>PROD-yyyyMMdd-0001, consecutive per tenant and Colombia calendar day.</summary>
    private async Task<string> GenerateDocumentNumberAsync(DateTime atUtc, CancellationToken cancellationToken)
    {
        var dayPrefix = $"PROD-{ColombiaTime.Stamp(atUtc, "yyyyMMdd")}-";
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

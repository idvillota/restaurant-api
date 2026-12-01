using AutoMapper;
using Microsoft.EntityFrameworkCore;
using Restaurant.Application.Common.Interfaces;
using Restaurant.Application.Common.Models;
using Restaurant.Application.Features.Inventory.ProductMovementTypes;
using Restaurant.Domain.Entities;
using Restaurant.Domain.Enums;
using Restaurant.Infrastructure.Common;

namespace Restaurant.Infrastructure.Services;

public sealed class ProductMovementTypeService : IProductMovementTypeService
{
    private readonly IRepository<ProductMovementType> _types;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;
    private readonly Persistence.ApplicationDbContext _db;

    public ProductMovementTypeService(
        IRepository<ProductMovementType> types,
        IUnitOfWork unitOfWork,
        IMapper mapper,
        Persistence.ApplicationDbContext db)
    {
        _types = types;
        _unitOfWork = unitOfWork;
        _mapper = mapper;
        _db = db;
    }

    public Task<PagedResult<ProductMovementTypeDto>> ListAsync(ListQuery query, CancellationToken cancellationToken = default) =>
        ListQueryHelpers.ToPagedResultAsync(
            _types.Query().AsNoTracking(),
            query,
            q => PagedEntityQueries.ShapeProductMovementTypes(q, query),
            entities => Task.FromResult<IReadOnlyList<ProductMovementTypeDto>>(
                _mapper.Map<IReadOnlyList<ProductMovementTypeDto>>(entities.ToList())),
            cancellationToken);

    public async Task<ProductMovementTypeDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var entity = await _types.Query().AsNoTracking().FirstOrDefaultAsync(t => t.Id == id, cancellationToken);
        return entity is null ? null : _mapper.Map<ProductMovementTypeDto>(entity);
    }

    public async Task<ProductMovementTypeDto> CreateAsync(
        CreateProductMovementTypeDto dto,
        CancellationToken cancellationToken = default)
    {
        await EnsureProductUnitsModeAsync(cancellationToken);

        var name = dto.Name.Trim();
        if (await _types.Query().AnyAsync(t => t.IsActive && t.Name == name, cancellationToken))
            throw new InvalidOperationException("Ya existe un tipo de movimiento activo con este nombre.");

        var entity = new ProductMovementType
        {
            Id = Guid.NewGuid(),
            Name = name,
            Description = dto.Description?.Trim(),
            IsInput = dto.IsInput,
            IsActive = true,
        };

        await _types.AddAsync(entity, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return _mapper.Map<ProductMovementTypeDto>(entity);
    }

    public async Task<ProductMovementTypeDto?> UpdateAsync(
        Guid id,
        UpdateProductMovementTypeDto dto,
        CancellationToken cancellationToken = default)
    {
        await EnsureProductUnitsModeAsync(cancellationToken);

        var entity = await _types.GetByIdAsync(id, cancellationToken);
        if (entity is null)
            return null;

        var name = dto.Name.Trim();
        if (await _types.Query().AnyAsync(t => t.Id != id && t.IsActive && t.Name == name, cancellationToken))
            throw new InvalidOperationException("Otro tipo de movimiento activo ya usa este nombre.");

        entity.Name = name;
        entity.Description = dto.Description?.Trim();
        entity.IsInput = dto.IsInput;
        entity.IsActive = dto.IsActive;
        _types.Update(entity);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return _mapper.Map<ProductMovementTypeDto>(entity);
    }

    public async Task<bool> SoftDeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await EnsureProductUnitsModeAsync(cancellationToken);

        var entity = await _types.GetByIdAsync(id, cancellationToken);
        if (entity is null || !entity.IsActive)
            return false;

        entity.IsActive = false;
        _types.Update(entity);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }

    private async Task EnsureProductUnitsModeAsync(CancellationToken cancellationToken)
    {
        var mode = await StockControlHelper.GetModeAsync(_db, cancellationToken);
        if (mode != StockControlMode.ProductUnits)
            throw new InvalidOperationException(
                "Los movimientos de producto solo están disponibles cuando el control de stock es por unidades de producto.");
    }
}

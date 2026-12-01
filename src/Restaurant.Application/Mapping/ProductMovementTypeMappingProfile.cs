using AutoMapper;
using Restaurant.Application.Features.Inventory.ProductMovementTypes;
using Restaurant.Domain.Entities;

namespace Restaurant.Application.Mapping;

public sealed class ProductMovementTypeMappingProfile : Profile
{
    public ProductMovementTypeMappingProfile() =>
        CreateMap<ProductMovementType, ProductMovementTypeDto>();
}

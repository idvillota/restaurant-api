using AutoMapper;
using Restaurant.Application.Features.Inventory.ProductMovements;
using Restaurant.Domain.Entities;

namespace Restaurant.Application.Mapping;

public sealed class ProductMovementDocumentMappingProfile : Profile
{
    public ProductMovementDocumentMappingProfile()
    {
        CreateMap<ProductMovementDocument, ProductMovementDocumentListItemDto>()
            .ForMember(d => d.MovementTypeName, o => o.MapFrom(s => s.MovementType.Name))
            .ForMember(d => d.IsInput, o => o.MapFrom(s => s.MovementType.IsInput))
            .ForMember(d => d.LineCount, o => o.MapFrom(s => s.Lines.Count))
            .ForMember(d => d.CreatedByUserEmail, o => o.MapFrom(s => s.CreatedByUser.Email));

        CreateMap<ProductMovementDocument, ProductMovementDocumentDto>()
            .IncludeBase<ProductMovementDocument, ProductMovementDocumentListItemDto>();

        CreateMap<ProductMovement, ProductMovementLineDto>()
            .ForMember(d => d.ProductName, o => o.MapFrom(s => s.Product.Name));
    }
}

using AutoMapper;
using Restaurant.Application.Features.Inventory.IngredientProductions;
using Restaurant.Domain.Entities;

namespace Restaurant.Application.Mapping;

public sealed class IngredientProductionDocumentMappingProfile : Profile
{
    public IngredientProductionDocumentMappingProfile()
    {
        CreateMap<IngredientProductionDocument, IngredientProductionDocumentListItemDto>()
            .ForMember(d => d.LineCount, o => o.MapFrom(s => s.Lines.Count))
            .ForMember(d => d.CreatedByUserEmail, o => o.MapFrom(s => s.CreatedByUser.Email));

        CreateMap<IngredientProductionDocument, IngredientProductionDocumentDto>()
            .IncludeBase<IngredientProductionDocument, IngredientProductionDocumentListItemDto>();

        CreateMap<IngredientProductionLine, IngredientProductionLineDto>()
            .ForMember(d => d.IngredientName, o => o.MapFrom(s => s.Ingredient.Name));
    }
}

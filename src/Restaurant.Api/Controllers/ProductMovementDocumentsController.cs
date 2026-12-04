using Microsoft.AspNetCore.Mvc;
using Restaurant.Api.Authorization;
using Restaurant.Application.Authorization;
using Restaurant.Application.Common.Interfaces;
using Restaurant.Application.Common.Models;
using Restaurant.Application.Features.Inventory.ProductMovements;

namespace Restaurant.Api.Controllers;

[ApiController]
[RequireFeature(FeatureCodes.InventoryProductMovements)]
[Route("api/[controller]")]
public sealed class ProductMovementDocumentsController : ControllerBase
{
    private readonly IProductMovementDocumentService _service;

    public ProductMovementDocumentsController(IProductMovementDocumentService service) => _service = service;

    [HttpGet]
    public async Task<ActionResult<PagedResult<ProductMovementDocumentListItemDto>>> List(
        [FromQuery] ListQuery query,
        CancellationToken cancellationToken = default) =>
        Ok(await _service.ListAsync(query, cancellationToken));

    [HttpGet("next-document-number")]
    public async Task<ActionResult<object>> SuggestNextDocumentNumber(CancellationToken cancellationToken = default) =>
        Ok(new { documentNumber = await _service.SuggestNextDocumentNumberAsync(cancellationToken) });

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ProductMovementDocumentDto>> GetById(Guid id, CancellationToken cancellationToken = default)
    {
        var item = await _service.GetByIdAsync(id, cancellationToken);
        return item is null ? NotFound() : Ok(item);
    }

    [HttpPost]
    public async Task<ActionResult<ProductMovementDocumentDto>> Create(
        [FromBody] CreateProductMovementDocumentDto dto,
        CancellationToken cancellationToken = default)
    {
        if (!ModelState.IsValid)
            return ValidationProblem(ModelState);
        try
        {
            var created = await _service.CreateAsync(dto, cancellationToken);
            return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }
}

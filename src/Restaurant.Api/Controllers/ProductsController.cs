using Microsoft.AspNetCore.Mvc;
using Restaurant.Api.Authorization;
using Restaurant.Application.Authorization;
using Restaurant.Application.Common;
using Restaurant.Application.Common.Interfaces;
using Restaurant.Application.Common.Models;
using Restaurant.Application.Features.Catalog;
using Restaurant.Application.Features.Catalog.Products;

namespace Restaurant.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class ProductsController : ControllerBase
{
    private readonly IProductService _products;

    public ProductsController(IProductService products) => _products = products;

    [HttpGet]
    [RequireSalonCatalogProductsRead]
    public async Task<ActionResult<PagedResult<ProductListItemDto>>> List(
        [FromQuery] ListQuery query,
        CancellationToken cancellationToken = default) =>
        Ok(await _products.ListAsync(query, cancellationToken));

    [HttpGet("stock-pdf")]
    [RequireSalonCatalogProductsRead]
    public async Task<IActionResult> DownloadStockPdf(
        [FromQuery] bool includeInactive = false,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var pdf = await _products.BuildStockPdfAsync(includeInactive, cancellationToken);
            return File(pdf, "application/pdf", $"stock-productos-{ColombiaTime.NowStamp("yyyy-MM-dd")}.pdf");
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet("menu")]
    [RequireSalonCatalogProductsRead]
    public async Task<ActionResult<ProductMenuDto>> GetMenu(CancellationToken cancellationToken = default)
    {
        try
        {
            return Ok(await _products.GetMenuAsync(cancellationToken));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet("by-barcode/{barcode}")]
    [RequireSalonCatalogProductsRead]
    public async Task<ActionResult<ProductListItemDto>> GetByBarcode(
        string barcode,
        CancellationToken cancellationToken = default)
    {
        var item = await _products.GetByBarcodeAsync(barcode, cancellationToken);
        return item is null ? NotFound(new { message = "No hay un producto activo con ese código." }) : Ok(item);
    }

    [HttpGet("{id:guid}")]
    [RequireSalonCatalogProductsRead]
    public async Task<ActionResult<ProductListItemDto>> GetById(Guid id, CancellationToken cancellationToken = default)
    {
        var item = await _products.GetByIdAsync(id, cancellationToken);
        return item is null ? NotFound() : Ok(item);
    }

    [HttpPost]
    [RequireFeature(FeatureCodes.CatalogProducts)]
    public async Task<ActionResult<ProductListItemDto>> Create(
        [FromBody] CreateProductDto dto,
        CancellationToken cancellationToken = default)
    {
        if (!ModelState.IsValid)
            return ValidationProblem(ModelState);
        try
        {
            var created = await _products.CreateAsync(dto, cancellationToken);
            return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }

    [HttpPut("{id:guid}")]
    [RequireFeature(FeatureCodes.CatalogProducts)]
    public async Task<ActionResult<ProductListItemDto>> Update(
        Guid id,
        [FromBody] UpdateProductDto dto,
        CancellationToken cancellationToken = default)
    {
        if (!ModelState.IsValid)
            return ValidationProblem(ModelState);
        try
        {
            var updated = await _products.UpdateAsync(id, dto, cancellationToken);
            return updated is null ? NotFound() : Ok(updated);
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }

    [HttpDelete("{id:guid}")]
    [RequireFeature(FeatureCodes.CatalogProducts)]
    public async Task<IActionResult> SoftDelete(Guid id, CancellationToken cancellationToken = default)
    {
        var ok = await _products.SoftDeleteAsync(id, cancellationToken);
        return ok ? NoContent() : NotFound();
    }

    [HttpGet("{id:guid}/recipe")]
    [RequireSalonCatalogProductsRead]
    public async Task<ActionResult<ProductRecipeDto>> GetRecipe(Guid id, CancellationToken cancellationToken = default)
    {
        var recipe = await _products.GetRecipeAsync(id, cancellationToken);
        return recipe is null ? NotFound() : Ok(recipe);
    }

    [HttpPut("{id:guid}/image")]
    [RequireFeature(FeatureCodes.CatalogProducts)]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<ActionResult<ProductListItemDto>> SetImage(
        Guid id,
        IFormFile file,
        CancellationToken cancellationToken = default)
    {
        if (file.Length == 0)
            return BadRequest(new { message = "Image file is required." });

        try
        {
            await using var stream = file.OpenReadStream();
            var updated = await _products.SetImageAsync(id, stream, file.FileName, cancellationToken);
            return updated is null ? NotFound() : Ok(updated);
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }

    [HttpDelete("{id:guid}/image")]
    [RequireFeature(FeatureCodes.CatalogProducts)]
    public async Task<ActionResult<ProductListItemDto>> RemoveImage(Guid id, CancellationToken cancellationToken = default)
    {
        var updated = await _products.RemoveImageAsync(id, cancellationToken);
        return updated is null ? NotFound() : Ok(updated);
    }

    [HttpPut("{id:guid}/recipe")]
    [RequireFeature(FeatureCodes.CatalogProducts)]
    public async Task<ActionResult<ProductRecipeDto>> SetRecipe(
        Guid id,
        [FromBody] SetProductRecipeDto dto,
        CancellationToken cancellationToken = default)
    {
        if (!ModelState.IsValid)
            return ValidationProblem(ModelState);
        try
        {
            var recipe = await _products.SetRecipeAsync(id, dto, cancellationToken);
            return recipe is null ? NotFound() : Ok(recipe);
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }

    [HttpGet("{id:guid}/choices")]
    [RequireSalonCatalogProductsRead]
    public async Task<ActionResult<ChoiceComboDto>> GetChoices(Guid id, CancellationToken cancellationToken = default)
    {
        var combo = await _products.GetChoiceComboAsync(id, cancellationToken);
        return combo is null ? NotFound() : Ok(combo);
    }

    [HttpGet("{id:guid}/bundle")]
    [RequireSalonCatalogProductsRead]
    public async Task<ActionResult<ProductBundleDto>> GetBundle(Guid id, CancellationToken cancellationToken = default)
    {
        var bundle = await _products.GetBundleAsync(id, cancellationToken);
        return bundle is null ? NotFound() : Ok(bundle);
    }

    [HttpPut("{id:guid}/bundle")]
    [RequireFeature(FeatureCodes.CatalogProducts)]
    public async Task<ActionResult<ProductBundleDto>> SetBundle(
        Guid id,
        [FromBody] SetProductBundleDto dto,
        CancellationToken cancellationToken = default)
    {
        if (!ModelState.IsValid)
            return ValidationProblem(ModelState);
        try
        {
            var bundle = await _products.SetBundleAsync(id, dto, cancellationToken);
            return bundle is null ? NotFound() : Ok(bundle);
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }
}

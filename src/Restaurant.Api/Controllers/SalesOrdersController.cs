using Microsoft.AspNetCore.Mvc;
using Restaurant.Api.Authorization;
using Restaurant.Application.Authorization;
using Restaurant.Application.Common.Interfaces;
using Restaurant.Application.Features.Crm.Customers;
using Restaurant.Application.Features.Sales.SalesOrders;
using Restaurant.Infrastructure.Authorization;

namespace Restaurant.Api.Controllers;

[ApiController]
[RequireFeature(FeatureCodes.ServiceSalon)]
[Route("api/[controller]")]
public sealed class SalesOrdersController : ControllerBase
{
    private readonly ISalesOrderService _service;
    private readonly ICustomerService _customers;

    public SalesOrdersController(ISalesOrderService service, ICustomerService customers)
    {
        _service = service;
        _customers = customers;
    }

    [HttpGet("tables")]
    public async Task<ActionResult<IReadOnlyList<TableServiceSummaryDto>>> ListTables(
        CancellationToken cancellationToken = default) =>
        Ok(await _service.ListTableSummariesAsync(cancellationToken));

    [HttpGet("table/{tableId:guid}/open")]
    public async Task<ActionResult<SalesOrderDto>> GetOpenByTable(
        Guid tableId,
        CancellationToken cancellationToken = default)
    {
        var order = await _service.GetOpenByTableIdAsync(tableId, cancellationToken);
        return order is null ? NotFound() : Ok(order);
    }

    [HttpGet("delivery-customers")]
    public async Task<IActionResult> FindDeliveryCustomer(
        [FromQuery] string? taxId,
        [FromQuery] string? name,
        CancellationToken cancellationToken = default)
    {
        var normalized = CustomerTaxId.Normalize(taxId);
        if (normalized is not null)
        {
            if (CustomerTaxId.IsConsumidorFinal(normalized))
                return Conflict(new { message = "No use consumidor final para un domicilio." });

            var item = await _customers.FindByTaxIdAsync(normalized, cancellationToken);
            return item is null ? NotFound() : Ok(item);
        }

        var term = name?.Trim() ?? string.Empty;
        if (term.Length < 3)
            return BadRequest(new { message = "Indique el documento o al menos 3 letras del nombre." });

        var matches = await _customers.FindByNameAsync(term, cancellationToken);
        return Ok(matches);
    }

    [HttpPost("delivery")]
    public async Task<ActionResult<SalesOrderDto>> StartDelivery(
        [FromBody] StartDeliveryCustomerDto dto,
        CancellationToken cancellationToken = default)
    {
        if (!ModelState.IsValid)
            return ValidationProblem(ModelState);

        try
        {
            var created = await _service.StartDeliveryOrderAsync(dto, cancellationToken);
            return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }

    [HttpGet("counter")]
    public async Task<ActionResult<IReadOnlyList<CounterOrderSummaryDto>>> ListCounter(
        CancellationToken cancellationToken = default) =>
        Ok(await _service.ListCounterOrdersAsync(cancellationToken));

    [HttpPost("counter")]
    public async Task<ActionResult<SalesOrderDto>> StartCounter(
        [FromBody] StartCounterOrderDto dto,
        CancellationToken cancellationToken = default)
    {
        if (!ModelState.IsValid)
            return ValidationProblem(ModelState);

        try
        {
            var created = await _service.StartCounterOrderAsync(dto, cancellationToken);
            return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }

    [HttpPost("{id:guid}/counter/ready")]
    public async Task<ActionResult<SalesOrderDto>> MarkCounterReady(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var updated = await _service.MarkCounterReadyAsync(id, cancellationToken);
            return updated is null ? NotFound() : Ok(updated);
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }

    [HttpPost("{id:guid}/counter/handover")]
    public async Task<ActionResult<SalesOrderDto>> HandOverCounter(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var updated = await _service.HandOverCounterOrderAsync(id, cancellationToken);
            return updated is null ? NotFound() : Ok(updated);
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }

    [HttpPost("{id:guid}/counter/abandon")]
    public async Task<ActionResult<SalesOrderDto>> AbandonCounter(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var updated = await _service.AbandonCounterOrderAsync(id, cancellationToken);
            return updated is null ? NotFound() : Ok(updated);
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }

    [HttpPost("table/{tableId:guid}")]
    public async Task<ActionResult<SalesOrderDto>> StartForTable(
        Guid tableId,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var created = await _service.StartOrderForTableAsync(tableId, cancellationToken);
            return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<SalesOrderDto>> GetById(Guid id, CancellationToken cancellationToken = default)
    {
        var item = await _service.GetByIdAsync(id, cancellationToken);
        return item is null ? NotFound() : Ok(item);
    }

    [HttpPost("{id:guid}/confirm")]
    public async Task<ActionResult<ConfirmSalesOrderResultDto>> ConfirmOrder(
        Guid id,
        [FromBody] ConfirmSalesOrderDto dto,
        CancellationToken cancellationToken = default)
    {
        if (!ModelState.IsValid)
            return ValidationProblem(ModelState);

        try
        {
            var result = await _service.ConfirmOrderAsync(id, dto, cancellationToken);
            return result is null ? NotFound() : Ok(result);
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
        catch (Exception ex)
        {
            // Kitchen PDF / file storage failures otherwise return empty 500 under env "dev".
            return StatusCode(
                StatusCodes.Status500InternalServerError,
                new { message = $"No se pudo enviar a cocina (PDF/almacenamiento): {ex.Message}" });
        }
    }

    [HttpDelete("{orderId:guid}/lines/{lineId:guid}")]
    public async Task<ActionResult<SalesOrderDto>> RemovePendingLine(
        Guid orderId,
        Guid lineId,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var updated = await _service.RemovePendingLineAsync(orderId, lineId, cancellationToken);
            return updated is null ? NotFound() : Ok(updated);
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }

    [HttpPatch("{orderId:guid}/lines/{lineId:guid}/quantity")]
    public async Task<ActionResult<SalesOrderDto>> UpdatePendingLineQuantity(
        Guid orderId,
        Guid lineId,
        [FromBody] UpdatePendingLineQuantityDto dto,
        CancellationToken cancellationToken = default)
    {
        if (!ModelState.IsValid)
            return ValidationProblem(ModelState);

        try
        {
            var updated = await _service.UpdatePendingLineQuantityAsync(
                orderId,
                lineId,
                dto.Quantity,
                cancellationToken);
            return updated is null ? NotFound() : Ok(updated);
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }

    [HttpPost("{id:guid}/lines")]
    public async Task<ActionResult<SalesOrderDto>> AddLine(
        Guid id,
        [FromBody] AddSalesOrderLineDto dto,
        CancellationToken cancellationToken = default)
    {
        if (!ModelState.IsValid)
            return ValidationProblem(ModelState);

        try
        {
            var updated = await _service.AddLineAsync(id, dto, cancellationToken);
            return updated is null ? NotFound() : Ok(updated);
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }

    [HttpPost("{id:guid}/complete")]
    public async Task<ActionResult<SalesOrderDto>> Complete(Guid id, CancellationToken cancellationToken = default)
    {
        try
        {
            var updated = await _service.CompleteAsync(id, cancellationToken);
            return updated is null ? NotFound() : Ok(updated);
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }

    [HttpPost("{id:guid}/relocate")]
    [RequireFeature(FeatureCodes.ServiceRelocateTable)]
    public async Task<ActionResult<RelocateOrderResultDto>> Relocate(
        Guid id,
        [FromBody] RelocateOrderDto dto,
        CancellationToken cancellationToken = default)
    {
        if (!ModelState.IsValid)
            return ValidationProblem(ModelState);

        try
        {
            var result = await _service.RelocateOrderAsync(id, dto, cancellationToken);
            if (result is null)
                return NotFound();

            if (result.Action == RelocateOrderActions.MergeRequired)
                return Conflict(result);

            return Ok(result);
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }

    [HttpPost("{id:guid}/cancel-lines")]
    [RequireFeature(FeatureCodes.ServiceCancelOrder)]
    public async Task<ActionResult<CancelSalesOrderResultDto>> CancelLines(
        Guid id,
        [FromBody] CancelSalesOrderLinesDto dto,
        CancellationToken cancellationToken = default)
    {
        if (!ModelState.IsValid)
            return ValidationProblem(ModelState);

        try
        {
            var result = await _service.CancelLinesAsync(id, dto, cancellationToken);
            return result is null ? NotFound() : Ok(result);
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
        catch (Exception ex)
        {
            return StatusCode(
                StatusCodes.Status500InternalServerError,
                new { message = $"No se pudo anular productos (PDF/almacenamiento): {ex.Message}" });
        }
    }

    [HttpPost("{id:guid}/void")]
    [RequireFeature(FeatureCodes.ServiceCancelOrder)]
    public async Task<ActionResult<CancelSalesOrderResultDto>> VoidOrder(
        Guid id,
        [FromBody] VoidSalesOrderDto dto,
        CancellationToken cancellationToken = default)
    {
        if (!ModelState.IsValid)
            return ValidationProblem(ModelState);

        try
        {
            var existing = await _service.GetByIdAsync(id, cancellationToken);
            if (existing is null)
                return NotFound();

            // Empty open order: only tenant Administrator may void to free the table.
            var hasActiveLines = existing.Lines.Any(l => l.Quantity > 0);
            if (!hasActiveLines && !UserIsTenantAdministrator())
            {
                return StatusCode(
                    StatusCodes.Status403Forbidden,
                    new
                    {
                        message = existing.IsCounterPickup
                            ? "Solo un administrador puede anular un pedido de mostrador vacío."
                            : "Solo un administrador puede liberar una mesa con pedido vacío.",
                    });
            }

            var result = await _service.VoidOrderAsync(id, dto, cancellationToken);
            return result is null ? NotFound() : Ok(result);
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
        catch (Exception ex)
        {
            return StatusCode(
                StatusCodes.Status500InternalServerError,
                new { message = $"No se pudo anular el pedido (PDF/almacenamiento): {ex.Message}" });
        }
    }

    private bool UserIsTenantAdministrator()
    {
        return User.IsInRole(SystemRoles.Administrator) || User.IsInRole(SystemRoles.Owner);
    }
}

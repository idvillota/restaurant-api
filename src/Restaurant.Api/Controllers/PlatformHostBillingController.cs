using Microsoft.AspNetCore.Mvc;
using Restaurant.Api.Authorization;
using Restaurant.Application.Common.Interfaces;
using Restaurant.Application.Features.HostBilling;

namespace Restaurant.Api.Controllers;

[ApiController]
[Route("api/platform/host-billing")]
[RequirePlatformConsole]
public sealed class PlatformHostBillingController : ControllerBase
{
    private readonly IHostBillingService _billing;

    public PlatformHostBillingController(IHostBillingService billing) => _billing = billing;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<PlatformHostBillingRowDto>>> List(
        CancellationToken cancellationToken) =>
        Ok(await _billing.ListPlatformAsync(cancellationToken));

    [HttpGet("pay-settings")]
    public async Task<ActionResult<HostBillingPaySettingsDto>> GetPaySettings(
        CancellationToken cancellationToken) =>
        Ok(await _billing.GetPaySettingsAsync(cancellationToken));

    [HttpPut("pay-settings")]
    public async Task<ActionResult<HostBillingPaySettingsDto>> UpdatePaySettings(
        [FromBody] UpdateHostBillingPaySettingsDto dto,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await _billing.UpdatePaySettingsAsync(dto, cancellationToken));
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }

    [HttpPut("tenants/{tenantId:guid}/fee")]
    public async Task<IActionResult> SetFee(
        Guid tenantId,
        [FromBody] UpdateTenantHostFeeDto dto,
        CancellationToken cancellationToken)
    {
        try
        {
            await _billing.SetTenantFeeAsync(tenantId, dto.MonthlyHostFee, cancellationToken);
            return NoContent();
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }

    [HttpPost("invoices/{invoiceId:guid}/paid")]
    public async Task<IActionResult> MarkPaid(
        Guid invoiceId,
        [FromBody] HostBillingReviewNoteDto? dto,
        CancellationToken cancellationToken)
    {
        try
        {
            await _billing.MarkPaidAsync(invoiceId, dto?.Note, cancellationToken);
            return NoContent();
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }

    [HttpPost("invoices/{invoiceId:guid}/reject")]
    public async Task<IActionResult> Reject(
        Guid invoiceId,
        [FromBody] HostBillingReviewNoteDto? dto,
        CancellationToken cancellationToken)
    {
        try
        {
            await _billing.RejectReviewAsync(invoiceId, dto?.Note, cancellationToken);
            return NoContent();
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }
}

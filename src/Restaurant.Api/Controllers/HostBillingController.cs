using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Restaurant.Api.Authorization;
using Restaurant.Application.Authorization;
using Restaurant.Application.Common.Interfaces;
using Restaurant.Application.Features.HostBilling;

namespace Restaurant.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/host-billing")]
public sealed class HostBillingController : ControllerBase
{
    private readonly IHostBillingService _billing;

    public HostBillingController(IHostBillingService billing) => _billing = billing;

    [HttpGet("access")]
    public async Task<ActionResult<HostBillingAccessDto>> Access(CancellationToken cancellationToken) =>
        Ok(await _billing.GetAccessAsync(cancellationToken));

    [HttpGet("current")]
    [RequireFeature(FeatureCodes.BillingHostPay)]
    public async Task<ActionResult<HostBillingInvoiceDto>> Current(CancellationToken cancellationToken)
    {
        var invoice = await _billing.GetCurrentInvoiceAsync(cancellationToken);
        if (invoice is null)
            return NotFound(new { message = "Este local no tiene una membresía HOST configurada." });
        return Ok(invoice);
    }

    [HttpPost("current/submit-review")]
    [RequireFeature(FeatureCodes.BillingHostPay)]
    public async Task<IActionResult> SubmitReview(CancellationToken cancellationToken)
    {
        try
        {
            await _billing.SubmitForReviewAsync(cancellationToken);
            return NoContent();
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }
}

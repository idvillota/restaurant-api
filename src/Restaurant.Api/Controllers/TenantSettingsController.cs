using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Restaurant.Api.Authorization;
using Restaurant.Application.Authorization;
using Restaurant.Application.Common.Interfaces;
using Restaurant.Application.Features.Sales.Bills;

namespace Restaurant.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/tenant/settings")]
public sealed class TenantSettingsController : ControllerBase
{
    private readonly ITenantSettingsService _service;

    public TenantSettingsController(ITenantSettingsService service) => _service = service;

    [HttpGet]
    public async Task<ActionResult<TenantSettingsDto>> Get(CancellationToken cancellationToken = default)
    {
        if (User.HasClaim(PermissionClaims.Type, FeatureCodes.SettingsTenant))
            return Ok(await _service.GetAsync(cancellationToken));

        return Ok(await _service.GetOperatingAsync(cancellationToken));
    }

    [HttpPut]
    [RequireFeature(FeatureCodes.SettingsTenant)]
    public async Task<ActionResult<TenantSettingsDto>> Update(
        [FromBody] UpdateTenantSettingsDto dto,
        CancellationToken cancellationToken = default)
    {
        if (!ModelState.IsValid)
            return ValidationProblem(ModelState);

        try
        {
            return Ok(await _service.UpdateAsync(dto, cancellationToken));
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }

    [HttpPut("logo")]
    [RequireFeature(FeatureCodes.SettingsTenant)]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<ActionResult<TenantSettingsDto>> SetLogo(
        IFormFile file,
        CancellationToken cancellationToken = default)
    {
        if (file is null || file.Length == 0)
            return BadRequest(new { message = "Image file is required." });

        try
        {
            await using var stream = file.OpenReadStream();
            return Ok(await _service.SetLogoAsync(stream, file.FileName, cancellationToken));
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }

    [HttpDelete("logo")]
    [RequireFeature(FeatureCodes.SettingsTenant)]
    public async Task<ActionResult<TenantSettingsDto>> RemoveLogo(
        CancellationToken cancellationToken = default) =>
        Ok(await _service.RemoveLogoAsync(cancellationToken));
}

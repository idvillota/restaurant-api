using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Restaurant.Api.Authorization;
using Restaurant.Application.Authorization;
using Microsoft.EntityFrameworkCore;
using Restaurant.Application.Common.Interfaces;
using Restaurant.Application.Features.Sales.Bills;
using Restaurant.Application.Features.Sales.LunchTickets;
using Restaurant.Infrastructure.Authorization;
using Restaurant.Infrastructure.Persistence;

namespace Restaurant.Api.Controllers;

[ApiController]
[RequireFeature(FeatureCodes.PaymentsCheckout)]
[Route("api/[controller]")]
public sealed class BillsController : ControllerBase
{
    private readonly IBillService _service;
    private readonly IBreBQrService _breBQr;
    private readonly ILunchTicketBookletService _lunchTickets;
    private readonly ApplicationDbContext _db;
    private readonly IGeneratedFileStorage _fileStorage;

    public BillsController(
        IBillService service,
        IBreBQrService breBQr,
        ILunchTicketBookletService lunchTickets,
        ApplicationDbContext db,
        IGeneratedFileStorage fileStorage)
    {
        _service = service;
        _breBQr = breBQr;
        _lunchTickets = lunchTickets;
        _db = db;
        _fileStorage = fileStorage;
    }

    [HttpGet("lunch-tickets/{customerId:guid}")]
    public async Task<ActionResult<LunchTicketBalanceDto>> GetLunchTicketBalance(
        Guid customerId,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return Ok(await _lunchTickets.GetBalanceAsync(customerId, cancellationToken));
        }
        catch (InvalidOperationException ex)
        {
            return NotFound(new { message = ex.Message });
        }
    }

    [HttpGet("payable")]
    public async Task<ActionResult<IReadOnlyList<PayableTableGroupDto>>> ListPayable(
        [FromQuery] string? tableSearch,
        CancellationToken cancellationToken = default) =>
        Ok(await _service.ListPayableByTableSearchAsync(tableSearch, cancellationToken));

    [HttpPost("preview")]
    public async Task<ActionResult<CheckoutTotalsDto>> Preview(
        [FromBody] CheckoutPreviewDto dto,
        CancellationToken cancellationToken = default)
    {
        if (!ModelState.IsValid)
            return ValidationProblem(ModelState);

        try
        {
            return Ok(await _service.PreviewCheckoutAsync(dto, cancellationToken));
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }

    [HttpPost("breb-qr")]
    public async Task<ActionResult<BreBQrDto>> CreateBreBQr(
        [FromBody] BreBQrRequestDto dto,
        CancellationToken cancellationToken = default)
    {
        if (!ModelState.IsValid)
            return ValidationProblem(ModelState);

        try
        {
            return Ok(await _breBQr.CreateAsync(dto.Amount, cancellationToken));
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }

    [HttpPost("finalize")]
    public async Task<ActionResult<BillDto>> Finalize(
        [FromBody] FinalizeCheckoutDto dto,
        CancellationToken cancellationToken = default)
    {
        if (!ModelState.IsValid)
            return ValidationProblem(ModelState);

        try
        {
            return Ok(await _service.FinalizeCheckoutAsync(dto, cancellationToken));
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }

    [HttpGet("receipts")]
    public async Task<ActionResult<IReadOnlyList<PaidBillListItemDto>>> ListReceipts(
        [FromQuery] DateOnly startDate,
        [FromQuery] DateOnly endDate,
        CancellationToken cancellationToken = default)
    {
        if (!UserCanAccessPaidBillArchive())
            return Forbid();

        try
        {
            return Ok(await _service.ListPaidBillsAsync(startDate, endDate, cancellationToken));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("{id:guid}/void")]
    public async Task<ActionResult<PaidBillListItemDto>> VoidPaidBill(
        Guid id,
        [FromBody] VoidPaidBillDto? dto,
        CancellationToken cancellationToken = default)
    {
        if (!UserIsTenantAdministrator())
            return Forbid();

        try
        {
            return Ok(await _service.VoidPaidBillAsync(id, dto ?? new VoidPaidBillDto(), cancellationToken));
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }

    [HttpGet("{id:guid}/receipt/pdf")]
    public async Task<IActionResult> DownloadReceiptPdf(Guid id, CancellationToken cancellationToken = default)
    {
        var bill = await _db.Bills.AsNoTracking().FirstOrDefaultAsync(b => b.Id == id, cancellationToken);
        if (bill?.ReceiptPdfRelativePath is null)
            return NotFound();

        var file = await _fileStorage.OpenReadAsync(bill.ReceiptPdfRelativePath, cancellationToken);
        if (file is null)
            return NotFound();

        return File(file.Stream, "application/pdf", $"factura-{bill.DianConsecutiveNumber}.pdf");
    }

    [HttpGet("{id:guid}/receipt/xml")]
    public async Task<IActionResult> DownloadReceiptXml(Guid id, CancellationToken cancellationToken = default)
    {
        var bill = await _db.Bills.AsNoTracking().FirstOrDefaultAsync(b => b.Id == id, cancellationToken);
        if (bill?.ReceiptXmlRelativePath is null)
            return NotFound();

        var file = await _fileStorage.OpenReadAsync(bill.ReceiptXmlRelativePath, cancellationToken);
        if (file is null)
            return NotFound();

        return File(file.Stream, "application/xml", $"factura-{bill.DianConsecutiveNumber}.xml");
    }

    private bool UserCanAccessPaidBillArchive()
    {
        var roles = User.FindAll(ClaimTypes.Role).Select(c => c.Value);
        return SystemRoles.CanAccessPaidBillArchive(roles);
    }

    private bool UserIsTenantAdministrator()
    {
        var roles = User.FindAll(ClaimTypes.Role).Select(c => c.Value);
        return SystemRoles.IsGeneralAdministrator(roles);
    }
}

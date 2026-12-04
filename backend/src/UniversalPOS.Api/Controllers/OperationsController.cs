using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UniversalPOS.Api.Http;
using UniversalPOS.Application.Abstractions;
using UniversalPOS.Application.Contracts;
using UniversalPOS.Application.Security;

namespace UniversalPOS.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1")]
public sealed class OperationsController : ControllerBase
{
    private readonly IBusinessService _business;
    private readonly IShiftService _shifts;
    private readonly IReportService _reports;

    public OperationsController(IBusinessService business, IShiftService shifts, IReportService reports)
    {
        _business = business;
        _shifts = shifts;
        _reports = reports;
    }

    [HttpGet("business")]
    [Authorize(Policy = "Owner")]
    public async Task<IActionResult> GetBusiness(CancellationToken cancellationToken) =>
        Ok(ApiResponse.Success(await _business.GetAsync(cancellationToken), HttpContext));

    [HttpPut("business")]
    [Authorize(Policy = "Owner")]
    public async Task<IActionResult> UpdateBusiness(UpdateBusinessRequest request, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Success(await _business.UpdateAsync(request, cancellationToken), HttpContext));

    [HttpGet("registers/current")]
    [Authorize(Policy = "RegisterView")]
    public async Task<IActionResult> CurrentRegister(CancellationToken cancellationToken) =>
        Ok(ApiResponse.Success(await _shifts.CurrentAsync(cancellationToken), HttpContext));

    [HttpPost("shifts/open")]
    [Authorize(Policy = Permissions.ShiftManage)]
    public async Task<IActionResult> OpenShift(OpenShiftRequest request, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Success(await _shifts.OpenAsync(request, cancellationToken), HttpContext));

    [HttpPost("shifts/close")]
    [Authorize(Policy = Permissions.ShiftManage)]
    public async Task<IActionResult> CloseShift(CloseShiftRequest request, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Success(await _shifts.CloseAsync(request, cancellationToken), HttpContext));

    [HttpPost("shifts/movements")]
    [Authorize(Policy = Permissions.ShiftManage)]
    public async Task<IActionResult> Movement(CashMovementRequest request, CancellationToken cancellationToken)
    {
        await _shifts.RecordMovementAsync(request, cancellationToken);
        return Ok(ApiResponse.Success(new { recorded = true }, HttpContext));
    }

    [HttpGet("dashboard/today")]
    [Authorize(Policy = Permissions.ReportView)]
    public async Task<IActionResult> Today(CancellationToken cancellationToken) =>
        Ok(ApiResponse.Success(await _reports.TodayAsync(cancellationToken), HttpContext));

    [HttpGet("reports/sales")]
    [Authorize(Policy = Permissions.ReportView)]
    public async Task<IActionResult> Sales([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Success(await _reports.SalesAsync(from, to, cancellationToken), HttpContext));
}

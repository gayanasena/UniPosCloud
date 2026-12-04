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
public sealed class SalesController : ControllerBase
{
    private readonly ICheckoutService _checkout;

    public SalesController(ICheckoutService checkout)
    {
        _checkout = checkout;
    }

    [HttpPost("sales/checkout")]
    [Authorize(Policy = Permissions.SaleCreate)]
    public async Task<IActionResult> Checkout(CheckoutRequest request, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Success(await _checkout.CheckoutAsync(request, cancellationToken), HttpContext));

    [HttpGet("sales")]
    [Authorize(Policy = "SalesHistory")]
    public async Task<IActionResult> List([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken cancellationToken = default) =>
        Ok(ApiResponse.Success(await _checkout.ListSalesAsync(from, to, page, pageSize, cancellationToken), HttpContext));

    [HttpGet("sales/{id:guid}")]
    [Authorize(Policy = "SalesHistory")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Success(await _checkout.GetSaleAsync(id, cancellationToken), HttpContext));

    [HttpPost("sales/{id:guid}/returns")]
    [Authorize(Policy = Permissions.SaleRefund)]
    public async Task<IActionResult> Return(Guid id, CreateReturnRequest request, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Success(await _checkout.ReturnAsync(id, request, cancellationToken), HttpContext));
}

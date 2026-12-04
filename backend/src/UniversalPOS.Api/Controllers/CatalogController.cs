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
public sealed class CatalogController : ControllerBase
{
    private readonly ICatalogService _catalog;
    private readonly IInventoryService _inventory;

    public CatalogController(ICatalogService catalog, IInventoryService inventory)
    {
        _catalog = catalog;
        _inventory = inventory;
    }

    [HttpGet("products")]
    [Authorize(Policy = Permissions.ProductView)]
    public async Task<IActionResult> List([FromQuery] string? search, [FromQuery] bool includeArchived, [FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken cancellationToken = default) =>
        Ok(ApiResponse.Success(await _catalog.SearchAsync(search, includeArchived, page, pageSize, cancellationToken), HttpContext));

    [HttpPost("products")]
    [Authorize(Policy = Permissions.ProductCreate)]
    public async Task<IActionResult> Create(UpsertProductRequest request, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Success(await _catalog.CreateAsync(request, cancellationToken), HttpContext));

    [HttpPut("products/{id:guid}")]
    [Authorize(Policy = Permissions.ProductEdit)]
    public async Task<IActionResult> Update(Guid id, UpsertProductRequest request, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Success(await _catalog.UpdateAsync(id, request, cancellationToken), HttpContext));

    [HttpPost("products/{id:guid}/archive")]
    [Authorize(Policy = Permissions.ProductEdit)]
    public async Task<IActionResult> Archive(Guid id, CancellationToken cancellationToken)
    {
        await _catalog.ArchiveAsync(id, cancellationToken);
        return Ok(ApiResponse.Success(new { archived = true }, HttpContext));
    }

    [HttpGet("barcodes/lookup")]
    [Authorize(Policy = Permissions.ProductView)]
    public async Task<IActionResult> Lookup([FromQuery] string code, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Success(await _catalog.LookupBarcodeAsync(code, cancellationToken), HttpContext));

    [HttpGet("inventory")]
    [Authorize(Policy = Permissions.StockAdjust)]
    public async Task<IActionResult> Inventory(CancellationToken cancellationToken) =>
        Ok(ApiResponse.Success(await _inventory.ListAsync(cancellationToken), HttpContext));

    [HttpPost("inventory/adjustments")]
    [Authorize(Policy = Permissions.StockAdjust)]
    public async Task<IActionResult> Adjust(StockAdjustmentRequest request, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Success(await _inventory.AdjustAsync(request, cancellationToken), HttpContext));
}

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UniversalPOS.Api.Http;
using UniversalPOS.Application.Abstractions;
using UniversalPOS.Application.Contracts;

namespace UniversalPOS.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/users")]
public sealed class UsersController : ControllerBase
{
    private readonly IAuthService _auth;

    public UsersController(IAuthService auth)
    {
        _auth = auth;
    }

    [HttpGet]
    [Authorize(Policy = "Owner")]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        Ok(ApiResponse.Success(await _auth.ListStaffAsync(cancellationToken), HttpContext));

    [HttpPost]
    [Authorize(Policy = "Owner")]
    public async Task<IActionResult> Create(CreateStaffRequest request, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Success(await _auth.CreateStaffAsync(request, cancellationToken), HttpContext));

    [HttpPatch("{id:guid}")]
    [Authorize(Policy = "Owner")]
    public async Task<IActionResult> Update(Guid id, UpdateStaffRequest request, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Success(await _auth.UpdateStaffAsync(id, request, cancellationToken), HttpContext));
}

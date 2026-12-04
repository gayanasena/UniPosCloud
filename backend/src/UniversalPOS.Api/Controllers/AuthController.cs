using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UniversalPOS.Api.Http;
using UniversalPOS.Application.Abstractions;
using UniversalPOS.Application.Contracts;

namespace UniversalPOS.Api.Controllers;

[ApiController]
[Route("api/v1/auth")]
public sealed class AuthController : ControllerBase
{
    private readonly IAuthService _auth;

    public AuthController(IAuthService auth)
    {
        _auth = auth;
    }

    [HttpPost("register")]
    [AllowAnonymous]
    public async Task<IActionResult> Register(RegisterBusinessRequest request, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Success(await _auth.RegisterAsync(request, cancellationToken), HttpContext));

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Success(await _auth.LoginAsync(request, cancellationToken), HttpContext));

    [HttpPost("refresh")]
    [AllowAnonymous]
    public async Task<IActionResult> Refresh(RefreshRequest request, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Success(await _auth.RefreshAsync(request.RefreshToken, cancellationToken), HttpContext));

    [HttpPost("logout")]
    [AllowAnonymous]
    public async Task<IActionResult> Logout(RefreshRequest request, CancellationToken cancellationToken)
    {
        await _auth.LogoutAsync(request.RefreshToken, cancellationToken);
        return Ok(ApiResponse.Success(new { signedOut = true }, HttpContext));
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<IActionResult> Me(CancellationToken cancellationToken) =>
        Ok(ApiResponse.Success(await _auth.MeAsync(cancellationToken), HttpContext));
}

using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using UniversalPOS.Application.Abstractions;

namespace UniversalPOS.Api.Security;

public sealed class JwtOptions
{
    public string Issuer { get; set; } = "UniversalPOS";
    public string Audience { get; set; } = "UniversalPOS.Web";
    public string SigningKey { get; set; } = string.Empty;
    public int AccessTokenMinutes { get; set; } = 30;
}

public sealed class JwtAccessTokenFactory : IAccessTokenFactory
{
    private readonly JwtOptions _options;

    public JwtAccessTokenFactory(IOptions<JwtOptions> options)
    {
        _options = options.Value;
    }

    public (string Token, DateTimeOffset ExpiresAt) Create(Guid userId, Guid tenantId, string email, string fullName, IReadOnlyList<string> permissions, IReadOnlyList<string> roles)
    {
        var expiresAt = DateTimeOffset.UtcNow.AddMinutes(_options.AccessTokenMinutes);
        var claims = new List<Claim>
        {
            new("sub", userId.ToString()),
            new("tenant_id", tenantId.ToString()),
            new("email", email),
            new("name", fullName)
        };
        claims.AddRange(permissions.Select(permission => new Claim("permission", permission)));
        claims.AddRange(roles.Select(role => new Claim("role", role)));

        var token = new JwtSecurityToken(
            issuer: _options.Issuer,
            audience: _options.Audience,
            claims: claims,
            expires: expiresAt.UtcDateTime,
            signingCredentials: new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.SigningKey)),
                SecurityAlgorithms.HmacSha256));

        return (new JwtSecurityTokenHandler().WriteToken(token), expiresAt);
    }
}

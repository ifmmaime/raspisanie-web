using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.IdentityModel.Tokens;

namespace Raspisanie.Api.Auth;

public sealed class JwtSettings
{
    public const string Issuer = "raspisanie-api";
    public const string Audience = "raspisanie-client";
    public SymmetricSecurityKey Key { get; }

    public JwtSettings(IConfiguration config)
    {
        var encoded = config["Auth:Key"] ?? throw new InvalidOperationException("Задайте Auth__Key (32 случайных байта в Base64).");
        var key = Convert.FromBase64String(encoded);
        if (key.Length < 32) throw new InvalidOperationException("Ключ JWT должен содержать минимум 32 байта.");
        Key = new SymmetricSecurityKey(key);
    }

    public string Issue(int id, string role)
    {
        var token = new JwtSecurityToken(Issuer, Audience,
            [new Claim("sub", id.ToString()), new Claim("role", role)],
            expires: DateTime.UtcNow.AddMinutes(20),
            signingCredentials: new SigningCredentials(Key, SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}

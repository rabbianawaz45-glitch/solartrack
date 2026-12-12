using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using SolarTrack.Api.Models;

namespace SolarTrack.Api.Services;

public class JwtOptions
{
    public string Key { get; set; } = "";
    public string Issuer { get; set; } = "SolarTrack";
    public string Audience { get; set; } = "SolarTrack";
    public int ExpiryHours { get; set; } = 8;
}

public interface ITokenService
{
    (string Token, DateTime ExpiresAtUtc) Create(UserRecord user);
}

public class TokenService : ITokenService
{
    private readonly JwtOptions _options;

    public TokenService(IOptions<JwtOptions> options)
    {
        _options = options.Value;
    }

    /// <summary>
    /// A short stamp derived from the user's password hash. It is stored in the token; if the password
    /// is reset, the stamp changes and every older token is rejected at the next request.
    /// </summary>
    public static string StampOf(string passwordHash)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(passwordHash));
        return Convert.ToHexString(bytes).Substring(0, 16);
    }

    public (string Token, DateTime ExpiresAtUtc) Create(UserRecord user)
    {
        var expires = DateTime.UtcNow.AddHours(_options.ExpiryHours);
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.Key));

        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(new[]
            {
                new Claim("sub", user.Id.ToString()),
                new Claim("name", user.Name),
                new Claim("role", user.Role),
                new Claim("pwd", StampOf(user.PasswordHash))
            }),
            Issuer = _options.Issuer,
            Audience = _options.Audience,
            NotBefore = DateTime.UtcNow,
            Expires = expires,
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256)
        };

        var token = new JsonWebTokenHandler().CreateToken(descriptor);
        return (token, expires);
    }
}

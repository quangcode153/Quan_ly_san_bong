using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using BTLtruc_quan.WebApi.Entities.Users;
using Microsoft.IdentityModel.Tokens;

namespace BTLtruc_quan.WebApi.Services.Security;

public class TokenService : ITokenService
{
    private readonly string _secretKey;
    private readonly string _issuer;
    private readonly string _audience;
    private readonly int _accessTokenMinutes;

    public TokenService(IConfiguration configuration)
    {
        var configuredSecret = configuration["JwtSettings:SecretKey"];
        var envSecret = Environment.GetEnvironmentVariable("JWT_SECRET_KEY");
        _secretKey = !string.IsNullOrWhiteSpace(configuredSecret)
            ? configuredSecret
            : (!string.IsNullOrWhiteSpace(envSecret)
                ? envSecret
                : throw new InvalidOperationException("Thiếu cấu hình JWT_SECRET_KEY trong .env hoặc JwtSettings:SecretKey."));

        _issuer = configuration["JwtSettings:Issuer"]
            ?? Environment.GetEnvironmentVariable("JWT_ISSUER")
            ?? "SportChainAuthServer";
        _audience = configuration["JwtSettings:Audience"]
            ?? Environment.GetEnvironmentVariable("JWT_AUDIENCE")
            ?? "SportChainApp";
        _accessTokenMinutes = int.TryParse(
            configuration["JwtSettings:AccessTokenMinutes"] ?? Environment.GetEnvironmentVariable("JWT_ACCESS_TOKEN_MINUTES"),
            out var mins) && mins > 0
            ? mins
            : 60;
    }

    public string GenerateAccessToken(User user)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_secretKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var roleCode = user.Role?.Code ?? "CUSTOMER";
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Role, roleCode),
            new(ClaimTypes.Name, user.FullName)
        };

        if (!string.IsNullOrWhiteSpace(user.Email))
        {
            claims.Add(new Claim(ClaimTypes.Email, user.Email));
        }

        if (user.BranchId.HasValue)
        {
            claims.Add(new Claim("branch_id", user.BranchId.Value.ToString()));
        }

        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Expires = DateTime.UtcNow.AddMinutes(_accessTokenMinutes),
            Issuer = _issuer,
            Audience = _audience,
            SigningCredentials = credentials
        };

        var handler = new JwtSecurityTokenHandler();
        var token = handler.CreateToken(descriptor);
        return handler.WriteToken(token);
    }

    public string GenerateRefreshToken()
    {
        return Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
    }

    public ClaimsPrincipal? ValidateToken(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        var handler = new JwtSecurityTokenHandler();
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_secretKey));

        try
        {
            return handler.ValidateToken(token, new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = key,
                ValidateIssuer = true,
                ValidIssuer = _issuer,
                ValidateAudience = true,
                ValidAudience = _audience,
                ValidateLifetime = true,
                ClockSkew = TimeSpan.Zero
            }, out _);
        }
        catch
        {
            return null;
        }
    }
}

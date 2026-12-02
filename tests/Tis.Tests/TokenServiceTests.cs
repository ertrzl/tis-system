using System.IdentityModel.Tokens.Jwt;
using Microsoft.Extensions.Options;
using Tis.Domain.Entities;
using Tis.Domain.Enums;
using Tis.Infrastructure.Services;

namespace Tis.Tests;

public class TokenServiceTests
{
    private static TokenService Create(int refreshDays = 30) =>
        new(Options.Create(new JwtOptions { SecretKey = new string('k', 40), ExpiryMinutes = 15, RefreshTokenExpiryDays = refreshDays }));

    [Fact]
    public void Access_token_carries_user_tenant_and_role()
    {
        var user = new User { Id = 42, TenantId = 7, Email = "a@u.az", Role = UserRole.Teacher };

        var (token, expiresAt) = Create().CreateAccessToken(user);
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token);

        Assert.Equal("42", jwt.Claims.First(c => c.Type == "sub").Value);
        Assert.Equal("7", jwt.Claims.First(c => c.Type == TokenService.TenantClaim).Value);
        Assert.Equal("Teacher", jwt.Claims.First(c => c.Type == TokenService.RoleClaim).Value);
        Assert.InRange(expiresAt, DateTime.UtcNow.AddMinutes(14), DateTime.UtcNow.AddMinutes(16));
    }

    [Fact]
    public void Hash_is_deterministic_and_64_hex_characters()
    {
        var service = Create();

        var first = service.HashToken("secret");

        Assert.Equal(first, service.HashToken("secret"));
        Assert.NotEqual(first, service.HashToken("Secret"));
        Assert.Equal(64, first.Length);
    }

    [Fact]
    public void Refresh_token_is_random_hashed_and_expires_after_configured_days()
    {
        var service = Create(refreshDays: 10);

        var (token1, hash1, expires1) = service.CreateRefreshToken();
        var (token2, _, _) = service.CreateRefreshToken();

        Assert.NotEqual(token1, token2);
        Assert.Equal(service.HashToken(token1), hash1);
        Assert.NotEqual(token1, hash1); // bazaya tokenin özü yox, hash-i yazılır
        Assert.InRange(expires1, DateTime.UtcNow.AddDays(9.9), DateTime.UtcNow.AddDays(10.1));
    }

    [Fact]
    public void One_time_tokens_are_unique_and_match_their_hash()
    {
        var service = Create();

        var (token1, hash1) = service.CreateOneTimeToken();
        var (token2, hash2) = service.CreateOneTimeToken();

        Assert.NotEqual(token1, token2);
        Assert.NotEqual(hash1, hash2);
        Assert.Equal(service.HashToken(token1), hash1);
    }
}

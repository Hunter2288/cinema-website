using System.Security.Claims;
using Microsoft.AspNetCore.DataProtection;
using PokazTiney.Api.Models;
using PokazTiney.Api.Security;

namespace PokazTiney.UnitTests;

public class AccessTokenServiceTests
{
    private static AccessTokenService CreateService() => new(new EphemeralDataProtectionProvider());

    [Fact]
    public void CreateAndValidate_RoundTripsUserClaims()
    {
        var service = CreateService();
        var token = service.Create(new User { Id = 42, Email = "user@example.com", Role = UserRole.Manager });

        var principal = service.Validate(token);

        Assert.NotNull(principal);
        Assert.Equal("42", principal.FindFirstValue(ClaimTypes.NameIdentifier));
        Assert.Equal("user@example.com", principal.FindFirstValue(ClaimTypes.Name));
        Assert.Equal("Manager", principal.FindFirstValue(ClaimTypes.Role));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-a-token")]
    [InlineData("invalid.protected.payload")]
    public void Validate_ReturnsNullForInvalidToken(string token) => Assert.Null(CreateService().Validate(token));

    [Fact]
    public void Validate_ReturnsNullWhenTokenWasProtectedByAnotherProvider()
    {
        var token = CreateService().Create(new User { Id = 1, Email = "user@example.com" });

        Assert.Null(CreateService().Validate(token));
    }
}

using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using PokazTiney.Api.Security;

namespace PokazTiney.UnitTests;

public class AuthorizationPolicyTests
{
    [Theory]
    [InlineData("Admin", "Administrators", true)]
    [InlineData("Manager", "Administrators", false)]
    [InlineData("Manager", "RequestManagers", true)]
    [InlineData("Viewer", "RequestManagers", false)]
    [InlineData("Viewer", "AuthenticatedUsers", true)]
    public async Task RolePolicy_GrantsOnlyConfiguredAccess(string role, string policy, bool expected)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddPokazTineyAuthorization();
        await using var provider = services.BuildServiceProvider();
        var authorization = provider.GetRequiredService<IAuthorizationService>();
        var user = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, role)], "test"));

        var result = await authorization.AuthorizeAsync(user, resource: null, policy);

        Assert.Equal(expected, result.Succeeded);
    }

    [Fact]
    public async Task AnonymousUser_DoesNotSatisfyAuthenticatedUsersPolicy()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddPokazTineyAuthorization();
        await using var provider = services.BuildServiceProvider();

        var result = await provider.GetRequiredService<IAuthorizationService>()
            .AuthorizeAsync(new ClaimsPrincipal(new ClaimsIdentity()), resource: null, "AuthenticatedUsers");

        Assert.False(result.Succeeded);
    }
}

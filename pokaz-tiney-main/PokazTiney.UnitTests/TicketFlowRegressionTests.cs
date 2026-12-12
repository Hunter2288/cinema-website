using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PokazTiney.Api.Controllers;

namespace PokazTiney.UnitTests;

public class TicketFlowRegressionTests
{
    [Theory]
    [InlineData("not-a-guid", "1-1")]
    [InlineData("6b582d26-583e-48df-a029-4c12f6349aa0", "0-1")]
    [InlineData("6b582d26-583e-48df-a029-4c12f6349aa0", "6-1")]
    [InlineData("6b582d26-583e-48df-a029-4c12f6349aa0", "1-9")]
    public async Task Hold_RejectsInvalidTokensOrSeats(string token, string seat)
    {
        await using var fixture = await SqliteAppDbFixture.CreateAsync();
        var controller = new TicketsController(fixture.Db);

        var result = await controller.Hold(new HoldSeatRequest(1, seat, token), CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public void TicketListRequiresAuthenticationWhileAvailabilityIsExplicitlyPublic()
    {
        var controllerAuthorization = Assert.Single(typeof(TicketsController).GetCustomAttributes(typeof(AuthorizeAttribute), true)
            .Cast<AuthorizeAttribute>());
        Assert.Equal("AuthenticatedUsers", controllerAuthorization.Policy);

        foreach (var methodName in new[] { nameof(TicketsController.GetAvailability), nameof(TicketsController.Hold), nameof(TicketsController.Release) })
        {
            var method = Assert.Single(typeof(TicketsController).GetMethods(), candidate => candidate.Name == methodName);
            Assert.Single(method.GetCustomAttributes(typeof(AllowAnonymousAttribute), inherit: true));
        }
    }
}

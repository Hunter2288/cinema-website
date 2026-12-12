using Microsoft.AspNetCore.Authorization;
using PokazTiney.Api.Controllers;

namespace PokazTiney.UnitTests;

public class AdminEndpointAuthorizationTests
{
    [Theory]
    [InlineData(typeof(MoviesController), nameof(MoviesController.CreateMovie))]
    [InlineData(typeof(MoviesController), nameof(MoviesController.DeleteMovie))]
    [InlineData(typeof(MoviesController), nameof(MoviesController.DeleteMovies))]
    [InlineData(typeof(SessionsController), nameof(SessionsController.CreateSession))]
    [InlineData(typeof(SessionsController), nameof(SessionsController.DeleteSession))]
    public void MovieAndSessionWriteEndpoints_RequireAdministratorPolicy(Type controllerType, string actionName)
    {
        var method = Assert.Single(controllerType.GetMethods(), candidate => candidate.Name == actionName);

        var authorization = Assert.Single(method.GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true)
            .Cast<AuthorizeAttribute>());
        Assert.Equal("Administrators", authorization.Policy);
    }
}

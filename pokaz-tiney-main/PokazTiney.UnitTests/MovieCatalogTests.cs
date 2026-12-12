using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using PokazTiney.Api.Controllers;
using PokazTiney.Api.DTOs;
using PokazTiney.Api.Models;

namespace PokazTiney.UnitTests;

public class MovieCatalogTests
{
    [Fact]
    public async Task GetMovies_ReturnsOnlyPublishedMovies()
    {
        await using var fixture = await SqliteAppDbFixture.CreateAsync();
        fixture.Db.Movies.AddRange(
            Movie(1, "Published movie", "Published"),
            Movie(2, "Draft movie", "Draft"));
        await fixture.Db.SaveChangesAsync();

        var result = await Controller(fixture).GetMovies(CancellationToken.None);

        var response = Assert.IsType<OkObjectResult>(result.Result);
        var movies = Assert.IsAssignableFrom<IEnumerable<MovieDto>>(response.Value);
        var movie = Assert.Single(movies);
        Assert.Equal("Published movie", movie.Title);
    }

    [Fact]
    public async Task GetMovies_ReturnsEmptyCollectionWhenNoMovieIsPublished()
    {
        await using var fixture = await SqliteAppDbFixture.CreateAsync();
        fixture.Db.Movies.Add(Movie(1, "Draft movie", "Draft"));
        await fixture.Db.SaveChangesAsync();

        var result = await Controller(fixture).GetMovies(CancellationToken.None);

        var response = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Empty(Assert.IsAssignableFrom<IEnumerable<MovieDto>>(response.Value));
    }

    private static MoviesController Controller(SqliteAppDbFixture fixture) =>
        new(fixture.Db, new ConfigurationBuilder().Build());

    private static Movie Movie(int id, string title, string status) => new()
    {
        Id = id,
        Title = title,
        Description = "Test description",
        Genre = "Drama",
        DurationMinutes = 90,
        PublicationStatus = status
    };
}

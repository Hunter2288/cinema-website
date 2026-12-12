using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using PokazTiney.Api.Controllers;
using PokazTiney.Api.Models;

namespace PokazTiney.UnitTests;

public class MovieDetailsTests
{
    [Fact]
    public async Task GetMovie_ReturnsDetailsForPublishedMovie()
    {
        await using var fixture = await SqliteAppDbFixture.CreateAsync();
        fixture.Db.Movies.Add(new Movie
        {
            Id = 1,
            Title = "Aurora",
            Description = "A journey through the north.",
            Genre = "Drama",
            DurationMinutes = 117,
            Director = "A. Director",
            AgeRating = "12+",
            PublicationStatus = "Published"
        });
        await fixture.Db.SaveChangesAsync();

        var result = await Controller(fixture).GetMovie(1, CancellationToken.None);

        var movie = Assert.IsType<OkObjectResult>(result.Result).Value!;
        Assert.Equal("Aurora", movie.GetType().GetProperty("Title")!.GetValue(movie));
        Assert.Equal("A journey through the north.", movie.GetType().GetProperty("Description")!.GetValue(movie));
        Assert.Equal(117, movie.GetType().GetProperty("DurationMinutes")!.GetValue(movie));
        Assert.Equal("12+", movie.GetType().GetProperty("AgeRating")!.GetValue(movie));
    }

    [Theory]
    [InlineData(2, "Draft")]
    [InlineData(404, "Published")]
    public async Task GetMovie_ReturnsNotFoundForDraftOrMissingMovie(int id, string? status)
    {
        await using var fixture = await SqliteAppDbFixture.CreateAsync();
        if (status == "Draft")
        {
            fixture.Db.Movies.Add(new Movie
            {
                Id = id,
                Title = "Unpublished",
                Genre = "Drama",
                DurationMinutes = 90,
                PublicationStatus = status
            });
            await fixture.Db.SaveChangesAsync();
        }

        var result = await Controller(fixture).GetMovie(id, CancellationToken.None);

        Assert.IsType<NotFoundResult>(result.Result);
    }

    private static MoviesController Controller(SqliteAppDbFixture fixture) =>
        new(fixture.Db, new ConfigurationBuilder().Build());
}

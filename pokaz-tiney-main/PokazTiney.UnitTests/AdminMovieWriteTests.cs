using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using PokazTiney.Api.Controllers;
using PokazTiney.Api.DTOs;
using PokazTiney.Api.Models;

namespace PokazTiney.UnitTests;

public class AdminMovieWriteTests
{
    [Fact]
    public async Task CreateMovie_PersistsMovieAndReturnsCreatedResource()
    {
        await using var fixture = await SqliteAppDbFixture.CreateAsync();
        var dto = ValidCreateMovieDto();

        var result = await Controller(fixture).CreateMovie(dto, CancellationToken.None);

        var created = Assert.IsType<CreatedAtActionResult>(result.Result);
        var saved = await fixture.Db.Movies.SingleAsync();
        Assert.Equal(nameof(MoviesController.GetAdminMovie), created.ActionName);
        Assert.Equal(saved.Id, Assert.IsType<MovieDto>(created.Value).Id);
        Assert.Equal("Test Feature", saved.Title);
        Assert.Equal("Drama", saved.Genre);
        Assert.Equal(103, saved.DurationMinutes);
        Assert.Equal("Published", saved.PublicationStatus);
    }

    [Fact]
    public async Task UpdateMovie_UpdatesFieldsAndKeepsStatusWhenOmitted()
    {
        await using var fixture = await SqliteAppDbFixture.CreateAsync();
        fixture.Db.Movies.Add(new Movie
        {
            Id = 21,
            Title = "Old title",
            Description = "Old description",
            Genre = "Comedy",
            DurationMinutes = 90,
            PublicationStatus = "Draft"
        });
        await fixture.Db.SaveChangesAsync();

        var result = await Controller(fixture).UpdateMovie(21, new UpdateMovieDto
        {
            Title = "Updated title",
            Description = "Updated description",
            Genre = "Drama",
            DurationMinutes = 110,
            PublicationStatus = null
        }, CancellationToken.None);

        Assert.IsType<NoContentResult>(result);
        var updated = await fixture.Db.Movies.AsNoTracking().SingleAsync(movie => movie.Id == 21);
        Assert.Equal("Updated title", updated.Title);
        Assert.Equal("Updated description", updated.Description);
        Assert.Equal("Drama", updated.Genre);
        Assert.Equal(110, updated.DurationMinutes);
        Assert.Equal("Draft", updated.PublicationStatus);
    }

    [Fact]
    public async Task UpdateMovie_ReturnsNotFoundWhenMovieDoesNotExist()
    {
        await using var fixture = await SqliteAppDbFixture.CreateAsync();

        var result = await Controller(fixture).UpdateMovie(404, new UpdateMovieDto(), CancellationToken.None);

        Assert.IsType<NotFoundResult>(result);
    }

    [Theory]
    [InlineData("", "A description", "Drama", 90)]
    [InlineData("Film", "", "Drama", 90)]
    [InlineData("Film", "A description", "", 90)]
    [InlineData("Film", "A description", "Drama", 0)]
    [InlineData("Film", "A description", "Drama", 601)]
    public void CreateMovieDto_RejectsMissingRequiredFieldsAndInvalidDuration(
        string title,
        string description,
        string genre,
        int durationMinutes)
    {
        var dto = new CreateMovieDto
        {
            Title = title,
            Description = description,
            Genre = genre,
            DurationMinutes = durationMinutes
        };

        Assert.NotEmpty(Validate(dto));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(600)]
    public void CreateMovieDto_AcceptsDurationBoundaries(int durationMinutes)
    {
        var dto = ValidCreateMovieDto();
        dto.DurationMinutes = durationMinutes;

        Assert.Empty(Validate(dto));
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(10.1)]
    public void CreateMovieDto_RejectsRatingOutsideAllowedRange(double rating)
    {
        var dto = ValidCreateMovieDto();
        dto.Rating = rating;

        Assert.Contains(Validate(dto), result => result.MemberNames.Contains(nameof(CreateMovieDto.Rating)));
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(10.1)]
    public void UpdateMovieDto_RejectsRatingOutsideAllowedRange(double rating)
    {
        var dto = new UpdateMovieDto
        {
            Title = "Film",
            Description = "A description",
            Genre = "Drama",
            DurationMinutes = 90,
            Rating = rating
        };

        Assert.Contains(Validate(dto), result => result.MemberNames.Contains(nameof(UpdateMovieDto.Rating)));
    }

    [Fact]
    public void CreateMovieDto_RejectsUnknownPublicationStatus()
    {
        var dto = ValidCreateMovieDto();
        dto.PublicationStatus = "Available";

        Assert.Contains(Validate(dto), result => result.MemberNames.Contains(nameof(CreateMovieDto.PublicationStatus)));
    }

    private static CreateMovieDto ValidCreateMovieDto() => new()
    {
        Title = "Test Feature",
        Description = "A test movie description.",
        Genre = "Drama",
        DurationMinutes = 103,
        PublicationStatus = "Published"
    };

    private static List<ValidationResult> Validate(object model)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true);
        return results;
    }

    private static MoviesController Controller(SqliteAppDbFixture fixture) =>
        new(fixture.Db, new ConfigurationBuilder().Build());
}

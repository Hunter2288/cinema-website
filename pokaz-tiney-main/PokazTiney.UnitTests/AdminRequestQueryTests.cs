using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using PokazTiney.Api.Controllers;
using PokazTiney.Api.Models;
using PokazTiney.Api.Services;

namespace PokazTiney.UnitTests;

public class AdminRequestQueryTests
{
    [Fact]
    public async Task List_FiltersByStatusAndReportsMatchingTotal()
    {
        await using var fixture = await CreateDatabaseAsync(
            Request(1, RequestStatus.New), Request(2, RequestStatus.Confirmed));

        var result = await Controller(fixture).List("New", null, null, null, 1, 25, CancellationToken.None);

        var payload = JsonSerializer.SerializeToElement(Assert.IsType<OkObjectResult>(result).Value);
        Assert.Equal(1, payload.GetProperty("total").GetInt32());
        Assert.Equal("New", payload.GetProperty("items")[0].GetProperty("status").GetString());
    }

    [Fact]
    public async Task List_SearchesByRequestNumberAndReturnsPaddedNumber()
    {
        await using var fixture = await CreateDatabaseAsync(
            Request(1, RequestStatus.New), Request(2, RequestStatus.Confirmed));

        var result = await Controller(fixture).List(null, "ЗП-0002", null, null, 1, 25, CancellationToken.None);

        var payload = JsonSerializer.SerializeToElement(Assert.IsType<OkObjectResult>(result).Value);
        Assert.Equal(1, payload.GetProperty("total").GetInt32());
        var request = Assert.Single(payload.GetProperty("items").EnumerateArray().ToList());
        Assert.Equal("ЗП-0002", request.GetProperty("number").GetString());
        Assert.Equal(2, request.GetProperty("id").GetInt32());
    }

    [Fact]
    public async Task Get_ReturnsPaddedRequestNumber()
    {
        await using var fixture = await CreateDatabaseAsync(Request(12, RequestStatus.New));

        var result = await Controller(fixture).Get(12, CancellationToken.None);

        var payload = JsonSerializer.SerializeToElement(Assert.IsType<OkObjectResult>(result).Value);
        Assert.Equal("ЗП-0012", payload.GetProperty("number").GetString());
    }

    [Fact]
    public async Task List_PaginatesAndReturnsTotalPages()
    {
        await using var fixture = await CreateDatabaseAsync(
            Request(1, RequestStatus.New), Request(2, RequestStatus.New));

        var result = await Controller(fixture).List(null, null, null, null, 1, 1, CancellationToken.None);

        var payload = JsonSerializer.SerializeToElement(Assert.IsType<OkObjectResult>(result).Value);
        Assert.Equal(2, payload.GetProperty("total").GetInt32());
        Assert.Equal(2, payload.GetProperty("totalPages").GetInt32());
        Assert.Equal(1, payload.GetProperty("items").GetArrayLength());
    }

    [Theory]
    [InlineData(0, 25)]
    [InlineData(1, 101)]
    public async Task List_RejectsOutOfRangePagination(int page, int pageSize)
    {
        await using var fixture = await SqliteAppDbFixture.CreateAsync();

        var result = await Controller(fixture).List(null, null, null, null, page, pageSize, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task Get_ReturnsNotFoundForMissingRequest()
    {
        await using var fixture = await SqliteAppDbFixture.CreateAsync();

        var result = await Controller(fixture).Get(404, CancellationToken.None);

        Assert.IsType<NotFoundResult>(result);
    }

    private static async Task<SqliteAppDbFixture> CreateDatabaseAsync(params CorporateRequest[] requests)
    {
        var fixture = await SqliteAppDbFixture.CreateAsync();
        fixture.Db.CorporateRequests.AddRange(requests);
        await fixture.Db.SaveChangesAsync();
        return fixture;
    }

    private static AdminRequestsController Controller(SqliteAppDbFixture fixture) =>
        new(fixture.Db, new TestEmailSender());

    private static CorporateRequest Request(int id, RequestStatus status) => new()
    {
        Id = id,
        ContactName = $"Guest {id}",
        ContactEmail = $"guest{id}@example.com",
        ContactPhone = "0000000000",
        Location = "Main hall",
        LocationType = "cinema",
        EventType = "private screening",
        DesiredDate = DateTime.Today.AddDays(id + 1),
        GuestsCount = 20,
        Status = status,
        CreatedAt = DateTime.UtcNow.AddMinutes(id)
    };

    private sealed class TestEmailSender : IEmailSender
    {
        public Task<bool> SendAsync(string recipient, string subject, string htmlBody, CancellationToken ct) => Task.FromResult(true);
    }
}

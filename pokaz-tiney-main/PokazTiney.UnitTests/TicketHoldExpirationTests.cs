using PokazTiney.Api.Controllers;

namespace PokazTiney.UnitTests;

public class TicketHoldExpirationTests
{
    [Theory]
    [InlineData(599, false)]
    [InlineData(600, true)]
    [InlineData(601, true)]
    public void IsExpired_UsesTenMinuteBoundary(int elapsedSeconds, bool expected)
    {
        var now = new DateTime(2026, 12, 12, 12, 0, 0, DateTimeKind.Utc);

        Assert.Equal(expected, TicketHolds.IsExpired(now.AddSeconds(-elapsedSeconds), now));
    }
}

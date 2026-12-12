using PokazTiney.Api.Controllers;

namespace PokazTiney.UnitTests;

public class BookingRulesTests
{
    [Theory]
    [InlineData(1, true)]
    [InlineData(8, true)]
    [InlineData(9, false)]
    [InlineData(0, false)]
    public void ValidateOrderSeatCountEnforcesOneToEightSeats(int count, bool isValid)
    {
        Assert.Equal(isValid, TicketHolds.ValidateOrderSeatCount(count) is null);
    }

    [Fact]
    public void ValidateOrderSeatCountReturnsUsefulBoundaryMessages()
    {
        Assert.Contains("Оберіть", TicketHolds.ValidateOrderSeatCount(0));
        Assert.Contains("8", TicketHolds.ValidateOrderSeatCount(9));
    }

    [Theory]
    [InlineData(100, 5, 150)]
    [InlineData(100, 4, 100)]
    [InlineData(0, 5, 0)]
    public void CalculateSeatPriceAppliesOneAndAHalfToVipSeats(decimal sessionPrice, int row, decimal expected)
    {
        Assert.Equal(expected, TicketHolds.CalculateSeatPrice(sessionPrice, row));
    }

    [Fact]
    public void CalculateSeatPricePreservesFractionalVipAmount()
    {
        Assert.Equal(135.75m, TicketHolds.CalculateSeatPrice(90.5m, TicketHolds.VipRow));
    }
}

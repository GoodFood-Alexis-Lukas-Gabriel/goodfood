using OrderService.Domain;

namespace OrderService.Tests;

public class OrderStatusCodesTests
{
    [Fact]
    public void The_six_statuses_of_the_ticket_have_their_code()
    {
        Assert.Equal(
            ["PENDING_PAYMENT", "PAID", "DELIVERY_PENDING", "IN_DELIVERY", "DELIVERED", "CANCELLED"],
            Enum.GetValues<OrderStatus>().Select(OrderStatusCodes.ToCode));
    }

    [Fact]
    public void Every_code_reads_back_as_its_status()
    {
        foreach (var status in Enum.GetValues<OrderStatus>())
        {
            Assert.Equal(status, OrderStatusCodes.Parse(OrderStatusCodes.ToCode(status)));
        }
    }

    [Theory]
    [InlineData("pending_payment")]
    [InlineData("PendingPayment")]
    [InlineData("")]
    public void An_unknown_code_is_refused(string code)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => OrderStatusCodes.Parse(code));
    }
}

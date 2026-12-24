using OrderService.Domain;

namespace OrderService.Tests;

public class OrderTransitionTests
{
    private static Order NewOrder() => Order.Place(
        "client", Guid.NewGuid(), TestDelivery.Lille, [new OrderLine(Guid.NewGuid(), "Burger", 11.90m, 1)], DateTimeOffset.UtcNow);

    [Fact]
    public void A_pending_order_can_be_cancelled_once()
    {
        var order = NewOrder();

        Assert.True(order.Cancel());
        Assert.Equal(OrderStatus.Cancelled, order.Status);
        Assert.False(order.Cancel());
        Assert.Equal(OrderStatus.Cancelled, order.Status);
    }

    [Fact]
    public void A_pending_order_can_be_completed_once()
    {
        var order = NewOrder();

        Assert.True(order.Complete());
        Assert.Equal(OrderStatus.Delivered, order.Status);
        Assert.False(order.Complete());
    }

    [Fact]
    public void A_delivered_order_cannot_be_cancelled()
    {
        var order = NewOrder();
        order.Complete();

        Assert.Throws<OrderTransitionException>(() => order.Cancel());
        Assert.Equal(OrderStatus.Delivered, order.Status);
    }

    [Fact]
    public void A_cancelled_order_cannot_be_completed()
    {
        var order = NewOrder();
        order.Cancel();

        var error = Assert.Throws<OrderTransitionException>(() => order.Complete());
        Assert.Contains("CANCELLED", error.Message);
        Assert.Equal(OrderStatus.Cancelled, order.Status);
    }
}

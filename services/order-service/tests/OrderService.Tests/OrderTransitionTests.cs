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

    [Fact]
    public void Payment_and_delivery_move_the_order_forward_step_by_step()
    {
        var order = NewOrder();

        Assert.True(order.AdvanceTo(OrderStatus.Paid));
        Assert.True(order.AdvanceTo(OrderStatus.DeliveryPending));
        Assert.True(order.AdvanceTo(OrderStatus.InDelivery));
        Assert.Equal(OrderStatus.InDelivery, order.Status);
    }

    [Fact]
    public void An_event_may_skip_a_step_that_arrives_later()
    {
        var order = NewOrder();

        Assert.True(order.AdvanceTo(OrderStatus.InDelivery));
        Assert.False(order.AdvanceTo(OrderStatus.Paid));
        Assert.False(order.AdvanceTo(OrderStatus.DeliveryPending));
        Assert.Equal(OrderStatus.InDelivery, order.Status);
    }

    [Fact]
    public void The_same_step_twice_changes_nothing()
    {
        var order = NewOrder();
        order.AdvanceTo(OrderStatus.Paid);

        Assert.False(order.AdvanceTo(OrderStatus.Paid));
        Assert.Equal(OrderStatus.Paid, order.Status);
    }

    [Theory]
    [InlineData(OrderStatus.Cancelled)]
    [InlineData(OrderStatus.Delivered)]
    public void A_closed_order_no_longer_follows_events(OrderStatus closed)
    {
        var order = NewOrder();
        if (closed == OrderStatus.Cancelled)
        {
            order.Cancel();
        }
        else
        {
            order.Complete();
        }

        Assert.False(order.AdvanceTo(OrderStatus.InDelivery));
        Assert.Equal(closed, order.Status);
    }

    [Theory]
    [InlineData(OrderStatus.PendingPayment)]
    [InlineData(OrderStatus.Delivered)]
    [InlineData(OrderStatus.Cancelled)]
    public void Only_intermediate_statuses_follow_an_event(OrderStatus target)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => NewOrder().AdvanceTo(target));
    }

    [Fact]
    public void An_order_in_delivery_can_be_completed()
    {
        var order = NewOrder();
        order.AdvanceTo(OrderStatus.InDelivery);

        Assert.True(order.Complete());
        Assert.Equal(OrderStatus.Delivered, order.Status);
    }
}

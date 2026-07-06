using MediatR;

namespace Microsoft.eShopWeb.ApplicationCore.IntegrationEvents;

// Published in-process when an order is created (OrderService.CreateOrderAsync). Drives the automatic
// "one order placed → one metered unit" usage hook for UC2 (plan §8).
public class OrderCreated : INotification
{
    public OrderCreated(string buyerId)
    {
        BuyerId = buyerId;
    }

    // The eShopOnWeb user reference (username/email) that placed the order.
    public string BuyerId { get; }
}

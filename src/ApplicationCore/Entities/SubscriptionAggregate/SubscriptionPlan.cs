namespace Microsoft.eShopWeb.ApplicationCore.Entities.SubscriptionAggregate;

// A recurring plan a customer can subscribe to (a Maxio Product inside the configured Product Family).
// This is a provider-agnostic read model returned by IBillingClient; it is not persisted (stateless mapping, see plan §8).
public class SubscriptionPlan
{
    public SubscriptionPlan(int id, string handle, string name, string? description,
        decimal price, string interval, int intervalCount)
    {
        Id = id;
        Handle = handle;
        Name = name;
        Description = description;
        Price = price;
        Interval = interval;
        IntervalCount = intervalCount;
    }

    public int Id { get; }
    public string Handle { get; }
    public string Name { get; }
    public string? Description { get; }

    // The recurring price in the site currency (e.g. 299.00), converted from the provider's integer cents.
    public decimal Price { get; }

    // The billing interval unit, e.g. "month" or "day".
    public string Interval { get; }

    // The number of interval units per billing period, e.g. 1 (every month).
    public int IntervalCount { get; }
}

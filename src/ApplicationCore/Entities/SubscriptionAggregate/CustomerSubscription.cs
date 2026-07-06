using System;

namespace Microsoft.eShopWeb.ApplicationCore.Entities.SubscriptionAggregate;

// A customer's subscription as reported by the billing provider. Provider-agnostic read model; not persisted
// (stateless mapping, plan §8) — the "my subscriptions" view reflects the provider's current truth.
public class CustomerSubscription
{
    public CustomerSubscription(long id, string state, int productId, string productHandle,
        string productName, decimal productPrice, long customerId, string? customerReference,
        DateTimeOffset? currentPeriodEndsAt, DateTimeOffset? nextAssessmentAt, bool cancelAtEndOfPeriod)
    {
        Id = id;
        State = state;
        ProductId = productId;
        ProductHandle = productHandle;
        ProductName = productName;
        ProductPrice = productPrice;
        CustomerId = customerId;
        CustomerReference = customerReference;
        CurrentPeriodEndsAt = currentPeriodEndsAt;
        NextAssessmentAt = nextAssessmentAt;
        CancelAtEndOfPeriod = cancelAtEndOfPeriod;
    }

    public long Id { get; }

    // The provider's subscription state, e.g. active, on_hold, canceled, trialing.
    public string State { get; }

    public int ProductId { get; }
    public string ProductHandle { get; }
    public string ProductName { get; }
    public decimal ProductPrice { get; }

    public long CustomerId { get; }
    public string? CustomerReference { get; }

    public DateTimeOffset? CurrentPeriodEndsAt { get; }
    public DateTimeOffset? NextAssessmentAt { get; }

    // When true, the subscription is scheduled to cancel at the end of the current period (end-of-period cancel).
    public bool CancelAtEndOfPeriod { get; }
}

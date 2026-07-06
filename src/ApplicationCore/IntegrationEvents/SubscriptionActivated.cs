using MediatR;

namespace Microsoft.eShopWeb.ApplicationCore.IntegrationEvents;

// Published in-process (best-effort, plan §2.5) after a subscription is successfully activated (UC1).
public class SubscriptionActivated : INotification
{
    public SubscriptionActivated(long subscriptionId, string userReference, string planHandle,
        string planName, decimal price, string state)
    {
        SubscriptionId = subscriptionId;
        UserReference = userReference;
        PlanHandle = planHandle;
        PlanName = planName;
        Price = price;
        State = state;
    }

    public long SubscriptionId { get; }
    public string UserReference { get; }
    public string PlanHandle { get; }
    public string PlanName { get; }
    public decimal Price { get; }
    public string State { get; }
}

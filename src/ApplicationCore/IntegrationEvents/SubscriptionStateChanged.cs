using MediatR;

namespace Microsoft.eShopWeb.ApplicationCore.IntegrationEvents;

// Published in-process (best-effort, plan §2.5) after a lifecycle transition — pause / resume / cancel /
// reactivate (UC4) — carrying the old and new subscription state.
public class SubscriptionStateChanged : INotification
{
    public SubscriptionStateChanged(long subscriptionId, string oldState, string newState)
    {
        SubscriptionId = subscriptionId;
        OldState = oldState;
        NewState = newState;
    }

    public long SubscriptionId { get; }
    public string OldState { get; }
    public string NewState { get; }
}

using System;
using MediatR;

namespace Microsoft.eShopWeb.ApplicationCore.IntegrationEvents;

// Published in-process (best-effort, plan §2.5) after a subscription's plan changes (UC3).
public class SubscriptionPlanChanged : INotification
{
    public SubscriptionPlanChanged(long subscriptionId, string oldPlanHandle, string newPlanHandle,
        decimal prorationAmount, DateTimeOffset? effectiveDate)
    {
        SubscriptionId = subscriptionId;
        OldPlanHandle = oldPlanHandle;
        NewPlanHandle = newPlanHandle;
        ProrationAmount = prorationAmount;
        EffectiveDate = effectiveDate;
    }

    public long SubscriptionId { get; }
    public string OldPlanHandle { get; }
    public string NewPlanHandle { get; }
    public decimal ProrationAmount { get; }
    public DateTimeOffset? EffectiveDate { get; }
}

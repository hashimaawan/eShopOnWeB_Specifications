using System.Threading;
using System.Threading.Tasks;
using MediatR;
using Microsoft.eShopWeb.ApplicationCore.Interfaces;

namespace Microsoft.eShopWeb.ApplicationCore.IntegrationEvents.Handlers;

// In-process audit reaction to a plan change (UC3). Best-effort (plan §2.5).
public class SubscriptionPlanChangedHandler : INotificationHandler<SubscriptionPlanChanged>
{
    private readonly IAppLogger<SubscriptionPlanChangedHandler> _logger;

    public SubscriptionPlanChangedHandler(IAppLogger<SubscriptionPlanChangedHandler> logger)
    {
        _logger = logger;
    }

    public Task Handle(SubscriptionPlanChanged notification, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Subscription {0} plan changed {1} -> {2} (proration {3:C}, effective {4}).",
            notification.SubscriptionId, notification.OldPlanHandle, notification.NewPlanHandle,
            notification.ProrationAmount, notification.EffectiveDate?.ToString() ?? "now");
        return Task.CompletedTask;
    }
}

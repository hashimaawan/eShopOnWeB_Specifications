using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MediatR;
using Microsoft.eShopWeb.ApplicationCore.Interfaces;

namespace Microsoft.eShopWeb.ApplicationCore.IntegrationEvents.Handlers;

// UC2 automatic usage hook (plan §8): when an order is placed, record one metered unit against the buyer's
// active subscription. Best-effort — a billing failure here must never break checkout, so all errors are
// swallowed and logged (the notification is published after the order is already persisted).
public class RecordUsageOnOrderCreatedHandler : INotificationHandler<OrderCreated>
{
    private static readonly string[] LiveStates = { "active", "trialing" };

    private readonly ISubscriptionService _subscriptionService;
    private readonly IAppLogger<RecordUsageOnOrderCreatedHandler> _logger;

    public RecordUsageOnOrderCreatedHandler(ISubscriptionService subscriptionService,
        IAppLogger<RecordUsageOnOrderCreatedHandler> logger)
    {
        _subscriptionService = subscriptionService;
        _logger = logger;
    }

    public async Task Handle(OrderCreated notification, CancellationToken cancellationToken)
    {
        try
        {
            var subscriptions = await _subscriptionService.GetSubscriptionsForUserAsync(notification.BuyerId, cancellationToken);
            var live = subscriptions.FirstOrDefault(s => LiveStates.Contains(s.State, StringComparer.OrdinalIgnoreCase));
            if (live is null)
            {
                return; // No active subscription for this buyer; nothing to meter.
            }

            var result = await _subscriptionService.RecordUsageAsync(live.Id, 1m, "Order placed", cancellationToken);
            _logger.LogInformation("Recorded 1 usage unit on subscription {0} for order by {1} (period-to-date {2}).",
                live.Id, notification.BuyerId, result.PeriodToDateTotal?.ToString() ?? "unavailable");
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Automatic usage recording for order by {0} failed: {1}", notification.BuyerId, ex.Message);
        }
    }
}

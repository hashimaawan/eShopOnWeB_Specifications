using System.Threading;
using System.Threading.Tasks;
using MediatR;
using Microsoft.eShopWeb.ApplicationCore.Interfaces;

namespace Microsoft.eShopWeb.ApplicationCore.IntegrationEvents.Handlers;

// In-process reaction to a subscription activation (UC1): write an audit line and send a confirmation email,
// reusing the existing IAppLogger / IEmailSender infrastructure. Best-effort (plan §2.5).
public class SubscriptionActivatedHandler : INotificationHandler<SubscriptionActivated>
{
    private readonly IAppLogger<SubscriptionActivatedHandler> _logger;
    private readonly IEmailSender _emailSender;

    public SubscriptionActivatedHandler(IAppLogger<SubscriptionActivatedHandler> logger, IEmailSender emailSender)
    {
        _logger = logger;
        _emailSender = emailSender;
    }

    public async Task Handle(SubscriptionActivated notification, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Subscription {0} activated for {1} on plan {2} ({3:C}), state {4}.",
            notification.SubscriptionId, notification.UserReference, notification.PlanHandle,
            notification.Price, notification.State);

        await _emailSender.SendEmailAsync(notification.UserReference, "Your subscription is active",
            $"You are now subscribed to {notification.PlanName} at {notification.Price:C}.");
    }
}

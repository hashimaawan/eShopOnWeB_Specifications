using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ardalis.GuardClauses;
using MediatR;
using Microsoft.eShopWeb.ApplicationCore.Entities.SubscriptionAggregate;
using Microsoft.eShopWeb.ApplicationCore.Exceptions;
using Microsoft.eShopWeb.ApplicationCore.IntegrationEvents;
using Microsoft.eShopWeb.ApplicationCore.Interfaces;

namespace Microsoft.eShopWeb.ApplicationCore.Services;

// Orchestrates the subscription use cases (mirrors OrderService): validates the request, drives the provider
// through IBillingClient, and publishes in-process MediatR notifications after a successful provider call.
public class SubscriptionService : ISubscriptionService
{
    // States in which a subscription is considered live enough to change plan or accrue usage.
    private static readonly string[] LiveStates = { "active", "trialing" };

    private readonly IBillingClient _billingClient;
    private readonly IPublisher _publisher;
    private readonly IAppLogger<SubscriptionService> _logger;

    public SubscriptionService(IBillingClient billingClient, IPublisher publisher,
        IAppLogger<SubscriptionService> logger)
    {
        _billingClient = billingClient;
        _publisher = publisher;
        _logger = logger;
    }

    public Task<IReadOnlyCollection<SubscriptionPlan>> ListPlansAsync(CancellationToken cancellationToken = default)
        => _billingClient.ListPlansAsync(cancellationToken);

    public async Task<CustomerSubscription> SubscribeAsync(string userReference, string email, string planHandle,
        CancellationToken cancellationToken = default)
    {
        Guard.Against.NullOrEmpty(userReference, nameof(userReference));
        Guard.Against.NullOrEmpty(planHandle, nameof(planHandle));

        // Ensure a provider customer exists for this eShopOnWeb user (idempotent on the user reference, §4.4).
        var customer = await _billingClient.EnsureCustomerAsync(userReference, email, cancellationToken);

        // Duplicate-subscribe guard: if the customer already has a live subscription, return it rather than
        // creating a second enrollment (plan UC1 failure scenario).
        var existing = await _billingClient.ListCustomerSubscriptionsAsync(customer.Id, cancellationToken);
        var alreadyLive = existing.FirstOrDefault(s => LiveStates.Contains(s.State, StringComparer.OrdinalIgnoreCase));
        if (alreadyLive is not null)
        {
            _logger.LogInformation("User {0} already has live subscription {1}; returning it (idempotent subscribe).",
                userReference, alreadyLive.Id);
            return alreadyLive;
        }

        var subscription = await _billingClient.CreateSubscriptionAsync(customer.Id, planHandle, cancellationToken);

        await PublishSafeAsync(new SubscriptionActivated(subscription.Id, userReference, subscription.ProductHandle,
            subscription.ProductName, subscription.ProductPrice, subscription.State), cancellationToken);

        return subscription;
    }

    public async Task<IReadOnlyCollection<CustomerSubscription>> GetSubscriptionsForUserAsync(string userReference,
        CancellationToken cancellationToken = default)
    {
        Guard.Against.NullOrEmpty(userReference, nameof(userReference));

        var customer = await _billingClient.FindCustomerAsync(userReference, cancellationToken);
        if (customer is null)
        {
            return Array.Empty<CustomerSubscription>();
        }

        return await _billingClient.ListCustomerSubscriptionsAsync(customer.Id, cancellationToken);
    }

    public async Task<UsageRecordResult> RecordUsageAsync(long subscriptionId, decimal quantity, string? memo,
        CancellationToken cancellationToken = default)
    {
        // Reject invalid input before any provider call (plan UC2 failure scenario).
        Guard.Against.NegativeOrZero(quantity, nameof(quantity));

        // Validate the configured component resolves to a metered-kind component before recording (plan UC2).
        var component = await _billingClient.GetMeteredComponentAsync(cancellationToken);
        if (!component.IsMetered)
        {
            throw new BillingProviderException(
                $"Configured usage component '{component.Handle}' is of kind '{component.Kind}', not metered. Fix the seed (UC0) before recording usage.");
        }

        // The subscription must be live for usage to accrue (plan UC2 failure scenario).
        var subscription = await _billingClient.GetSubscriptionAsync(subscriptionId, cancellationToken);
        if (!LiveStates.Contains(subscription.State, StringComparer.OrdinalIgnoreCase))
        {
            throw new BillingProviderException(
                $"Subscription {subscriptionId} is '{subscription.State}', not active; usage cannot be recorded.");
        }

        return await _billingClient.RecordUsageAsync(subscriptionId, quantity, memo, cancellationToken);
    }

    public async Task<PlanChangePreview> PreviewPlanChangeAsync(long subscriptionId, string targetPlanHandle,
        PlanChangeTiming timing, CancellationToken cancellationToken = default)
    {
        Guard.Against.NullOrEmpty(targetPlanHandle, nameof(targetPlanHandle));

        var subscription = await _billingClient.GetSubscriptionAsync(subscriptionId, cancellationToken);

        // The subscription must be in a state that allows a plan change (plan UC3 failure scenario).
        if (!LiveStates.Contains(subscription.State, StringComparer.OrdinalIgnoreCase))
        {
            throw new BillingProviderException(
                $"Subscription {subscriptionId} is '{subscription.State}'; a plan change requires an active subscription. Reactivate it first.");
        }

        // Changing to the current plan is a no-op (plan UC3 failure scenario).
        if (string.Equals(subscription.ProductHandle, targetPlanHandle, StringComparison.OrdinalIgnoreCase))
        {
            throw new BillingProviderException($"Subscription {subscriptionId} is already on plan '{targetPlanHandle}'.");
        }

        // The target plan handle must resolve to a configured plan (plan UC3 failure scenario → configuration error).
        var plans = await _billingClient.ListPlansAsync(cancellationToken);
        var targetPlan = plans.FirstOrDefault(p => string.Equals(p.Handle, targetPlanHandle, StringComparison.OrdinalIgnoreCase));
        if (targetPlan is null)
        {
            throw new BillingProviderException(
                $"Target plan '{targetPlanHandle}' does not resolve to a configured plan. Check the seed / configuration (UC0).");
        }

        if (timing == PlanChangeTiming.Now)
        {
            var amounts = await _billingClient.PreviewPlanChangeAsync(subscriptionId, subscription.ProductHandle, targetPlanHandle, cancellationToken);
            return new PlanChangePreview(subscription.ProductHandle, targetPlan.Handle, targetPlan.Name, timing,
                amounts.ProratedAdjustment, amounts.Charge, amounts.PaymentDue, amounts.CreditApplied, effectiveDate: null);
        }

        // At renewal there is no proration: the new plan price takes effect from the next period.
        return new PlanChangePreview(subscription.ProductHandle, targetPlan.Handle, targetPlan.Name, timing,
            proratedAdjustment: 0m, charge: targetPlan.Price, paymentDue: 0m, creditApplied: 0m,
            effectiveDate: subscription.CurrentPeriodEndsAt);
    }

    public async Task<CustomerSubscription> ChangePlanAsync(long subscriptionId, string targetPlanHandle,
        PlanChangeTiming timing, PlanChangePreview confirmedPreview, CancellationToken cancellationToken = default)
    {
        Guard.Against.NullOrEmpty(targetPlanHandle, nameof(targetPlanHandle));
        Guard.Against.Null(confirmedPreview, nameof(confirmedPreview));

        var subscription = await _billingClient.GetSubscriptionAsync(subscriptionId, cancellationToken);
        var oldPlanHandle = subscription.ProductHandle;

        // Re-run the preview at commit time and reject if it no longer matches what the customer confirmed —
        // never silently apply a different amount than the one shown (plan UC3, §6 Phase 4).
        var freshPreview = await PreviewPlanChangeAsync(subscriptionId, targetPlanHandle, timing, cancellationToken);
        if (!PreviewMatches(freshPreview, confirmedPreview))
        {
            throw new BillingProviderException(
                "The plan-change preview is stale (pricing or proration changed since it was shown). Please review a fresh preview and confirm again.");
        }

        var updated = await _billingClient.ChangePlanAsync(subscriptionId, targetPlanHandle, timing, cancellationToken);

        await PublishSafeAsync(new SubscriptionPlanChanged(subscriptionId, oldPlanHandle, targetPlanHandle,
            confirmedPreview.ProratedAdjustment, confirmedPreview.EffectiveDate), cancellationToken);

        return updated;
    }

    public Task<CustomerSubscription> PauseAsync(long subscriptionId, CancellationToken cancellationToken = default)
        => TransitionAsync(subscriptionId, "pause",
            legal: state => LiveStates.Contains(state, StringComparer.OrdinalIgnoreCase),
            illegalMessage: state => $"Only an active subscription can be paused; subscription {subscriptionId} is '{state}'.",
            action: () => _billingClient.PauseAsync(subscriptionId, cancellationToken),
            cancellationToken);

    public Task<CustomerSubscription> ResumeAsync(long subscriptionId, CancellationToken cancellationToken = default)
        => TransitionAsync(subscriptionId, "resume",
            legal: state => string.Equals(state, "on_hold", StringComparison.OrdinalIgnoreCase),
            illegalMessage: state => $"Only a paused (on_hold) subscription can be resumed; subscription {subscriptionId} is '{state}'.",
            action: () => _billingClient.ResumeAsync(subscriptionId, cancellationToken),
            cancellationToken);

    public Task<CustomerSubscription> CancelAsync(long subscriptionId, CancellationTiming timing, string? reason,
        CancellationToken cancellationToken = default)
        => TransitionAsync(subscriptionId, "cancel",
            legal: state => !new[] { "canceled", "expired" }.Contains(state, StringComparer.OrdinalIgnoreCase),
            illegalMessage: state => $"Subscription {subscriptionId} cannot be canceled from state '{state}'.",
            action: () => _billingClient.CancelAsync(subscriptionId, timing, reason, cancellationToken),
            cancellationToken);

    public Task<CustomerSubscription> ReactivateAsync(long subscriptionId, CancellationToken cancellationToken = default)
        => TransitionAsync(subscriptionId, "reactivate",
            legal: state => new[] { "canceled", "trial_ended" }.Contains(state, StringComparer.OrdinalIgnoreCase),
            illegalMessage: state => $"Only a canceled or trial-ended subscription can be reactivated; subscription {subscriptionId} is '{state}'.",
            action: () => _billingClient.ReactivateAsync(subscriptionId, cancellationToken),
            cancellationToken);

    // Shared lifecycle flow (UC4): read current state, validate the transition is legal locally (make no provider
    // call if not), apply it, then publish SubscriptionStateChanged with old -> new.
    private async Task<CustomerSubscription> TransitionAsync(long subscriptionId, string actionName,
        Func<string, bool> legal, Func<string, string> illegalMessage, Func<Task<CustomerSubscription>> action,
        CancellationToken cancellationToken)
    {
        var current = await _billingClient.GetSubscriptionAsync(subscriptionId, cancellationToken);
        if (!legal(current.State))
        {
            throw new BillingProviderException(illegalMessage(current.State));
        }

        var updated = await action();

        await PublishSafeAsync(new SubscriptionStateChanged(subscriptionId, current.State, updated.State), cancellationToken);

        return updated;
    }

    // Amounts derive from the provider's integer cents, so an exact comparison is correct here.
    private static bool PreviewMatches(PlanChangePreview a, PlanChangePreview b)
        => a.Timing == b.Timing
           && string.Equals(a.TargetPlanHandle, b.TargetPlanHandle, StringComparison.OrdinalIgnoreCase)
           && a.ProratedAdjustment == b.ProratedAdjustment
           && a.Charge == b.Charge
           && a.PaymentDue == b.PaymentDue
           && a.CreditApplied == b.CreditApplied;

    // In-process, best-effort publication (plan §2.5): a handler failure never rolls back the provider action.
    private async Task PublishSafeAsync(INotification notification, CancellationToken cancellationToken)
    {
        try
        {
            await _publisher.Publish(notification, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning("In-process publication of {0} failed: {1}", notification.GetType().Name, ex.Message);
        }
    }
}

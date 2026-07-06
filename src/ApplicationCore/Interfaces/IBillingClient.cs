using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.eShopWeb.ApplicationCore.Entities.SubscriptionAggregate;

namespace Microsoft.eShopWeb.ApplicationCore.Interfaces;

// The provider-agnostic seam to the billing provider (Maxio Advanced Billing). This is the single abstraction
// the domain depends on; the one concrete implementation lives in Infrastructure and is the only place that
// touches the provider over HTTP. Mirrors how IEmailSender / IRepository abstract their Infrastructure I/O.
public interface IBillingClient
{
    // UC1 — list the recurring plans available in the configured product family.
    Task<IReadOnlyCollection<SubscriptionPlan>> ListPlansAsync(CancellationToken cancellationToken = default);

    // UC1 — ensure a provider customer exists for the eShopOnWeb user, keyed idempotently on the user reference.
    Task<BillingCustomer> EnsureCustomerAsync(string reference, string email, CancellationToken cancellationToken = default);

    // Look up a provider customer by the eShopOnWeb user reference; returns null when none exists yet.
    Task<BillingCustomer?> FindCustomerAsync(string reference, CancellationToken cancellationToken = default);

    // UC1 — enroll a customer in the given plan.
    Task<CustomerSubscription> CreateSubscriptionAsync(long customerId, string productHandle, CancellationToken cancellationToken = default);

    // UC1 / UC4 — list a customer's subscriptions.
    Task<IReadOnlyCollection<CustomerSubscription>> ListCustomerSubscriptionsAsync(long customerId, CancellationToken cancellationToken = default);

    // Read a single subscription's current state (used for transition checks and staleness re-reads).
    Task<CustomerSubscription> GetSubscriptionAsync(long subscriptionId, CancellationToken cancellationToken = default);

    // UC2 — describe the configured metered component (for the metered-kind validation).
    Task<MeteredComponentInfo> GetMeteredComponentAsync(CancellationToken cancellationToken = default);

    // UC2 — record metered usage against a subscription's configured component.
    Task<UsageRecordResult> RecordUsageAsync(long subscriptionId, decimal quantity, string? memo, CancellationToken cancellationToken = default);

    // UC2 — read the running period-to-date unit balance for the configured component; null when unavailable.
    Task<int?> GetUsageTotalAsync(long subscriptionId, CancellationToken cancellationToken = default);

    // UC3 — preview the prorated cost of migrating a subscription to a different plan (applied immediately).
    Task<PlanChangePreview> PreviewPlanChangeAsync(long subscriptionId, string currentPlanHandle, string targetPlanHandle, CancellationToken cancellationToken = default);

    // UC3 — commit a plan change with the chosen timing (now, prorated; or at renewal, no proration).
    Task<CustomerSubscription> ChangePlanAsync(long subscriptionId, string targetPlanHandle, PlanChangeTiming timing, CancellationToken cancellationToken = default);

    // UC4 — pause an active subscription.
    Task<CustomerSubscription> PauseAsync(long subscriptionId, CancellationToken cancellationToken = default);

    // UC4 — resume a paused (on-hold) subscription.
    Task<CustomerSubscription> ResumeAsync(long subscriptionId, CancellationToken cancellationToken = default);

    // UC4 — cancel a subscription immediately or at the end of the current period.
    Task<CustomerSubscription> CancelAsync(long subscriptionId, CancellationTiming timing, string? reason, CancellationToken cancellationToken = default);

    // UC4 — reactivate a canceled subscription.
    Task<CustomerSubscription> ReactivateAsync(long subscriptionId, CancellationToken cancellationToken = default);
}

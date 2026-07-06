using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.eShopWeb.ApplicationCore.Entities.SubscriptionAggregate;

namespace Microsoft.eShopWeb.ApplicationCore.Interfaces;

// The subscription use-case surface (mirrors IOrderService). Orchestrates the billing client, validation, and
// in-process MediatR notifications; hosts (Web / PublicApi) call into this and never touch the provider directly.
public interface ISubscriptionService
{
    // UC1 — list the plans a customer can subscribe to.
    Task<IReadOnlyCollection<SubscriptionPlan>> ListPlansAsync(CancellationToken cancellationToken = default);

    // UC1 — subscribe the eShopOnWeb user (identified by userReference) to a plan. Idempotent: an existing active
    // subscription for the customer is returned rather than creating a duplicate.
    Task<CustomerSubscription> SubscribeAsync(string userReference, string email, string planHandle, CancellationToken cancellationToken = default);

    // UC1 / UC4 — list the user's subscriptions.
    Task<IReadOnlyCollection<CustomerSubscription>> GetSubscriptionsForUserAsync(string userReference, CancellationToken cancellationToken = default);

    // UC2 — record metered usage against a subscription and read back the period-to-date total.
    Task<UsageRecordResult> RecordUsageAsync(long subscriptionId, decimal quantity, string? memo, CancellationToken cancellationToken = default);

    // UC3 — preview the cost of moving a subscription to a different plan with the chosen timing.
    Task<PlanChangePreview> PreviewPlanChangeAsync(long subscriptionId, string targetPlanHandle, PlanChangeTiming timing, CancellationToken cancellationToken = default);

    // UC3 — commit a plan change; the previously shown preview is re-validated to guard against a stale preview.
    Task<CustomerSubscription> ChangePlanAsync(long subscriptionId, string targetPlanHandle, PlanChangeTiming timing, PlanChangePreview confirmedPreview, CancellationToken cancellationToken = default);

    // UC4 — lifecycle transitions.
    Task<CustomerSubscription> PauseAsync(long subscriptionId, CancellationToken cancellationToken = default);
    Task<CustomerSubscription> ResumeAsync(long subscriptionId, CancellationToken cancellationToken = default);
    Task<CustomerSubscription> CancelAsync(long subscriptionId, CancellationTiming timing, string? reason, CancellationToken cancellationToken = default);
    Task<CustomerSubscription> ReactivateAsync(long subscriptionId, CancellationToken cancellationToken = default);
}

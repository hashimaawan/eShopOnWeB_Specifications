namespace Microsoft.eShopWeb.ApplicationCore.Entities.SubscriptionAggregate;

// When a plan change (UC3) takes effect.
public enum PlanChangeTiming
{
    // Apply immediately with proration (prorated charge/credit issued now, billing period preserved).
    Now = 0,

    // Apply at the next renewal without proration (delayed product change).
    AtRenewal = 1
}

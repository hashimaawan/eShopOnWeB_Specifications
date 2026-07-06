namespace Microsoft.eShopWeb.PublicApi.SubscriptionEndpoints;

// Shared by the preview and commit endpoints. On commit, ConfirmedPreview carries back the amounts the customer
// saw so the service can re-validate them against a fresh preview (staleness guard, plan UC3).
public class PlanChangeRequest : BaseRequest
{
    public long SubscriptionId { get; set; }
    public string TargetPlanHandle { get; set; } = string.Empty;

    // "Now" (immediate, prorated) or "AtRenewal" (no proration).
    public string Timing { get; set; } = "Now";

    public PlanChangePreviewDto? ConfirmedPreview { get; set; }
}

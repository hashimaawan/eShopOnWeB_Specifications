namespace Microsoft.eShopWeb.PublicApi.SubscriptionEndpoints;

public class SubscribeRequest : BaseRequest
{
    // The plan to enroll in (from the request body).
    public string PlanHandle { get; set; } = string.Empty;

    // The eShopOnWeb user reference — set from the JWT (ClaimTypes.Name), not from the request body.
    public string? UserReference { get; set; }
}

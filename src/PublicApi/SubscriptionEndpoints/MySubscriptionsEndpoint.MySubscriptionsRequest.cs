namespace Microsoft.eShopWeb.PublicApi.SubscriptionEndpoints;

public class MySubscriptionsRequest : BaseRequest
{
    // Set from the JWT (ClaimTypes.Name), not from the request.
    public string? UserReference { get; set; }
}

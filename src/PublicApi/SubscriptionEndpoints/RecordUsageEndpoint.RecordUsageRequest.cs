namespace Microsoft.eShopWeb.PublicApi.SubscriptionEndpoints;

public class RecordUsageRequest : BaseRequest
{
    // The target subscription (from the route).
    public long SubscriptionId { get; set; }

    // Units consumed (from the body).
    public decimal Quantity { get; set; }

    public string? Memo { get; set; }
}

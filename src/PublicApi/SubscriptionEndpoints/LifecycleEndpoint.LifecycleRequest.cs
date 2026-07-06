namespace Microsoft.eShopWeb.PublicApi.SubscriptionEndpoints;

public class LifecycleRequest : BaseRequest
{
    public long SubscriptionId { get; set; }

    // One of: pause, resume, cancel, reactivate.
    public string? Action { get; set; }

    // For cancel: "Immediate" or "EndOfPeriod".
    public string? Timing { get; set; }

    public string? Reason { get; set; }
}

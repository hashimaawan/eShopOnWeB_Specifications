namespace Microsoft.eShopWeb.ApplicationCore.Entities.SubscriptionAggregate;

// When a cancellation (UC4) takes effect.
public enum CancellationTiming
{
    // Cancel immediately; the subscription moves to canceled now.
    Immediate = 0,

    // Cancel at the end of the current billing period (delayed cancellation).
    EndOfPeriod = 1
}

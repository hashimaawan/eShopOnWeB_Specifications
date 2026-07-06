namespace Microsoft.eShopWeb.ApplicationCore.Entities.SubscriptionAggregate;

// The outcome of recording metered usage against a subscription (UC2). Provider-agnostic read model.
public class UsageRecordResult
{
    public UsageRecordResult(long id, decimal quantity, string? memo, int? periodToDateTotal)
    {
        Id = id;
        Quantity = quantity;
        Memo = memo;
        PeriodToDateTotal = periodToDateTotal;
    }

    public long Id { get; }
    public decimal Quantity { get; }
    public string? Memo { get; }

    // The running period-to-date unit balance read back after recording. Null when the read-back was
    // unavailable — the usage still stands (plan UC2 failure scenario).
    public int? PeriodToDateTotal { get; }
}

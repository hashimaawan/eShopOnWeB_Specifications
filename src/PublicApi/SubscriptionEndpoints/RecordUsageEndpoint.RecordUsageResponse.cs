using System;

namespace Microsoft.eShopWeb.PublicApi.SubscriptionEndpoints;

public class RecordUsageResponse : BaseResponse
{
    public RecordUsageResponse(Guid correlationId) : base(correlationId)
    {
    }

    public RecordUsageResponse()
    {
    }

    public long UsageId { get; set; }
    public decimal Quantity { get; set; }

    // Running period-to-date total; null when the read-back was unavailable (plan UC2).
    public int? PeriodToDateTotal { get; set; }
}

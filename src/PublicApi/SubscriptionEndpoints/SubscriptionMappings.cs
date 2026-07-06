using System;
using Microsoft.eShopWeb.ApplicationCore.Entities.SubscriptionAggregate;

namespace Microsoft.eShopWeb.PublicApi.SubscriptionEndpoints;

// Small hand-mapping between the provider-agnostic domain read models and the API DTOs (mirrors how the
// catalog endpoints project entities to DTOs; kept explicit rather than via AutoMapper for the value conversions).
internal static class SubscriptionMappings
{
    public static PlanDto ToDto(this SubscriptionPlan plan) => new()
    {
        Id = plan.Id,
        Handle = plan.Handle,
        Name = plan.Name,
        Description = plan.Description,
        Price = plan.Price,
        Interval = plan.Interval,
        IntervalCount = plan.IntervalCount
    };

    public static SubscriptionDto ToDto(this CustomerSubscription subscription) => new()
    {
        Id = subscription.Id,
        State = subscription.State,
        PlanHandle = subscription.ProductHandle,
        PlanName = subscription.ProductName,
        Price = subscription.ProductPrice,
        CurrentPeriodEndsAt = subscription.CurrentPeriodEndsAt,
        NextBillingDate = subscription.NextAssessmentAt,
        CancelAtEndOfPeriod = subscription.CancelAtEndOfPeriod
    };

    public static PlanChangePreviewDto ToDto(this PlanChangePreview preview) => new()
    {
        CurrentPlanHandle = preview.CurrentPlanHandle,
        TargetPlanHandle = preview.TargetPlanHandle,
        TargetPlanName = preview.TargetPlanName,
        Timing = preview.Timing.ToString(),
        ProratedAdjustment = preview.ProratedAdjustment,
        Charge = preview.Charge,
        PaymentDue = preview.PaymentDue,
        CreditApplied = preview.CreditApplied,
        EffectiveDate = preview.EffectiveDate
    };

    // Rebuilds the confirmed preview from what the caller echoes back, so ChangePlanAsync can re-validate it
    // against a fresh preview (staleness guard, plan UC3).
    public static PlanChangePreview ToDomain(this PlanChangePreviewDto dto, PlanChangeTiming timing) => new(
        dto.CurrentPlanHandle, dto.TargetPlanHandle, dto.TargetPlanName, timing,
        dto.ProratedAdjustment, dto.Charge, dto.PaymentDue, dto.CreditApplied, dto.EffectiveDate);

    public static PlanChangeTiming ParsePlanChangeTiming(string? value)
        => Enum.TryParse<PlanChangeTiming>(value, ignoreCase: true, out var t) ? t : PlanChangeTiming.Now;

    public static CancellationTiming ParseCancellationTiming(string? value)
        => Enum.TryParse<CancellationTiming>(value, ignoreCase: true, out var t) ? t : CancellationTiming.Immediate;
}

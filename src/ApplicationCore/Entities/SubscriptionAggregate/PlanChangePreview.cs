using System;

namespace Microsoft.eShopWeb.ApplicationCore.Entities.SubscriptionAggregate;

// The previewed cost of a plan change (UC3), shown to the customer before they commit. All amounts are in the
// site currency, converted from the provider's integer cents. For an "at renewal" change there is no proration,
// so the amounts are zero and Charge reflects the new plan price effective from the next period.
public class PlanChangePreview
{
    public PlanChangePreview(string currentPlanHandle, string targetPlanHandle, string targetPlanName,
        PlanChangeTiming timing, decimal proratedAdjustment, decimal charge, decimal paymentDue,
        decimal creditApplied, DateTimeOffset? effectiveDate)
    {
        CurrentPlanHandle = currentPlanHandle;
        TargetPlanHandle = targetPlanHandle;
        TargetPlanName = targetPlanName;
        Timing = timing;
        ProratedAdjustment = proratedAdjustment;
        Charge = charge;
        PaymentDue = paymentDue;
        CreditApplied = creditApplied;
        EffectiveDate = effectiveDate;
    }

    public string CurrentPlanHandle { get; }
    public string TargetPlanHandle { get; }
    public string TargetPlanName { get; }
    public PlanChangeTiming Timing { get; }

    public decimal ProratedAdjustment { get; }
    public decimal Charge { get; }
    public decimal PaymentDue { get; }
    public decimal CreditApplied { get; }

    // When the change would take effect (now, or the current period end for an at-renewal change).
    public DateTimeOffset? EffectiveDate { get; }
}

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.eShopWeb.ApplicationCore.Entities.SubscriptionAggregate;
using Microsoft.eShopWeb.ApplicationCore.Exceptions;
using Microsoft.eShopWeb.ApplicationCore.Interfaces;

namespace Microsoft.eShopWeb.Web.Pages.Subscriptions;

// UC1 view + UC2 usage + UC3 plan change + UC4 lifecycle — the customer's subscription management surface.
[Authorize]
public class MineModel : PageModel
{
    private readonly ISubscriptionService _subscriptionService;

    public MineModel(ISubscriptionService subscriptionService)
    {
        _subscriptionService = subscriptionService;
    }

    public IReadOnlyCollection<CustomerSubscription> Subscriptions { get; private set; } = new List<CustomerSubscription>();
    public IReadOnlyCollection<SubscriptionPlan> Plans { get; private set; } = new List<SubscriptionPlan>();

    // A pending plan-change preview awaiting confirmation (UC3), and the subscription it applies to.
    public PlanChangePreview? PendingPreview { get; private set; }
    public long PendingPreviewSubscriptionId { get; private set; }

    public string? ErrorMessage { get; private set; }

    public async Task OnGetAsync()
    {
        await LoadAsync();
    }

    public async Task<IActionResult> OnPostRecordUsageAsync(long subscriptionId, decimal quantity, string? memo)
    {
        return await RunAsync(async () =>
        {
            var result = await _subscriptionService.RecordUsageAsync(subscriptionId, quantity, memo);
            var total = result.PeriodToDateTotal?.ToString() ?? "unavailable";
            TempData["SubscriptionMessage"] = $"Recorded {result.Quantity} unit(s). Period-to-date total: {total}. It will appear on the next renewal invoice.";
        });
    }

    public async Task<IActionResult> OnPostPreviewPlanChangeAsync(long subscriptionId, string targetPlanHandle, string timing)
    {
        var planTiming = ParsePlanChangeTiming(timing);
        try
        {
            PendingPreview = await _subscriptionService.PreviewPlanChangeAsync(subscriptionId, targetPlanHandle, planTiming);
            PendingPreviewSubscriptionId = subscriptionId;
        }
        catch (BillingProviderException ex)
        {
            ErrorMessage = ex.Message;
        }

        await LoadAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostConfirmPlanChangeAsync(long subscriptionId, string targetPlanHandle,
        string timing, string currentPlanHandle, string targetPlanName, decimal proratedAdjustment, decimal charge,
        decimal paymentDue, decimal creditApplied, DateTimeOffset? effectiveDate)
    {
        var planTiming = ParsePlanChangeTiming(timing);
        var confirmed = new PlanChangePreview(currentPlanHandle, targetPlanHandle, targetPlanName, planTiming,
            proratedAdjustment, charge, paymentDue, creditApplied, effectiveDate);

        return await RunAsync(async () =>
        {
            var updated = await _subscriptionService.ChangePlanAsync(subscriptionId, targetPlanHandle, planTiming, confirmed);
            TempData["SubscriptionMessage"] = $"Plan changed to {updated.ProductName}. State: {updated.State}.";
        });
    }

    public Task<IActionResult> OnPostPauseAsync(long subscriptionId)
        => RunAsync(async () =>
        {
            var s = await _subscriptionService.PauseAsync(subscriptionId);
            TempData["SubscriptionMessage"] = $"Subscription paused. State: {s.State}.";
        });

    public Task<IActionResult> OnPostResumeAsync(long subscriptionId)
        => RunAsync(async () =>
        {
            var s = await _subscriptionService.ResumeAsync(subscriptionId);
            TempData["SubscriptionMessage"] = $"Subscription resumed. State: {s.State}.";
        });

    public Task<IActionResult> OnPostReactivateAsync(long subscriptionId)
        => RunAsync(async () =>
        {
            var s = await _subscriptionService.ReactivateAsync(subscriptionId);
            TempData["SubscriptionMessage"] = $"Subscription reactivated. State: {s.State}.";
        });

    public Task<IActionResult> OnPostCancelAsync(long subscriptionId, string timing, string? reason)
        => RunAsync(async () =>
        {
            var cancellationTiming = ParseCancellationTiming(timing);
            var s = await _subscriptionService.CancelAsync(subscriptionId, cancellationTiming, reason);
            var when = cancellationTiming == CancellationTiming.EndOfPeriod
                ? $"at end of period ({s.CurrentPeriodEndsAt:d})"
                : "immediately";
            TempData["SubscriptionMessage"] = $"Subscription cancellation requested {when}. State: {s.State}.";
        });

    // Post/redirect/get wrapper: run an action, surface provider errors as a page-level message.
    private async Task<IActionResult> RunAsync(Func<Task> action)
    {
        try
        {
            await action();
            return RedirectToPage();
        }
        catch (BillingProviderException ex)
        {
            ErrorMessage = ex.Message;
            await LoadAsync();
            return Page();
        }
    }

    private async Task LoadAsync()
    {
        var userReference = User.Identity?.Name ?? string.Empty;
        try
        {
            Subscriptions = await _subscriptionService.GetSubscriptionsForUserAsync(userReference);
            Plans = await _subscriptionService.ListPlansAsync();
        }
        catch (BillingProviderException ex)
        {
            ErrorMessage ??= $"Your subscriptions are currently unavailable: {ex.Message}";
        }
    }

    private static PlanChangeTiming ParsePlanChangeTiming(string? value)
        => Enum.TryParse<PlanChangeTiming>(value, ignoreCase: true, out var t) ? t : PlanChangeTiming.Now;

    private static CancellationTiming ParseCancellationTiming(string? value)
        => Enum.TryParse<CancellationTiming>(value, ignoreCase: true, out var t) ? t : CancellationTiming.Immediate;
}

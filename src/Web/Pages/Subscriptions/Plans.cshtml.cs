using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.eShopWeb.ApplicationCore.Entities.SubscriptionAggregate;
using Microsoft.eShopWeb.ApplicationCore.Exceptions;
using Microsoft.eShopWeb.ApplicationCore.Interfaces;

namespace Microsoft.eShopWeb.Web.Pages.Subscriptions;

// UC1 — browse plans and subscribe. [Authorize] so the signed-in customer is available (plan §2.4).
[Authorize]
public class PlansModel : PageModel
{
    private readonly ISubscriptionService _subscriptionService;

    public PlansModel(ISubscriptionService subscriptionService)
    {
        _subscriptionService = subscriptionService;
    }

    public IReadOnlyCollection<SubscriptionPlan> Plans { get; private set; } = new List<SubscriptionPlan>();

    public string? ErrorMessage { get; private set; }

    public async Task OnGetAsync()
    {
        await LoadPlansAsync();
    }

    public async Task<IActionResult> OnPostSubscribeAsync(string planHandle)
    {
        var userReference = User.Identity?.Name;
        if (string.IsNullOrEmpty(userReference))
        {
            return Challenge();
        }

        try
        {
            var subscription = await _subscriptionService.SubscribeAsync(userReference, userReference, planHandle);
            TempData["SubscriptionMessage"] = $"You are subscribed to {subscription.ProductName} ({subscription.ProductPrice:C}). State: {subscription.State}.";
            return RedirectToPage("./Mine");
        }
        catch (BillingProviderException ex)
        {
            ErrorMessage = ex.Message;
            await LoadPlansAsync();
            return Page();
        }
    }

    private async Task LoadPlansAsync()
    {
        try
        {
            Plans = await _subscriptionService.ListPlansAsync();
        }
        catch (BillingProviderException ex)
        {
            ErrorMessage = $"Plans are currently unavailable: {ex.Message}";
        }
    }
}

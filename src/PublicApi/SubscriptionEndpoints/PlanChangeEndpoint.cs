using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.eShopWeb.ApplicationCore.Entities.SubscriptionAggregate;
using Microsoft.eShopWeb.ApplicationCore.Interfaces;
using MinimalApi.Endpoint;

namespace Microsoft.eShopWeb.PublicApi.SubscriptionEndpoints;

/// <summary>
/// Commits a plan change (UC3) with the confirmed preview, which is re-validated to reject a stale preview.
/// </summary>
public class PlanChangeEndpoint : IEndpoint<IResult, PlanChangeRequest, ISubscriptionService>
{
    public void AddRoute(IEndpointRouteBuilder app)
    {
        app.MapPost("api/subscriptions/{subscriptionId}/plan-change",
            [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)] async
            (long subscriptionId, PlanChangeRequest request, ISubscriptionService subscriptionService) =>
            {
                request.SubscriptionId = subscriptionId;
                return await HandleAsync(request, subscriptionService);
            })
            .Produces<PlanChangeResponse>()
            .WithTags("SubscriptionEndpoints");
    }

    public async Task<IResult> HandleAsync(PlanChangeRequest request, ISubscriptionService subscriptionService)
    {
        if (request.ConfirmedPreview is null)
        {
            return Results.BadRequest("A confirmed preview is required to commit a plan change.");
        }

        var timing = SubscriptionMappings.ParsePlanChangeTiming(request.Timing);
        PlanChangePreview confirmed = request.ConfirmedPreview.ToDomain(timing);

        var response = new PlanChangeResponse(request.CorrelationId());
        var subscription = await subscriptionService.ChangePlanAsync(request.SubscriptionId, request.TargetPlanHandle, timing, confirmed);
        response.Subscription = subscription.ToDto();
        return Results.Ok(response);
    }
}

using System;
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
/// One surface for the four lifecycle actions (UC4): pause / resume / cancel / reactivate.
/// </summary>
public class LifecycleEndpoint : IEndpoint<IResult, LifecycleRequest, ISubscriptionService>
{
    public void AddRoute(IEndpointRouteBuilder app)
    {
        app.MapPost("api/subscriptions/{subscriptionId}/lifecycle",
            [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)] async
            (long subscriptionId, LifecycleRequest request, ISubscriptionService subscriptionService) =>
            {
                request.SubscriptionId = subscriptionId;
                return await HandleAsync(request, subscriptionService);
            })
            .Produces<LifecycleResponse>()
            .WithTags("SubscriptionEndpoints");
    }

    public async Task<IResult> HandleAsync(LifecycleRequest request, ISubscriptionService subscriptionService)
    {
        var response = new LifecycleResponse(request.CorrelationId());

        CustomerSubscription subscription = (request.Action ?? string.Empty).ToLowerInvariant() switch
        {
            "pause" => await subscriptionService.PauseAsync(request.SubscriptionId),
            "resume" => await subscriptionService.ResumeAsync(request.SubscriptionId),
            "reactivate" => await subscriptionService.ReactivateAsync(request.SubscriptionId),
            "cancel" => await subscriptionService.CancelAsync(request.SubscriptionId,
                SubscriptionMappings.ParseCancellationTiming(request.Timing), request.Reason),
            _ => throw new ArgumentException($"Unknown lifecycle action '{request.Action}'. Use pause, resume, cancel or reactivate.")
        };

        response.Subscription = subscription.ToDto();
        return Results.Ok(response);
    }
}

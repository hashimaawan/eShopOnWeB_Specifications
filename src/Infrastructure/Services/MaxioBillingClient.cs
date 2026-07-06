using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.eShopWeb.ApplicationCore.Entities.SubscriptionAggregate;
using Microsoft.eShopWeb.ApplicationCore.Exceptions;
using Microsoft.eShopWeb.ApplicationCore.Interfaces;
using Microsoft.eShopWeb.Infrastructure.Configuration;
using Microsoft.Extensions.Options;

namespace Microsoft.eShopWeb.Infrastructure.Services;

// The single concrete integration point with Maxio Advanced Billing, behind ApplicationCore's IBillingClient.
// Talks to the provider over HTTP only (no SDK), using a typed HttpClient whose BaseAddress is resolved from
// MaxioSettings (explicit BaseUrl wins, else subdomain-derived — plan §2.3). Endpoints/shapes come from the
// Maxio OpenAPI specification. Authentication is HTTP Basic with the API key as username and the literal "x"
// as password. Provider errors are normalized into BillingProviderException.
public class MaxioBillingClient : IBillingClient
{
    private readonly HttpClient _httpClient;
    private readonly MaxioSettings _settings;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public MaxioBillingClient(HttpClient httpClient, IOptions<MaxioSettings> settings)
    {
        _httpClient = httpClient;
        _settings = settings.Value;

        // HTTP Basic auth: "<api_key>:x" (Maxio OpenAPI: `curl -u <api_key>:x`).
        var token = Convert.ToBase64String(Encoding.ASCII.GetBytes($"{_settings.ApiKey}:x"));
        _httpClient.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", $"Basic {token}");
        _httpClient.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "application/json");
    }

    // ---- UC1: plans, customer, subscribe, list ----

    public async Task<IReadOnlyCollection<SubscriptionPlan>> ListPlansAsync(CancellationToken cancellationToken = default)
    {
        // GET /product_families/{product_family_id}/products.json (listProductsForProductFamily)
        var products = await SendAsync<List<ProductWrapper>>(HttpMethod.Get,
            $"product_families/{_settings.ProductFamilyId}/products.json", null, cancellationToken);

        return products
            .Select(w => w.Product)
            .Where(p => p is not null && p!.ArchivedAt is null)
            .Select(p => MapPlan(p!))
            .ToList();
    }

    public async Task<BillingCustomer?> FindCustomerAsync(string reference, CancellationToken cancellationToken = default)
    {
        // GET /customers/lookup.json?reference={reference} (readCustomerByReference). 404 => not found.
        using var request = new HttpRequestMessage(HttpMethod.Get,
            $"customers/lookup.json?reference={Uri.EscapeDataString(reference)}");
        using var response = await SendRawAsync(request, cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        await EnsureSuccessAsync(response, HttpMethod.Get, "customers/lookup.json", cancellationToken);
        var wrapper = await DeserializeAsync<CustomerWrapper>(response, cancellationToken);
        return MapCustomer(wrapper.Customer!);
    }

    public async Task<BillingCustomer> EnsureCustomerAsync(string reference, string email,
        CancellationToken cancellationToken = default)
    {
        var existing = await FindCustomerAsync(reference, cancellationToken);
        if (existing is not null)
        {
            return existing;
        }

        // POST /customers.json (createCustomer). Maxio requires first_name/last_name/email; derive names from the
        // eShopOnWeb identity, keyed idempotently on the user reference.
        var (firstName, lastName) = DeriveNames(email, reference);
        var body = new { customer = new { FirstName = firstName, LastName = lastName, Email = email, Reference = reference } };

        var wrapper = await SendAsync<CustomerWrapper>(HttpMethod.Post, "customers.json", body, cancellationToken);
        return MapCustomer(wrapper.Customer!);
    }

    public async Task<CustomerSubscription> CreateSubscriptionAsync(long customerId, string productHandle,
        CancellationToken cancellationToken = default)
    {
        // POST /subscriptions.json (createSubscription).
        var body = new { subscription = new { ProductHandle = productHandle, CustomerId = customerId } };
        var wrapper = await SendAsync<SubscriptionWrapper>(HttpMethod.Post, "subscriptions.json", body, cancellationToken);
        return MapSubscription(wrapper.Subscription!);
    }

    public async Task<IReadOnlyCollection<CustomerSubscription>> ListCustomerSubscriptionsAsync(long customerId,
        CancellationToken cancellationToken = default)
    {
        // GET /customers/{customer_id}/subscriptions.json (listCustomerSubscriptions).
        var subscriptions = await SendAsync<List<SubscriptionWrapper>>(HttpMethod.Get,
            $"customers/{customerId}/subscriptions.json", null, cancellationToken);

        return subscriptions.Select(w => MapSubscription(w.Subscription!)).ToList();
    }

    public async Task<CustomerSubscription> GetSubscriptionAsync(long subscriptionId,
        CancellationToken cancellationToken = default)
    {
        // GET /subscriptions/{subscription_id}.json (readSubscription).
        var wrapper = await SendAsync<SubscriptionWrapper>(HttpMethod.Get,
            $"subscriptions/{subscriptionId}.json", null, cancellationToken);
        return MapSubscription(wrapper.Subscription!);
    }

    // ---- UC2: metered usage ----

    public async Task<MeteredComponentInfo> GetMeteredComponentAsync(CancellationToken cancellationToken = default)
    {
        // GET /product_families/{product_family_id}/components/{component_id}.json (readComponent).
        var wrapper = await SendAsync<ComponentWrapper>(HttpMethod.Get,
            $"product_families/{_settings.ProductFamilyId}/components/{_settings.MeteredComponentId}.json",
            null, cancellationToken);

        var c = wrapper.Component!;
        return new MeteredComponentInfo(c.Id, c.Handle, c.Name ?? string.Empty, c.Kind ?? string.Empty);
    }

    public async Task<UsageRecordResult> RecordUsageAsync(long subscriptionId, decimal quantity, string? memo,
        CancellationToken cancellationToken = default)
    {
        // POST /subscriptions/{id}/components/{component_id}/usages.json (createUsage).
        var body = new { usage = new { Quantity = quantity, Memo = memo } };
        var wrapper = await SendAsync<UsageWrapper>(HttpMethod.Post,
            $"subscriptions/{subscriptionId}/components/{_settings.MeteredComponentId}/usages.json",
            body, cancellationToken);

        // Read back the running period-to-date total; a failure here does not fail the operation (plan UC2).
        var total = await GetUsageTotalAsync(subscriptionId, cancellationToken);

        return new UsageRecordResult(wrapper.Usage?.Id ?? 0, quantity, memo, total);
    }

    public async Task<int?> GetUsageTotalAsync(long subscriptionId, CancellationToken cancellationToken = default)
    {
        // GET /subscriptions/{id}/components/{component_id}.json (readSubscriptionComponent) → unit_balance.
        try
        {
            var wrapper = await SendAsync<ComponentWrapper>(HttpMethod.Get,
                $"subscriptions/{subscriptionId}/components/{_settings.MeteredComponentId}.json",
                null, cancellationToken);
            return wrapper.Component?.UnitBalance;
        }
        catch (BillingProviderException)
        {
            return null;
        }
    }

    // ---- UC3: plan change ----

    public async Task<PlanChangePreview> PreviewPlanChangeAsync(long subscriptionId, string currentPlanHandle,
        string targetPlanHandle, CancellationToken cancellationToken = default)
    {
        // POST /subscriptions/{id}/migrations/preview.json (previewSubscriptionProductMigration).
        var body = new { migration = new { ProductHandle = targetPlanHandle, PreservePeriod = true } };
        var wrapper = await SendAsync<MigrationPreviewWrapper>(HttpMethod.Post,
            $"subscriptions/{subscriptionId}/migrations/preview.json", body, cancellationToken);

        var m = wrapper.Migration!;
        return new PlanChangePreview(currentPlanHandle, targetPlanHandle, targetPlanHandle, PlanChangeTiming.Now,
            CentsToDecimal(m.ProratedAdjustmentInCents), CentsToDecimal(m.ChargeInCents),
            CentsToDecimal(m.PaymentDueInCents), CentsToDecimal(m.CreditAppliedInCents), effectiveDate: null);
    }

    public async Task<CustomerSubscription> ChangePlanAsync(long subscriptionId, string targetPlanHandle,
        PlanChangeTiming timing, CancellationToken cancellationToken = default)
    {
        if (timing == PlanChangeTiming.Now)
        {
            // POST /subscriptions/{id}/migrations.json with preserve_period=true → prorated change applied now.
            var body = new { migration = new { ProductHandle = targetPlanHandle, PreservePeriod = true } };
            var wrapper = await SendAsync<SubscriptionWrapper>(HttpMethod.Post,
                $"subscriptions/{subscriptionId}/migrations.json", body, cancellationToken);
            return MapSubscription(wrapper.Subscription!);
        }

        // At renewal, no proration: PUT /subscriptions/{id}.json with product_change_delayed=true (delayed change).
        var delayedBody = new { subscription = new { ProductHandle = targetPlanHandle, ProductChangeDelayed = true } };
        var delayed = await SendAsync<SubscriptionWrapper>(HttpMethod.Put,
            $"subscriptions/{subscriptionId}.json", delayedBody, cancellationToken);
        return MapSubscription(delayed.Subscription!);
    }

    // ---- UC4: lifecycle ----

    public async Task<CustomerSubscription> PauseAsync(long subscriptionId, CancellationToken cancellationToken = default)
    {
        // POST /subscriptions/{id}/hold.json (holdSubscription). Body (automatically_resume_at) is optional.
        var wrapper = await SendAsync<SubscriptionWrapper>(HttpMethod.Post,
            $"subscriptions/{subscriptionId}/hold.json", null, cancellationToken);
        return MapSubscription(wrapper.Subscription!);
    }

    public async Task<CustomerSubscription> ResumeAsync(long subscriptionId, CancellationToken cancellationToken = default)
    {
        // POST /subscriptions/{id}/resume.json (resumeSubscription).
        var wrapper = await SendAsync<SubscriptionWrapper>(HttpMethod.Post,
            $"subscriptions/{subscriptionId}/resume.json", null, cancellationToken);
        return MapSubscription(wrapper.Subscription!);
    }

    public async Task<CustomerSubscription> CancelAsync(long subscriptionId, CancellationTiming timing, string? reason,
        CancellationToken cancellationToken = default)
    {
        var body = new { subscription = new { CancellationMessage = reason } };

        if (timing == CancellationTiming.Immediate)
        {
            // DELETE /subscriptions/{id}.json (cancelSubscription) → subscription in canceled state.
            var wrapper = await SendAsync<SubscriptionWrapper>(HttpMethod.Delete,
                $"subscriptions/{subscriptionId}.json", body, cancellationToken);
            return MapSubscription(wrapper.Subscription!);
        }

        // POST /subscriptions/{id}/delayed_cancel.json (initiateDelayedCancellation) sets cancel_at_end_of_period;
        // then re-read the subscription for a consistent view.
        await SendAsync<DelayedCancellationResponse>(HttpMethod.Post,
            $"subscriptions/{subscriptionId}/delayed_cancel.json", body, cancellationToken);
        return await GetSubscriptionAsync(subscriptionId, cancellationToken);
    }

    public async Task<CustomerSubscription> ReactivateAsync(long subscriptionId, CancellationToken cancellationToken = default)
    {
        // PUT /subscriptions/{id}/reactivate.json (reactivateSubscription).
        var wrapper = await SendAsync<SubscriptionWrapper>(HttpMethod.Put,
            $"subscriptions/{subscriptionId}/reactivate.json", null, cancellationToken);
        return MapSubscription(wrapper.Subscription!);
    }

    // ---- HTTP plumbing ----

    private async Task<T> SendAsync<T>(HttpMethod method, string uri, object? body, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, uri);
        if (body is not null)
        {
            request.Content = new StringContent(JsonSerializer.Serialize(body, JsonOptions), Encoding.UTF8, "application/json");
        }

        using var response = await SendRawAsync(request, cancellationToken);
        await EnsureSuccessAsync(response, method, uri, cancellationToken);
        return await DeserializeAsync<T>(response, cancellationToken);
    }

    private async Task<HttpResponseMessage> SendRawAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        try
        {
            return await _httpClient.SendAsync(request, cancellationToken);
        }
        catch (HttpRequestException ex)
        {
            throw new BillingProviderException(
                $"Could not reach the billing provider at {_httpClient.BaseAddress}: {ex.Message}", ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new BillingProviderException(
                $"The billing provider request to {request.RequestUri} timed out.", ex);
        }
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response, HttpMethod method, string uri,
        CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        var content = await response.Content.ReadAsStringAsync(cancellationToken);
        throw new BillingProviderException(
            $"Billing provider {method} {uri} failed with status {(int)response.StatusCode}: {content}");
    }

    private static async Task<T> DeserializeAsync<T>(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var content = await response.Content.ReadAsStringAsync(cancellationToken);
        var result = JsonSerializer.Deserialize<T>(content, JsonOptions);
        if (result is null)
        {
            throw new BillingProviderException("Billing provider returned an empty or unreadable response.");
        }
        return result;
    }

    // ---- mapping ----

    private static SubscriptionPlan MapPlan(ProductDto p) => new(
        p.Id, p.Handle ?? string.Empty, p.Name ?? string.Empty, p.Description,
        CentsToDecimal(p.PriceInCents), p.IntervalUnit ?? "month", p.Interval);

    private static BillingCustomer MapCustomer(CustomerDto c) => new(
        c.Id, c.Reference, c.Email ?? string.Empty, c.FirstName ?? string.Empty, c.LastName ?? string.Empty);

    private static CustomerSubscription MapSubscription(SubscriptionDto s) => new(
        s.Id, s.State ?? string.Empty, s.Product?.Id ?? 0, s.Product?.Handle ?? string.Empty,
        s.Product?.Name ?? string.Empty, CentsToDecimal(s.Product?.PriceInCents),
        s.Customer?.Id ?? 0, s.Customer?.Reference, s.CurrentPeriodEndsAt, s.NextAssessmentAt,
        s.CancelAtEndOfPeriod ?? false);

    private static decimal CentsToDecimal(long? cents) => (cents ?? 0) / 100m;

    // Maxio requires non-blank first/last names; derive them from the email local-part with a stable fallback.
    private static (string firstName, string lastName) DeriveNames(string email, string reference)
    {
        var basis = !string.IsNullOrWhiteSpace(email) ? email : reference;
        var local = basis.Contains('@') ? basis[..basis.IndexOf('@')] : basis;
        var first = string.IsNullOrWhiteSpace(local) ? "eShopOnWeb" : local;
        return (first, "Subscriber");
    }

    // ---- Maxio wire DTOs (snake_case handled by the naming policy) ----

    private sealed class ProductWrapper { public ProductDto? Product { get; set; } }

    private sealed class ProductDto
    {
        public int Id { get; set; }
        public string? Handle { get; set; }
        public string? Name { get; set; }
        public string? Description { get; set; }
        public long? PriceInCents { get; set; }
        public int Interval { get; set; }
        public string? IntervalUnit { get; set; }
        public DateTimeOffset? ArchivedAt { get; set; }
    }

    private sealed class CustomerWrapper { public CustomerDto? Customer { get; set; } }

    private sealed class CustomerDto
    {
        public long Id { get; set; }
        public string? Reference { get; set; }
        public string? Email { get; set; }
        public string? FirstName { get; set; }
        public string? LastName { get; set; }
    }

    private sealed class SubscriptionWrapper { public SubscriptionDto? Subscription { get; set; } }

    private sealed class SubscriptionDto
    {
        public long Id { get; set; }
        public string? State { get; set; }
        public ProductDto? Product { get; set; }
        public CustomerDto? Customer { get; set; }
        public DateTimeOffset? CurrentPeriodEndsAt { get; set; }
        public DateTimeOffset? NextAssessmentAt { get; set; }
        public bool? CancelAtEndOfPeriod { get; set; }
    }

    private sealed class UsageWrapper { public UsageDto? Usage { get; set; } }

    private sealed class UsageDto { public long Id { get; set; } }

    private sealed class ComponentWrapper { public ComponentDto? Component { get; set; } }

    private sealed class ComponentDto
    {
        public long Id { get; set; }
        public string? Handle { get; set; }
        public string? Name { get; set; }
        public string? Kind { get; set; }
        public int? UnitBalance { get; set; }
    }

    private sealed class MigrationPreviewWrapper { public MigrationPreviewDto? Migration { get; set; } }

    private sealed class MigrationPreviewDto
    {
        public long ProratedAdjustmentInCents { get; set; }
        public long ChargeInCents { get; set; }
        public long PaymentDueInCents { get; set; }
        public long CreditAppliedInCents { get; set; }
    }

    private sealed class DelayedCancellationResponse { public string? Message { get; set; } }
}

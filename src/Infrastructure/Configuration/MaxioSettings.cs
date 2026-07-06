using System;

namespace Microsoft.eShopWeb.Infrastructure.Configuration;

// Typed options for the Maxio Advanced Billing integration (bound from the "Maxio" configuration section,
// mirroring CatalogSettings). Only ApiKey is sensitive and must come from user-secrets / environment variables;
// the handles, IDs, subdomain and BaseUrl are environment metadata (plan §5).
public class MaxioSettings
{
    // The only sensitive value. Supplied via .NET user-secrets or the Maxio__ApiKey environment variable — never
    // committed to source. Used as the HTTP Basic username (password is the literal "x"), per the Maxio API.
    public string ApiKey { get; set; } = string.Empty;

    // The Advanced Billing site subdomain, e.g. "apimatic-hackathon". Used to derive the host when BaseUrl is empty.
    public string Subdomain { get; set; } = string.Empty;

    // The Maxio DATA-CENTER REGION (US/EU) — NOT the deployment target. Selects the host template when deriving
    // the base URL from the subdomain (plan §2.3).
    public string Environment { get; set; } = "US";

    // Optional explicit outbound base URL. When set it WINS over the subdomain-derived host, so the same build can
    // target production, a dev/sandbox tenant, or a local mock server purely through configuration (plan §2.3).
    public string? BaseUrl { get; set; }

    // Demo entities seeded on the sandbox (plan §1.3 / §5).
    public string ProductFamilyHandle { get; set; } = string.Empty;
    public int ProductFamilyId { get; set; }

    public string DefaultProductHandle { get; set; } = string.Empty;
    public int DefaultProductId { get; set; }

    public string AlternateProductHandle { get; set; } = string.Empty;
    public int AlternateProductId { get; set; }

    public string MeteredComponentHandle { get; set; } = string.Empty;
    public int MeteredComponentId { get; set; }

    // Resolves the outbound base URL: an explicit BaseUrl always wins; otherwise the host is derived from the
    // subdomain and region. This is the single place retargeting (prod / dev / mock) happens (plan §2.3 / §4.3).
    public string ResolveBaseUrl()
    {
        if (!string.IsNullOrWhiteSpace(BaseUrl))
        {
            return BaseUrl.TrimEnd('/') + "/";
        }

        if (string.IsNullOrWhiteSpace(Subdomain))
        {
            throw new InvalidOperationException(
                "Maxio configuration is incomplete: set either Maxio:BaseUrl or Maxio:Subdomain.");
        }

        // Host templates from the Maxio OpenAPI x-server-configuration: US -> {site}.chargify.com,
        // EU -> {site}.ebilling.maxio.com.
        var host = string.Equals(Environment, "EU", StringComparison.OrdinalIgnoreCase)
            ? $"https://{Subdomain}.ebilling.maxio.com/"
            : $"https://{Subdomain}.chargify.com/";

        return host;
    }
}

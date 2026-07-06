namespace Microsoft.eShopWeb.ApplicationCore.Entities.SubscriptionAggregate;

// Describes the configured metered component on the product family, used for the startup / first-call
// validation that the handle resolves to a component of metered kind (plan UC2 preconditions).
public class MeteredComponentInfo
{
    public MeteredComponentInfo(long id, string? handle, string name, string kind)
    {
        Id = id;
        Handle = handle;
        Name = name;
        Kind = kind;
    }

    public long Id { get; }
    public string? Handle { get; }
    public string Name { get; }

    // The provider's component kind, e.g. "metered_component".
    public string Kind { get; }

    public bool IsMetered => string.Equals(Kind, "metered_component", System.StringComparison.OrdinalIgnoreCase);
}

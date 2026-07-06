namespace Microsoft.eShopWeb.ApplicationCore.Entities.SubscriptionAggregate;

// The billing-provider customer record linked to an eShopOnWeb user via a stable reference
// (the user's email/username, see plan §4.4). Provider-agnostic read model; not persisted.
public class BillingCustomer
{
    public BillingCustomer(long id, string? reference, string email, string firstName, string lastName)
    {
        Id = id;
        Reference = reference;
        Email = email;
        FirstName = firstName;
        LastName = lastName;
    }

    public long Id { get; }
    public string? Reference { get; }
    public string Email { get; }
    public string FirstName { get; }
    public string LastName { get; }
}

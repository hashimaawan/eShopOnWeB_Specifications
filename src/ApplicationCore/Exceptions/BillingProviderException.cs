using System;

namespace Microsoft.eShopWeb.ApplicationCore.Exceptions;

// Thrown when the billing provider (Maxio) rejects a request or is unreachable. The concrete billing client
// normalizes provider errors into this single type so callers never depend on provider-specific details.
public class BillingProviderException : Exception
{
    public BillingProviderException(string message) : base(message)
    {
    }

    public BillingProviderException(string message, Exception innerException) : base(message, innerException)
    {
    }
}

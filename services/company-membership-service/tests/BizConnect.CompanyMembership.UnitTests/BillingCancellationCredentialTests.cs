using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Infrastructure.Business;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests;

public sealed class BillingCancellationCredentialTests
{
    [Fact]
    public void CancellationCredentialCanReadItsSourceAndCancelButCannotCreateInvoices() =>
        Assert.Equal("billing.membership-fee.read billing.membership-fee.cancel", JwtBillingCallCredentials.Scope(BillingCredentialPurpose.ServiceInvoiceCancel));
}

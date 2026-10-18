using System.Reflection;
using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Finance;
using BizConnect.BillingPayment.Application.Payments;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests;

public sealed class AutomaticReceiptTests
{
    [Fact]
    public async Task InternalRepairPreservesExistingReceiptAndDoesNotNeedAnEndUserIdentity()
    {
        var f = new Fixture();
        var first = await f.Service.IssueAutomaticallyAsync(f.State.Invoice.InvoiceId, f.State.Payment.PaymentTransactionId, default);
        var second = await f.Service.IssueAutomaticallyAsync(f.State.Invoice.InvoiceId, f.State.Payment.PaymentTransactionId, default);
        Assert.Equal(first, second); Assert.Equal(1, f.State.Adds);
        f.State.Receipt!.ReceiptNumber = "RC-legacy-confirmation";
        f.State.Receipt.IssuedAt = DateTimeOffset.UtcNow.AddYears(-1);
        var legacy = await f.Service.IssueAutomaticallyAsync(f.State.Invoice.InvoiceId, f.State.Payment.PaymentTransactionId, default);
        Assert.Equal("RC-legacy-confirmation", legacy.ReceiptNumber); Assert.Equal(f.State.Receipt.IssuedAt, legacy.IssuedAt);
        Assert.Equal(1, f.State.Adds);
    }
    [Theory]
    [InlineData("pending")]
    [InlineData("unverified")]
    [InlineData("invoice")]
    [InlineData("allocation")]
    [InlineData("correlation")]
    public async Task RepairDoesNotIssueWithoutVerifiedCollectedAndAllocatedEvidence(string invalid)
    {
        var f = new Fixture();
        if (invalid == "pending") f.State.Payment.Status = PaymentTransactionStatus.PENDING;
        if (invalid == "unverified") f.State.Payment.VerifiedAt = null;
        if (invalid == "invoice") f.State.Invoice.Status = InvoiceStatus.ISSUED;
        if (invalid == "allocation") f.State.Allocated = 0;
        if (invalid == "correlation") f.State.Intent.InvoiceId = Guid.NewGuid();
        await Assert.ThrowsAsync<BillingException>(() => f.Service.IssueAutomaticallyAsync(f.State.Invoice.InvoiceId, f.State.Payment.PaymentTransactionId, default));
        Assert.Equal(0, f.State.Adds); Assert.Null(f.State.Receipt);
    }
    private sealed class Fixture
    {
        public State State { get; } = new();
        public ReceiptService Service { get; }
        public Fixture()
        {
            State.Intent.InvoiceId = State.Invoice.InvoiceId; State.Payment.PaymentIntentId = State.Intent.PaymentIntentId;
            var financial = DispatchProxy.Create<IFinancialStore, Store>(); ((Store)(object)financial).Data = State;
            var payments = DispatchProxy.Create<IPaymentStore, Store>(); ((Store)(object)payments).Data = State;
            Service = new(financial, payments, new BillingActor(), TimeProvider.System);
        }
    }
    public sealed class State
    {
        public Invoice Invoice { get; } = new() { InvoiceId = Guid.NewGuid(), Status = InvoiceStatus.PAID, PaidAmount = 10000, TotalAmount = 10000 };
        public PaymentIntent Intent { get; } = new() { PaymentIntentId = Guid.NewGuid(), Status = PaymentIntentStatus.SUCCEEDED };
        public PaymentTransaction Payment { get; } = new() { PaymentTransactionId = Guid.NewGuid(), Status = PaymentTransactionStatus.SUCCEEDED,
            TransactionType = TransactionType.PAYMENT, Amount = 10000, VerifiedAt = DateTimeOffset.UtcNow };
        public Receipt? Receipt; public int Adds; public decimal Allocated = 10000;
    }
    public class Store : DispatchProxy
    {
        public State Data = null!;
        protected override object? Invoke(MethodInfo? method, object?[]? args) => method!.Name switch
        {
            "InRequestAsync" => ((Delegate)args![1]!).DynamicInvoke(),
            "LockInvoiceAsync" or "SaveAsync" => Task.CompletedTask,
            "InvoiceAsync" => Task.FromResult<Invoice?>(Data.Invoice),
            "TransactionAsync" => Task.FromResult<PaymentTransaction?>(Data.Payment),
            "IntentAsync" => Task.FromResult<PaymentIntent?>(Data.Intent),
            "AllocatedAsync" => Task.FromResult(Data.Allocated),
            "ReceiptByTransactionAsync" => Task.FromResult(Data.Receipt),
            "Add" => Add((Receipt)args![0]!),
            _ => throw new InvalidOperationException(method.Name)
        };
        private object? Add(Receipt receipt) { Data.Receipt = receipt; Data.Adds++; return null; }
    }
}

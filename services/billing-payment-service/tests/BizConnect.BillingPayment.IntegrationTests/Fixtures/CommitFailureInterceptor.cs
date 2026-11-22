using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace BizConnect.BillingPayment.IntegrationTests.Fixtures;

/// <summary>Fails the commit containing the settlement outbox write, after its SQL has completed.</summary>
public sealed class CommitFailureInterceptor : DbTransactionInterceptor
{
    private int failNext;
    private Guid invoiceId;
    public bool FailureInjected { get; private set; }

    public void FailSettlementCommit(Guid invoice)
    {
        invoiceId = invoice;
        Interlocked.Exchange(ref failNext, 1);
    }

    public override async ValueTask<InterceptionResult> TransactionCommittingAsync(DbTransaction transaction,
        TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
    {
        if (Volatile.Read(ref failNext) == 0) return result;
        // Earlier separate commits must succeed: otherwise the test could hide a partial-save regression.
        await using var command = transaction.Connection!.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT EXISTS (SELECT 1 FROM \"OutboxMessage\" WHERE aggregate_id=@invoice)";
        var parameter = command.CreateParameter();
        parameter.ParameterName = "invoice";
        parameter.Value = invoiceId;
        command.Parameters.Add(parameter);
        if (await command.ExecuteScalarAsync(cancellationToken) is true && Interlocked.Exchange(ref failNext, 0) == 1)
        {
            FailureInjected = true;
            throw new InvalidOperationException("Integration test commit failure.");
        }
        return result;
    }
}

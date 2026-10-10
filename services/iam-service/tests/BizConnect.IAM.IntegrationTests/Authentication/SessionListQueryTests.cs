using System.Data;
using System.Data.Common;
using BizConnect.IAM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

namespace BizConnect.IAM.IntegrationTests.Authentication;

// Capture the real provider SQL without opening a socket or reading/writing any database.
// The connection interceptor suppresses Open, and the command returns an empty in-memory reader.
public sealed class SessionListQueryTests
{
    [Fact]
    public async Task Session_list_scopes_account_and_requires_completed_authentication_before_pagination()
    {
        var capture = new CaptureCommand();
        await using var db = new IAMDbContext(new DbContextOptionsBuilder<IAMDbContext>()
            .UseNpgsql("Host=127.0.0.1;Database=unused;Username=unused")
            .AddInterceptors(new NoConnection(), capture).Options);
        var account = Guid.NewGuid();
        var result = await new AuthenticationStore(db).SessionsAsync(account, Guid.NewGuid(), default, page: 2, pageSize: 20);
        Assert.Empty(result);
        var sql = Assert.IsType<string>(capture.Sql);
        // A non-MFA password login also has a refresh token: do not filter on mfa_verified_at.
        Assert.Contains("EXISTS", sql);
        Assert.Contains("refresh_token", sql);
        Assert.Contains("session_id", sql);
        Assert.DoesNotContain("mfa_verified_at IS NOT NULL", sql);
        Assert.True(sql.IndexOf("EXISTS", StringComparison.Ordinal) < sql.IndexOf("LIMIT", StringComparison.Ordinal));
        Assert.Contains("account_id", sql);
        Assert.Contains(account, capture.Parameters);
        Assert.Contains(20, capture.Parameters);
    }

    private sealed class NoConnection : DbConnectionInterceptor
    {
        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection connection,
            ConnectionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
            => ValueTask.FromResult(InterceptionResult.Suppress());
    }
    private sealed class CaptureCommand : DbCommandInterceptor
    {
        public string? Sql { get; private set; }
        public object?[] Parameters { get; private set; } = [];
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            Sql = command.CommandText;
            Parameters = command.Parameters.Cast<DbParameter>().Select(p => p.Value).ToArray();
            return ValueTask.FromResult(InterceptionResult<DbDataReader>.SuppressWithResult(new DataTable().CreateDataReader()));
        }
    }
}

using BizConnect.IAM.Infrastructure.Security;
using Xunit;

namespace BizConnect.IAM.IntegrationTests.Authentication;

public sealed class SessionStateInvalidationTests
{
    [Theory]
    [InlineData("UPDATE \"session\" SET revoked_at = @p0 WHERE session_id = @p1", true)]
    [InlineData("UPDATE s SET revoked_at = @p0 FROM \"session\" AS s", false)]
    [InlineData("UPDATE public.\"device\" SET revoked_at = now()", true)]
    [InlineData("DELETE FROM \"session\" WHERE session_id = ANY(@ids)", true)]
    [InlineData("UPDATE \"account_security_state\" SET security_stamp = @p0", true)]
    [InlineData("UPDATE \"password_credential\" SET must_change_password = TRUE", true)]
    [InlineData("UPDATE \"account\" SET status = 'LOCKED'", true)]
    [InlineData("SELECT 1;\nUPDATE \"account\" SET status = 'ACTIVE' WHERE account_id = @p", true)]
    [InlineData("UPDATE \"account_role_assignment\" SET status = 'REVOKED'", false)]
    [InlineData("UPDATE \"account_action_token\" SET consumed_at = now()", false)]
    [InlineData("INSERT INTO \"session\" (session_id) VALUES (@p0)", false)]
    [InlineData("SELECT * FROM \"session\" WHERE session_id = @p0 FOR UPDATE", false)]
    public void Only_writes_that_change_session_validity_invalidate_the_cache(string sql, bool invalidates) =>
        Assert.Equal(invalidates, SessionStateInvalidation.ChangesSessionValidity(sql));

    [Fact]
    public async Task Activity_scope_marks_only_its_own_flow()
    {
        Assert.False(SessionStateCache.ActivityOnly);
        using (SessionStateCache.ActivityScope())
        {
            Assert.True(SessionStateCache.ActivityOnly);
            await Task.Yield();
            Assert.True(SessionStateCache.ActivityOnly);
        }
        Assert.False(SessionStateCache.ActivityOnly);
    }
}

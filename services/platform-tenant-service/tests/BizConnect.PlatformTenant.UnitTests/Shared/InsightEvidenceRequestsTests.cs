using System.Globalization;
using System.Security.Claims;
using BizConnect.Contracts.Insights.V1;
using BizConnect.Insights;
using BizConnect.Time;
using Grpc.Core;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Shared;

public sealed class InsightEvidenceRequestsTests
{
    private static readonly Guid TenantA = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid TenantB = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid TenantHex = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");

    private static ClaimsPrincipal User(string? scopeClaim) => new(new ClaimsIdentity(
        scopeClaim is null ? Array.Empty<Claim>() : new[] { new Claim("insights.read.tenant", scopeClaim) }));

    private static RpcException Fails(Action action) => Assert.Throws<RpcException>(action);

    private static void AssertStatus(RpcException error, StatusCode status, string detail)
    {
        Assert.Equal(status, error.StatusCode);
        Assert.Equal(detail, error.Status.Detail);
    }

    // ---- MatchesScope -------------------------------------------------------

    [Fact]
    public void MatchesScope_TenantClaimMustEqualCanonicalTenantIdOrPlatform()
    {
        Assert.True(InsightEvidenceRequests.MatchesScope(User(TenantA.ToString("D")), TenantA));
        Assert.True(InsightEvidenceRequests.MatchesScope(User("PLATFORM"), null));
        Assert.False(InsightEvidenceRequests.MatchesScope(User("PLATFORM"), TenantA));
        Assert.False(InsightEvidenceRequests.MatchesScope(User(TenantB.ToString("D")), TenantA));
        Assert.False(InsightEvidenceRequests.MatchesScope(User(TenantA.ToString("D")), null));
        Assert.False(InsightEvidenceRequests.MatchesScope(User(null), TenantA));
        Assert.False(InsightEvidenceRequests.MatchesScope(User(null), null));
    }

    [Fact]
    public void MatchesScope_ClaimComparisonIsOrdinal_OtherGuidFormatsAndCaseDoNotMatch()
    {
        Assert.False(InsightEvidenceRequests.MatchesScope(User(TenantA.ToString("N")), TenantA));
        Assert.False(InsightEvidenceRequests.MatchesScope(User(TenantHex.ToString("D").ToUpperInvariant()), TenantHex));
        Assert.False(InsightEvidenceRequests.MatchesScope(User("platform"), null));
        Assert.True(InsightEvidenceRequests.MatchesScope(User(Guid.Empty.ToString("D")), Guid.Empty));
    }

    // ---- ParseTenantId ------------------------------------------------------

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("PLATFORM")]
    public void ParseTenantId_BlankOrPlatform_IsPlatformScope(string? raw)
    {
        Assert.Null(InsightEvidenceRequests.ParseTenantId(raw, InsightIdParsing.Lenient));
        Assert.Null(InsightEvidenceRequests.ParseTenantId(raw, InsightIdParsing.StrictD));
    }

    [Fact]
    public void ParseTenantId_Lenient_UsesGuidParse()
    {
        Assert.Equal(TenantA, InsightEvidenceRequests.ParseTenantId(TenantA.ToString("D"), InsightIdParsing.Lenient));
        Assert.Equal(TenantA, InsightEvidenceRequests.ParseTenantId(TenantA.ToString("N"), InsightIdParsing.Lenient));
        Assert.Equal(TenantA, InsightEvidenceRequests.ParseTenantId(TenantA.ToString("B"), InsightIdParsing.Lenient));
        Assert.Equal(Guid.Empty, InsightEvidenceRequests.ParseTenantId(Guid.Empty.ToString("D"), InsightIdParsing.Lenient));
        Assert.Throws<FormatException>(() => InsightEvidenceRequests.ParseTenantId("not-a-guid", InsightIdParsing.Lenient));
        Assert.Throws<FormatException>(() => InsightEvidenceRequests.ParseTenantId("platform", InsightIdParsing.Lenient));
    }

    [Fact]
    public void ParseTenantId_StrictD_AcceptsOnlyCanonicalNonEmptyD()
    {
        Assert.Equal(TenantA, InsightEvidenceRequests.ParseTenantId(TenantA.ToString("D"), InsightIdParsing.StrictD));
        Assert.Equal(TenantA, InsightEvidenceRequests.ParseTenantId(TenantA.ToString("D").ToUpperInvariant(), InsightIdParsing.StrictD));
        AssertStatus(Fails(() => InsightEvidenceRequests.ParseTenantId(TenantA.ToString("N"), InsightIdParsing.StrictD)), StatusCode.InvalidArgument, "INVALID_REQUEST");
        AssertStatus(Fails(() => InsightEvidenceRequests.ParseTenantId(TenantA.ToString("B"), InsightIdParsing.StrictD)), StatusCode.InvalidArgument, "INVALID_REQUEST");
        AssertStatus(Fails(() => InsightEvidenceRequests.ParseTenantId(Guid.Empty.ToString("D"), InsightIdParsing.StrictD)), StatusCode.InvalidArgument, "INVALID_REQUEST");
        AssertStatus(Fails(() => InsightEvidenceRequests.ParseTenantId("not-a-guid", InsightIdParsing.StrictD)), StatusCode.InvalidArgument, "INVALID_REQUEST");
        AssertStatus(Fails(() => InsightEvidenceRequests.ParseTenantId("platform", InsightIdParsing.StrictD)), StatusCode.InvalidArgument, "INVALID_REQUEST");
    }

    // ---- ParseCursor --------------------------------------------------------

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ParseCursor_Blank_IsFirstPage(string? raw)
    {
        Assert.Null(InsightEvidenceRequests.ParseCursor(raw, InsightIdParsing.Lenient));
        Assert.Null(InsightEvidenceRequests.ParseCursor(raw, InsightIdParsing.StrictD));
    }

    [Fact]
    public void ParseCursor_PlatformIsNotSpecial_ItIsParsedAsAnId()
    {
        Assert.Throws<FormatException>(() => InsightEvidenceRequests.ParseCursor("PLATFORM", InsightIdParsing.Lenient));
        AssertStatus(Fails(() => InsightEvidenceRequests.ParseCursor("PLATFORM", InsightIdParsing.StrictD)), StatusCode.InvalidArgument, "INVALID_REQUEST");
    }

    [Fact]
    public void ParseCursor_UsesTheServiceStrictness()
    {
        Assert.Equal(TenantA, InsightEvidenceRequests.ParseCursor(TenantA.ToString("N"), InsightIdParsing.Lenient));
        AssertStatus(Fails(() => InsightEvidenceRequests.ParseCursor(TenantA.ToString("N"), InsightIdParsing.StrictD)), StatusCode.InvalidArgument, "INVALID_REQUEST");
        Assert.Equal(Guid.Empty, InsightEvidenceRequests.ParseCursor(Guid.Empty.ToString("D"), InsightIdParsing.Lenient));
        AssertStatus(Fails(() => InsightEvidenceRequests.ParseCursor(Guid.Empty.ToString("D"), InsightIdParsing.StrictD)), StatusCode.InvalidArgument, "INVALID_REQUEST");
        Assert.Equal(TenantA, InsightEvidenceRequests.ParseCursor(TenantA.ToString("D"), InsightIdParsing.StrictD));
    }

    // ---- RequireSnapshotScope ----------------------------------------------

    [Fact]
    public void RequireSnapshotScope_AllowsOnlyABoundTenant()
    {
        InsightEvidenceRequests.RequireSnapshotScope(User(TenantA.ToString("D")), TenantA);

        AssertStatus(Fails(() => InsightEvidenceRequests.RequireSnapshotScope(User("PLATFORM"), null)), StatusCode.PermissionDenied, "FORBIDDEN_SCOPE");
        AssertStatus(Fails(() => InsightEvidenceRequests.RequireSnapshotScope(User(TenantA.ToString("D")), null)), StatusCode.PermissionDenied, "FORBIDDEN_SCOPE");
        AssertStatus(Fails(() => InsightEvidenceRequests.RequireSnapshotScope(User(TenantA.ToString("D")), Guid.Empty)), StatusCode.PermissionDenied, "FORBIDDEN_SCOPE");
        AssertStatus(Fails(() => InsightEvidenceRequests.RequireSnapshotScope(User(TenantB.ToString("D")), TenantA)), StatusCode.PermissionDenied, "FORBIDDEN_SCOPE");
        AssertStatus(Fails(() => InsightEvidenceRequests.RequireSnapshotScope(User(null), TenantA)), StatusCode.PermissionDenied, "FORBIDDEN_SCOPE");
    }

    // ---- RequireEvidenceScope ----------------------------------------------

    [Fact]
    public void RequireEvidenceScope_PlatformAllowed_AcceptsPlatformOrMatchingTenant()
    {
        InsightEvidenceRequests.RequireEvidenceScope(User("PLATFORM"), null, "outbox", InsightEvidenceScopeRule.PlatformAllowed);
        InsightEvidenceRequests.RequireEvidenceScope(User(TenantA.ToString("D")), TenantA, "outbox", InsightEvidenceScopeRule.PlatformAllowed);
        InsightEvidenceRequests.RequireEvidenceScope(User(TenantA.ToString("D")), TenantA, "anything", InsightEvidenceScopeRule.PlatformAllowed);

        AssertStatus(Fails(() => InsightEvidenceRequests.RequireEvidenceScope(User(TenantA.ToString("D")), TenantB, "outbox", InsightEvidenceScopeRule.PlatformAllowed)), StatusCode.PermissionDenied, "FORBIDDEN_SCOPE");
        AssertStatus(Fails(() => InsightEvidenceRequests.RequireEvidenceScope(User("PLATFORM"), TenantA, "outbox", InsightEvidenceScopeRule.PlatformAllowed)), StatusCode.PermissionDenied, "FORBIDDEN_SCOPE");
        AssertStatus(Fails(() => InsightEvidenceRequests.RequireEvidenceScope(User(TenantA.ToString("D")), null, "outbox", InsightEvidenceScopeRule.PlatformAllowed)), StatusCode.PermissionDenied, "FORBIDDEN_SCOPE");
        AssertStatus(Fails(() => InsightEvidenceRequests.RequireEvidenceScope(User(null), null, "outbox", InsightEvidenceScopeRule.PlatformAllowed)), StatusCode.PermissionDenied, "FORBIDDEN_SCOPE");
    }

    [Fact]
    public void RequireEvidenceScope_TenantRequired_RejectsPlatformAndEmptyTenant()
    {
        InsightEvidenceRequests.RequireEvidenceScope(User(TenantA.ToString("D")), TenantA, "invoice-history", InsightEvidenceScopeRule.TenantRequired);

        AssertStatus(Fails(() => InsightEvidenceRequests.RequireEvidenceScope(User("PLATFORM"), null, "invoice-history", InsightEvidenceScopeRule.TenantRequired)), StatusCode.PermissionDenied, "FORBIDDEN_SCOPE");
        AssertStatus(Fails(() => InsightEvidenceRequests.RequireEvidenceScope(User(TenantA.ToString("D")), null, "invoice-history", InsightEvidenceScopeRule.TenantRequired)), StatusCode.PermissionDenied, "FORBIDDEN_SCOPE");
        AssertStatus(Fails(() => InsightEvidenceRequests.RequireEvidenceScope(User(TenantA.ToString("D")), Guid.Empty, "invoice-history", InsightEvidenceScopeRule.TenantRequired)), StatusCode.PermissionDenied, "FORBIDDEN_SCOPE");
        AssertStatus(Fails(() => InsightEvidenceRequests.RequireEvidenceScope(User(TenantB.ToString("D")), TenantA, "invoice-history", InsightEvidenceScopeRule.TenantRequired)), StatusCode.PermissionDenied, "FORBIDDEN_SCOPE");
    }

    [Fact]
    public void RequireEvidenceScope_PlatformOnlyForAdminHistory_AllowsPlatformOnlyOnAdminHistory()
    {
        InsightEvidenceRequests.RequireEvidenceScope(User("PLATFORM"), null, "admin-history", InsightEvidenceScopeRule.PlatformOnlyForAdminHistory);
        InsightEvidenceRequests.RequireEvidenceScope(User(TenantA.ToString("D")), TenantA, "admin-history", InsightEvidenceScopeRule.PlatformOnlyForAdminHistory);
        InsightEvidenceRequests.RequireEvidenceScope(User(TenantA.ToString("D")), TenantA, "membership-history", InsightEvidenceScopeRule.PlatformOnlyForAdminHistory);

        AssertStatus(Fails(() => InsightEvidenceRequests.RequireEvidenceScope(User("PLATFORM"), null, "membership-history", InsightEvidenceScopeRule.PlatformOnlyForAdminHistory)), StatusCode.PermissionDenied, "FORBIDDEN_SCOPE");
        AssertStatus(Fails(() => InsightEvidenceRequests.RequireEvidenceScope(User("PLATFORM"), null, "connection-history", InsightEvidenceScopeRule.PlatformOnlyForAdminHistory)), StatusCode.PermissionDenied, "FORBIDDEN_SCOPE");
        AssertStatus(Fails(() => InsightEvidenceRequests.RequireEvidenceScope(User("PLATFORM"), null, "", InsightEvidenceScopeRule.PlatformOnlyForAdminHistory)), StatusCode.PermissionDenied, "FORBIDDEN_SCOPE");
        AssertStatus(Fails(() => InsightEvidenceRequests.RequireEvidenceScope(User(TenantA.ToString("D")), Guid.Empty, "admin-history", InsightEvidenceScopeRule.PlatformOnlyForAdminHistory)), StatusCode.PermissionDenied, "FORBIDDEN_SCOPE");
        AssertStatus(Fails(() => InsightEvidenceRequests.RequireEvidenceScope(User(TenantB.ToString("D")), TenantA, "admin-history", InsightEvidenceScopeRule.PlatformOnlyForAdminHistory)), StatusCode.PermissionDenied, "FORBIDDEN_SCOPE");
        AssertStatus(Fails(() => InsightEvidenceRequests.RequireEvidenceScope(User(TenantA.ToString("D")), null, "admin-history", InsightEvidenceScopeRule.PlatformOnlyForAdminHistory)), StatusCode.PermissionDenied, "FORBIDDEN_SCOPE");
        AssertStatus(Fails(() => InsightEvidenceRequests.RequireEvidenceScope(User(null), null, "admin-history", InsightEvidenceScopeRule.PlatformOnlyForAdminHistory)), StatusCode.PermissionDenied, "FORBIDDEN_SCOPE");
    }

    // ---- ValidateEvidencePage ----------------------------------------------

    [Fact]
    public void ValidateEvidencePage_DefaultsTo100WhenSizeIsNotSet()
    {
        Assert.Equal(100, InsightEvidenceRequests.ValidateEvidencePage(false, 0, "outbox", ["outbox"]));
        Assert.Equal(100, InsightEvidenceRequests.ValidateEvidencePage(false, 999, "outbox", ["outbox"]));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(50)]
    [InlineData(100)]
    public void ValidateEvidencePage_AcceptsOneToHundred(int size)
    {
        Assert.Equal(size, InsightEvidenceRequests.ValidateEvidencePage(true, size, "outbox", ["outbox"]));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(101)]
    [InlineData(int.MaxValue)]
    public void ValidateEvidencePage_RejectsSizeOutsideOneToHundred(int size)
    {
        AssertStatus(Fails(() => InsightEvidenceRequests.ValidateEvidencePage(true, size, "outbox", ["outbox"])), StatusCode.InvalidArgument, "INVALID_CHANNEL_OR_SIZE");
    }

    [Fact]
    public void ValidateEvidencePage_ChannelWhitelistIsOrdinalAndExact()
    {
        string[] channels = ["connection-history", "meeting-history", "admin-history"];

        Assert.Equal(10, InsightEvidenceRequests.ValidateEvidencePage(true, 10, "admin-history", channels));
        AssertStatus(Fails(() => InsightEvidenceRequests.ValidateEvidencePage(true, 10, "ADMIN-HISTORY", channels)), StatusCode.InvalidArgument, "INVALID_CHANNEL_OR_SIZE");
        AssertStatus(Fails(() => InsightEvidenceRequests.ValidateEvidencePage(true, 10, "admin-history ", channels)), StatusCode.InvalidArgument, "INVALID_CHANNEL_OR_SIZE");
        AssertStatus(Fails(() => InsightEvidenceRequests.ValidateEvidencePage(true, 10, "", channels)), StatusCode.InvalidArgument, "INVALID_CHANNEL_OR_SIZE");
        AssertStatus(Fails(() => InsightEvidenceRequests.ValidateEvidencePage(true, 10, "outbox", channels)), StatusCode.InvalidArgument, "INVALID_CHANNEL_OR_SIZE");
        AssertStatus(Fails(() => InsightEvidenceRequests.ValidateEvidencePage(true, 10, null!, channels)), StatusCode.InvalidArgument, "INVALID_CHANNEL_OR_SIZE");
        Assert.False(InsightEvidenceRequests.IsAllowedChannel(null, channels));
        Assert.True(InsightEvidenceRequests.IsAllowedChannel("meeting-history", channels));
    }

    // ---- ValidateDailySnapshotPeriod ---------------------------------------

    private static readonly DateTimeOffset Now = new(2026, 6, 1, 17, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ValidateDailySnapshotPeriod_AcceptsOneVietnamBusinessDayInUtc()
    {
        var start = VietnamTime.DayStart(new DateTimeOffset(2026, 5, 10, 3, 0, 0, TimeSpan.Zero));
        var end = start.AddDays(1);

        var (parsedStart, parsedEnd) = InsightEvidenceRequests.ValidateDailySnapshotPeriod(start.ToString("O"), end.ToString("O"), Now);

        Assert.Equal(start, parsedStart);
        Assert.Equal(end, parsedEnd);
        Assert.Equal(TimeSpan.Zero, parsedStart.Offset);
        Assert.Equal(TimeSpan.FromHours(17), parsedStart.TimeOfDay);
        Assert.Equal(TimeSpan.Zero, VietnamTime.Local(parsedStart).TimeOfDay);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-a-date")]
    [InlineData("2026-02-30")]
    public void ValidateDailySnapshotPeriod_UnparseableValues_AreInvalidPeriod(string bad)
    {
        var start = VietnamTime.DayStart(new DateTimeOffset(2026, 5, 10, 3, 0, 0, TimeSpan.Zero)).ToString("O");
        AssertStatus(Fails(() => InsightEvidenceRequests.ValidateDailySnapshotPeriod(bad, start, Now)), StatusCode.InvalidArgument, "INVALID_PERIOD");
        AssertStatus(Fails(() => InsightEvidenceRequests.ValidateDailySnapshotPeriod(start, bad, Now)), StatusCode.InvalidArgument, "INVALID_PERIOD");
    }

    [Fact]
    public void ValidateDailySnapshotPeriod_MisalignedOrTooLong_IsInvalidAlignment()
    {
        var day = VietnamTime.DayStart(new DateTimeOffset(2026, 5, 10, 3, 0, 0, TimeSpan.Zero));
        var localOffsetStart = new DateTimeOffset(2026, 5, 11, 0, 0, 0, TimeSpan.FromHours(7));
        var localOffsetEnd = localOffsetStart.AddDays(1);

        void Aligned(string s, string e) => AssertStatus(Fails(() => InsightEvidenceRequests.ValidateDailySnapshotPeriod(s, e, Now)), StatusCode.InvalidArgument, "INVALID_PERIOD_ALIGNMENT");

        Aligned(localOffsetStart.ToString("O"), localOffsetEnd.ToString("O")); // non-UTC offsets
        Aligned(day.AddHours(1).ToString("O"), day.AddHours(1).AddDays(1).ToString("O")); // not midnight in Vietnam
        Aligned(day.ToString("O"), day.AddDays(1).AddHours(1).ToString("O")); // span not exactly one day
        Aligned(day.ToString("O"), day.AddDays(2).ToString("O")); // span too long
        Aligned(day.ToString("O"), day.AddHours(12).ToString("O")); // span too short
        Aligned(day.AddDays(1).ToString("O"), day.ToString("O")); // end before start
    }

    [Fact]
    public void ValidateDailySnapshotPeriod_FutureStart_IsInvalidAlignment()
    {
        var future = VietnamTime.DayStart(Now.AddDays(2));
        AssertStatus(Fails(() => InsightEvidenceRequests.ValidateDailySnapshotPeriod(future.ToString("O"), future.AddDays(1).ToString("O"), Now)), StatusCode.InvalidArgument, "INVALID_PERIOD_ALIGNMENT");
    }

    [Fact]
    public void ValidateDailySnapshotPeriod_Bounds_UseTheSuppliedNow()
    {
        var start = VietnamTime.DayStart(Now);
        Assert.Equal(Now, start); // now is exactly a Vietnam business-day start
        var (parsedStart, _) = InsightEvidenceRequests.ValidateDailySnapshotPeriod(start.ToString("O"), start.AddDays(1).ToString("O"), Now);
        Assert.Equal(start, parsedStart);
        // A later clock keeps the same start in the past.
        var (parsedLater, _) = InsightEvidenceRequests.ValidateDailySnapshotPeriod(start.ToString("O"), start.AddDays(1).ToString("O"), Now.AddSeconds(1));
        Assert.Equal(start, parsedLater);
        // A clock just before midnight (Vietnam) makes today's day start a future instant.
        AssertStatus(Fails(() => InsightEvidenceRequests.ValidateDailySnapshotPeriod(start.ToString("O"), start.AddDays(1).ToString("O"), Now.AddTicks(-1))), StatusCode.InvalidArgument, "INVALID_PERIOD_ALIGNMENT");
    }

    // ---- IsValidSignalWindow -----------------------------------------------

    [Fact]
    public void IsValidSignalWindow_MatchesTheEngagementSignalRules()
    {
        var end = Now;
        var start = end.AddDays(-30);

        Assert.True(InsightEvidenceRequests.IsValidSignalWindow(TenantA, TenantB, start, end, Now));
        Assert.True(InsightEvidenceRequests.IsValidSignalWindow(TenantA, TenantB, end.AddDays(-366), end, Now));
        Assert.True(InsightEvidenceRequests.IsValidSignalWindow(TenantA, TenantB, start, Now.AddMinutes(1), Now));

        Assert.False(InsightEvidenceRequests.IsValidSignalWindow(Guid.Empty, TenantB, start, end, Now));
        Assert.False(InsightEvidenceRequests.IsValidSignalWindow(TenantA, Guid.Empty, start, end, Now));
        Assert.False(InsightEvidenceRequests.IsValidSignalWindow(TenantA, TenantB, start.ToOffset(TimeSpan.FromHours(7)), end, Now));
        Assert.False(InsightEvidenceRequests.IsValidSignalWindow(TenantA, TenantB, start, end.ToOffset(TimeSpan.FromHours(7)), Now));
        Assert.False(InsightEvidenceRequests.IsValidSignalWindow(TenantA, TenantB, end, end, Now));
        Assert.False(InsightEvidenceRequests.IsValidSignalWindow(TenantA, TenantB, end, start, Now));
        Assert.False(InsightEvidenceRequests.IsValidSignalWindow(TenantA, TenantB, end.AddDays(-366).AddTicks(-1), end, Now));
        Assert.False(InsightEvidenceRequests.IsValidSignalWindow(TenantA, TenantB, start, Now.AddMinutes(1).AddTicks(1), Now));
    }

    // ---- Proto mapping -----------------------------------------------------

    [Fact]
    public void ToMetricItem_MapsEveryFieldWithInvariantFormats()
    {
        var periodStart = new DateTimeOffset(2026, 5, 10, 17, 0, 0, TimeSpan.Zero);
        var periodEnd = periodStart.AddDays(1);
        var capturedAt = new DateTimeOffset(2026, 5, 11, 1, 2, 3, TimeSpan.Zero);

        var item = InsightProto.ToMetricItem("billing-payment-service", "INVOICE_PAID", TenantA, "NONE", TenantB, "Label",
            1234.5m, periodStart, periodEnd, capturedAt);

        Assert.Equal("billing-payment-service", item.Producer);
        Assert.Equal("INVOICE_PAID", item.Code);
        Assert.Equal(TenantA.ToString("D"), item.TenantId);
        Assert.Equal("NONE", item.DimensionType);
        Assert.Equal(TenantB.ToString("D"), item.DimensionId);
        Assert.Equal("Label", item.DimensionLabel);
        Assert.Equal("1234.5", item.Value);
        Assert.Equal(periodStart.ToString("O"), item.PeriodStart);
        Assert.Equal(periodEnd.ToString("O"), item.PeriodEnd);
        Assert.Equal(capturedAt.ToString("O"), item.CapturedAt);
    }

    [Fact]
    public void ToMetricItem_AbsentValuesBecomeEmptyStrings()
    {
        var at = new DateTimeOffset(2026, 5, 11, 1, 2, 3, TimeSpan.Zero);

        var item = InsightProto.ToMetricItem("p", "C", null, "DIM", null, null, 0m, at, at, at);

        Assert.Equal("", item.TenantId);
        Assert.Equal("", item.DimensionId);
        Assert.Equal("", item.DimensionLabel);
        Assert.Equal("0", item.Value);
    }

    [Fact]
    public void ToMetricItem_ValueUsesInvariantCulture()
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("vi-VN");
            var at = new DateTimeOffset(2026, 5, 11, 1, 2, 3, TimeSpan.Zero);
            var item = InsightProto.ToMetricItem("p", "C", TenantA, "NONE", null, null, 1234.5m, at, at, at);
            Assert.Equal("1234.5", item.Value);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void ToEvidenceItem_MapsEveryFieldAndLeavesIpAddressEmptyByDefault()
    {
        var occurredAt = new DateTimeOffset(2026, 5, 11, 1, 2, 3, TimeSpan.Zero);
        var eventId = Guid.NewGuid();
        var resourceId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var correlationId = Guid.NewGuid();

        var item = InsightProto.ToEvidenceItem(eventId, "billing-payment-service", "billing-payment-service.invoice-history.v1", 1,
            TenantA, "PAYMENT", "Invoice_PAID", "Invoice", resourceId, "SUCCESS", actorId, correlationId, occurredAt);

        Assert.Equal(eventId.ToString("D"), item.EventId);
        Assert.Equal("billing-payment-service", item.Producer);
        Assert.Equal("billing-payment-service.invoice-history.v1", item.EventType);
        Assert.Equal(1, item.PayloadVersion);
        Assert.Equal(TenantA.ToString("D"), item.TenantId);
        Assert.Equal("PAYMENT", item.Category);
        Assert.Equal("Invoice_PAID", item.Action);
        Assert.Equal("Invoice", item.ResourceType);
        Assert.Equal(resourceId.ToString("D"), item.ResourceId);
        Assert.Equal("SUCCESS", item.Result);
        Assert.Equal(actorId.ToString("D"), item.ActorId);
        Assert.Equal(correlationId.ToString("D"), item.CorrelationId);
        Assert.Equal(occurredAt.ToString("O"), item.OccurredAt);
        Assert.Equal("", item.IpAddress);
    }

    [Fact]
    public void ToEvidenceItem_AbsentValuesBecomeEmptyStringsAndIpAddressIsOptional()
    {
        var occurredAt = new DateTimeOffset(2026, 5, 11, 1, 2, 3, TimeSpan.Zero);
        var eventId = Guid.NewGuid();

        var item = InsightProto.ToEvidenceItem(eventId, "platform-tenant-service", "platform-tenant-service.tenant-history.v1", 2,
            null, "ADMIN", "Tenant_ACTIVE", "Tenant", null, "SUCCESS", null, null, occurredAt, "203.0.113.7");

        Assert.Equal("", item.TenantId);
        Assert.Equal("", item.ResourceId);
        Assert.Equal("", item.ActorId);
        Assert.Equal("", item.CorrelationId);
        Assert.Equal(2, item.PayloadVersion);
        Assert.Equal("203.0.113.7", item.IpAddress);
    }

    [Fact]
    public void NextCursor_FormatsCanonicalOrEmpty()
    {
        Assert.Equal("", InsightProto.NextCursor(null));
        Assert.Equal(TenantA.ToString("D"), InsightProto.NextCursor(TenantA));
    }
}

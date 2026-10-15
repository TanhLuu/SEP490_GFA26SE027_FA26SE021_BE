using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xunit;
using Xunit.Abstractions;

namespace BizConnect.Gateway.Tests;

[Trait("Category", "Integration/System")]
public sealed class ProxyWorkflowTests(ITestOutputHelper output)
{
    [Fact]
    public async Task CompletedServiceContracts_PreserveCredentialsIdentityAndFinancialBody_AndBlockMachineRoutes()
    {
        const string financialBody = "{\"sourceType\":\"PLATFORM_SUBSCRIPTION\",\"sourceId\":\"immutable-test-id\"}";
        const string key = "stable-request-key";
        await using var downstream = await ControlledDownstream.StartAsync(handleRequest: async context =>
        {
            Assert.Equal(key, context.Request.Headers["Idempotency-Key"].ToString());
            context.Response.StatusCode = 409;
            context.Response.ContentType = "application/problem+json";
            await context.Response.WriteAsync("{\"status\":409,\"code\":\"CONFLICT\"}");
        });
        await using var factory = new GatewayFactory(downstream.Address, environment: "Production");
        using var client = factory.CreateClient();
        foreach (var prefix in new[] { "iam", "platform-tenant", "company-membership", "billing-payment", "notification", "ai" })
        {
            foreach (var method in new[] { HttpMethod.Get, HttpMethod.Post, HttpMethod.Options })
            {
                using var request = new HttpRequestMessage(method, $"/{prefix}/api%2Finternal/test");
                using var response = await client.SendAsync(request);
                Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            }
        }
        using (var response = await client.GetAsync("/ai/internal/ai/test"))
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        foreach (var path in new[] { "/iam/swagger/v1/swagger.json", "/platform-tenant/swagger/index.html", "/billing-payment/swagger%2Fv1/swagger.json" })
        {
            using var response = await client.GetAsync(path);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }
        Assert.Empty(downstream.Requests);
        foreach (var path in new[] { "/iam/api/auth/login", "/platform-tenant/api/association-registrations/test/initial-billing/payment-intents",
            "/billing-payment/api/billing/invoices/test/payment-intents" })
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, path);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "unchanged-test-token");
            request.Headers.Add("X-Correlation-ID", "same-request-chain");
            request.Headers.Add("Idempotency-Key", key);
            foreach (var name in new[] { "X-Role", "X-Tenant", "X-Permission", "X-Permissions", "X-Tenant-Id", "X-Account-Id", "X-Forwarded-Authorization", "X-Forwarded-Host" })
                request.Headers.Add(name, "untrusted-test-value");
            request.Content = new StringContent(financialBody, System.Text.Encoding.UTF8, "application/json");
            using var response = await client.SendAsync(request);
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Equal("{\"status\":409,\"code\":\"CONFLICT\"}", await response.Content.ReadAsStringAsync());
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
        }
        Assert.Equal(3, downstream.Requests.Count);
        Assert.All(downstream.Requests, receipt =>
        {
            Assert.Equal("Bearer unchanged-test-token", receipt.Authorization);
            Assert.Equal("same-request-chain", receipt.CorrelationId);
            Assert.Equal(financialBody, receipt.Body);
            Assert.DoesNotContain(receipt.HeaderNames, name => new[] { "X-Role", "X-Tenant", "X-Permission", "X-Permissions", "X-Tenant-Id", "X-Account-Id", "X-Forwarded-Authorization", "X-Forwarded-Host" }
                .Contains(name, StringComparer.OrdinalIgnoreCase));
        });
    }

    [Fact]
    public async Task RateLimit_OptInRejectsWithoutProxy_AndPreservesSecurityCorsAndHealth()
    {
        const string origin = "https://browser.example";
        await using var downstream = await ControlledDownstream.StartAsync();
        await using (var defaults = new GatewayFactory(downstream.Address))
        using (var defaultClient = defaults.CreateClient())
        {
            for (var i = 0; i < 3; i++)
            {
                using var response = await defaultClient.GetAsync("/iam/api/test-only");
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                Assert.False(response.Headers.Contains("Retry-After"));
            }
        }
        downstream.Requests.Clear();
        await using var factory = new GatewayFactory(downstream.Address, [origin], "Production", new()
        {
            ["RateLimiting:Enabled"] = "true", ["RateLimiting:PermitLimit"] = "2",
            ["RateLimiting:WindowSeconds"] = "60" // Test-only shared bucket.
        });
        using var client = factory.CreateClient();
        using var preflight = new HttpRequestMessage(HttpMethod.Options, "/iam/api/test-only");
        preflight.Headers.Add("Origin", origin);
        preflight.Headers.Add("Access-Control-Request-Method", "POST");
        using var preflightResponse = await client.SendAsync(preflight);
        Assert.Equal(HttpStatusCode.NoContent, preflightResponse.StatusCode);
        foreach (var (path, status) in new[] { ("/health", HttpStatusCode.OK),
            ("/unknown-route", HttpStatusCode.NotFound), ("/notification/api/internal/email-deliveries", HttpStatusCode.NotFound) })
        {
            using var response = await client.GetAsync(path);
            Assert.Equal(status, response.StatusCode);
        }
        for (var i = 0; i < 4; i++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "/iam/api/test-only");
            request.Headers.Add("Origin", i == 3 ? "https://unapproved.example" : origin);
            request.Headers.Add("X-User-Id", "untrusted-" + i);
            request.Headers.Add("X-Role", "untrusted-" + i);
            request.Headers.Add("X-Forwarded-For", "192.0.2." + (i + 1));
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "gateway-test-token");
            request.Headers.Add("X-Correlation-ID", "controlled-correlation");
            using var response = await client.SendAsync(request);
            Assert.Equal(i < 2 ? HttpStatusCode.OK : HttpStatusCode.TooManyRequests, response.StatusCode);
            Assert.Equal(i != 3, response.Headers.Contains("Access-Control-Allow-Origin"));
            Assert.False(response.Headers.Contains("Access-Control-Allow-Credentials"));
            if (i >= 2) Assert.InRange(response.Headers.RetryAfter!.Delta!.Value.TotalSeconds, 1, 60);
        }
        Assert.Equal(2, downstream.Requests.Count);
        foreach (var path in new[] { "/NOTIFICATION/API/INTERNAL/email-deliveries",
            "/notification/api%2Finternal/email-deliveries", "/notification//api/internal/email-deliveries",
            "/notification/api/admin/../internal/email-deliveries" })
        {
            using var response = await client.GetAsync(path);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }
        Assert.Equal(2, downstream.Requests.Count);
        Assert.All(downstream.Requests, receipt =>
        {
            Assert.Equal("Bearer gateway-test-token", receipt.Authorization);
            Assert.Equal("controlled-correlation", receipt.CorrelationId);
            Assert.DoesNotContain(receipt.HeaderNames, name => name.Equals("X-Forwarded-For", StringComparison.OrdinalIgnoreCase));
        });
        foreach (var (path, status) in new[] { ("/health", HttpStatusCode.OK),
            ("/unknown-route", HttpStatusCode.NotFound), ("/notification/api/internal/email-deliveries", HttpStatusCode.NotFound) })
        {
            using var response = await client.GetAsync(path);
            Assert.Equal(status, response.StatusCode);
        }
        Assert.Equal(2, downstream.Requests.Count);
        using var callback = await client.PostAsync("/billing-payment/api/billing/payos/webhook",
            new StringContent("{\"signedFixture\":true}"));
        Assert.Equal(HttpStatusCode.OK, callback.StatusCode);
        Assert.Equal(3, downstream.Requests.Count);
    }

    [Fact]
    public async Task Production_DownstreamErrorsRemainTransparent_AndPostIsNeverReplayed()
    {
        const string body = "{\"code\":\"controlled_error\"}";
        foreach (var status in new[] { 400, 401, 403, 404, 409, 422, 500, 503, 504 })
        {
            await using var downstream = await ControlledDownstream.StartAsync(status, body, "application/json");
            await using var factory = new GatewayFactory(downstream.Address, environment: "Production");
            using var client = factory.CreateClient();
            using var response = await client.PostAsync("/billing-payment/api/test-only",
                new StringContent("{\"probe\":true}", System.Text.Encoding.UTF8, "application/json"));
            Assert.Equal((HttpStatusCode)status, response.StatusCode);
            Assert.Equal("application/json", response.Content.Headers.ContentType!.MediaType);
            Assert.Equal(body, await response.Content.ReadAsStringAsync());
            Assert.Equal("POST", Assert.Single(downstream.Requests).Method);
        }
    }

    [Fact]
    public async Task Production_TransportTimeoutIs503_ExplicitDownstream504IsPreserved_AndPostIsNotReplayed()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var aborted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var cleanup = new CancellationTokenSource();
        await using var downstream = await ControlledDownstream.StartAsync(handleRequest: async context =>
        {
            if (context.Request.Path == "/api/slow")
            {
                entered.TrySetResult();
                using var linked = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted, cleanup.Token);
                try { await Task.Delay(Timeout.Infinite, linked.Token); }
                catch (OperationCanceledException) when (linked.IsCancellationRequested)
                { if (context.RequestAborted.IsCancellationRequested) aborted.TrySetResult(); }
                return;
            }
            context.Response.StatusCode = context.Request.Path == "/api/explicit-504" ? 504 : 200;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsync("{\"code\":\"controlled_response\"}");
        });
        try
        {
            await using var factory = new GatewayFactory(downstream.Address, ["https://browser.example"], environment: "Production", configurationOverrides: new()
            { ["DownstreamTimeout:Enabled"] = "true", ["DownstreamTimeout:Seconds"] = "1" }); // Test-only.
            using var client = factory.CreateClient();
            client.DefaultRequestHeaders.Add("Origin", "https://browser.example");
            using var fast = await client.GetAsync("/notification/api/fast");
            Assert.Equal(HttpStatusCode.OK, fast.StatusCode);
            var pending = client.PostAsync("/billing-payment/api/slow", new StringContent("{\"probe\":true}"));
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5)); // Test safety deadline only.
            using var timeout = await pending.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal(HttpStatusCode.ServiceUnavailable, timeout.StatusCode);
            Assert.Equal("https://browser.example", Assert.Single(timeout.Headers.GetValues("Access-Control-Allow-Origin")));
            Assert.False(timeout.Headers.Contains("Access-Control-Allow-Credentials"));
            var failure = await timeout.Content.ReadAsStringAsync();
            Assert.Empty(failure);
            output.WriteLine("Controlled Production transport timeout: HTTP {0}; body length {1}.", (int)timeout.StatusCode, failure.Length);
            await aborted.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal("POST", Assert.Single(downstream.Requests, r => r.Path == "/api/slow").Method);
            using var explicitTimeout = await client.GetAsync("/notification/api/explicit-504");
            Assert.Equal(HttpStatusCode.GatewayTimeout, explicitTimeout.StatusCode);
            Assert.Equal("application/json", explicitTimeout.Content.Headers.ContentType!.MediaType);
            Assert.Equal("{\"code\":\"controlled_response\"}", await explicitTimeout.Content.ReadAsStringAsync());
            using var health = await client.GetAsync("/health");
            Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        }
        finally { cleanup.Cancel(); }
    }

    [Fact]
    public async Task CallerCancellation_AbortsDownstreamWithoutContinuingOrReplayingPost()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var aborted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var cleanup = new CancellationTokenSource();
        await using var downstream = await ControlledDownstream.StartAsync(handleRequest: async context =>
        {
            entered.TrySetResult();
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted, cleanup.Token);
            try { await Task.Delay(Timeout.Infinite, linked.Token); }
            catch (OperationCanceledException) when (linked.IsCancellationRequested)
            { if (context.RequestAborted.IsCancellationRequested) aborted.TrySetResult(); }
        });
        try
        {
            await using var factory = new GatewayFactory(downstream.Address, environment: "Production");
            using var client = factory.CreateClient();
            using var caller = new CancellationTokenSource();
            var pending = client.PostAsync("/billing-payment/api/test-only", new StringContent("{\"probe\":true}"), caller.Token);
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            caller.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await pending);
            await aborted.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal("POST", Assert.Single(downstream.Requests).Method);
            using var health = await client.GetAsync("/health");
            Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        }
        finally { cleanup.Cancel(); }
    }

    [Fact]
    public async Task PublicRoutes_StripPrefix_AndForwardHeadersQueryBodyAndMethod()
    {
        await using var downstream = await ControlledDownstream.StartAsync();
        await using var factory = new GatewayFactory(downstream.Address);
        using var client = factory.CreateClient();
        var cases = new[] { ("/notification/api/admin/email-configuration?probe=one", "/api/admin/email-configuration"),
            ("/iam/api/auth/login?probe=one", "/api/auth/login") };
        foreach (var (upstream, expectedPath) in cases)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, upstream);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "gateway-test-token");
            request.Headers.Add("X-Correlation-ID", "controlled-correlation");
            request.Content = new StringContent("{\"probe\":true}", System.Text.Encoding.UTF8, "application/json");
            using var response = await client.SendAsync(request);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("controlled-downstream", await response.Content.ReadAsStringAsync());
            Assert.True(downstream.Requests.TryDequeue(out var received));
            Assert.Equal(expectedPath, received!.Path);
            Assert.Equal("POST", received.Method);
            Assert.Equal("?probe=one", received.Query);
            Assert.Equal("Bearer gateway-test-token", received.Authorization);
            Assert.Equal("controlled-correlation", received.CorrelationId);
            Assert.Equal("{\"probe\":true}", received.Body);
        }
    }

    [Fact]
    public async Task NotificationInternalPaths_Return404WithoutAnyDownstreamRequest()
    {
        await using var downstream = await ControlledDownstream.StartAsync();
        await using var factory = new GatewayFactory(downstream.Address);
        using var client = factory.CreateClient();
        string[] paths = ["/notification/api/internal/email-deliveries", "/notification/api/internal",
            "/NOTIFICATION/API/INTERNAL/email-deliveries", "/notification/api%2Finternal/email-deliveries",
            "/notification//api/internal/email-deliveries", "/notification/api/./internal/email-deliveries",
            "/notification/api/admin/../internal/email-deliveries", "/notification/api%5Cinternal/email-deliveries",
            "/notification/api/internal/email-deliveries/", "/notification/api/internal/deeper/child?probe=one",
            "/notification/api/%69nternal/email-deliveries", "/notification/api/%2569nternal/email-deliveries"];
        foreach (var path in paths)
        foreach (var method in new[] { HttpMethod.Post, HttpMethod.Get, HttpMethod.Options })
        {
            using var request = new HttpRequestMessage(method, path);
            using var response = await client.SendAsync(request);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }
        Assert.Empty(downstream.Requests);
        using var publicResponse = await client.GetAsync("/notification/api/admin/email-configuration");
        Assert.Equal(HttpStatusCode.OK, publicResponse.StatusCode);
        Assert.Single(downstream.Requests);
    }

    [Fact]
    public async Task AllConfiguredFamilies_ProxyTheirHealthPath_ToControlledDownstream()
    {
        await using var downstream = await ControlledDownstream.StartAsync();
        await using var factory = new GatewayFactory(downstream.Address);
        using var client = factory.CreateClient();
        string[] prefixes = ["iam", "platform-tenant", "company-membership", "community-event",
            "b2b-networking", "billing-payment", "notification", "insights-audit"];
        foreach (var prefix in prefixes)
        {
            using var response = await client.GetAsync($"/{prefix}/health");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.True(downstream.Requests.TryDequeue(out var received));
            Assert.Equal("/health", received!.Path);
        }
    }

    [Fact]
    public async Task Health_IsIndependentOfUnavailableDownstream_AndUnknownRouteIs404()
    {
        var downstream = await ControlledDownstream.StartAsync();
        var unavailable = downstream.Address;
        await downstream.DisposeAsync();
        await using var factory = new GatewayFactory(unavailable);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using var health = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        Assert.Equal("Healthy", await health.Content.ReadAsStringAsync());
        using var unknown = await client.GetAsync("/unknown-route");
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        using var failedProxy = await client.GetAsync("/notification/health");
        Assert.Equal(HttpStatusCode.BadGateway, failedProxy.StatusCode);
        using var stillHealthy = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, stillHealthy.StatusCode);
        var failureBody = await failedProxy.Content.ReadAsStringAsync();
        Assert.DoesNotContain(unavailable.Host, failureBody);
        Assert.DoesNotContain("StackTrace", failureBody, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Production_UnavailableDownstream_Returns502WithoutSensitiveDetails()
    {
        var downstream = await ControlledDownstream.StartAsync();
        var unavailable = downstream.Address;
        await downstream.DisposeAsync();
        await using var factory = new GatewayFactory(unavailable, environment: Environments.Production);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        Assert.Equal(Environments.Production, factory.Services.GetRequiredService<IHostEnvironment>().EnvironmentName);

        const string fakeToken = "gateway-production-unavailable-test-token";
        const string fakeCredential = "gateway-production-unavailable-test-credential";
        using var request = new HttpRequestMessage(HttpMethod.Get, "/notification/health");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", fakeToken);
        request.Headers.Add("X-Correlation-ID", "production-unavailable-correlation");
        request.Headers.Add("X-IAM-Delivery-KeyId", "production-unavailable-test-key");
        request.Headers.Add("X-IAM-Delivery-Credential", fakeCredential);
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        var failureBody = await response.Content.ReadAsStringAsync();

        // Assert confidentiality, not framework-owned wording: an empty or generic body is acceptable.
        string[] sensitive = [unavailable.Host, unavailable.Authority, "localhost",
            "iam-service", "platform-tenant-service", "company-membership-service", "community-event-service",
            "b2b-networking-service", "billing-payment-service", "notification-service", "insights-audit-service",
            "StackTrace", "stack trace", "System.Net.Http", "SocketException", "HttpRequestException",
            " at Ocelot.", ".cs:line ", ".pfx", ".pem", "C:\\Users\\", "E:\\Project\\", "/etc/ssl/",
            fakeToken, "Bearer " + fakeToken, fakeCredential];
        foreach (var value in sensitive)
            Assert.DoesNotContain(value, failureBody, StringComparison.OrdinalIgnoreCase);

        output.WriteLine("Controlled Production unavailable response: HTTP {0}; body length {1} characters.",
            (int)response.StatusCode, failureBody.Length);
        using var health = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
    }

    [Fact]
    public async Task Cors_PreflightIsLocal_AndOnlyConfiguredOriginGetsApproval()
    {
        const string allowed = "https://browser.example"; // Controlled test origin, not a frontend configuration.
        await using var downstream = await ControlledDownstream.StartAsync();
        await using var factory = new GatewayFactory(downstream.Address, [allowed], "Development");
        using var client = factory.CreateClient();
        foreach (var origin in new[] { allowed, "https://unapproved.example" })
        {
            using var request = new HttpRequestMessage(HttpMethod.Options, "/notification/api/test-only");
            request.Headers.Add("Origin", origin);
            request.Headers.Add("Access-Control-Request-Method", "POST");
            request.Headers.Add("Access-Control-Request-Headers", "authorization,content-type,accept,x-correlation-id");
            using var response = await client.SendAsync(request);
            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            Assert.Empty(downstream.Requests);
            Assert.False(response.Headers.Contains("Access-Control-Allow-Credentials"));
            if (origin == allowed)
            {
                Assert.Equal(allowed, Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
                Assert.Contains("POST", string.Join(",", response.Headers.GetValues("Access-Control-Allow-Methods")));
                Assert.Contains("Authorization", string.Join(",", response.Headers.GetValues("Access-Control-Allow-Headers")), StringComparison.OrdinalIgnoreCase);
            }
            else Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
        }
        foreach (var origin in new[] { allowed, "https://unapproved.example" })
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "/notification/api/test-only");
            request.Headers.Add("Origin", origin);
            using var response = await client.SendAsync(request);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode); // CORS is not authentication.
            Assert.Equal(origin == allowed, response.Headers.Contains("Access-Control-Allow-Origin"));
            Assert.False(response.Headers.Contains("Access-Control-Allow-Credentials"));
        }
        Assert.Equal(2, downstream.Requests.Count);
        using var internalRequest = new HttpRequestMessage(HttpMethod.Options, "/notification/api/internal/email-deliveries?probe=one");
        internalRequest.Headers.Add("Origin", allowed);
        internalRequest.Headers.Add("Access-Control-Request-Method", "POST");
        using var blocked = await client.SendAsync(internalRequest);
        Assert.Equal(HttpStatusCode.NotFound, blocked.StatusCode);
        Assert.False(blocked.Headers.Contains("Access-Control-Allow-Origin"));
        Assert.Equal(2, downstream.Requests.Count);
        await using var emptyFactory = new GatewayFactory(downstream.Address);
        using var emptyClient = emptyFactory.CreateClient();
        using var unconfigured = new HttpRequestMessage(HttpMethod.Options, "/notification/api/test-only");
        unconfigured.Headers.Add("Origin", allowed);
        unconfigured.Headers.Add("Access-Control-Request-Method", "POST");
        using var denied = await emptyClient.SendAsync(unconfigured);
        Assert.False(denied.Headers.Contains("Access-Control-Allow-Origin"));
        Assert.Equal(2, downstream.Requests.Count);
    }

    [Fact]
    public async Task PublicProxy_RemovesKnownInternalCredentialsAndForwardedClaims_PreservesNormalHeaders()
    {
        await using var downstream = await ControlledDownstream.StartAsync();
        await using var factory = new GatewayFactory(downstream.Address);
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/notification/api/test-only");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "gateway-test-token");
        request.Headers.Add("X-Correlation-ID", "controlled-correlation");
        string[] stripped = ["X-IAM-Delivery-KeyId", "X-IAM-Delivery-Credential", "Forwarded",
            "X-Forwarded-For", "X-Forwarded-Proto", "X-Forwarded-Host"];
        foreach (var header in stripped) request.Headers.TryAddWithoutValidation(header, "fake-untrusted-value");
        request.Headers.Add("X-Probe", "harmless");
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var received = Assert.Single(downstream.Requests);
        foreach (var header in stripped) Assert.DoesNotContain(received.HeaderNames, name => name.Equals(header, StringComparison.OrdinalIgnoreCase));
        Assert.Contains(received.HeaderNames, name => name.Equals("X-Probe", StringComparison.OrdinalIgnoreCase));
        Assert.Equal("Bearer gateway-test-token", received.Authorization);
        Assert.Equal("controlled-correlation", received.CorrelationId);
        using var absent = await client.GetAsync("/notification/api/test-only");
        Assert.Equal(HttpStatusCode.OK, absent.StatusCode);
        Assert.True(downstream.Requests.TryDequeue(out _));
        Assert.True(downstream.Requests.TryDequeue(out var noCorrelation));
        Assert.Equal("", noCorrelation!.CorrelationId); // No generation or implicit rewriting.
        Assert.Equal("", noCorrelation.Authorization);
    }

    [Fact]
    public async Task Proxy_PreservesQueryMethodBodyAndDownstreamStatusContentTypeBody_InProduction()
    {
        const string body = "{\"probe\":true}";
        const string responseBody = "{\"code\":\"controlled_business_error\"}";
        await using var downstream = await ControlledDownstream.StartAsync(422, responseBody, "application/json");
        await using var factory = new GatewayFactory(downstream.Address, environment: "Production");
        using var client = factory.CreateClient();
        foreach (var method in new[] { HttpMethod.Get, HttpMethod.Post })
        {
            using var request = new HttpRequestMessage(method, "/notification/api/test-only?page=2&size=20");
            if (method == HttpMethod.Post) request.Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json");
            using var response = await client.SendAsync(request);
            Assert.Equal((HttpStatusCode)422, response.StatusCode);
            Assert.Equal("application/json", response.Content.Headers.ContentType!.MediaType);
            Assert.Equal(responseBody, await response.Content.ReadAsStringAsync());
            Assert.True(downstream.Requests.TryDequeue(out var received));
            Assert.Equal("/api/test-only", received!.Path);
            Assert.Equal("?page=2&size=20", received.Query);
            Assert.Equal(method.Method, received.Method);
            Assert.Equal(method == HttpMethod.Post ? body : "", received.Body);
        }
    }

    [Fact]
    public async Task Proxy_ManagesHopByHopHeaders_WithoutBlindForwarding()
    {
        await using var downstream = await ControlledDownstream.StartAsync(responseHeaders: new()
        {
            ["Connection"] = "X-Response-Hop-Probe", ["X-Response-Hop-Probe"] = "harmless",
            ["Keep-Alive"] = "timeout=3"
        });
        await using var factory = new GatewayFactory(downstream.Address);
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/notification/api/test-only");
        request.Headers.Connection.Add("X-Hop-Probe");
        request.Headers.Add("X-Hop-Probe", "harmless-hop-value");
        request.Headers.TryAddWithoutValidation("Keep-Alive", "timeout=3");
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var received = Assert.Single(downstream.Requests);
        Assert.DoesNotContain(received.HeaderNames, name => name.Equals("X-Hop-Probe", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(received.HeaderNames, name => name.Equals("Keep-Alive", StringComparison.OrdinalIgnoreCase));
        Assert.False(response.Headers.Contains("X-Response-Hop-Probe"));
        Assert.False(response.Headers.Contains("Keep-Alive"));
    }

    [Fact]
    public async Task Cors_DownstreamCannotWidenGatewayPolicy_OrEnableCredentials()
    {
        const string allowed = "https://browser.example";
        await using var downstream = await ControlledDownstream.StartAsync(responseHeaders: new()
        {
            ["Access-Control-Allow-Origin"] = "*", ["Access-Control-Allow-Credentials"] = "true",
            ["Access-Control-Expose-Headers"] = "Authorization", ["Access-Control-Max-Age"] = "9999"
        });
        await using var factory = new GatewayFactory(downstream.Address, [allowed]);
        using var client = factory.CreateClient();
        foreach (var origin in new[] { allowed, "https://unapproved.example" })
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "/notification/api/test-only");
            request.Headers.Add("Origin", origin);
            using var response = await client.SendAsync(request);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            if (origin == allowed) Assert.Equal(allowed, Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
            else Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
            foreach (var header in new[] { "Access-Control-Allow-Credentials", "Access-Control-Expose-Headers", "Access-Control-Max-Age" })
                Assert.False(response.Headers.Contains(header));
        }
    }
}

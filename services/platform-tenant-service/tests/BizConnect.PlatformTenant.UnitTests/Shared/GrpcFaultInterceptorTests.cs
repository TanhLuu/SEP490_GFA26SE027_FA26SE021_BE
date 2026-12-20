using BizConnect.Grpc;
using BizConnect.PlatformTenant.Application.Common;
using Grpc.Core;
using Xunit;
using PlatformInterceptor = BizConnect.PlatformTenant.API.GrpcServices.GrpcFaultInterceptor;

namespace BizConnect.PlatformTenant.UnitTests.Shared;

public sealed class GrpcFaultInterceptorTests
{
    private sealed class CustomFailure(string code) : Exception(code)
    {
        public string Code { get; } = code;
    }

    private sealed class HttpFailure(int status) : Exception
    {
        public int Status { get; } = status;
    }

    private sealed class TestInterceptor : GrpcFaultInterceptor
    {
        public int Calls { get; private set; }

        protected override bool TryMap(Exception exception, out RpcException rpcException)
        {
            Calls++;
            if (exception is CustomFailure failure)
            {
                rpcException = new RpcException(new Status(StatusCode.FailedPrecondition, failure.Code),
                    new Metadata { { "custom-trailer", "value" } });
                return true;
            }
            rpcException = null!;
            return false;
        }
    }

    private sealed class HttpStatusInterceptor : GrpcFaultInterceptor
    {
        protected override bool TryMap(Exception exception, out RpcException rpcException)
        {
            if (exception is HttpFailure failure)
            {
                rpcException = new RpcException(new Status(FromHttpStatus(failure.Status), "CODE"));
                return true;
            }
            rpcException = null!;
            return false;
        }
    }

    private static Task<T> Fail<T>(Exception error) => Task.FromException<T>(error);

    private static async Task<RpcException> Fails<TInterceptor>(Exception error) where TInterceptor : GrpcFaultInterceptor, new()
    {
        var interceptor = new TInterceptor();
        return await Assert.ThrowsAsync<RpcException>(() =>
            interceptor.UnaryServerHandler<string, string>("request", null!, (_, _) => Fail<string>(error)));
    }

    [Fact]
    public async Task SuccessfulCall_ReturnsTheResponse()
    {
        var interceptor = new TestInterceptor();

        var response = await interceptor.UnaryServerHandler<string, string>("request", null!, (request, _) => Task.FromResult(request + "-ok"));

        Assert.Equal("request-ok", response);
    }

    [Fact]
    public async Task FormatException_MapsToInvalidArgument()
    {
        var error = await Fails<TestInterceptor>(new FormatException("secret parse detail"));

        Assert.Equal(StatusCode.InvalidArgument, error.StatusCode);
        Assert.Equal("INVALID_REQUEST", error.Status.Detail);
        Assert.Empty(error.Trailers);
    }

    [Fact]
    public async Task ArgumentException_MapsToInvalidArgument()
    {
        var error = await Fails<TestInterceptor>(new ArgumentException("secret argument detail"));
        Assert.Equal(StatusCode.InvalidArgument, error.StatusCode);
        Assert.Equal("INVALID_REQUEST", error.Status.Detail);

        var nullArgument = await Fails<TestInterceptor>(new ArgumentNullException("value"));
        Assert.Equal(StatusCode.InvalidArgument, nullArgument.StatusCode);
        Assert.Equal("INVALID_REQUEST", nullArgument.Status.Detail);
    }

    [Fact]
    public async Task CustomMappingHook_MapsServiceExceptionsWithTheirStatusDetailAndTrailers()
    {
        var error = await Fails<TestInterceptor>(new CustomFailure("MY_CODE"));

        Assert.Equal(StatusCode.FailedPrecondition, error.StatusCode);
        Assert.Equal("MY_CODE", error.Status.Detail);
        Assert.Equal("value", error.Trailers.GetValue("custom-trailer"));
    }

    [Fact]
    public async Task CustomMappingHook_IsInvokedForUnmappedExceptions()
    {
        var interceptor = new TestInterceptor();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            interceptor.UnaryServerHandler<string, string>("request", null!, (_, _) => Fail<string>(new InvalidOperationException("secret internal detail"))));

        Assert.Equal(1, interceptor.Calls);
    }

    [Fact]
    public async Task UnmappedException_PropagatesUnchangedWithoutLeakingItsMessage()
    {
        var original = new InvalidOperationException("secret internal detail");
        var interceptor = new TestInterceptor();

        var caught = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            interceptor.UnaryServerHandler<string, string>("request", null!, (_, _) => Fail<string>(original)));

        Assert.Same(original, caught);
        Assert.IsNotType<RpcException>(caught);
    }

    [Fact]
    public async Task RpcException_PassesThroughUnchanged()
    {
        var original = new RpcException(new Status(StatusCode.PermissionDenied, "EXISTING"), new Metadata { { "trailer", "keep" } });
        var interceptor = new TestInterceptor();

        var caught = await Assert.ThrowsAsync<RpcException>(() =>
            interceptor.UnaryServerHandler<string, string>("request", null!, (_, _) => Fail<string>(original)));

        Assert.Same(original, caught);
        Assert.Equal(StatusCode.PermissionDenied, caught.StatusCode);
        Assert.Equal("EXISTING", caught.Status.Detail);
        Assert.Equal("keep", caught.Trailers.GetValue("trailer"));
    }

    [Fact]
    public async Task Cancellation_PassesThroughUnchanged()
    {
        using var source = new CancellationTokenSource();
        source.Cancel();
        var original = new OperationCanceledException(source.Token);
        var interceptor = new TestInterceptor();

        var caught = await Assert.ThrowsAsync<OperationCanceledException>(() =>
            interceptor.UnaryServerHandler<string, string>("request", null!, (_, _) => Fail<string>(original)));

        Assert.Same(original, caught);
    }

    [Fact]
    public async Task SynchronousThrowFromContinuation_IsMappedLikeAnAwaitFailure()
    {
        var interceptor = new TestInterceptor();

        var error = await Assert.ThrowsAsync<RpcException>(() =>
            interceptor.UnaryServerHandler<string, string>("request", null!, (_, _) => throw new FormatException("secret")));

        Assert.Equal(StatusCode.InvalidArgument, error.StatusCode);
        Assert.Equal("INVALID_REQUEST", error.Status.Detail);
    }

    [Theory]
    [InlineData(401, StatusCode.Unauthenticated)]
    [InlineData(403, StatusCode.PermissionDenied)]
    [InlineData(404, StatusCode.NotFound)]
    [InlineData(409, StatusCode.FailedPrecondition)]
    [InlineData(400, StatusCode.InvalidArgument)]
    [InlineData(422, StatusCode.InvalidArgument)]
    [InlineData(429, StatusCode.ResourceExhausted)]
    [InlineData(503, StatusCode.Unavailable)]
    [InlineData(500, StatusCode.Internal)]
    [InlineData(418, StatusCode.Internal)]
    public async Task FromHttpStatus_MapsTheSharedHttpStatusTable(int httpStatus, StatusCode expected)
    {
        var error = await Fails<HttpStatusInterceptor>(new HttpFailure(httpStatus));

        Assert.Equal(expected, error.StatusCode);
        Assert.Equal("CODE", error.Status.Detail);
        Assert.Empty(error.Trailers);
    }

    [Fact]
    public async Task PlatformTenantInterceptor_KeepsEveryServiceMapping()
    {
        var forbidden = await Fails<PlatformInterceptor>(new ForbiddenException("secret"));
        Assert.Equal((StatusCode.PermissionDenied, "FORBIDDEN"), (forbidden.StatusCode, forbidden.Status.Detail));
        var notFound = await Fails<PlatformInterceptor>(new NotFoundException("secret"));
        Assert.Equal((StatusCode.NotFound, "NOT_FOUND"), (notFound.StatusCode, notFound.Status.Detail));
        var conflict = await Fails<PlatformInterceptor>(new ConflictException("secret"));
        Assert.Equal((StatusCode.FailedPrecondition, "CONFLICT"), (conflict.StatusCode, conflict.Status.Detail));
        var validation = await Fails<PlatformInterceptor>(new ApplicationValidationException("secret", "CODE"));
        Assert.Equal((StatusCode.InvalidArgument, "INVALID_REQUEST"), (validation.StatusCode, validation.Status.Detail));
        var unavailable = await Fails<PlatformInterceptor>(new ServiceUnavailableException("secret"));
        Assert.Equal((StatusCode.Unavailable, "DEPENDENCY_UNAVAILABLE"), (unavailable.StatusCode, unavailable.Status.Detail));
        var format = await Fails<PlatformInterceptor>(new FormatException("secret"));
        Assert.Equal((StatusCode.InvalidArgument, "INVALID_REQUEST"), (format.StatusCode, format.Status.Detail));
        var argument = await Fails<PlatformInterceptor>(new ArgumentException("secret"));
        Assert.Equal((StatusCode.InvalidArgument, "INVALID_REQUEST"), (argument.StatusCode, argument.Status.Detail));

        var original = new InvalidOperationException("secret internal detail");
        var interceptor = new PlatformInterceptor();
        var caught = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            interceptor.UnaryServerHandler<string, string>("request", null!, (_, _) => Fail<string>(original)));
        Assert.Same(original, caught);
        Assert.All(new[] { forbidden, notFound, conflict, validation, unavailable, format, argument },
            mapped => Assert.DoesNotContain("secret", mapped.Status.Detail));
    }
}

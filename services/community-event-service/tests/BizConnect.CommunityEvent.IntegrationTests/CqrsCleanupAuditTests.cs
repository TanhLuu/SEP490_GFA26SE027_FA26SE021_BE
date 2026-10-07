using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Xml.Linq;
using BizConnect.CommunityEvent.API.Controllers;
using BizConnect.CommunityEvent.Application.CheckIn;
using BizConnect.CommunityEvent.Application.CheckIn.Commands.QrCheckIn;
using BizConnect.CommunityEvent.Domain.Events;
using MediatR;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace BizConnect.CommunityEvent.IntegrationTests;

public sealed class CqrsCleanupAuditTests
{
    [Fact]
    public void ProjectGraphAndAllDiscoveredBusinessControllersRespectLayering()
    {
        var root = Root();
        var allowed = new Dictionary<string, string[]>
        {
            ["Domain"] = [],
            ["Application"] = ["Domain"],
            ["Infrastructure"] = ["Application", "Domain"],
            ["API"] = ["Application", "Infrastructure"]
        };
        foreach (var (layer, references) in allowed)
        {
            var project = XDocument.Load(Path.Combine(root, "src", $"BizConnect.CommunityEvent.{layer}", $"BizConnect.CommunityEvent.{layer}.csproj"));
            var actual = project.Descendants("ProjectReference").Select(e =>
                Path.GetFileNameWithoutExtension(e.Attribute("Include")!.Value).Split('.').Last()).Order().ToArray();
            Assert.Equal(references.Order(), actual);
            Assert.DoesNotContain(project.Descendants("ProjectReference"), e =>
                !e.Attribute("Include")!.Value.Replace((char)92, '/').StartsWith("../BizConnect.CommunityEvent."));
        }
        var appReferences = typeof(QrCheckInCommand).Assembly.GetReferencedAssemblies();
        Assert.DoesNotContain(appReferences, r => r.Name!.Contains("AspNetCore") || r.Name.Contains("EntityFrameworkCore") ||
            r.Name.Contains("Npgsql") || r.Name.Contains("Grpc") || r.Name.Contains("Protobuf") ||
            r.Name.EndsWith(".API") || r.Name.EndsWith(".Infrastructure"));
        Assert.DoesNotContain(typeof(Event).Assembly.GetReferencedAssemblies(), r => r.Name!.StartsWith("BizConnect."));
        var controllers = typeof(ArticlesController).Assembly.GetTypes()
            .Where(t => !t.IsAbstract && typeof(ControllerBase).IsAssignableFrom(t)).ToArray();
        Assert.Equal(9, controllers.Length);
        foreach (var controller in controllers)
        {
            var parameters = Assert.Single(controller.GetConstructors()).GetParameters();
            if (controller == typeof(SystemController)) Assert.Empty(parameters);
            else Assert.Equal(typeof(ISender), Assert.Single(parameters).ParameterType);
        }
    }

    [Fact]
    public async Task RuntimeDiHasExactlyOneHandlerPerRequestAndNoProductionPipeline()
    {
        await using var host = new ContentTestHost();
        using var client = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var app = typeof(QrCheckInCommand).Assembly;
        var requests = app.GetTypes().Where(t => !t.IsAbstract &&
            (typeof(IRequest).IsAssignableFrom(t) || t.GetInterfaces().Any(i =>
                i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IRequest<>)))).ToArray();
        Assert.Equal(65, requests.Length);
        foreach (var request in requests)
        {
            var response = request.GetInterfaces().SingleOrDefault(i =>
                i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IRequest<>))?.GenericTypeArguments[0];
            var contract = response is null ? typeof(IRequestHandler<>).MakeGenericType(request) :
                typeof(IRequestHandler<,>).MakeGenericType(request, response);
            var handler = Assert.Single(scope.ServiceProvider.GetServices(contract));
            Assert.Equal(app, handler!.GetType().Assembly);
            var behavior = typeof(IPipelineBehavior<,>).MakeGenericType(request, response ?? typeof(Unit));
            Assert.Empty(scope.ServiceProvider.GetServices(behavior));
            Assert.True(request.Namespace!.Contains(".Commands.") || request.Namespace.Contains(".Queries."));
        }
        var source = File.ReadAllText(Path.Combine(Root(), "src", "BizConnect.CommunityEvent.API", "Program.cs"));
        Assert.Equal(1, source.Split("AddMediatR(").Length - 1);
        Assert.Contains("RegisterServicesFromAssembly(typeof(BizConnect.CommunityEvent.Application.DependencyInjection).Assembly)", source);
    }

    [Fact]
    public async Task ActualQrHttpFailureLogsOnlySanitizedErrorWithoutTokenJwtOrException()
    {
        await using var host = new ContentTestHost();
        using var identity = await host.InitializeAsync();
        var logs = new CaptureLogs();
        await using var factory = host.WithWebHostBuilder(builder => builder.ConfigureLogging(logging =>
        {
            logging.AddProvider(logs);
            logging.SetMinimumLevel(LogLevel.Trace);
        }));
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = identity.DefaultRequestHeaders.Authorization;
        var secret = "private-qr-" + Guid.NewGuid().ToString("N");
        var response = await client.PostAsJsonAsync($"/api/tenants/{host.Tenant}/events/{Guid.NewGuid()}/check-in/qr", new QrRequest(secret));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(logs.Entries, e => e.Category.EndsWith("ApiExceptionHandler") && e.Message.Contains("status 400"));
        var rendered = string.Join("\n", logs.Entries.Select(e => e.Message));
        Assert.DoesNotContain(secret, rendered);
        Assert.DoesNotContain(identity.DefaultRequestHeaders.Authorization!.Parameter!, rendered);
        Assert.DoesNotContain("Invalid check-in request.", rendered);
        Assert.All(logs.Entries.Where(e => e.Category.EndsWith("ApiExceptionHandler")), e => Assert.Null(e.Exception));
        Assert.DoesNotContain(secret, await response.Content.ReadAsStringAsync());
    }

    private static string Root()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
            if (File.Exists(Path.Combine(directory.FullName, "BizConnect.CommunityEvent.sln"))) return directory.FullName;
        throw new InvalidOperationException("Service source root not found.");
    }

    private sealed class CaptureLogs : ILoggerProvider
    {
        public ConcurrentQueue<(string Category, string Message, Exception? Exception)> Entries { get; } = new();
        public ILogger CreateLogger(string categoryName) => new CaptureLogger(this, categoryName);
        public void Dispose() { }
        private sealed class CaptureLogger(CaptureLogs owner, string category) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;
            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
                var fields = state is IEnumerable<KeyValuePair<string, object?>> values
                    ? string.Join(" ", values.Select(v => $"{v.Key}={v.Value}")) : "";
                owner.Entries.Enqueue((category, formatter(state, exception) + " " + fields, exception));
            }
        }
    }
}


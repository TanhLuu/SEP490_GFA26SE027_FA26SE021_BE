using BizConnect.Notification.Application;
using BizConnect.Notification.Application.Administration;
using BizConnect.Notification.Domain.Enums;
using BizConnect.Notification.Application.EmailDelivery;
using BizConnect.Notification.Application.Features.EmailDeliveries.Commands.DeliverEmail;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using BizConnect.Notification.Infrastructure;
using Xunit;

namespace BizConnect.Notification.UnitTests;

public sealed class DependencyInjectionTests
{
    private sealed class TestEnvironment(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "NotificationTests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private static EmailDeliveryRequest LoopbackRequest() => new(Guid.NewGuid(), "MEMBERSHIP_INVITATION", Guid.NewGuid(),
        "recipient@example.test", "Recipient", [new("displayName", "Recipient"), new("companyName", "Company"), new("actionUrl", "http://localhost:5173/login")]);

    [Fact]
    public void Application_alone_keeps_the_safe_renderer_default()
    {
        var services = new ServiceCollection();
        services.AddApplication();
        using var provider = services.BuildServiceProvider();
        var renderer = Assert.Single(provider.GetServices<SafeTemplateRenderer>());
        Assert.Throws<AdminFault>(() => renderer.ValidateRequest(LoopbackRequest()));
    }

    [Theory]
    [InlineData("Development", true, true)]
    [InlineData("Development", true, false)]
    [InlineData("Development", false, true)]
    [InlineData("Development", false, false)]
    [InlineData("Production", true, true)]
    [InlineData("Production", true, false)]
    [InlineData("Production", false, true)]
    [InlineData("Production", false, false)]
    public void Renderer_registration_preserves_environment_and_opt_in_in_either_order(string environment, bool optIn, bool applicationFirst)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = "Host=localhost;Database=notification_test;Username=notification_test",
            ["InternalEmail:AllowDevelopmentLoopbackActionUrls"] = optIn.ToString()
        }).Build();
        var services = new ServiceCollection();
        services.AddSingleton<IHostEnvironment>(new TestEnvironment(environment));
        if (applicationFirst) services.AddApplication();
        services.AddInfrastructure(configuration);
        if (!applicationFirst) services.AddApplication();
        using var provider = services.BuildServiceProvider();
        var renderer = Assert.Single(provider.GetServices<SafeTemplateRenderer>());
        if (environment == Environments.Development && optIn)
            renderer.ValidateRequest(LoopbackRequest());
        else
            Assert.Throws<AdminFault>(() => renderer.ValidateRequest(LoopbackRequest()));
    }

    private sealed class FakeDeliveryService : IEmailDeliveryService
    {
        public bool Invoked { get; private set; }

        public Task<EmailDeliveryResult> DeliverEmailAsync(EmailDeliveryRequest request, CancellationToken ct = default)
        {
            Invoked = true;
            return Task.FromResult(new EmailDeliveryResult(request.RequestId, Guid.NewGuid(), DeliveryStatus.SENT, "SUCCESS"));
        }
    }

    [Fact]
    public void AddApplication_PreservesExistingRegistrations()
    {
        IServiceCollection services = new ServiceCollection();
        var existing = ServiceDescriptor.Singleton(typeof(object), new object());
        services.Add(existing);

        var result = services.AddApplication();

        Assert.Same(services, result);
        Assert.Contains(existing, services);
    }

    [Fact]
    public async Task AddApplication_RegistersMediatR_AndDispatchesCommandToHandler()
    {
        var services = new ServiceCollection();
        var fakeDelivery = new FakeDeliveryService();
        services.AddApplication();
        services.AddSingleton<IEmailDeliveryService>(fakeDelivery);

        var provider = services.BuildServiceProvider();
        var mediator = provider.GetRequiredService<IMediator>();
        Assert.NotNull(mediator);

        var request = new EmailDeliveryRequest(Guid.NewGuid(), "WELCOME", null, "test@example.com", "Test User", Array.Empty<EmailVariable>());
        var command = new DeliverEmailCommand(request);
        var result = await mediator.Send(command);

        Assert.NotNull(result);
        Assert.True(result.Accepted);
        Assert.True(fakeDelivery.Invoked);
    }
}

using BizConnect.Notification.Application;
using BizConnect.Notification.Domain.Enums;
using BizConnect.Notification.Application.EmailDelivery;
using BizConnect.Notification.Application.Features.EmailDeliveries.Commands.DeliverEmail;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.Notification.UnitTests;

public sealed class DependencyInjectionTests
{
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

        var request = new EmailDeliveryRequest(Guid.NewGuid(), "WELCOME", "en-US", null, "test@example.com", "Test User", Array.Empty<EmailVariable>());
        var command = new DeliverEmailCommand(request);
        var result = await mediator.Send(command);

        Assert.NotNull(result);
        Assert.True(result.Accepted);
        Assert.True(fakeDelivery.Invoked);
    }
}

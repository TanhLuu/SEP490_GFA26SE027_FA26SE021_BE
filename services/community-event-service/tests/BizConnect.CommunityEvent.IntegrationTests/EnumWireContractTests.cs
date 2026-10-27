using System.Text.Json;
using System.Text.Json.Serialization;
using BizConnect.CommunityEvent.API.Integration;
using BizConnect.CommunityEvent.Application.Content;
using BizConnect.CommunityEvent.Application.Events;
using BizConnect.CommunityEvent.Domain;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Integration;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;
namespace BizConnect.CommunityEvent.IntegrationTests;
public sealed class EnumWireContractTests
{
    [Fact]
    public async Task ApiAndBrokerUseStringEnumsAndPreserveExistingPropertyNames()
    {
        await using var host=new ContentTestHost();using var client=await host.InitializeAsync();
        var options=host.Services.GetRequiredService<IOptions<JsonOptions>>().Value.JsonSerializerOptions;
        Assert.Contains(options.Converters,c=>c is JsonStringEnumConverter);
        Assert.Equal("{\"status\":\"PUBLISHED\",\"day\":\"Monday\"}",JsonSerializer.Serialize(new{Status=ArticleStatus.PUBLISHED,Day=DayOfWeek.Monday},options));
        var eventId=Guid.NewGuid();
        using var broker=JsonDocument.Parse(NotificationBrokerPublisher.SerializeEnvelope(eventId,host.Tenant,"IN_APP",new{Status=ArticleStatus.PUBLISHED,Day=DayOfWeek.Monday}));
        Assert.Equal("community-event-service",broker.RootElement.GetProperty("producer").GetString());
        Assert.Equal(eventId,broker.RootElement.GetProperty("eventId").GetGuid());
        Assert.Equal("PUBLISHED",broker.RootElement.GetProperty("payload").GetProperty("status").GetString());
        Assert.Equal("Monday",broker.RootElement.GetProperty("payload").GetProperty("day").GetString());
        Assert.Throws<JsonException>(()=>JsonSerializer.Deserialize<ArticleWriteRequest>("{\"title\":\"T\",\"body\":\"B\",\"visibility\":0}",options));
        Assert.Throws<JsonException>(()=>JsonSerializer.Deserialize<ArticleWriteRequest>("{\"title\":\"T\",\"body\":\"B\"}",options));
        Assert.Throws<JsonException>(()=>JsonSerializer.Deserialize<MediaMetadata>("{\"objectKey\":\"cover\"}",options));
    }

    [Fact]
    public async Task ExistingArticleRevisionJsonAndInboxOutboxPayloadsRemainReadable()
    {
        await using var host=new ContentTestHost();using var client=await host.InitializeAsync();
        await using var db=host.NewDb();
        var now=DateTimeOffset.UtcNow;
        var article=Article.Create(host.Tenant,host.Account,"Title",null,"Body",ContentVisibility.PUBLIC,[new(ArticleMediaType.IMAGE,"cover.png","cover")],now);
        db.Articles.Add(article);await db.SaveChangesAsync();
        var workspace=new ArticleWorkspaceStore(db,host.PrivateFiles.Storage);workspace.Capture(article,host.Account,now);await db.SaveChangesAsync();
        var saved=await db.ArticleRevisions.SingleAsync();
        using var json=JsonDocument.Parse(saved.Snapshot);
        Assert.Equal("DRAFT",json.RootElement.GetProperty("Status").GetString());
        Assert.Equal("PUBLIC",json.RootElement.GetProperty("Visibility").GetString());
        Assert.Equal("IMAGE",json.RootElement.GetProperty("Media")[0].GetProperty("MediaType").GetString());
        Assert.Equal(ArticleStatus.DRAFT,(await workspace.RevisionAsync(article.ArticleId,saved.RevisionId,default))!.Content.Status);
        var message=new MessageData(Guid.NewGuid(),"ExistingEventType",1,saved.Snapshot,now,"Article",article.ArticleId);
        var outbox=OutboxMessage.CreatePending(message);var inbox=InboxMessage.Receive(message,"community-event-service",now);
        Assert.Equal(saved.Snapshot,outbox.Payload);Assert.Equal(outbox.Payload,inbox.Payload);
        Assert.Equal("ExistingEventType",outbox.EventType);Assert.Equal("Article",inbox.AggregateType);
    }
}

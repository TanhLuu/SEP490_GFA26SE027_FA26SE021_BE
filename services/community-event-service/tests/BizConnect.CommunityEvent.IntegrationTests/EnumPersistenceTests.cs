using BizConnect.CommunityEvent.Domain;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Domain.Surveys;
using BizConnect.CommunityEvent.Domain.Voting;
using BizConnect.CommunityEvent.Domain.CheckIn;
using BizConnect.CommunityEvent.Domain.Integration;
using Microsoft.EntityFrameworkCore;
using Xunit;
namespace BizConnect.CommunityEvent.IntegrationTests;
[Collection("PostgreSQL")]
public sealed class EnumPersistenceTests(PostgresFixture fixture)
{
    [PostgresFact]
    public void AllFourteenEnumColumnsKeepStringStorageWithoutSchemaChanges()
    {
        using var db=fixture.NewDb();
        Assert.False(db.Database.HasPendingModelChanges());
        var columns=new[]{(typeof(Article),"Status","status"),(typeof(Article),"Visibility","visibility"),(typeof(ArticleMedia),"MediaType","media_type"),
            (typeof(Event),"Status","status"),(typeof(Event),"Visibility","visibility"),(typeof(EventRegistration),"Status","status"),
            (typeof(Survey),"Status","status"),(typeof(SurveyAudience),"AudienceType","audience_type"),(typeof(SurveyQuestion),"QuestionType","question_type"),
            (typeof(VotingSession),"Status","status"),(typeof(VotingSession),"ResultVisibility","result_visibility"),(typeof(Attendance),"Method","method"),
            (typeof(InboxMessage),"Status","status"),(typeof(OutboxMessage),"Status","status")};
        foreach(var (type,name,column) in columns){var entity=db.Model.FindEntityType(type)!;var p=entity.FindProperty(name)!;
            Assert.Equal(column,p.GetColumnName());var converter=p.GetTypeMapping().Converter!;Assert.Equal(typeof(string),converter.ProviderClrType);
            foreach(var value in Enum.GetValues(p.ClrType)){Assert.Equal(value.ToString(),converter.ConvertToProvider(value));Assert.Equal(value,converter.ConvertFromProvider(value.ToString()));}
        }
    }
    [PostgresFact]
    public async Task EventWithoutRegistrationKeepsNullParticipantStatus()
    {
        await using var db=fixture.NewDb();
        await using var tx=await db.Database.BeginTransactionAsync();
        var tenant=Guid.NewGuid();var account=Guid.NewGuid();var now=DateTimeOffset.UtcNow;
        var e=Event.Create(tenant,account,new("No registration",now.AddDays(1),now.AddDays(1).AddHours(1),ContentVisibility.PUBLIC,VenueName:"Venue"),now);
        e.Transition("publish",now);db.Events.Add(e);await db.SaveChangesAsync();
        var repository=new BizConnect.CommunityEvent.Infrastructure.Persistence.EventRepository(db,new ControlledEventQuota(),TimeProvider.System);
        var page=await repository.ListAsync(tenant,new(1,20),new(tenant,account,Guid.NewGuid(),true,null,false),default);
        Assert.Null(Assert.Single(page.Items).RegistrationStatus);
        await tx.RollbackAsync();
    }

}

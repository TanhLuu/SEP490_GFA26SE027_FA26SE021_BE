using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.CommunityEvent.API.Controllers;
using BizConnect.CommunityEvent.Application.Content;
using BizConnect.CommunityEvent.Application.Content.Commands.CreateArticle;
using BizConnect.CommunityEvent.Application.Surveys;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using MediatR;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.CommunityEvent.IntegrationTests;

public sealed class CqrsDispatchTests
{
    [Fact]
    public void ControllersOnlyDependOnSenderAndHandlersStayInApplication()
    {
        foreach (var type in new[] { typeof(ArticlesController), typeof(ContentCategoriesController),
            typeof(ContentFeedController), typeof(SurveysController) })
            Assert.Equal(typeof(ISender), Assert.Single(Assert.Single(type.GetConstructors()).GetParameters()).ParameterType);
        var application = typeof(CreateArticleCommand).Assembly;
        Assert.DoesNotContain(application.GetReferencedAssemblies(), a =>
            a.Name!.Contains("AspNetCore") || a.Name.Contains("EntityFrameworkCore") || a.Name.Contains("Infrastructure") || a.Name.Contains(".API"));
        var requests = application.GetTypes().Where(t => !t.IsAbstract &&
            (t.Namespace?.StartsWith("BizConnect.CommunityEvent.Application.Content.") == true ||
             t.Namespace?.StartsWith("BizConnect.CommunityEvent.Application.Surveys.") == true) && t.GetInterfaces()
            .Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IRequest<>))).ToArray();
        Assert.Equal(24, requests.Length);
        foreach (var request in requests)
        {
            Assert.True(request.Namespace!.Contains(".Commands.") || request.Namespace.Contains(".Queries."));
            var response = request.GetInterfaces().Single(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IRequest<>)).GenericTypeArguments[0];
            var handler = typeof(IRequestHandler<,>).MakeGenericType(request, response);
            Assert.Single(application.GetTypes(), t => t.IsClass && !t.IsAbstract && handler.IsAssignableFrom(t));
        }
        Assert.Null(application.GetType("BizConnect.CommunityEvent.Application.Content.ContentService"));
        Assert.Null(application.GetType("BizConnect.CommunityEvent.Application.Surveys.SurveyService"));
    }

    [Fact]
    public async Task HttpCreateAndQueriesDispatchAndPreserveJsonAndPagination()
    {
        await using var host = new ContentTestHost();
        using var admin = await host.InitializeAsync();
        var probe = new Calls();
        await using var factory = Instrument(host, probe);
        using var client = Authorized(factory, admin);
        var response = await client.PostAsJsonAsync(host.Articles, new ArticleWriteRequest("Title", "Body", "PUBLIC"));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var article = (await response.Content.ReadFromJsonAsync<ArticleResponse>())!;
        Assert.Equal(host.Account, article.AuthorAccountId);
        Assert.Equal(host.Tenant, article.TenantId);
        Assert.Equal("DRAFT", article.Status);
        Assert.EndsWith($"/articles/{article.ArticleId}", response.Headers.Location!.ToString());
        var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(new[] { "articleId", "audiences", "authorAccountId", "body", "category", "createdAt", "media",
            "publishedAt", "status", "summary", "tenantId", "title", "updatedAt", "version", "visibility" },
            json.RootElement.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(response.Headers.Location)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(host.Articles + "?pageSize=1")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(host.Categories)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/tenants/{host.Tenant}/content/feed")).StatusCode);
        Assert.Equal(new[] { "CreateArticleCommand", "GetArticleQuery", "GetArticlesQuery", "GetContentCategoriesQuery",
            "GetAvailableArticlesQuery" }, probe.Names);
        Assert.All(probe.Tokens, token => Assert.True(token.CanBeCanceled));
    }

    [Fact]
    public async Task PublishDispatchKeepsArticleAndOutboxInOneCommit()
    {
        await using var host = new ContentTestHost();
        using var admin = await host.InitializeAsync();
        var probe = new Calls();
        await using var factory = Instrument(host, probe);
        using var client = Authorized(factory, admin);
        var draft = (await (await client.PostAsJsonAsync(host.Articles,
            new ArticleWriteRequest("Title", "Body", "PUBLIC"))).Content.ReadFromJsonAsync<ArticleResponse>())!;
        var route = $"{host.Articles}/{draft.ArticleId}/publish";
        host.Sql.FailAfterOutboxInsert = true;
        Assert.Equal(HttpStatusCode.InternalServerError, (await client.PostAsJsonAsync(route, new ArticleTransitionRequest(draft.Version))).StatusCode);
        await using (var db = host.NewDb())
        {
            Assert.Equal("DRAFT", (await db.Articles.SingleAsync()).Status);
            Assert.Empty(await db.OutboxMessages.ToListAsync());
        }
        host.Sql.FailAfterOutboxInsert = false;
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync(route, new ArticleTransitionRequest(draft.Version))).StatusCode);
        await using (var db = host.NewDb())
        {
            Assert.Equal("PUBLISHED", (await db.Articles.SingleAsync()).Status);
            Assert.Equal("CommunityArticlePublished", (await db.OutboxMessages.SingleAsync()).EventType);
        }
        Assert.Equal(new[] { "CreateArticleCommand", "PublishArticleCommand", "PublishArticleCommand" }, probe.Names);
    }

    [Fact]
    public async Task SurveyDispatchRollsBackChildrenAndPreservesAnonymousResultsWithoutWrites()
    {
        await using var host = new ContentTestHost();
        using var admin = await host.InitializeAsync();
        host.Membership.Active = true;
        var probe = new Calls();
        await using var factory = Instrument(host, probe);
        using var client = Authorized(factory, admin);
        var route = $"/api/tenants/{host.Tenant}/surveys";
        var draft = (await (await client.PostAsJsonAsync(route, new SurveyWriteRequest("Feedback", AnonymousResponse: true,
            Audiences: [new("COMPANY", host.Company)], Questions: [new("Choice", "SINGLE_CHOICE", true, Options: [new("A"), new("B")])])))
            .Content.ReadFromJsonAsync<SurveyDto>())!;
        var survey = (await (await client.PostAsync($"{route}/{draft.SurveyId}/open", null)).Content.ReadFromJsonAsync<SurveyDto>())!;
        using var owner = host.Client("BUSINESS_OWNER");
        using var participant = Authorized(factory, owner);
        var question = survey.Questions.Single();
        var answers = new SurveySubmitRequest([new(question.QuestionId, OptionIds: [question.Options[0].OptionId])]);
        host.Sql.FailAfterInsertTable = "survey_answer_options";
        Assert.Equal(HttpStatusCode.InternalServerError,
            (await participant.PostAsJsonAsync($"{route}/{survey.SurveyId}/responses", answers)).StatusCode);
        await using (var db = host.NewDb())
        {
            Assert.Empty(await db.SurveyResponses.ToListAsync());
            Assert.Empty(await db.SurveyAnswers.ToListAsync());
            Assert.Empty(await db.SurveyAnswerOptions.ToListAsync());
        }
        host.Sql.FailAfterInsertTable = null;
        Assert.Equal(HttpStatusCode.OK, (await participant.PostAsJsonAsync($"{route}/{survey.SurveyId}/responses", answers)).StatusCode);
        await using (var db = host.NewDb())
        {
            var row = await db.SurveyResponses.SingleAsync();
            Assert.Null(row.AccountId);
            Assert.Null(row.CompanyId);
            Assert.Single(await db.SurveyAnswers.ToListAsync());
            Assert.Single(await db.SurveyAnswerOptions.ToListAsync());
            // A results query must not flush unrelated tracked writes in the same scope.
            db.ContentCategories.Add(ContentCategory.Create(host.Tenant, "Uncommitted", null, DateTimeOffset.UtcNow));
            var repository = new SurveyRepository(db);
            await repository.WithReadLockAsync(host.Tenant, survey.SurveyId, s => repository.ResultsAsync(s, default), default);
            await using var check = host.NewDb();
            Assert.Empty(await check.ContentCategories.ToListAsync());
        }
        host.Sql.Commands.Clear();
        var resultResponse = await client.GetAsync($"{route}/{survey.SurveyId}/results");
        var json = await resultResponse.Content.ReadAsStringAsync();
        var results = (await resultResponse.Content.ReadFromJsonAsync<SurveyResults>())!;
        Assert.Equal(1, results.TotalResponses);
        Assert.Equal(1, results.Questions.Single().Options[0].Count);
        Assert.DoesNotContain("accountId", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("companyId", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(host.Sql.Commands, sql => sql.StartsWith("INSERT") || sql.StartsWith("UPDATE") || sql.StartsWith("DELETE"));
        Assert.Equal(new[] { "CreateSurveyCommand", "OpenSurveyCommand", "SubmitSurveyResponseCommand",
            "SubmitSurveyResponseCommand", "GetSurveyResultsQuery" }, probe.Names);
    }

    [Fact]
    public async Task DispatchRetainsPermissionLifecycleAndDependencyProblemDetails()
    {
        await using var host = new ContentTestHost();
        using var admin = await host.InitializeAsync();
        var probe = new Calls();
        await using var factory = Instrument(host, probe);
        using var client = Authorized(factory, admin);
        var route = $"/api/tenants/{host.Tenant}/surveys";
        var draft = (await (await client.PostAsJsonAsync(route, new SurveyWriteRequest("Draft"))).Content.ReadFromJsonAsync<SurveyDto>())!;
        await Problem(await client.PostAsync($"{route}/{draft.SurveyId}/close", null), HttpStatusCode.Conflict);
        using var deniedIdentity = host.Client("CUSTOM");
        using var denied = Authorized(factory, deniedIdentity);
        await Problem(await denied.GetAsync($"{route}/{draft.SurveyId}"), HttpStatusCode.Forbidden);
        host.Membership.Unavailable = true;
        using var ownerIdentity = host.Client("BUSINESS_OWNER");
        using var owner = Authorized(factory, ownerIdentity);
        await Problem(await owner.GetAsync(route + "/available"), HttpStatusCode.ServiceUnavailable);
        Assert.Equal(new[] { "CreateSurveyCommand", "CloseSurveyCommand", "GetSurveyQuery", "GetAvailableSurveysQuery" }, probe.Names);
    }

    private static async Task Problem(HttpResponseMessage response, HttpStatusCode expected)
    {
        Assert.Equal(expected, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal((int)expected, json.RootElement.GetProperty("status").GetInt32());
        Assert.True(json.RootElement.TryGetProperty("traceId", out _));
    }

    private static WebApplicationFactory<Program> Instrument(ContentTestHost host, Calls calls) =>
        host.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.AddSingleton(calls);
            services.AddTransient(typeof(IPipelineBehavior<,>), typeof(DispatchProbe<,>));
            services.AddScoped<IContentMembershipBoundary>(provider =>
                new OutsideTransactionBoundary(provider.GetRequiredService<CommunityEventDbContext>(), host.Membership));
        }));

    private static HttpClient Authorized(WebApplicationFactory<Program> factory, HttpClient identity)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = identity.DefaultRequestHeaders.Authorization;
        return client;
    }

    public sealed class Calls
    {
        public ConcurrentQueue<string> Names { get; } = new();
        public ConcurrentQueue<CancellationToken> Tokens { get; } = new();
    }

    public sealed class DispatchProbe<TRequest, TResponse>(Calls calls) : IPipelineBehavior<TRequest, TResponse>
        where TRequest : notnull
    {
        public Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
        {
            calls.Names.Enqueue(typeof(TRequest).Name);
            calls.Tokens.Enqueue(cancellationToken);
            return next();
        }
    }

    private sealed class OutsideTransactionBoundary(CommunityEventDbContext db, IContentMembershipBoundary inner) : IContentMembershipBoundary
    {
        public Task<bool> ValidateAudienceAsync(Guid tenantId, AudienceTarget target, CancellationToken ct)
        {
            Assert.Null(db.Database.CurrentTransaction);
            return inner.ValidateAudienceAsync(tenantId, target, ct);
        }
        public Task<ContentReaderContext> ResolveReaderAsync(Guid tenantId, Guid accountId, Guid? companyId, CancellationToken ct)
        {
            Assert.Null(db.Database.CurrentTransaction);
            return inner.ResolveReaderAsync(tenantId, accountId, companyId, ct);
        }
    }
}

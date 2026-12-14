using System.Net.Http.Headers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using BizConnect.CommunityEvent.Infrastructure.Messaging;
using System.Text.Json;
using System.Security.Cryptography;
using System.Text;
using System.Globalization;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Domain.Integration;
using MediatR;
using BizConnect.CommunityEvent.Application.Features.Announcements;
using BizConnect.CommunityEvent.Domain.Surveys;

namespace BizConnect.CommunityEvent.Infrastructure.External;
public sealed class SurveyAudienceDirectory(IHttpClientFactory clients, CommunityPrivateClient tokens, IConfiguration config, IHostEnvironment environment) : ISurveyAudienceDirectory, ISurveyAudiencePageReader
{
    public async Task<SurveyMemberPage> PageAsync(Survey survey, int page, Guid? after, CancellationToken ct)
    {
        if (page is < 1 or > 10000)
            throw new ExternalDependencyUnavailableException();
        var packages = survey.Audiences.Where(a => a.AudienceType == SurveyAudienceType.MEMBERSHIP_PACKAGE).Select(a => a.AudienceId!.Value).ToArray();
        // An empty or unsupported audience must never broaden to all members.
        if (survey.Audiences.Count == 0 || survey.Audiences.Any(a => a.AudienceType is not (SurveyAudienceType.ALL_MEMBERS or SurveyAudienceType.MEMBERSHIP_PACKAGE)))
            throw new ExternalDependencyUnavailableException();
        var filter = string.Concat(packages.Select(id => $"&packageIds={id:D}"));
        var endpoint = CommunityHttp.Endpoint(config, environment, "CompanyMembership");
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(endpoint, $"api/internal/community/tenants/{survey.TenantId:D}/member-owner-accounts?page={page}{filter}{MemberOwnerCursor.Query(after)}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokens.CreateMachineToken(survey.TenantId, "company-membership-service"));
        try
        {
            using var json = await CommunityHttp.JsonAsync(clients.CreateClient(nameof(SurveyAudienceDirectory)), request, ct, maxBytes: 524288) ?? throw new ExternalDependencyUnavailableException();
            var data = json.RootElement;
            if (data.GetProperty("tenantId").GetGuid() != survey.TenantId || data.GetProperty("page").GetInt32() != page)
                throw new ExternalDependencyUnavailableException();
            var companies = Ids(data.GetProperty("companyIds"));
            var accounts = Ids(data.GetProperty("accountIds"));
            return new(companies, accounts, data.GetProperty("hasMore").GetBoolean(), MemberOwnerCursor.Next(data));
        }
        catch (OperationCanceledException)when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            throw new ExternalDependencyUnavailableException();
        }
    }

    private static Guid[] Ids(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Array || element.GetArrayLength() > 1000)
            throw new ExternalDependencyUnavailableException();
        var ids = element.EnumerateArray().Select(x => x.GetGuid()).ToArray();
        if (ids.Contains(Guid.Empty) || ids.Distinct().Count() != ids.Length)
            throw new ExternalDependencyUnavailableException();
        return ids;
    }

    public async Task<IReadOnlyList<Guid>> CompaniesAsync(Survey survey, CancellationToken ct)
    {
        var ids = new HashSet<Guid>();
        Guid? after = null;
        // Bound one results request; unavailable denominator does not hide historical answers.
        for (var page = 1; page <= 100; page++)
        {
            var result = await PageAsync(survey, page, after, ct);
            ids.UnionWith(result.CompanyIds);
            if (!result.HasMore)
                return ids.ToArray();
            after = result.NextAfter;
        }

        throw new ExternalDependencyUnavailableException();
    }
}

using BizConnect.CompanyMembership.Domain.Entities;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Industries;
namespace BizConnect.CompanyMembership.Application.Features.Industries.Commands.IndustrySave;
public sealed class IndustrySaveCommandHandler(IndustryCatalogActions actions, ICompanyDataStore store, IBusinessActor actor, TimeProvider clock) : IRequestHandler<IndustrySaveCommand, IndustryCatalogView>
{
    public async Task<IndustryCatalogView> Handle(IndustrySaveCommand request, CancellationToken ct)
    {
        var r = await HandleCoreAsync(request, ct);
        return IndustryCatalogView.From(r);
    }

    private async Task<Industry> HandleCoreAsync(IndustrySaveCommand request, CancellationToken ct)
    {
        var id = request.id;
        var input = request.input;
        await actor.SuperAdminAsync(ct);
        var code = input.Code.Trim().ToUpperInvariant();
        var name = input.Name.Trim();
        Rules.Require(code.Length is >= 1 and <= 80 && code.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-' or '.') && name.Length is >= 1 and <= 200 && !name.Any(char.IsControl), 400, "INVALID_INDUSTRY");
        Rules.Require(input.Status is { } status && Enum.IsDefined(status), 400, "INVALID_STATUS");
        return await store.SerializedAsync(IndustryCatalogActions.LockId, async () =>
        {
            var item = id is { } existing ? await actions.FindAsync(existing, ct) : new Industry
            {
                IndustryId = Guid.NewGuid()
            };
            if (id.HasValue) IndustryCatalogView.RequireCurrent(item, input.Version);
            Rules.Require(!(await store.ListAsync<Industry>(x => x.Code.ToUpper() == code && x.IndustryId != item.IndustryId, ct)).Any(), 409, "INDUSTRY_CODE_EXISTS");
            if (id is not null)
                Rules.Require(string.Equals(item.Code, code, StringComparison.OrdinalIgnoreCase), 409, "INDUSTRY_CODE_IMMUTABLE");
            var changed = item.Name != name || item.Status != input.Status;
            item.Code = code;
            item.Name = name;
            item.Status = input.Status!.Value;
            if (id is null)
                store.Add(item);
            else if (changed)
            {
                // Downstream B2B/AI projections reject changed content at the same source version.
                var companyIds = (await store.ListAsync<CompanyIndustry>(x => x.IndustryId == item.IndustryId, ct)).Select(x => x.CompanyId).ToArray();
                foreach (var companyId in companyIds.Distinct())
                {
                    var company = await store.FindAsync<Company>(x => x.CompanyId == companyId, ct) ?? throw new BusinessException(404, "COMPANY_NOT_FOUND");
                    company.UpdatedAt = clock.GetUtcNow();
                    store.Touch(company);
                }
            }

            await store.SaveAsync(ct);
            return item;
        }, ct);
    }
}

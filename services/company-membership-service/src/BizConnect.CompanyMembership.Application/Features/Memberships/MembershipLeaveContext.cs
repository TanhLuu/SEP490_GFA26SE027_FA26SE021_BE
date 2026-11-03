using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Memberships;
public abstract class MembershipLeaveContext(ICompanyDataStore store, MediatR.ISender lifecycle, MediatR.ISender packages, MediatR.ISender mediator)
{
    protected readonly ICompanyDataStore store = store;
    protected readonly MediatR.ISender lifecycle = lifecycle;
    protected readonly MediatR.ISender packages = packages;
    protected readonly MediatR.ISender mediator = mediator;
}

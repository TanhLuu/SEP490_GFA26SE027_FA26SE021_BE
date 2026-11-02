using BizConnect.CompanyMembership.Domain.Entities;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipReminders;
public abstract class MembershipReminderContext(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ITargetTenantValidation tenants, MediatR.ISender mediator)
{
    protected readonly ICompanyDataStore store = store;
    protected readonly IBusinessActor actor = actor;
    protected readonly TimeProvider clock = clock;
    protected readonly ITargetTenantValidation tenants = tenants;
    protected readonly MediatR.ISender mediator = mediator;
    public static int[] DefaultDaysBefore => [7, 1];

    public static int[] ValidateDays(int[]? days)
    {
        Rules.Require(days is { Length: <= 6 } && days.All(day => day is >= 1 and <= 60) && days.Distinct().Count() == days.Length, 400, "INVALID_MEMBERSHIP_REMINDER_DAYS");
        return days!.OrderDescending().ToArray();
    }
}

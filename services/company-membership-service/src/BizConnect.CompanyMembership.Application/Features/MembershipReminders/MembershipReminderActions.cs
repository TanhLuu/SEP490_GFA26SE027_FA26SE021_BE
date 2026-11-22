using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
namespace BizConnect.CompanyMembership.Application.Features.MembershipReminders;
public sealed class MembershipReminderActions(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ITargetTenantValidation tenants)
{
    private readonly ICompanyDataStore store = store;
    private readonly IBusinessActor actor = actor;
    private readonly TimeProvider clock = clock;
    private readonly ITargetTenantValidation tenants = tenants;
    public static int[] DefaultDaysBefore => [7, 1];

    public static int[] ValidateDays(int[]? days)
    {
        Rules.Require(days is { Length: <= 6 } && days.All(day => day is >= 1 and <= 60) && days.Distinct().Count() == days.Length, 400, "INVALID_MEMBERSHIP_REMINDER_DAYS");
        return days!.OrderDescending().ToArray();
    }
}

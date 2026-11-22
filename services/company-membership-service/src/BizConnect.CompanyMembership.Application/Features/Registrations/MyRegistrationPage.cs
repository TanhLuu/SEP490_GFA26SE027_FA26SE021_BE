using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Registrations;
public sealed record MyRegistrationPage(IReadOnlyList<MyRegistrationItem> Items, int Page, int PageSize, int Total);

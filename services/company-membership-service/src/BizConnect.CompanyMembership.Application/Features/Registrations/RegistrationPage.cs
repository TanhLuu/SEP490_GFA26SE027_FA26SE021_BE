using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Registrations;
public sealed record RegistrationPage(IReadOnlyList<RegistrationItem> Items, int Page, int PageSize, int Total);

using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Registrations;
public sealed record RegistrationView(BusinessRegistration Registration, Company Company, IReadOnlyList<IndustryView>? Industries = null, RegistrationDocumentChecklist? DocumentChecklist = null);

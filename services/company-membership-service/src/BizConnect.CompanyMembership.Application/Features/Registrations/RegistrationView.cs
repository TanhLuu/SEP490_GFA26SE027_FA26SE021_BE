using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.Documents;
namespace BizConnect.CompanyMembership.Application.Features.Registrations;
public sealed record RegistrationView(BusinessRegistration Registration, Company Company, IReadOnlyList<IndustryView>? Industries = null, RegistrationDocumentChecklist? DocumentChecklist = null);

using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.Industries;
namespace BizConnect.CompanyMembership.Application.Features.Industries.Commands.IndustrySave;
public sealed record IndustrySaveCommand(Guid? id, IndustryCatalogInput input) : IRequest<IndustryCatalogView>;
